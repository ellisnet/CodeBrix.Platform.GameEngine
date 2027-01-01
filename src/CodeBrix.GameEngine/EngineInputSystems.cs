using CodeBrix.GameEngine.Input.Gamepad;
using CodeBrix.GameEngine.Input.Keyboard;
using CodeBrix.GameEngine.Input.Mouse;
using CodeBrix.GameEngine.Input.Touch;
using CodeBrix.GameEngine.Timers;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.GameEngine; //was previously: Gondwana;
/// <summary>
/// Provides centralized access to all the input systems of the engine, including gamepad, keyboard, mouse, and touch input.
/// </summary>
public sealed class EngineInputSystems
{
    internal EngineInputSystems() { }

    private IGamepadManager<IGamepadAdapter>? _gamepadManager = null;

    private long _lastGamepadStateUpdateTick = 0;

    // How far a stick or a trigger must be moved to count as used.
    private const float UseThreshold = 0.5f;

    private readonly HashSet<string> _busyGamepads = new(StringComparer.Ordinal);
    private string? _lastGamepad;

    /// <summary>
    /// Gets or sets the gamepad manager responsible for handling gamepad input.
    /// </summary>
    /// <remarks>
    /// Once assigned, the manager's state is refreshed by whichever loop is driving the game - the
    /// engine cycle in Mode A, or <see cref="CodeBrix.GameEngine.Input.InputPump.PollNow"/>
    /// in Mode B - immediately before the gamepad event poller runs, so events are always raised
    /// against freshly-read device state. The refresh rate is bounded by
    /// <see cref="Configuration.EngineConfiguration.TimeBetweenGamepadStateUpdates"/>. Games do not
    /// call <see cref="IGamepadManager{T}.Update"/> themselves.
    /// </remarks>
    public IGamepadManager<IGamepadAdapter>? GamepadManager
    {
        get => _gamepadManager;
        set
        {
            GamepadEventPoller.Initialize(value?.ConnectedAdapters);
            _gamepadManager = value;
            _lastGamepad = null;
            _busyGamepads.Clear();

            // A newly assigned manager has never been read; let the next poll refresh it
            // regardless of when the previous manager was last refreshed.
            _lastGamepadStateUpdateTick = 0;
        }
    }

    /// <summary>
    /// Refreshes the state of the connected gamepads, subject to the
    /// <see cref="Configuration.EngineConfiguration.TimeBetweenGamepadStateUpdates"/> throttle.
    /// </summary>
    /// <param name="tick">The current high-resolution tick, as the calling loop measured it.</param>
    /// <remarks>
    /// Called by the engine cycle and by <see cref="CodeBrix.GameEngine.Input.InputPump.PollNow"/>,
    /// in both cases immediately before the gamepad event poller runs. Keeping the call in one place is
    /// what makes the two hosting modes behave identically; it is internal because a game driving it
    /// directly would defeat the throttle that <see cref="IGamepadManager{T}.Update"/> requires.
    /// </remarks>
    internal void UpdateGamepadState(long tick)
    {
        var manager = _gamepadManager;
        if (manager is null)
            return;

        // The first refresh after a manager is assigned always runs; after that the configured
        // interval applies. A non-positive interval means "refresh on every poll".
        var minimumInterval = Engine.Instance.Configuration.TimeBetweenGamepadStateUpdates;
        if (minimumInterval > 0
            && _lastGamepadStateUpdateTick != 0
            && HighResTimer.GetDuration(_lastGamepadStateUpdateTick, tick) < minimumInterval)
        {
            return;
        }

        _lastGamepadStateUpdateTick = tick;
        manager.Update();
        NoteGamepadUse(manager);
    }

    /// <summary>
    /// Gets the <see cref="IGamepadAdapter.GamepadId"/> of the gamepad somebody used last - a button, a stick or a trigger -
    /// or the first connected one as long as nobody did; <see langword="null"/> when none is connected.
    /// </summary>
    public string? LastGamepadId => FindGamepad(_lastGamepad)?.GamepadId ?? FindGamepad(null)?.GamepadId;

    /// <summary>
    /// Lets the gamepad that was used last rumble. Ask for it only when the player plays with a gamepad at the moment
    /// (<see cref="Input.Actions.InputActionMap.LastDevice"/>), and only when the player wants it: that option belongs to the game.
    /// </summary>
    /// <remarks>
    /// The rumble ends after its time, and earlier when the engine pauses or ends, or when the player goes to another
    /// program (unless <see cref="Configuration.EngineConfiguration.AllowGamepadInputWithoutFocus"/> is set).
    /// </remarks>
    /// <param name="low">The strength of the heavy, slow motor, 0 to 1.</param>
    /// <param name="high">The strength of the light, quick motor, 0 to 1.</param>
    /// <param name="seconds">How long, up to <see cref="RumbleEffect.MaximumSeconds"/>. No time, or both strengths 0, stops it.</param>
    /// <returns>What became of it.</returns>
    public RumbleResult Rumble(float low, float high, double seconds) => RumbleOn(LastGamepadId, low, high, seconds);

    /// <summary>Lets one gamepad rumble; see <see cref="Rumble(float, float, double)"/>.</summary>
    /// <param name="gamepadId">The <see cref="IGamepadAdapter.GamepadId"/>.</param>
    /// <param name="low">The strength of the heavy, slow motor, 0 to 1.</param>
    /// <param name="high">The strength of the light, quick motor, 0 to 1.</param>
    /// <param name="seconds">How long, up to <see cref="RumbleEffect.MaximumSeconds"/>.</param>
    /// <returns>What became of it.</returns>
    public RumbleResult Rumble(string gamepadId, float low, float high, double seconds)
    {
        ArgumentNullException.ThrowIfNull(gamepadId);
        return RumbleOn(gamepadId, low, high, seconds);
    }

