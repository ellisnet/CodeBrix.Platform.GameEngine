using CodeBrix.GameEngine.Input.Gamepad;
using CodeBrix.Sdl3;
using System;
using System.Collections.Generic;
using static CodeBrix.Sdl3.SDL3;

namespace CodeBrix.GameEngine.Host.Input.Gamepad;

/// <summary>
/// An <see cref="IGamepadAdapter"/> backed by a single SDL gamepad.
/// </summary>
/// <remarks>
/// Instances are created and owned by <see cref="SdlGamepadManager"/>; there is no reason to
/// construct one directly. State is refreshed by the manager once per engine frame, and every
/// property here is a snapshot of the most recent refresh rather than a live query, so reading
/// several properties in one frame is guaranteed to give a consistent view of the controller.
/// </remarks>
public sealed unsafe class SdlGamepadAdapter : IGamepadAdapter, IDisposable
{
    private readonly HashSet<string> _pressedButtons = new(StringComparer.Ordinal);

    private readonly IReadOnlyDictionary<string, string> _labels;

    // The manager uses and closes the gamepad under this lock; a game can ask for a rumble on any thread.
    private readonly object _gate;

    private SDL_Gamepad* _gamepad;
    private bool _disposed;
    private bool _isWithoutFocus;
    private bool _mayRumble;

    // A freshly connected Bluetooth controller reads -32768 on every stick axis - full deflection in
    // both directions - until its first HID report arrives, and an Xbox controller sends that only
    // when the player touches it, which can be seconds later. A deadzone cannot filter a maximum
    // reading. So an axis that is at its end when it is read for the first time counts as centered
    // until it has moved. That is decided for each axis on its own: SDL drops reports that arrive
    // without the keyboard focus, so the axes can get their first real values at different times.
    private readonly short?[] _untouchedValues = new short?[(int)SDL_GamepadAxis.SDL_GAMEPAD_AXIS_COUNT];
    private readonly bool[] _hasMoved = new bool[(int)SDL_GamepadAxis.SDL_GAMEPAD_AXIS_COUNT];

    internal SdlGamepadAdapter(SDL_Gamepad* gamepad, int instanceId, string name, object gate)
    {
        _gamepad = gamepad;
        _gate = gate;
        InstanceId = instanceId;
        Name = name;
        GamepadId = $"sdl:{instanceId}";

        SDL_GamepadType type = SDL_GetGamepadType(gamepad);
        Style = SdlGamepadLabels.StyleOf(type);
        _labels = SdlGamepadLabels.LabelsOf(gamepad, type);
        HasRumble = SDL_GetBooleanProperty(SDL_GetGamepadProperties(gamepad), SDL_PROP_GAMEPAD_CAP_RUMBLE_BOOLEAN, false);
    }

    /// <summary>
    /// Gets the unique identifier for the gamepad device.
    /// </summary>
    /// <remarks>
    /// Derived from the SDL joystick instance ID, which is not reused while a device stays
    /// connected. A controller that disconnects and reconnects gets a NEW identifier, so anything
    /// registered against the old one - button monitoring in particular - has to be registered
    /// again for the new adapter.
    /// </remarks>
    public string GamepadId { get; }

    /// <summary>
    /// Gets the SDL joystick instance ID backing this adapter.
    /// </summary>
    public int InstanceId { get; }

    /// <summary>
    /// Gets the human-readable device name reported by SDL, for example "Xbox One S Controller".
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets a read-only collection of button identifiers that are currently pressed on the gamepad.
    /// </summary>
    /// <remarks>
    /// The values come from <see cref="SdlGamepadButtons"/>. This is a live view of the adapter's
    /// internal set: it is refreshed in place each frame rather than reallocated, so it should be
    /// read within the frame and not cached.
    /// </remarks>
    public IReadOnlyCollection<string> PressedButtons => _pressedButtons;

    /// <summary>
    /// Gets the current state of the left analog stick.
    /// </summary>
    public GamepadStickState? LeftStick { get; private set; }

    /// <summary>
    /// Gets the current state of the right analog stick.
    /// </summary>
    public GamepadStickState? RightStick { get; private set; }

    /// <summary>
    /// Gets the current pressure of the left trigger, from 0.0 (released) to 1.0 (fully pressed).
    /// </summary>
    public float LeftTrigger { get; private set; }

    /// <summary>
    /// Gets the current pressure of the right trigger, from 0.0 (released) to 1.0 (fully pressed).
    /// </summary>
    public float RightTrigger { get; private set; }

    /// <summary>
    /// Gets whose names are on the buttons of this controller.
    /// </summary>
    public GamepadStyle Style { get; }

    /// <summary>
    /// Returns what is printed on a button of this controller, or <see langword="null"/> when it is not known.
    /// </summary>
    /// <param name="button">The button, one of <see cref="GamepadButtons"/>.</param>
    public string? GetButtonLabel(string button) => button is null ? null : _labels.GetValueOrDefault(button);

    /// <summary>
    /// Gets a value indicating whether this controller can rumble.
    /// </summary>
    public bool HasRumble { get; }

