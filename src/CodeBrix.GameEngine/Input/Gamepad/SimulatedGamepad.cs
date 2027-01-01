using System;
using System.Collections.Generic;

namespace CodeBrix.GameEngine.Input.Gamepad;

/// <summary>
/// A gamepad without hardware, for tests and demos: the code presses its buttons and moves its sticks, and sees what the
/// game asked it to rumble. Connect it with a <see cref="SimulatedGamepadManager"/>.
/// </summary>
/// <remarks>It can be used from any thread.</remarks>
public sealed class SimulatedGamepad : IGamepadAdapter
{
    private readonly object _gate = new();
    private readonly Dictionary<string, string> _labels = new(StringComparer.Ordinal);
    private readonly List<RumbleEffect> _rumbles = [];

    // Replaced as a whole, so that a reader never sees it change.
    private HashSet<string> _pressed = new(StringComparer.Ordinal);
    private GamepadStickState? _leftStick = default(GamepadStickState);
    private GamepadStickState? _rightStick = default(GamepadStickState);
    private float _leftTrigger;
    private float _rightTrigger;

    /// <summary>Creates a gamepad with nothing pressed and both sticks in the middle.</summary>
    /// <param name="gamepadId">Its id. Give each of several gamepads its own.</param>
    public SimulatedGamepad(string gamepadId = "simulated")
    {
        ArgumentException.ThrowIfNullOrEmpty(gamepadId);
        GamepadId = gamepadId;
    }

    /// <inheritdoc />
    public string GamepadId { get; }

    /// <inheritdoc />
    public IReadOnlyCollection<string> PressedButtons
    {
        get
        {
            lock (_gate)
                return _pressed;
        }
    }

    /// <summary>Gets or sets where the left stick is; <see langword="null"/> for a gamepad without one.</summary>
    public GamepadStickState? LeftStick
    {
        get
        {
            lock (_gate)
                return _leftStick;
        }

        set
        {
            lock (_gate)
                _leftStick = value;
        }
    }

    /// <summary>Gets or sets where the right stick is; <see langword="null"/> for a gamepad without one.</summary>
    public GamepadStickState? RightStick
    {
        get
        {
            lock (_gate)
                return _rightStick;
        }

        set
        {
            lock (_gate)
                _rightStick = value;
        }
    }

    /// <summary>Gets or sets how far the left trigger is pulled, 0 to 1.</summary>
    public float LeftTrigger
    {
        get
        {
            lock (_gate)
                return _leftTrigger;
        }

        set
        {
            lock (_gate)
                _leftTrigger = value;
        }
    }

    /// <summary>Gets or sets how far the right trigger is pulled, 0 to 1.</summary>
    public float RightTrigger
    {
        get
        {
            lock (_gate)
                return _rightTrigger;
        }

        set
        {
            lock (_gate)
                _rightTrigger = value;
        }
    }

    /// <summary>Gets or sets whose names are on the buttons.</summary>
    public GamepadStyle Style { get; set; }

    /// <summary>Gets or sets whether it can rumble. At first <see langword="true"/>.</summary>
    public bool HasRumble { get; set; } = true;

    /// <summary>Gets every request to rumble, the oldest first, also those to stop and those it could not do: a copy.</summary>
    public IReadOnlyList<RumbleEffect> RumbleRequests
    {
        get
        {
            lock (_gate)
                return _rumbles.ToArray();
        }
    }

    /// <summary>Presses buttons and holds them.</summary>
    /// <param name="buttons">The buttons, of <see cref="GamepadButtons"/>.</param>
    public void Press(params string[] buttons)
    {
        ArgumentNullException.ThrowIfNull(buttons);
        lock (_gate)
        {
            var pressed = new HashSet<string>(_pressed, StringComparer.Ordinal);
            pressed.UnionWith(buttons);
            _pressed = pressed;
        }
    }

    /// <summary>Releases buttons.</summary>
    /// <param name="buttons">The buttons.</param>
    public void Release(params string[] buttons)
    {
        ArgumentNullException.ThrowIfNull(buttons);
        lock (_gate)
        {
            var pressed = new HashSet<string>(_pressed, StringComparer.Ordinal);
            pressed.ExceptWith(buttons);
            _pressed = pressed;
        }
    }

    /// <summary>Releases every button and both triggers, and lets the sticks go back to the middle.</summary>
    public void ReleaseAll()
    {
        lock (_gate)
        {
            _pressed = new HashSet<string>(StringComparer.Ordinal);
            _leftTrigger = 0f;
            _rightTrigger = 0f;
            _leftStick = _leftStick is null ? null : default(GamepadStickState);
            _rightStick = _rightStick is null ? null : default(GamepadStickState);
        }
    }

    /// <summary>Sets what is printed on a button of this gamepad.</summary>
    /// <param name="button">The button.</param>
    /// <param name="label">The label; <see langword="null"/> for the usual one of its <see cref="Style"/>.</param>
    public void SetButtonLabel(string button, string? label)
    {
        ArgumentNullException.ThrowIfNull(button);
        lock (_gate)
        {
            if (label is null)
                _labels.Remove(button);
            else
                _labels[button] = label;
        }
    }

    /// <summary>Forgets the requests in <see cref="RumbleRequests"/>.</summary>
    public void ClearRumbleRequests()
    {
        lock (_gate)
            _rumbles.Clear();
    }

    /// <inheritdoc />
    public string? GetButtonLabel(string button)
    {
        lock (_gate)
            return _labels.GetValueOrDefault(button);
    }

    /// <inheritdoc />
    public RumbleResult Rumble(float low, float high, double seconds)
    {
        lock (_gate)
            _rumbles.Add(new RumbleEffect(low, high, seconds));

        return HasRumble ? RumbleResult.Accepted : RumbleResult.NotSupported;
    }
}
