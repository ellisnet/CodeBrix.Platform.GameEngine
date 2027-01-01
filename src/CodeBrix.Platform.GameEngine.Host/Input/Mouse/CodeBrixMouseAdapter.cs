using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Numerics;
using System.Threading;
using CodeBrix.GameEngine.Input.Keyboard;
using CodeBrix.GameEngine.Input.Mouse;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace CodeBrix.GameEngine.Host.Input.Mouse;

/// <summary>
/// Provides a mouse/pointer input adapter for CodeBrix.Platform applications, tracking pointer
/// position, button states, modifier keys, and scroll events on a <see cref="UIElement"/>
/// (typically the game surface canvas).
/// </summary>
/// <remarks>
/// Every pointer event this adapter reads on the element (press, release, wheel, cancel, capture loss, and
/// a move while a button it tracks is held - a drag) is marked handled
/// (<see cref="PointerRoutedEventArgs.Handled"/>); a hover move is read but left unhandled, so hover
/// tracking above the surface keeps working. The game owns input over its surface, so ancestors of the surface (a ScrollViewer, a page-level handler) do not act on a game click
/// as well, and the framework does not take a click on the focused surface as one nobody wanted (which
/// would drop keyboard focus). Events that are not the surface's own never reach the adapter, and an event
/// something inside the surface handled first (a button placed over the game) is left alone. A handler of
/// the application's own on the surface sees the events too when it is subscribed with
/// <see cref="UIElement.AddHandler"/> and <c>handledEventsToo: true</c>; one attached with <c>+=</c> after
/// this adapter does not.
/// <para>
/// The adapter captures the pointer on the element for the duration of a press
/// (<see cref="UIElement.CapturePointer"/>), so the release reaches it even when the press opened
/// something over the surface (a pane, a dialog) before the button came up; the capture is released when
/// the last button is released or the pointer is cancelled. When the capture is lost
/// (<see cref="UIElement.PointerCaptureLost"/>) or the pointer is cancelled, every pressed button is
/// cleared, so a button is never reported held after the adapter stops seeing the pointer.
/// </para>
/// <para>
/// Every press and release is kept with its position until the engine reads it
/// (<see cref="ConsumeButtonChanges"/>), so a click shorter than the time between two polls is not lost.
/// </para>
/// <para>
/// The side buttons of a mouse are <see cref="MouseButton.Back"/> and <see cref="MouseButton.Forward"/>.
/// </para>
/// </remarks>
public sealed class CodeBrixMouseAdapter : IMouseAdapter, IDisposable
{
    private readonly UIElement _element;
    private readonly PointerCoordinateMapper _coordinates;
    private readonly PointerEventHandler _pressedHandler;
    private readonly PointerEventHandler _releasedHandler;
    private readonly PointerEventHandler _movedHandler;
    private readonly PointerEventHandler _wheelChangedHandler;
    private readonly PointerEventHandler _canceledHandler;
    private readonly PointerEventHandler _captureLostHandler;
    private const int MaximumChanges = 256;

    private readonly HashSet<MouseButton> _pressed = new(); // UI thread only
    private readonly ConcurrentQueue<MouseButtonChange> _changes = new();
    private readonly int[] _presses = new int[8]; // by the number of the button's bit
    private volatile HashSet<MouseButton> _shownPressed = new();
    private volatile bool _isTouch;
    private Point _currentPosition;
    private KeyboardModifierState _modifiers;
    private int _scrollDelta;
    private Pointer? _capturedPointer;
    private bool _isDisposed;

    /// <summary>
    /// Gets the current position of the pointer cursor in logical Backbuffer ScreenPx — the space
    /// the engine's views, cameras and drawings work in — mapped from the element's own pixels
    /// through the render surface adapter's presentation transform.
    /// </summary>
    /// <remarks>
    /// A pointer over the letterbox or pillarbox margins keeps its outside coordinates (negative, or
    /// past the logical width or height) rather than being clamped to the edge of the image.
    /// </remarks>
    public Point CurrentPosition => _currentPosition;

    /// <summary>
    /// Gets the set of currently pressed mouse buttons. The adapter never changes a set it has handed out;
    /// every change of a button gives a new one.
    /// </summary>
    public HashSet<MouseButton> PressedButtons => _shownPressed;

    /// <inheritdoc/>
    public int GetPressCount(MouseButton button) =>
        BitOperations.IsPow2((int)button) && (int)button < 1 << _presses.Length
            ? Volatile.Read(ref _presses[BitOperations.Log2((uint)button)])
            : 0;

    /// <inheritdoc/>
    public bool IsTouch => _isTouch;

