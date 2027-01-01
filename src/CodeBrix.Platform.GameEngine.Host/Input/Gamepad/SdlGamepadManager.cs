using CodeBrix.GameEngine.Configuration;
using CodeBrix.GameEngine.Input.Gamepad;
using CodeBrix.Sdl3;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using static CodeBrix.Sdl3.SDL3;

namespace CodeBrix.GameEngine.Host.Input.Gamepad;

/// <summary>
/// An <see cref="IGamepadManager{T}"/> that discovers and polls game controllers through SDL.
/// </summary>
/// <remarks>
/// <para>
/// One instance serves every CodeBrix.Platform head. The desktop heads have their windows from the same SDL
/// library, and this class adds its gamepad subsystem to it. On the Linux frame buffer SDL is used for
/// gamepads only: no window is created and no display is opened.
/// </para>
/// <para>
/// <b>Starting this never throws.</b> When gamepad support cannot start, the result is an instance whose
/// <see cref="IsAvailable"/> is <see langword="false"/> and whose <see cref="UnavailableReason"/>
/// explains the situation. A game that is playable with keyboard and mouse keeps working.
/// </para>
/// <para>
/// <b>Keyboard focus.</b> While no window of the game has the keyboard focus, the gamepads stay connected and
/// report that nothing is pressed or pushed, unless
/// <see cref="EngineConfiguration.AllowGamepadInputWithoutFocus"/> is set.
/// </para>
/// <para>
/// <b>Threading.</b> Start it on the UI thread. <see cref="Update"/> is called from the engine loop, and the
/// adapter collection changes only there, so read it there as well. <see cref="Dispose"/> can be called from
/// any thread.
/// </para>
/// </remarks>
public sealed unsafe class SdlGamepadManager : IGamepadManager<SdlGamepadAdapter>, IDisposable
{
    private readonly List<SdlGamepadAdapter> _adapters = [];
    private readonly ReadOnlyCollection<SdlGamepadAdapter> _adaptersView;
    private readonly bool _ownsSdlInitialization;

    // Update runs on the engine's thread, and Dispose usually on the UI thread.
    private readonly object _gate = new();
    private long _lastWakeup;
    private bool? _appliedWithoutFocus;
    private bool _allowsInputWithoutFocus;
    private bool _disposed;

    private SdlGamepadManager(
        bool isAvailable,
        SdlGamepadUnavailableCause cause,
        string? unavailableReason,
        bool ownsSdlInitialization)
    {
        _adaptersView = new ReadOnlyCollection<SdlGamepadAdapter>(_adapters);
        _ownsSdlInitialization = ownsSdlInitialization;
        IsAvailable = isAvailable;
        UnavailableCause = cause;
        UnavailableReason = unavailableReason;
    }

    /// <summary>
    /// Gets a value indicating whether SDL loaded and its gamepad subsystem started.
    /// </summary>
    /// <remarks>
    /// This says that gamepad support is <i>functional</i>, not that a controller is plugged in.
    /// Check <see cref="ConnectedAdapters"/> for that.
    /// </remarks>
    public bool IsAvailable { get; }

    /// <summary>
    /// Gets the reason gamepad support is unavailable, phrased for display to a player, or
    /// <see langword="null"/> when <see cref="IsAvailable"/> is <see langword="true"/>.
    /// </summary>
    /// <remarks>
    /// The engine logs this once at startup, and a game can show the same text when the player
    /// turns gamepad support on in a menu and nothing happens.
    /// </remarks>
    public string? UnavailableReason { get; }

    /// <summary>
    /// Gets the machine-readable reason gamepad support is unavailable.
    /// </summary>
    public SdlGamepadUnavailableCause UnavailableCause { get; }

    /// <summary>
    /// Gets the currently connected gamepad adapters.
    /// </summary>
    /// <remarks>
    /// This is a live view. The same collection instance is returned every time and its contents
    /// change as controllers are connected and disconnected, which is what allows the engine's
    /// gamepad event poller - which captures this collection once, when the manager is assigned -
    /// to see controllers that appear later.
    /// </remarks>
    public IReadOnlyCollection<SdlGamepadAdapter> ConnectedAdapters => _adaptersView;