    /// <summary>
    /// Lets this controller rumble. It can be called from any thread.
    /// </summary>
    /// <param name="low">The strength of the heavy, slow motor, 0 to 1.</param>
    /// <param name="high">The strength of the light, quick motor, 0 to 1.</param>
    /// <param name="seconds">How long, up to <see cref="RumbleEffect.MaximumSeconds"/>. No time, or both strengths 0, stops it.</param>
    /// <returns>What became of it.</returns>
    public RumbleResult Rumble(float low, float high, double seconds)
    {
        var effect = new RumbleEffect(low, high, seconds);

        lock (_gate)
        {
            if (_disposed) { return RumbleResult.NoSuchPad; }
            if (!HasRumble) { return RumbleResult.NotSupported; }

            if (effect.IsStop)
            {
                StopRumble();
                return RumbleResult.Accepted;
            }

            if (_isWithoutFocus) { return RumbleResult.NotStarted; }

            _mayRumble = true;
            bool accepted = SDL_RumbleGamepad(_gamepad, ToMotor(effect.Low), ToMotor(effect.High),
                (uint)Math.Max(1.0, Math.Round(effect.Seconds * 1000.0)));
            return accepted ? RumbleResult.Accepted : RumbleResult.NotSupported;
        }
    }

    private static ushort ToMotor(float strength) => (ushort)MathF.Round(strength * ushort.MaxValue);

    // SDL ends a rumble in time only while somebody updates the gamepads, so it is stopped before that ends.
    private void StopRumble()
    {
        if (!_mayRumble) { return; }

        _mayRumble = false;
        SDL_RumbleGamepad(_gamepad, 0, 0, 0);
    }

    /// <summary>
    /// Gets a value indicating whether SDL still reports this controller as connected.
    /// </summary>
    public bool IsConnected => !_disposed && SDL_GamepadConnected(_gamepad);

    /// <summary>
    /// Gets the SDL mapping string in use for this controller, for diagnostics.
    /// </summary>
    /// <returns>The mapping string, or an empty string if it is unavailable.</returns>
    /// <remarks>
    /// The mapping is what reconciles a device's raw button and axis numbering with the standard
    /// layout. It differs more than one might expect between transports - the same Xbox pad reports
    /// a different raw layout over Bluetooth than over USB - so this is the first thing worth
    /// logging when a controller behaves oddly.
    /// </remarks>
    public string GetMappingString()
        => _disposed ? string.Empty : SDL_GetGamepadMapping(_gamepad) ?? string.Empty;

    /// <summary>
    /// Re-reads button and axis state from SDL.
    /// </summary>
    /// <remarks>
    /// Called by <see cref="SdlGamepadManager.Update"/> once per frame, after a single
    /// <c>SDL_UpdateGamepads</c> covering every open gamepad.
    /// </remarks>
    /// <param name="reportNothing">
    /// <see langword="true"/> to report a gamepad nobody touches, whatever it does. SDL keeps a button that is
    /// held when the game loses the keyboard focus as pressed, and a game would go on firing.
    /// </param>
    internal void Refresh(bool reportNothing)
    {
        if (_disposed) { return; }

        _pressedButtons.Clear();
        _isWithoutFocus = reportNothing;

        if (reportNothing)
        {
            StopRumble();
            ReportCentered();
            return;
        }

        for (int i = 0; i < SdlGamepadButtons.All.Count; i++)
        {
            if (SDL_GetGamepadButton(_gamepad, (SDL_GamepadButton)i))
            {
                _pressedButtons.Add(SdlGamepadButtons.All[i]);
            }
        }

        LeftStick = ReadStick(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTX, SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTY);
        RightStick = ReadStick(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHTX, SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHTY);
        LeftTrigger = ReadTrigger(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFT_TRIGGER);
        RightTrigger = ReadTrigger(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHT_TRIGGER);
    }

    private void ReportCentered()
    {
        LeftStick = new GamepadStickState(0f, 0f);
        RightStick = new GamepadStickState(0f, 0f);
        LeftTrigger = 0f;
        RightTrigger = 0f;
    }

    private GamepadStickState ReadStick(SDL_GamepadAxis xAxis, SDL_GamepadAxis yAxis)
        => SdlAxisConversion.ToStickState(ReadAxis(xAxis), ReadAxis(yAxis));

    private float ReadTrigger(SDL_GamepadAxis axis)
        => SdlAxisConversion.ToTriggerValue(ReadAxis(axis));

    private short ReadAxis(SDL_GamepadAxis axis)
    {
        short value = SDL_GetGamepadAxis(_gamepad, axis);
        int index = (int)axis;

        if (_hasMoved[index]) { return value; }

        short untouched = _untouchedValues[index] ??= value;
        _hasMoved[index] = value != untouched;

        return !_hasMoved[index] && value is <= -short.MaxValue or short.MaxValue ? (short)0 : value;
    }

    /// <summary>
    /// Closes the underlying SDL gamepad.
    /// </summary>
    public void Dispose()
    {
        if (_disposed) { return; }

        StopRumble();
        _disposed = true;
        _pressedButtons.Clear();
        LeftStick = null;
        RightStick = null;
        LeftTrigger = 0f;
        RightTrigger = 0f;

        SDL_CloseGamepad(_gamepad);
        _gamepad = null;
    }
}