    /// <inheritdoc/>
    public IReadOnlyList<MouseButtonChange> ConsumeButtonChanges()
    {
        if (_changes.IsEmpty) return [];

        var changes = new List<MouseButtonChange>();
        while (_changes.TryDequeue(out var change))
        {
            changes.Add(change);
        }

        return changes;
    }

    /// <summary>
    /// Gets the current state of keyboard modifiers (Shift, Ctrl, Alt).
    /// </summary>
    public KeyboardModifierState CurrentKeyboardModifiers => _modifiers;

    /// <summary>
    /// Gets the accumulated scroll wheel delta since the last read, then resets it to zero.
    /// </summary>
    public int ScrollDelta => Interlocked.Exchange(ref _scrollDelta, 0);

    /// <summary>
    /// Initializes a new instance of the <see cref="CodeBrixMouseAdapter"/> class attached to the specified element.
    /// </summary>
    /// <param name="element">The element to monitor for pointer events.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="element"/> is <see langword="null"/>.</exception>
    public CodeBrixMouseAdapter(UIElement element)
    {
        _element = element ?? throw new ArgumentNullException(nameof(element));
        _coordinates = new PointerCoordinateMapper(element);

        // Subscribed for handled events too, so the adapters on one surface each see every event
        // whichever of them marked it handled first (see SurfacePointerEvents).
        _pressedHandler = OnPointerPressed;
        _releasedHandler = OnPointerReleased;
        _movedHandler = OnPointerMoved;
        _wheelChangedHandler = OnPointerWheelChanged;
        _canceledHandler = OnPointerCanceled;
        _captureLostHandler = OnPointerCaptureLost;
        SurfacePointerEvents.Subscribe(_element, UIElement.PointerPressedEvent, _pressedHandler);
        SurfacePointerEvents.Subscribe(_element, UIElement.PointerReleasedEvent, _releasedHandler);
        SurfacePointerEvents.Subscribe(_element, UIElement.PointerMovedEvent, _movedHandler);
        SurfacePointerEvents.Subscribe(_element, UIElement.PointerWheelChangedEvent, _wheelChangedHandler);
        SurfacePointerEvents.Subscribe(_element, UIElement.PointerCanceledEvent, _canceledHandler);
        SurfacePointerEvents.Subscribe(_element, UIElement.PointerCaptureLostEvent, _captureLostHandler);
    }

    private void OnPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (!SurfacePointerEvents.IsAvailable(e)) return;

        var point = e.GetCurrentPoint(_element);
        var props = point.Properties;
        UpdatePosition(point.Position, e.KeyModifiers);
        _isTouch = e.Pointer.PointerDeviceType != PointerDeviceType.Mouse; // before the button is shown
        SyncButtons(props);
        SurfacePointerEvents.Consume(e);