    /// <summary>
    /// Starts SDL gamepad support.
    /// </summary>
    /// <param name="manager">
    /// Always receives a usable manager instance, even on failure. When this method returns
    /// <see langword="false"/> the instance reports <see cref="IsAvailable"/> as
    /// <see langword="false"/> and carries the explanation in <see cref="UnavailableReason"/>.
    /// </param>
    /// <returns>
    /// <see langword="true"/> if SDL gamepad support is available; otherwise <see langword="false"/>.
    /// </returns>
    /// <remarks>
    /// A manager is handed back even in the failure case on purpose. It can still be assigned to
    /// the engine, where it simply reports no controllers, and it remains the single place to ask
    /// why gamepad support is missing - so the startup log and a settings screen can consult one
    /// object instead of each working out the answer for themselves.
    /// </remarks>
    public static bool TryStart(out SdlGamepadManager manager)
    {
        bool started;
        try
        {
            started = StartSubsystem();
        }
        catch (Exception ex) when (ex is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException)
        {
            manager = new SdlGamepadManager(
                isAvailable: false,
                SdlGamepadUnavailableCause.NativeLibraryMissing,
                "Gamepad support is unavailable because the SDL native library is missing from the "
                    + "application package. This is an application packaging problem; please report it.",
                ownsSdlInitialization: false);
            return false;
        }

        if (!started)
        {
            string? detail = SDL_GetError();
            manager = new SdlGamepadManager(
                isAvailable: false,
                SdlGamepadUnavailableCause.SubsystemInitializationFailed,
                "The gamepad subsystem of SDL could not be started, so gamepad support is unavailable."
                    + (string.IsNullOrWhiteSpace(detail) ? string.Empty : $" SDL reported: {detail}"),
                ownsSdlInitialization: false);
            return false;
        }

        // This manager polls state directly, and polled reads do not need the events: nobody would take
        // them out of the queue without a window, and with one they would only wake the UI thread.
        SDL_SetGamepadEventsEnabled(false);
        SDL_SetJoystickEventsEnabled(false);

        // Those two leave out the events that end an update.
        SDL_SetEventEnabled((uint)SDL_EventType.SDL_EVENT_JOYSTICK_UPDATE_COMPLETE, false);
        SDL_SetEventEnabled((uint)SDL_EventType.SDL_EVENT_GAMEPAD_UPDATE_COMPLETE, false);

        manager = new SdlGamepadManager(
            isAvailable: true,
            SdlGamepadUnavailableCause.None,
            unavailableReason: null,
            ownsSdlInitialization: true);

        manager.Update();
        return true;
    }

