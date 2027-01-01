using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.Platform.GameEngine.Input.Keyboard; //was previously: Gondwana.Input.Keyboard;
/// <summary>
/// Cross-platform singleton keyboard handler with throttling and manual input state feeding.
/// </summary>
public sealed class KeyboardEventPoller
{
    /// <summary>
    /// Singleton instance of the <see cref="KeyboardEventPoller"/> class.
    /// </summary>
    public static KeyboardEventPoller? Instance { get; private set; }

    /// <summary>
    /// Initializes the singleton instance of the <see cref="KeyboardEventPoller"/> with the specified keyboard adapter.
    /// This method replaces the existing instance and configures it to monitor keyboard input through the provided adapter.
    /// </summary>
    /// <param name="adapter">
    /// The keyboard adapter that provides access to the current keyboard state and key press information.
    /// This adapter abstracts platform-specific keyboard input handling.
    /// </param>
    public static void Initialize(IKeyboardAdapter adapter)
    {
        Instance = new KeyboardEventPoller(adapter);
    }

    /// <summary>
    /// Clears <see cref="Instance"/>. Only for tests, which share one process.
    /// </summary>
    internal static void ResetForTests() => Instance = null;

    /// <summary>
    /// Occurs when a monitored keyboard key is pressed, released, or repeated based on its configuration
    /// and throttling settings. Subscribe to this event to handle keyboard input in your application.
    /// The event provides information about the key action (pressed, released, or repeated) and current
    /// keyboard modifier states.
    /// </summary>
    public event Action<KeyDownEventArgs>? KeyDown;

    // Hot path uses int key codes.
    private readonly Dictionary<int, KeyEventConfiguration> _keyConfigs = new();
    private readonly Dictionary<int, bool> _previousPressed = new();

    // How many presses of a key the events have reported, in the adapter's count.
    private readonly Dictionary<int, int> _reportedPresses = new();
    private readonly MissedInput _missed = new();
    private bool _dropMissed;

    // Apply monitoring changes on the engine thread to avoid ToList() allocations.
    private readonly ConcurrentQueue<Action> _pendingOps = new();

    // The key codes currently registered for monitoring. Unlike the configurations above (changed on the
    // engine thread at the next poll), this set changes at once, on the calling thread, and is safe to
    // read from any thread - a host keyboard adapter asks it, on the UI thread, which keys the game uses.
    private readonly ConcurrentDictionary<int, byte> _monitoredKeyCodes = new();

    private KeyboardEventPoller() { }

    private KeyboardEventPoller(IKeyboardAdapter adapter)
    {
        Adapter = adapter;
    }

    /// <summary>
    /// Gets the current keyboard adapter in use.
    /// </summary>
    public IKeyboardAdapter? Adapter { get; private set; }

    /// <summary>
    /// Pauses all key events globally.
    /// </summary>
    public bool PauseAllKeyEvents { get; set; }

    /// <summary>
    /// Updates internal key states and raises throttled key down events.
    /// Emits platform-agnostic KeyAction (Pressed / Released / Repeated).
    /// </summary>
    /// <remarks>
    /// A key pressed and released since the last poll gives Pressed now and Released at the next poll. Such
    /// presses from the time of a pause are not reported afterwards.
    /// </remarks>
    /// <param name="tick">Current global tick</param>
    internal void PollForEvents(long tick)
    {
        _dropMissed |= _missed.IsStale(tick);

        if (PauseAllKeyEvents)
        {
            _dropMissed = true;
            return;
        }

        var adapter = Adapter;
        if (adapter is null)
            return;

        // Apply any pending adds/removes on the engine thread.
        while (_pendingOps.TryDequeue(out var op))
            op();

        var mods = adapter.CurrentKeyboardModifiers;

        foreach (var kvp in _keyConfigs)
        {
            int keyCode = kvp.Key;
            var config = kvp.Value;

            bool currentlyPressed = adapter.IsDown(keyCode);
            bool previouslyPressed = _previousPressed.TryGetValue(keyCode, out var prev) && prev;

            // Read after IsDown: a key that is down has its press in the count.
            int presses = adapter.GetPressCount(keyCode);
            int reported = _reportedPresses.GetValueOrDefault(keyCode);

            // Fewer than reported: another count, which starts anew.
            if (_dropMissed || presses < reported)
            {
                _reportedPresses[keyCode] = presses;
            }
            else if (presses != reported)
            {
                // Up before: this is the press. Down before: the key came up and went down again, so the
                // release comes first and the press at the next poll.
                currentlyPressed = !previouslyPressed;

                if (currentlyPressed)
                    _reportedPresses[keyCode] = reported + 1;
            }

            // Transition: not pressed -> pressed
            if (currentlyPressed && !previouslyPressed)
            {
                _previousPressed[keyCode] = true;
                config._lastEventTick = tick;

                KeyDown?.Invoke(new KeyDownEventArgs(config, mods, KeyAction.Pressed, keyCode));
                continue;
            }

            // Still pressed -> maybe repeated (throttled)
            if (currentlyPressed && previouslyPressed)
            {
                if (!config.IsPaused && config.ReadyForNextEvent(tick))
                {
                    config._lastEventTick = tick;
                    KeyDown?.Invoke(new KeyDownEventArgs(config, mods, KeyAction.Repeated, keyCode));
                }
                continue;
            }

            // Transition: pressed -> not pressed
            if (!currentlyPressed && previouslyPressed)
            {
                _previousPressed[keyCode] = false;
                KeyDown?.Invoke(new KeyDownEventArgs(config, mods, KeyAction.Released, keyCode));
            }

            // not pressed && not previously pressed => nothing
        }

        _dropMissed = false;
    }