        // Keep the pointer until the button comes up, so the release reaches this adapter even when
        // the press opened something over the surface before it.
        if (_pressed.Count > 0 && _element.CapturePointer(e.Pointer))
            _capturedPointer = e.Pointer;
    }

    private void OnPointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!SurfacePointerEvents.IsAvailable(e)) return;

        var point = e.GetCurrentPoint(_element);
        var props = point.Properties;
        UpdatePosition(point.Position, e.KeyModifiers);
        // Re-sync from the live button state so the button that was just released is cleared.
        SyncButtons(props);
        SurfacePointerEvents.Consume(e);

        if (_pressed.Count == 0) ReleaseCapture();
    }

    private void OnPointerCanceled(object sender, PointerRoutedEventArgs e)
    {
        if (!SurfacePointerEvents.IsAvailable(e)) return;

        // The system took the pointer away: nothing is held any more.
        UpdatePosition(e.GetCurrentPoint(_element).Position, e.KeyModifiers);
        CancelButtons();
        SurfacePointerEvents.Consume(e);
        ReleaseCapture();
    }

    private void OnPointerCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        // The loss of the adapter's own capture is always read: the framework builds this event from the
        // last one dispatched to the surface, which this adapter has usually marked handled already.
        var ownCapture = _capturedPointer is { } captured
            && captured.PointerId == e.Pointer.PointerId
            && captured.PointerDeviceType == e.Pointer.PointerDeviceType;
        if (!ownCapture && !SurfacePointerEvents.IsAvailable(e)) return;

        // The release of a pointer whose capture is gone may never reach this adapter, so every pressed
        // button counts as released - whatever buttons the event itself reports.
        _capturedPointer = null;
        UpdatePosition(e.GetCurrentPoint(_element).Position, e.KeyModifiers);
        CancelButtons();
        SurfacePointerEvents.Consume(e);
    }

    private void ReleaseCapture()
    {
        var pointer = _capturedPointer;
        if (pointer is null) return;

        // Cleared first: releasing raises PointerCaptureLost on the element, which comes back here.
        _capturedPointer = null;
        _element.ReleasePointerCapture(pointer);
    }

    private void OnPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!SurfacePointerEvents.IsAvailable(e)) return;

        var point = e.GetCurrentPoint(_element);
        UpdatePosition(point.Position, e.KeyModifiers);

        // Only a drag is kept; a hover move still bubbles to the surface's ancestors.
        if (_pressed.Count > 0) SurfacePointerEvents.Consume(e);
    }

    private void OnPointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        if (!SurfacePointerEvents.IsAvailable(e)) return;

        // MouseWheelDelta is already in Windows WHEEL_DELTA units (120 per notch);
        // positive = scroll up/away, matching the engine convention.
        var delta = e.GetCurrentPoint(_element).Properties.MouseWheelDelta;
        Interlocked.Add(ref _scrollDelta, delta);
        SurfacePointerEvents.Consume(e);
    }

    private void SyncButtons(PointerPointProperties properties)
    {
        SyncButton(MouseButton.Left, properties.IsLeftButtonPressed);
        SyncButton(MouseButton.Right, properties.IsRightButtonPressed);
        SyncButton(MouseButton.Middle, properties.IsMiddleButtonPressed);
        SyncButton(MouseButton.Back, properties.IsXButton1Pressed);
        SyncButton(MouseButton.Forward, properties.IsXButton2Pressed);
        ShowPressed();
    }

    private void SyncButton(MouseButton button, bool isDown)
    {
        if (isDown ? _pressed.Add(button) : _pressed.Remove(button))
            Note(button, isDown ? MouseButtonChangeKind.Pressed : MouseButtonChangeKind.Released);
    }

    private void CancelButtons()
    {
        foreach (var button in _pressed)
            Note(button, MouseButtonChangeKind.Canceled);

        _pressed.Clear();
        ShowPressed();
    }

    private void Note(MouseButton button, MouseButtonChangeKind kind)
    {
        if (kind == MouseButtonChangeKind.Pressed && !_isTouch)
            Interlocked.Increment(ref _presses[BitOperations.Log2((uint)button)]);

        _changes.Enqueue(new MouseButtonChange(button, kind, _currentPosition, _modifiers));

        // Nothing reads them while the engine stands still; what is that old is dropped anyway.
        while (_changes.Count > MaximumChanges)
            _changes.TryDequeue(out _);
    }

    // After the changes were noted: a button the engine sees pressed has its press among them.
    private void ShowPressed()
    {
        if (!_shownPressed.SetEquals(_pressed))
            _shownPressed = new HashSet<MouseButton>(_pressed);
    }

    private void UpdatePosition(global::Windows.Foundation.Point position, VirtualKeyModifiers keyModifiers)
    {
        _currentPosition = _coordinates.ToScreenPx(position);

        var modifiers = KeyboardModifierState.None;
        if ((keyModifiers & VirtualKeyModifiers.Shift) != 0) modifiers |= KeyboardModifierState.Shift;
        if ((keyModifiers & VirtualKeyModifiers.Control) != 0) modifiers |= KeyboardModifierState.Ctrl;
        if ((keyModifiers & VirtualKeyModifiers.Menu) != 0) modifiers |= KeyboardModifierState.Alt;
        _modifiers = modifiers;
    }

    /// <summary>
    /// Releases all resources and removes all event handlers registered by this adapter.
    /// </summary>
    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;

        SurfacePointerEvents.Unsubscribe(_element, UIElement.PointerPressedEvent, _pressedHandler);
        SurfacePointerEvents.Unsubscribe(_element, UIElement.PointerReleasedEvent, _releasedHandler);
        SurfacePointerEvents.Unsubscribe(_element, UIElement.PointerMovedEvent, _movedHandler);
        SurfacePointerEvents.Unsubscribe(_element, UIElement.PointerWheelChangedEvent, _wheelChangedHandler);
        SurfacePointerEvents.Unsubscribe(_element, UIElement.PointerCanceledEvent, _canceledHandler);
        SurfacePointerEvents.Unsubscribe(_element, UIElement.PointerCaptureLostEvent, _captureLostHandler);

        // Handlers are gone, so a capture the adapter still holds is simply handed back.
        ReleaseCapture();
        _pressed.Clear();
        ShowPressed();
        _changes.Clear();
    }
}
