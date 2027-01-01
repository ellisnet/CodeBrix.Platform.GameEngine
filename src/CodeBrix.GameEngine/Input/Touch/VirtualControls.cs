using System;
using System.Collections.Generic;
using System.Numerics;
using CodeBrix.GameEngine.Graphics3D;
using CodeBrix.GameEngine.Input.Actions;
using CodeBrix.GameEngine.Input.Gamepad;
using CodeBrix.GameEngine.Rendering.Text;
using CodeBrix.GameEngine.Timers;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.GameEngine.Input.Touch;

/// <summary>
/// Sticks and buttons on the screen, for players without a gamepad and a keyboard. Give them to the game's
/// <see cref="InputActionMap"/> (<see cref="InputActionMap.VirtualControls"/>) and they act like those of a gamepad: the
/// game reads its actions as before and needs no code for them.
/// </summary>
/// <remarks>
/// <para>
/// The fingers come from <see cref="TouchEventPoller"/>, whatever element the Host listens to. To try the controls with a
/// mouse, let the Host report the mouse as a finger.
/// </para>
/// <para>
/// They are drawn over a 3D view as its <see cref="ISceneOverlay"/>, and over the 2D surface of the engine with a
/// <see cref="VirtualControlsDrawing"/>. The size of the picture they are drawn on places them; until they were drawn
/// once, or <see cref="SetSize"/> was called, they do not react.
/// </para>
/// <para>
/// A finger that touches a control keeps it until it is lifted or cancelled. Every finger has its own control, so a stick
/// and a button are used together. When the engine pauses, when the player goes to another program and when the controls
/// are hidden, all of them are let go.
/// </para>
/// </remarks>
public sealed class VirtualControls : ISceneOverlay, IDisposable
{
    private readonly object _gate = new();
    private readonly Func<ITouchInput?> _touch;
    private readonly List<VirtualControl> _controls = [];
    private readonly VirtualPad _pad = new();
    private readonly MissedInput _missed = new();
    private readonly GfxPaint _paint = new() { IsAntialias = true };
    private readonly HashSet<int> _takenTouches = []; // those the source told of; the others can be gestures
    private ITouchInput? _source;
    private Action<InputDeviceKind>? _noteDevice;
    private GestureCounter? _gestures;
    private VirtualControlsVisibility _visibility;
    private volatile InputDeviceKind _lastDevice;
    private VirtualControlsLook _look = new();
    private GfxRect _area;
    private GfxTypeface? _typeface;
    private GfxFont? _font;
    private float _margin = 0.04f;
    private float _smallestSide = 240f;
    private float _largestSide = 1200f;
    private bool _disposed;

    /// <summary>Creates an empty set that listens to the fingers of the engine.</summary>
    public VirtualControls()
        : this(() => TouchEventPoller.Instance)
    {
    }

    /// <summary>Creates an empty set that listens to other fingers, for tests and for a game with its own source.</summary>
    /// <param name="touch">Returns the source, or <see langword="null"/> for none; it is asked again and again.</param>
    public VirtualControls(Func<ITouchInput?> touch)
    {
        ArgumentNullException.ThrowIfNull(touch);
        _touch = touch;
    }

    /// <summary>
    /// Creates the usual set: a stick at the bottom left, the four face buttons at the bottom right and a small Start
    /// button at the top right.
    /// </summary>
    /// <param name="withRightStick">Whether a second stick, to look around, takes the corner at the bottom right; the
    /// face buttons are then above it.</param>
    /// <returns>The controls; more can be added.</returns>
    public static VirtualControls CreateStandard(bool withRightStick = false)
    {
        var controls = new VirtualControls();
        controls.Add(new VirtualStick(GamepadStick.Left, ScreenCorner.BottomLeft, new Vector2(0.2f, 0.2f)));
        float up = 0f;
        if (withRightStick)
        {
            controls.Add(new VirtualStick(GamepadStick.Right, ScreenCorner.BottomRight, new Vector2(0.2f, 0.2f)));
            up = 0.4f;
        }

        controls.Add(new VirtualButton(GamepadButtons.A, "A", ScreenCorner.BottomRight, new Vector2(0.2f, 0.08f + up)));
        controls.Add(new VirtualButton(GamepadButtons.B, "B", ScreenCorner.BottomRight, new Vector2(0.08f, 0.2f + up)));
        controls.Add(new VirtualButton(GamepadButtons.X, "X", ScreenCorner.BottomRight, new Vector2(0.32f, 0.2f + up)));
        controls.Add(new VirtualButton(GamepadButtons.Y, "Y", ScreenCorner.BottomRight, new Vector2(0.2f, 0.32f + up)));
        controls.Add(new VirtualButton(GamepadButtons.Start, "II", ScreenCorner.TopRight, new Vector2(0.05f, 0.05f), 0.05f));
        return controls;
    }