    // SDL starts and stops subsystems on its main thread only. With windows that is the UI thread, which
    // runs SDL's event loop; without them there is no such loop, and the thread that starts it will do.
    private static bool StartSubsystem()
    {
        // Otherwise the event loop of the window would poll the gamepads about every millisecond.
        SDL_SetHint(SDL_HINT_AUTO_UPDATE_JOYSTICKS, "0"u8);

        if (!HasVideo)
        {
            // SDL would take over Ctrl+C and the termination signal and turn them into events nobody reads.
            SDL_SetHint(SDL_HINT_NO_SIGNAL_HANDLERS, "1"u8);
            return SDL_InitSubSystem(SDL_InitFlags.SDL_INIT_GAMEPAD);
        }

        int started = 0;
        return SDL_RunOnMainThread(&InitSubsystemCallback, (IntPtr)(&started), true) && started != 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void InitSubsystemCallback(IntPtr started)
        => *(int*)started = SDL_InitSubSystem(SDL_InitFlags.SDL_INIT_GAMEPAD) ? 1 : 0;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void QuitSubsystemCallback(IntPtr unused) => SDL_QuitSubSystem(SDL_InitFlags.SDL_INIT_GAMEPAD);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void WakeupCallback(IntPtr unused) { }

    private static bool HasVideo => SDL_WasInit(SDL_InitFlags.SDL_INIT_VIDEO) != 0;

    /// <summary>
    /// Refreshes the connected controller list and the state of every connected controller.
    /// </summary>
    /// <remarks>
    /// Called by the engine once per frame. Disconnected controllers are dropped and newly attached
    /// ones picked up, so a controller that goes to sleep and wakes again - which Bluetooth
    /// controllers do readily - is handled without any action from the game beyond re-registering
    /// button monitoring against the new <see cref="SdlGamepadAdapter.GamepadId"/>.
    /// </remarks>
    public void Update()
    {
        if (!IsAvailable) { return; }

        lock (_gate)
        {
            if (_disposed) { return; }

            ApplyFocusSetting();
            LookForDevices();
            SDL_UpdateGamepads();

            RemoveDisconnectedAdapters();
            AddNewlyConnectedAdapters();

            bool reportNothing = IsWithoutFocus();

            for (int i = 0; i < _adapters.Count; i++)
            {
                _adapters[i].Refresh(reportNothing);
            }
        }
    }

    // ---- Gamepads and the keyboard focus: this method and IsWithoutFocus are the only places. ----

    // SDL ignores what is newly pressed or pushed while the application has windows and none of them has the
    // keyboard focus, unless this hint is set. It takes a change of the hint at any time. An environment
    // variable with the hint's name has priority over the setting, as for every hint of SDL, so what
    // counts is read back.
    private void ApplyFocusSetting()
    {
        bool setting = Engine.Instance.Configuration.AllowGamepadInputWithoutFocus;

        if (_appliedWithoutFocus == setting) { return; }

        SDL_SetHint(SDL_HINT_JOYSTICK_ALLOW_BACKGROUND_EVENTS, setting ? "1"u8 : "0"u8);
        _allowsInputWithoutFocus = SDL_GetHintBoolean(SDL_HINT_JOYSTICK_ALLOW_BACKGROUND_EVENTS, false);
        _appliedWithoutFocus = setting;
    }

    // SDL asks the same question on this thread, inside SDL_UpdateGamepads. The window is only compared with
    // null, never used.
    private bool IsWithoutFocus() => !_allowsInputWithoutFocus && HasVideo && SDL_GetKeyboardFocus() == null;

    // On Linux, SDL notices a new gamepad only when somebody pumps its events. The event loop of the windows
    // does that, but it sleeps while nothing happens, so it is woken now and then. Without windows nobody does.
    private void LookForDevices()
    {
        if (!HasVideo)
        {
            SDL_PumpEvents();
            return;
        }

        if (_lastWakeup == 0 || Stopwatch.GetElapsedTime(_lastWakeup).TotalSeconds >= 1)
        {
            _lastWakeup = Stopwatch.GetTimestamp();
            SDL_RunOnMainThread(&WakeupCallback, IntPtr.Zero, false);
        }
    }

    /// <summary>
    /// Stops the rumble of every controller. The engine calls it when it pauses and when it ends.
    /// </summary>
    public void StopRumble()
    {
        lock (_gate)
        {
            for (int i = 0; i < _adapters.Count; i++) { _adapters[i].Rumble(0f, 0f, 0.0); }
        }
    }

    /// <summary>
    /// Returns advice about why no controllers are being detected, or <see langword="null"/> when
    /// at least one is connected or when gamepad support is unavailable outright.
    /// </summary>
    /// <returns>A player-facing hint, or <see langword="null"/> if there is nothing useful to add.</returns>
    /// <remarks>
    /// Distinct from <see cref="UnavailableReason"/>: here SDL is working fine and simply sees no
    /// devices. The usual explanation is that the controller is off or asleep, but on a system
    /// running without a desktop login session - a kiosk or Frame Buffer deployment, say - the
    /// account may also lack read access to the input devices, which produces exactly the same
    /// silence. This checks for that case specifically so it does not have to be guessed at.
    /// </remarks>
    public string? GetNoControllersHint()
    {
        if (!IsAvailable || _adapters.Count > 0) { return null; }

        const string generalHint =
            "No game controller detected. Make sure it is switched on and paired - wireless "
            + "controllers power down on their own after a period of inactivity.";

        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Linux)) { return generalHint; }