    /// <summary>Stops the rumble of every gamepad. The engine does it when it pauses and when it ends.</summary>
    public void StopRumble()
    {
        try
        {
            _gamepadManager?.StopRumble();
        }
        catch (InvalidOperationException)
        {
            // A gamepad came or went while the list was read; a rumble ends by itself.
        }
    }

    /// <summary>
    /// Raised when the player goes to another program, for what must let go then. The Host calls
    /// <see cref="NoteFocusLost"/>.
    /// </summary>
    internal event Action? FocusLost;

    internal void NoteFocusLost() => FocusLost?.Invoke();

    private RumbleResult RumbleOn(string? gamepadId, float low, float high, double seconds)
    {
        if (_gamepadManager is null || Engine.Instance.IsPaused)
            return RumbleResult.NotStarted;

        return gamepadId is not null && FindGamepad(gamepadId) is { } gamepad
            ? gamepad.Rumble(low, high, seconds)
            : RumbleResult.NoSuchPad;
    }

    // Returns the gamepad with the id, or the first one for no id.
    private IGamepadAdapter? FindGamepad(string? gamepadId)
    {
        try
        {
            return _gamepadManager?.ConnectedAdapters
                .FirstOrDefault(gamepad => gamepadId is null || gamepad.GamepadId == gamepadId);
        }
        catch (InvalidOperationException)
        {
            // A gamepad came or went while another thread read the list.
            return null;
        }
    }

    private void NoteGamepadUse(IGamepadManager<IGamepadAdapter> manager)
    {
        foreach (var gamepad in manager.ConnectedAdapters)
        {
            bool isBusy = gamepad.PressedButtons is { Count: > 0 }
                || gamepad.LeftStick is { Magnitude: > UseThreshold }
                || gamepad.RightStick is { Magnitude: > UseThreshold }
                || gamepad.LeftTrigger > UseThreshold
                || gamepad.RightTrigger > UseThreshold;

            if (!isBusy)
                _busyGamepads.Remove(gamepad.GamepadId);
            else if (_busyGamepads.Add(gamepad.GamepadId))
                _lastGamepad = gamepad.GamepadId;
        }
    }

    /// <summary>
    /// Gets the gamepad event polling subsystem, if initialized.
    /// </summary>
    /// <value>
    /// The <see cref="CodeBrix.GameEngine.Input.Gamepad.GamepadEventPoller"/> instance if initialized;
    /// otherwise, <c>null</c>.
    /// </value>
    /// <remarks>
    /// This property provides access to the gamepad input subsystem. The poller is
    /// automatically initialized when a <see cref="GamepadManager"/> is assigned.
    /// </remarks>
    public GamepadEventPoller? GamepadEventPoller => GamepadEventPoller.Instance;

    /// <summary>
    /// Gets the keyboard event polling subsystem, if initialized.
    /// </summary>
    /// <value>
    /// The <see cref="CodeBrix.GameEngine.Input.Keyboard.KeyboardEventPoller"/> instance if initialized;
    /// otherwise, <c>null</c>.
    /// </value>
    /// <remarks>
    /// This property provides access to the keyboard input subsystem. The poller must be
    /// initialized via <see cref="Initialize"/> with a valid <see cref="IKeyboardAdapter"/>
    /// before use.
    /// </remarks>
    public KeyboardEventPoller? KeyboardEventPoller => KeyboardEventPoller.Instance ?? null;

    /// <summary>
    /// Gets the mouse event polling subsystem, if initialized.
    /// </summary>
    /// <value>
    /// The <see cref="CodeBrix.GameEngine.Input.Mouse.MouseEventPoller"/> instance if initialized;
    /// otherwise, <c>null</c>.
    /// </value>
    /// <remarks>
    /// This property provides access to the mouse input subsystem. The poller must be
    /// initialized via <see cref="Initialize"/> with a valid <see cref="IMouseAdapter"/>
    /// before use.
    /// </remarks>
    public MouseEventPoller? MouseEventPoller => MouseEventPoller.Instance ?? null;

    /// <summary>
    /// Gets or sets the touch adapter responsible for providing raw touch state to the engine.
    /// </summary>
    /// <remarks>
    /// Setting this property disposes the previous poller - which in turn disposes the previous
    /// adapter when it implements <see cref="IDisposable"/> - and initializes a new
    /// <see cref="TouchEventPoller"/> instance backed by the supplied adapter. Pass
    /// <see langword="null"/> to tear the touch poller down entirely without replacing it.
    /// </remarks>
    public ITouchAdapter? TouchAdapter
    {
        get => TouchEventPoller.Instance?.Adapter;
        set
        {
            if (value is null)
                TouchEventPoller.Reset();
            else
                TouchEventPoller.Initialize(value);
        }
    }

    /// <summary>
    /// Gets the touch event polling subsystem, if initialized.
    /// </summary>
    /// <value>
    /// The <see cref="CodeBrix.GameEngine.Input.Touch.TouchEventPoller"/> instance if initialized;
    /// otherwise, <c>null</c>.
    /// </value>
    /// <remarks>
    /// This property provides access to the touch input subsystem, which also implements
    /// <see cref="ITouchInput"/> for gesture recognizer consumption. Initialize it by assigning
    /// a platform adapter to <see cref="TouchAdapter"/>, or by calling
    /// <c>engine.InitializeCodeBrixTouchAdapter(element)</c> from the <c>CodeBrix.GameEngine.Host</c>
    /// package.
    /// </remarks>
    public TouchEventPoller? TouchEventPoller => TouchEventPoller.Instance;
}