    /// <summary>Gets the sticks and buttons: a copy.</summary>
    public IReadOnlyList<VirtualControl> Controls
    {
        get
        {
            lock (_gate)
                return _controls.ToArray();
        }
    }

    /// <summary>Gets or sets when the controls are shown. At first <see cref="VirtualControlsVisibility.Auto"/>.</summary>
    public VirtualControlsVisibility Visibility
    {
        get => _visibility;
        set
        {
            _visibility = value;
            if (!IsVisible)
                ReleaseAll();
        }
    }

    /// <summary>
    /// Gets whether the controls are shown and react. In the Auto case a game for phones sets
    /// <see cref="InputActionMap.LastDevice"/> to Touch at its start, so that they are there before the first touch.
    /// </summary>
    public bool IsVisible => _visibility switch
    {
        VirtualControlsVisibility.Always => true,
        VirtualControlsVisibility.Never => false,
        _ => _lastDevice == InputDeviceKind.Touch,
    };

    /// <summary>Gets or sets the colours, lines and the font.</summary>
    public VirtualControlsLook Look
    {
        get => _look;
        set => _look = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>Gets or sets the free space at the edges, a share of the shorter side of the screen. At first 0.04.</summary>
    public float Margin
    {
        get => _margin;
        set => _margin = value >= 0f && float.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "The margin must be zero or more.");
    }

    /// <summary>
    /// Gets or sets the shortest side of a screen the sizes are shares of: on a smaller one the controls do not shrink any
    /// further. In the units the controls are drawn in; at first 240.
    /// </summary>
    public float SmallestSide
    {
        get => _smallestSide;
        set => _smallestSide = CheckSide(value);
    }

    /// <summary>
    /// Gets or sets the longest shorter side of a screen the sizes are shares of: on a larger one the controls do not grow
    /// any further. In the units the controls are drawn in; at first 1200.
    /// </summary>
    public float LargestSide
    {
        get => _largestSide;
        set => _largestSide = CheckSide(value);
    }

    /// <summary>Gets the gamepad the controls act as.</summary>
    internal IGamepadAdapter Pad => _pad;

    /// <summary>Adds a stick or a button.</summary>
    /// <param name="control">The control. It belongs to one set.</param>
    /// <returns>These controls, for chaining.</returns>
    public VirtualControls Add(VirtualControl control)
    {
        ArgumentNullException.ThrowIfNull(control);
        lock (_gate)
        {
            if (!_controls.Contains(control))
                _controls.Add(control);

            PlaceControls();
        }

        return this;
    }

    /// <summary>Removes a stick or a button; a finger on it lets go.</summary>
    /// <param name="control">The control.</param>
    /// <returns><see langword="true"/> if it was there.</returns>
    public bool Remove(VirtualControl control)
    {
        lock (_gate)
        {
            if (control is null || !_controls.Remove(control))
                return false;

            LetGo(control);
            return true;
        }
    }

    /// <summary>
    /// Sets the size of the picture the controls belong to. Drawing them does it too, so a game calls this only when it
    /// draws them in its own way or when they must react before they were drawn.
    /// </summary>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    public void SetSize(float width, float height) => SetArea(GfxRect.Create(width, height));