        return HasUnreadableJoystickDevices()
            ? generalHint
                + " A joystick device IS attached to this system but this account cannot read it, "
                + "which prevents it from being detected; adding the account to the 'input' group "
                + "and signing in again resolves that."
            : generalHint;
    }

    /// <summary>
    /// Extracts the evdev node names of devices the kernel reports as joysticks.
    /// </summary>
    /// <param name="procBusInputDevices">The contents of /proc/bus/input/devices.</param>
    /// <returns>Node names such as "event19", empty if none are joysticks.</returns>
    /// <remarks>
    /// Each device is described by a block of lines, one of which lists the handlers bound to it,
    /// for example: <c>H: Handlers=kbd event19 js0</c>. A joystick is identified by a <c>js</c>
    /// handler, and the <c>event</c> handler in the same block names the node SDL actually reads.
    /// </remarks>
    internal static IReadOnlyList<string> ParseJoystickEventNodes(string procBusInputDevices)
    {
        var nodes = new List<string>();

        foreach (string rawLine in procBusInputDevices.Split('\n'))
        {
            string line = rawLine.Trim();
            if (!line.StartsWith("H: Handlers=", StringComparison.Ordinal)) { continue; }

            string[] handlers = line["H: Handlers=".Length..]
                .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            bool isJoystick = false;
            string? eventNode = null;

            foreach (string handler in handlers)
            {
                // "js0", "js1"... but NOT something merely starting with those letters.
                if (handler.Length > 2 && handler.StartsWith("js", StringComparison.Ordinal)
                    && char.IsAsciiDigit(handler[2]))
                {
                    isJoystick = true;
                }
                else if (handler.StartsWith("event", StringComparison.Ordinal))
                {
                    eventNode = handler;
                }
            }

            if (isJoystick && eventNode is not null) { nodes.Add(eventNode); }
        }

        return nodes;
    }

    private static bool HasUnreadableJoystickDevices()
    {
        try
        {
            // Only a JOYSTICK device that cannot be read indicates a permissions problem worth
            // reporting. An earlier version of this check asked whether ANY /dev/input/event* node
            // was readable, which is wrong on an ordinary desktop: those nodes are mode 660 and
            // owned by group 'input', and a login session is granted access to individual devices
            // through a per-device ACL rather than through group membership. With no controller
            // attached, typically NOTHING under /dev/input is readable - which is the normal,
            // healthy state, and is exactly the state this method is called in. Reporting that as a
            // permissions fault sent the user chasing a problem they did not have.
            IReadOnlyList<string> joystickNodes = ParseJoystickEventNodes(
                File.ReadAllText("/proc/bus/input/devices"));

            if (joystickNodes.Count == 0)
            {
                // No joystick is attached at all, so this is simply a controller that is off or
                // out of range. Nothing to say about permissions.
                return false;
            }

            foreach (string node in joystickNodes)
            {
                try
                {
                    // Opening for read is the only reliable test, since access may come from an ACL
                    // that the file mode bits do not reflect.
                    using FileStream stream = File.OpenRead($"/dev/input/{node}");
                    return false;
                }
                catch (UnauthorizedAccessException) { }
                catch (IOException) { }
            }

            return true;
        }
        catch (Exception)
        {
            // Diagnostics must never be the thing that breaks. If the input devices cannot be
            // inspected, simply decline to offer the extra advice.
            return false;
        }
    }

    private void RemoveDisconnectedAdapters()
    {
        for (int i = _adapters.Count - 1; i >= 0; i--)
        {
            if (!_adapters[i].IsConnected)
            {
                _adapters[i].Dispose();
                _adapters.RemoveAt(i);
            }
        }
    }

    private void AddNewlyConnectedAdapters()
    {
        // The full device list is rescanned every frame. With the handful of devices a real machine
        // has, this is a few cheap native calls and is far simpler to reason about than tracking
        // add and remove events - and it self-corrects if a device swap is ever missed.
        using SDLArray<SDL_JoystickID>? ids = SDL_GetGamepads();

        for (int i = 0; i < (ids?.Count ?? 0); i++)
        {
            SDL_JoystickID id = ids![i];
            if (IsTracked((int)id)) { continue; }

            SDL_Gamepad* gamepad = SDL_OpenGamepad(id);
            if (gamepad == null) { continue; }

            _adapters.Add(new SdlGamepadAdapter(gamepad, (int)id, SDL_GetGamepadName(gamepad) ?? "Unknown controller", _gate));
        }
    }

    private bool IsTracked(int instanceId)
    {
        for (int i = 0; i < _adapters.Count; i++)
        {
            if (_adapters[i].InstanceId == instanceId) { return true; }
        }

        return false;
    }

    /// <summary>
    /// Closes every open controller and shuts down the SDL subsystem this manager started.
    /// </summary>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) { return; }

            _disposed = true;

            for (int i = 0; i < _adapters.Count; i++)
            {
                _adapters[i].Dispose();
            }

            _adapters.Clear();
        }

        if (!_ownsSdlInitialization) { return; }

        // SDL counts the starts, so other users of the subsystem keep it.
        if (HasVideo)
        {
            SDL_RunOnMainThread(&QuitSubsystemCallback, IntPtr.Zero, false);
        }
        else
        {
            SDL_QuitSubSystem(SDL_InitFlags.SDL_INIT_GAMEPAD);
        }
    }
}