    /// <summary>
    /// Primary API: monitor by platform-agnostic key code.
    /// Platform layers (WinForms, SDL, etc.) are responsible for mapping their key enums/names to key codes.
    /// </summary>
    public void StartMonitoringKey(int keyCode, string? displayName = null, double timeBetweenEvents = -1, bool isPaused = false)
    {
        _monitoredKeyCodes[keyCode] = 0;
        _pendingOps.Enqueue(() =>
        {
            if (timeBetweenEvents < 0)
                timeBetweenEvents = Engine.Instance.Configuration.TimeBetweenKeyboardEvents;

            var name = string.IsNullOrWhiteSpace(displayName) ? keyCode.ToString() : displayName;
            var config = new KeyEventConfiguration(name, timeBetweenEvents, isPaused);

            _keyConfigs[keyCode] = config;

            var adapter = Adapter;
            _previousPressed[keyCode] = adapter?.IsDown(keyCode) ?? false;
            _reportedPresses[keyCode] = adapter?.GetPressCount(keyCode) ?? 0;
        });
    }

    /// <summary>
    /// Registers a batch of key codes for monitoring in one call — a game's whole binding
    /// set, for example. Equivalent to calling <see cref="StartMonitoringKey"/> for each code.
    /// </summary>
    /// <param name="keyCodes">The platform-agnostic key codes to monitor.</param>
    /// <param name="timeBetweenEvents">
    /// The repeat-event throttle in milliseconds applied to each key; negative uses the
    /// engine configuration default.
    /// </param>
    public void StartMonitoringKeys(IEnumerable<int> keyCodes, double timeBetweenEvents = -1)
    {
        ArgumentNullException.ThrowIfNull(keyCodes);

        foreach (var keyCode in keyCodes)
        {
            StartMonitoringKey(keyCode, null, timeBetweenEvents);
        }
    }

    /// <summary>
    /// Registers every key code in the standard 8-bit virtual-key space (1–255), so menu and
    /// typing consumers receive events for any key without hand-registering the whole map.
    /// </summary>
    /// <param name="timeBetweenEvents">
    /// The repeat-event throttle in milliseconds applied to each key; negative uses the
    /// engine configuration default.
    /// </param>
    public void StartMonitoringAllKeys(double timeBetweenEvents = -1)
    {
        for (var keyCode = 1; keyCode <= 255; keyCode++)
        {
            StartMonitoringKey(keyCode, null, timeBetweenEvents);
        }
    }

    /// <summary>
    /// Unregisters a specific key from event monitoring by its platform-agnostic key code.
    /// After calling this method, the key will no longer be polled and will not generate
    /// <see cref="KeyDown"/> events until it is registered again using <see cref="StartMonitoringKey"/>.
    /// </summary>
    /// <param name="keyCode">
    /// The platform-agnostic key code identifying the key to stop monitoring.
    /// This should match the key code used when calling <see cref="StartMonitoringKey"/>.
    /// </param>
    public void StopMonitoringKey(int keyCode)
    {
        _monitoredKeyCodes.TryRemove(keyCode, out _);
        _pendingOps.Enqueue(() =>
        {
            _keyConfigs.Remove(keyCode);
            _previousPressed.Remove(keyCode);
            _reportedPresses.Remove(keyCode);
        });
    }

    /// <summary>
    /// Unregisters a specific key from event monitoring by parsing its string representation.
    /// If the string can be parsed as an integer key code, the key will be unregistered.
    /// After calling this method, the key will no longer generate <see cref="KeyDown"/> events.
    /// </summary>
    /// <param name="key">
    /// A string representation of the key code to stop monitoring. The string must be parseable
    /// as an integer. If parsing fails, this method has no effect.
    /// </param>
    public void StopMonitoringKey(string key)
    {
        if (int.TryParse(key, out int code))
            StopMonitoringKey(code);
    }

    /// <summary>
    /// Unregisters all keys from event monitoring, clearing all key configurations and state tracking.
    /// After calling this method, no keys will generate events until they are registered again
    /// using <see cref="StartMonitoringKey"/>. This is useful for resetting the keyboard state
    /// when changing game modes or screens.
    /// </summary>
    public void StopMonitoringAllKeys()
    {
        _monitoredKeyCodes.Clear();
        _pendingOps.Enqueue(() =>
        {
            _keyConfigs.Clear();
            _previousPressed.Clear();
            _reportedPresses.Clear();
        });
    }

    /// <summary>
    /// Returns <see langword="true"/> if <paramref name="keyCode"/> is registered for monitoring - that is,
    /// the game uses the key. Unlike <see cref="AllKeyConfigs"/>, this reflects a
    /// <see cref="StartMonitoringKey"/> / <see cref="StopMonitoringKey(int)"/> call at once (not at the next
    /// poll) and is safe to call from any thread.
    /// </summary>
    /// <param name="keyCode">The platform-agnostic key code.</param>
    /// <returns><see langword="true"/> if the key is registered for monitoring; otherwise <see langword="false"/>.</returns>
    public bool IsMonitoringKey(int keyCode) => _monitoredKeyCodes.ContainsKey(keyCode);

    /// <summary>
    /// Exposes monitored key configurations. Treat as engine-thread-only unless you add external synchronization.
    /// </summary>
    public IReadOnlyDictionary<int, KeyEventConfiguration> AllKeyConfigs =>
        new ReadOnlyDictionary<int, KeyEventConfiguration>(_keyConfigs);
}