    /// <summary>
    /// A finger touched the screen. The source of the fingers does this; a game calls it only for fingers it knows from
    /// elsewhere.
    /// </summary>
    /// <param name="touchId">The id of the finger.</param>
    /// <param name="position">Where, in the units the controls are drawn in.</param>
    /// <returns><see langword="true"/> if a control took the finger.</returns>
    public bool TouchDown(int touchId, Vector2 position)
    {
        bool isTaken = false;
        lock (_gate)
        {
            // An id that comes again while a control has it: its end was lost.
            LetGo(touchId);
            if (IsVisible && FindFree(position) is { } control)
            {
                control.Hold(touchId, position);
                isTaken = true;
            }
        }

        // The first touch only shows controls that were hidden. The map is told outside of the lock: it reads the
        // controls while it holds its own.
        _noteDevice?.Invoke(InputDeviceKind.Touch);
        _lastDevice = InputDeviceKind.Touch;
        return isTaken;
    }

    /// <summary>A finger moved.</summary>
    /// <param name="touchId">The id of the finger.</param>
    /// <param name="position">Where it is now, in the units the controls are drawn in.</param>
    public void TouchMove(int touchId, Vector2 position)
    {
        lock (_gate)
        {
            foreach (VirtualControl control in _controls)
            {
                if (control.TouchId == touchId)
                    control.Move(position);
            }
        }
    }

    /// <summary>A finger was lifted, or the system took it away.</summary>
    /// <param name="touchId">The id of the finger.</param>
    public void TouchUp(int touchId)
    {
        lock (_gate)
            LetGo(touchId);
    }

    /// <summary>Lets go of everything. Fingers that are still on the screen have to touch again.</summary>
    public void ReleaseAll()
    {
        lock (_gate)
        {
            foreach (VirtualControl control in _controls)
                LetGo(control);

            _pad.Clear();
        }
    }

    /// <inheritdoc />
    public void Draw(GfxCanvas canvas, GfxSize size) => DrawIn(canvas, GfxRect.Create(size.Width, size.Height));

    /// <summary>Draws the controls in a part of a picture, and places them there. Nothing is drawn while they are hidden.</summary>
    /// <param name="canvas">The canvas.</param>
    /// <param name="area">The part of the picture, in the units of the canvas. Fingers are expected in the same units.</param>
    public void DrawIn(GfxCanvas canvas, GfxRect area)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        lock (_gate)
        {
            SetArea(area);
            if (_disposed || !IsVisible || !HasArea)
                return;

            VirtualControlsLook look = _look;
            foreach (VirtualControl control in _controls)
            {
                if (control is VirtualStick stick)
                    DrawStick(canvas, stick, look);
                else if (control is VirtualButton button)
                    DrawButton(canvas, button, look);
            }
        }
    }

    /// <summary>Lets go of everything, stops listening and releases what drawing needed.</summary>
    public void Dispose()
    {
        Disconnect();
        lock (_gate)
        {
            if (_disposed)
                return;

            _disposed = true;
            _paint.Dispose();
            _font?.Dispose();
            _font = null;
            _typeface = null;
        }
    }

    /// <summary>
    /// The map that reads the controls wants to know when a finger was used, and about the gestures of the fingers that are
    /// not on a control.
    /// </summary>
    internal void Connect(Action<InputDeviceKind> noteDevice, GestureCounter gestures)
    {
        _noteDevice = noteDevice;
        _gestures = gestures;
        Listen();
    }

    internal void Disconnect()
    {
        _noteDevice = null;
        StopListening();
        _gestures = null;
    }

    internal void StopListening()
    {
        ListenTo(null);
        ReleaseAll();
    }

    /// <summary>
    /// Brings <see cref="Pad"/> up to date for the map, which calls this on every read. A tap that began and ended since
    /// the last call is pressed for this one.
    /// </summary>
    internal void Sample(InputDeviceKind lastDevice)
    {
        Listen();
        _lastDevice = lastDevice;
        bool dropMissed = _missed.IsStale(HighResTimer.GetCurrentTick());
        lock (_gate)
        {
            if (!IsVisible)
            {
                ReleaseAll();
                return;
            }

            if (dropMissed)
            {
                // Taps from before the map began to read, or from a pause.
                foreach (VirtualControl control in _controls)
                    (control as VirtualButton)?.Forget();
            }

            _pad.Read(_controls);
        }
    }

    /// <summary>Returns whether a button was pressed at the last <see cref="Sample"/>.</summary>
    internal bool IsButtonPressed(string name) => _pad.IsNamePressed(name);

    /// <summary>Returns what is on the control that works a binding; <see langword="null"/> if there is none.</summary>
    internal string? GetLabelFor(InputBinding binding)
    {
        lock (_gate)
        {
            foreach (VirtualControl control in _controls)
            {
                switch (control)
                {
                    case VirtualButton button when (binding.Kind == InputBindingKind.GamepadButton && button.Button == binding.Button)
                        || (binding.Kind == InputBindingKind.VirtualButton && button.Name == binding.Button):
                        return button.Label.Length > 0 ? button.Label : button.Button;
                    case VirtualStick stick when binding.Kind == InputBindingKind.StickDirection && stick.Stick == binding.Stick:
                        return GamepadLabels.GetLabel(stick.Stick, binding.Direction);
                }
            }

            return null;
        }
    }

    /// <summary>Returns a number that changes with everything that is seen, for a picture that is only painted when needed.</summary>
    internal int GetPictureHash(GfxRect area)
    {
        lock (_gate)
        {
            SetArea(area);
            if (!IsVisible)
                return 0;

            var hash = new HashCode();
            hash.Add(area);
            hash.Add(_look);
            foreach (VirtualControl control in _controls)
            {
                hash.Add(control.Center);
                hash.Add(control.ScreenRadius);
                hash.Add(control.TouchId.HasValue);
                if (control is VirtualButton button)
                {
                    hash.Add(button.IsPressed);
                    hash.Add(button.Label);
                }
                else if (control is VirtualStick stick)
                {
                    hash.Add(stick.DrawnCenter);
                    hash.Add(stick.KnobCenter);
                }
            }

            return hash.ToHashCode();
        }
    }

    /// <summary>Returns the smallest rectangle around everything that is painted in an area.</summary>
    internal GfxRect GetPaintedBounds(GfxRect area)
    {
        lock (_gate)
        {
            SetArea(area);
            GfxRect bounds = GfxRect.Empty;
            foreach (VirtualControl control in _controls)
            {
                GfxRect own = control.PaintedBounds;
                float edge = (control.ScreenRadius * Math.Max(0f, _look.OutlineWidth)) + 2f;
                own.Inflate(edge, edge);
                bounds = bounds.IsEmpty ? own : GfxRect.Union(bounds, own);
            }

            return bounds;
        }
    }

    private bool HasArea => _area.Width > 0f && _area.Height > 0f;

    private static float CheckSide(float value) => value > 0f && float.IsFinite(value)
        ? value
        : throw new ArgumentOutOfRangeException(nameof(value), value, "The side must be above zero.");

    private void SetArea(GfxRect area)
    {
        lock (_gate)
        {
            if (!float.IsFinite(area.Left) || !float.IsFinite(area.Top) || !float.IsFinite(area.Right) || !float.IsFinite(area.Bottom))
                return;

            _area = area;
            PlaceControls();
        }
    }

    private void PlaceControls()
    {
        if (!HasArea)
            return;

        float side = Math.Min(_area.Width, _area.Height);
        float unit = Math.Min(Math.Max(side, _smallestSide), _largestSide);
        foreach (VirtualControl control in _controls)
            control.Place(_area, unit, _margin * unit);
    }

    // The nearest one, because the reach of a stick can overlap a button. A button that is hit directly comes first.
    private VirtualControl? FindFree(Vector2 position)
    {
        VirtualControl? found = null;
        float nearest = float.PositiveInfinity;
        if (!HasArea)
            return null;

        foreach (VirtualControl control in _controls)
        {
            if (control.TouchId is not null || !control.IsHit(position))
                continue;

            float distance = Vector2.Distance(position, control.Center);
            bool isBetter = found is VirtualButton == control is VirtualButton ? distance < nearest : control is VirtualButton;
            if (isBetter)
            {
                found = control;
                nearest = distance;
            }
        }

        return found;
    }

    private void LetGo(int touchId)
    {
        foreach (VirtualControl control in _controls)
        {
            if (control.TouchId == touchId)
                control.Release();
        }
    }

    private static void LetGo(VirtualControl control)
    {
        control.Release();
        (control as VirtualButton)?.Forget();
    }

    // ---- The fingers. The poller of the engine is replaced when the game gets another touch adapter. ----

    private void Listen() => ListenTo(_disposed ? null : _touch());

    private void ListenTo(ITouchInput? source)
    {
        ITouchInput? previous = _source;
        if (ReferenceEquals(source, previous))
            return;

        _source = source;
        if (previous is not null)
        {
            previous.TouchBegan -= OnTouchBegan;
            previous.TouchMoved -= OnTouchMoved;
            previous.TouchEnded -= OnTouchEnded;
            if (previous is TouchEventPoller poller)
                poller.ContactsForgotten -= OnContactsForgotten;

            OnContactsForgotten();
            ReleaseAll();
        }

        if (source is not null)
        {
            source.TouchBegan += OnTouchBegan;
            source.TouchMoved += OnTouchMoved;
            source.TouchEnded += OnTouchEnded;
            if (source is TouchEventPoller poller)
                poller.ContactsForgotten += OnContactsForgotten;
        }
    }

    private void OnTouchBegan(object? sender, TouchEventArgs e)
    {
        bool isTaken = TouchDown(e.Touch.Id, ToArea(sender, e.Touch));
        lock (_gate)
        {
            if (isTaken)
                _takenTouches.Add(e.Touch.Id);
            else
                _takenTouches.Remove(e.Touch.Id);
        }

        if (!isTaken)
            _gestures?.OnBegan(sender, e);
    }

    private void OnTouchMoved(object? sender, TouchEventArgs e)
    {
        TouchMove(e.Touch.Id, ToArea(sender, e.Touch));
        bool isTaken;
        lock (_gate)
            isTaken = _takenTouches.Contains(e.Touch.Id);

        if (!isTaken)
            _gestures?.OnMoved(sender, e);
    }

    private void OnTouchEnded(object? sender, TouchEventArgs e)
    {
        TouchUp(e.Touch.Id);
        bool isTaken;
        lock (_gate)
            isTaken = _takenTouches.Remove(e.Touch.Id);

        if (!isTaken)
            _gestures?.OnEnded(sender, e);
    }

    private void OnContactsForgotten()
    {
        lock (_gate)
            _takenTouches.Clear();

        _gestures?.Reset();
    }

    private Vector2 ToArea(object? sender, TouchPoint touch)
    {
        var position = new Vector2(touch.Position.X, touch.Position.Y);
        if ((sender as ITouchInput)?.SurfaceSize is not { Width: > 0f, Height: > 0f } surface)
            return position;

        lock (_gate)
        {
            return HasArea
                ? new Vector2(
                    _area.Left + (position.X * _area.Width / surface.Width),
                    _area.Top + (position.Y * _area.Height / surface.Height))
                : position;
        }
    }

    // ---- Drawing ----

    private void DrawStick(GfxCanvas canvas, VirtualStick stick, VirtualControlsLook look)
    {
        DrawCircle(canvas, stick.DrawnCenter, stick.ScreenRadius, look.Base, look);
        DrawCircle(canvas, stick.KnobCenter, stick.ScreenRadius * VirtualStick.KnobShare,
            stick.TouchId is null ? look.Knob : look.Pressed, look);
    }

    private void DrawButton(GfxCanvas canvas, VirtualButton button, VirtualControlsLook look)
    {
        DrawCircle(canvas, button.Center, button.ScreenRadius, button.IsPressed ? look.Pressed : look.Base, look);
        DrawLabel(canvas, button, look);
    }

    private void DrawCircle(GfxCanvas canvas, Vector2 center, float radius, GfxColor color, VirtualControlsLook look)
    {
        _paint.Style = GfxPaintStyle.Fill;
        _paint.Color = Seen(color, look);
        canvas.DrawCircle(center.X, center.Y, radius, _paint);

        float width = radius * look.OutlineWidth;
        if (width > 0f)
        {
            _paint.Style = GfxPaintStyle.Stroke;
            _paint.StrokeWidth = Math.Max(1f, width);
            _paint.Color = Seen(look.Outline, look);
            canvas.DrawCircle(center.X, center.Y, radius, _paint);
        }
    }

    private void DrawLabel(GfxCanvas canvas, VirtualButton button, VirtualControlsLook look)
    {
        if (button.Label.Length == 0
            || !FontManager.Instance.TryGet(look.FontKey ?? string.Empty, out GfxTypeface? typeface)
            || typeface is null
            || !(look.LabelSize > 0f))
        {
            return;
        }

        if (_font is null || !ReferenceEquals(typeface, _typeface))
        {
            _font?.Dispose();
            _font = new GfxFont(typeface, 12f) { Subpixel = true, Edging = GfxFontEdging.Antialias };
            _typeface = typeface;
        }

        _font.Size = button.ScreenRadius * look.LabelSize;
        float width = _font.MeasureText(button.Label);
        float room = button.ScreenRadius * 1.6f;
        if (width > room)
            _font.Size *= room / width;

        GfxFontMetrics metrics = _font.Metrics;
        float baseline = button.Center.Y - ((metrics.Ascent + metrics.Descent) / 2f);
        _paint.Style = GfxPaintStyle.Fill;
        _paint.Color = Seen(button.IsPressed ? look.PressedLabel : look.Label, look);
        canvas.DrawText(button.Label, button.Center.X, baseline, GfxTextAlign.Center, _font, _paint);
    }

    private static GfxColor Seen(GfxColor color, VirtualControlsLook look) =>
        look.Opacity >= 1f ? color : color.WithAlpha((byte)(look.Opacity > 0f ? color.Alpha * look.Opacity : 0f));

    /// <summary>What the controls do, in the form of a gamepad.</summary>
    private sealed class VirtualPad : IGamepadAdapter
    {
        private static readonly HashSet<string> Nothing = [];

        // Replaced as a whole, so that a reader never sees it change.
        private HashSet<string> _pressed = Nothing;
        private HashSet<string> _pressedNames = Nothing;

        public string GamepadId => "screen";

        public IReadOnlyCollection<string> PressedButtons => _pressed;

        public GamepadStickState? LeftStick { get; private set; } = default(GamepadStickState);

        public GamepadStickState? RightStick { get; private set; } = default(GamepadStickState);

        public float LeftTrigger => 0f;

        public float RightTrigger => 0f;

        public void Read(List<VirtualControl> controls)
        {
            HashSet<string>? pressed = null;
            HashSet<string>? names = null;
            var left = default(GamepadStickState);
            var right = default(GamepadStickState);
            foreach (VirtualControl control in controls)
            {
                if (control is VirtualButton button && button.Sample())
                {
                    (pressed ??= new HashSet<string>(StringComparer.Ordinal)).Add(button.Button);
                    (names ??= new HashSet<string>(StringComparer.Ordinal)).Add(button.Name);
                }
                else if (control is VirtualStick { Stick: GamepadStick.Left } leftStick && leftStick.Value.Magnitude > left.Magnitude)
                    left = leftStick.Value;
                else if (control is VirtualStick { Stick: GamepadStick.Right } rightStick && rightStick.Value.Magnitude > right.Magnitude)
                    right = rightStick.Value;
            }

            _pressed = pressed ?? Nothing;
            _pressedNames = names ?? Nothing;
            LeftStick = left;
            RightStick = right;
        }

        public bool IsNamePressed(string name) => _pressedNames.Contains(name);

        public void Clear()
        {
            _pressed = Nothing;
            _pressedNames = Nothing;
            LeftStick = default(GamepadStickState);
            RightStick = default(GamepadStickState);
        }
    }
}
