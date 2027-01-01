// padcheck -- interactive hardware check for the gamepad support of CodeBrix.Platform.GameEngine.
//
// Drives the REAL SdlGamepadManager, so that what it reports is what a game would actually see.
// It exists because the parts of gamepad support that matter most cannot be unit tested: whether
// each physical button reports under the right name, whether up is up, and whether a controller
// that sleeps and wakes is picked back up.
//
// TWO DRIVE MODES, because the engine has two hosting modes and a controller has to work in both:
//
//   (default)  DIRECT  -- calls manager.Update() itself on a frame cadence.
//   --pump     PUMP    -- assigns the manager to the engine and calls InputPump.PollNow(), the
//                         Mode-B path a software-rendered game (Doom.Brix, Wolfenstein.Brix)
//                         actually runs. Nothing here calls Update() directly.
//
// RUN BOTH. The direct mode is the more forgiving of the two: it drove every hardware check of
// the original gamepad implementation, and because it refreshed the manager itself it could not
// detect that NOTHING refreshed it on the InputPump path -- which left gamepads completely dead
// in Mode B while every hardware test passed. A check that only exercises the driver it supplies
// itself cannot see a missing driver.
//
// THE KEYBOARD FOCUS is checked with a third switch:
//
//   --window   opens a small window that also shows what the gamepad reports. While it does not have the keyboard focus a gamepad has to report
//              nothing, unless EngineConfiguration.AllowGamepadInputWithoutFocus is set. The space bar
//              switches that setting while the check runs; --without-focus starts with it on.
//
// RUMBLE is checked with a fourth switch:
//
//   --rumble   the face buttons let the gamepad rumble: bottom = the heavy motor, right = the light motor,
//              left = both, top = a rumble of 5 seconds, and the left shoulder stops it. Together with
//              --window a long rumble has to end as soon as another window gets the keyboard focus.
//
// See README.md beside this file for the suggested test sequence and what to look for.
using CodeBrix.GameEngine;
using CodeBrix.GameEngine.Input;
using CodeBrix.GameEngine.Input.Gamepad;
using CodeBrix.GameEngine.Host.Input.Gamepad;
using CodeBrix.Sdl3;
using static CodeBrix.Sdl3.SDL3;

bool usePump = args.Any(a => string.Equals(a, "--pump", StringComparison.OrdinalIgnoreCase));
bool useWindow = args.Any(a => string.Equals(a, "--window", StringComparison.OrdinalIgnoreCase));
bool withoutFocus = args.Any(a => string.Equals(a, "--without-focus", StringComparison.OrdinalIgnoreCase));
bool useRumble = args.Any(a => string.Equals(a, "--rumble", StringComparison.OrdinalIgnoreCase));
int seconds = 30;
foreach (string arg in args)
{
    if (int.TryParse(arg, out int parsed))
    {
        seconds = parsed;
        break;
    }
}

Console.WriteLine("=== CodeBrix.Platform.GameEngine -- real controller check ===");
Console.WriteLine($"Drive mode          : {(usePump ? "PUMP (InputPump.PollNow -- the Mode-B game path)" : "DIRECT (manager.Update)")}");
Console.WriteLine();

Engine.Instance.Configuration.AllowGamepadInputWithoutFocus = withoutFocus;

if (useWindow && !FocusWindow.Open())
{
    Console.WriteLine($"The window could not be opened: {SDL_GetError()}");
    return 1;
}

bool started = SdlGamepadManager.TryStart(out SdlGamepadManager manager);

Console.WriteLine($"TryStart returned   : {started}");
Console.WriteLine($"IsAvailable         : {manager.IsAvailable}");
Console.WriteLine($"UnavailableCause    : {manager.UnavailableCause}");
Console.WriteLine($"UnavailableReason   : {manager.UnavailableReason ?? "(none)"}");
Console.WriteLine();

if (!manager.IsAvailable)
{
    Console.WriteLine("Gamepad support unavailable; nothing further to check.");
    manager.Dispose();
    return 1;
}

Console.WriteLine($"Controllers found   : {manager.ConnectedAdapters.Count}");
Console.WriteLine($"No-controller hint  : {manager.GetNoControllersHint() ?? "(none - a controller is connected)"}");
Console.WriteLine();

PrintControllers(manager);

if (usePump)
{
    // Exactly what a Mode-B game does: hand the manager to the engine and never touch it again.
    // From here on the loop only calls InputPump.PollNow().
    Engine.Instance.Input.GamepadManager = manager;
    Console.WriteLine("Manager assigned to Engine.Instance.Input.GamepadManager; driving with InputPump.PollNow().");
    Console.WriteLine();
}

Console.WriteLine($"Polling for {seconds}s at ~60fps. Press buttons and move the sticks.");
Console.WriteLine("(Only CHANGES are printed: a stick when its direction changes.)");
if (useRumble)
{
    Console.WriteLine("RUMBLE: bottom face button = heavy motor, right = light motor, left = both (1 s each),");
    Console.WriteLine("        top = both for 5 s, left shoulder = stop.");
}

Console.WriteLine();

var seenButtons = new SortedSet<string>(StringComparer.Ordinal);
var pressedLastFrame = new HashSet<string>(StringComparer.Ordinal);

// Controllers whose sticks have been seen near their centers, by GamepadId. Until then both sticks
// at full deflection at once are not the player's doing: it is what a Bluetooth controller reads
// before its first report, and the adapter has to hold it back. Checking for it at any other time
// would flag a legitimate hard diagonal, which reads identically.
var seenCentered = new HashSet<string>(StringComparer.Ordinal);

float maxLeftMagnitude = 0f, maxRightMagnitude = 0f;
float maxLeftTrigger = 0f, maxRightTrigger = 0f;
int frames = 0, hotplugEvents = 0;
int previousPadCount = manager.ConnectedAdapters.Count;
bool sawWarmUpGlitch = false;

bool? hadFocus = null;
var lastPrinted = new Dictionary<string, string>(StringComparer.Ordinal);

var stopwatch = System.Diagnostics.Stopwatch.StartNew();
while (stopwatch.Elapsed.TotalSeconds < seconds)
{
    if (useWindow)
    {
        bool hasFocus = FocusWindow.HandleEvents(out bool switchSetting, out bool closed);
        if (closed)
        {
            Console.WriteLine($"  [{stopwatch.Elapsed.TotalSeconds,5:0.0}s] The window was closed.");
            break;
        }

        if (switchSetting)
        {
            withoutFocus = !withoutFocus;
            Engine.Instance.Configuration.AllowGamepadInputWithoutFocus = withoutFocus;
            Console.WriteLine($"  [{stopwatch.Elapsed.TotalSeconds,5:0.0}s] AllowGamepadInputWithoutFocus = {withoutFocus}");
        }

        if (hasFocus != hadFocus)
        {
            Console.WriteLine($"  [{stopwatch.Elapsed.TotalSeconds,5:0.0}s] FOCUS: "
                + (hasFocus ? "the window has it"
                    : hadFocus is null ? "the window does not have it"
                    : withoutFocus ? "LOST - input goes on"
                    : "LOST - held buttons must be reported as released now")
                + $" (AllowGamepadInputWithoutFocus = {withoutFocus})");
            hadFocus = hasFocus;
        }
    }

    if (usePump)
    {
        InputPump.PollNow();
    }
    else
    {
        manager.Update();
    }

    frames++;

    if (manager.ConnectedAdapters.Count != previousPadCount)
    {
        hotplugEvents++;
        Console.WriteLine($"  [{stopwatch.Elapsed.TotalSeconds,5:0.0}s] HOTPLUG: controller count "
            + $"{previousPadCount} -> {manager.ConnectedAdapters.Count}");
        previousPadCount = manager.ConnectedAdapters.Count;
        PrintControllers(manager);
    }

    foreach (SdlGamepadAdapter pad in manager.ConnectedAdapters)
    {
        foreach (string button in pad.PressedButtons)
        {
            if (pressedLastFrame.Add(button))
            {
                seenButtons.Add(button);
                Console.WriteLine($"  [{stopwatch.Elapsed.TotalSeconds,5:0.0}s] BUTTON DOWN: {button} (printed on it: {GamepadLabels.GetLabel(pad, button)}){Elsewhere()}");
                if (useRumble) { TryRumble(pad, button); }
            }
        }

        foreach (string button in pressedLastFrame.Where(b => !pad.PressedButtons.Contains(b)).ToArray())
        {
            pressedLastFrame.Remove(button);
            Console.WriteLine($"  [{stopwatch.Elapsed.TotalSeconds,5:0.0}s] BUTTON UP  : {button}{Elsewhere()}");
        }

        var left = pad.LeftStick ?? default;
        var right = pad.RightStick ?? default;

        if (!left.IsEngaged() && !right.IsEngaged())
        {
            if (seenCentered.Add(pad.GamepadId))
            {
                Console.WriteLine($"  [{stopwatch.Elapsed.TotalSeconds,5:0.0}s] STICKS CENTERED: L={left} R={right} ({pad.GamepadId})");
            }
        }
        else if (!seenCentered.Contains(pad.GamepadId) && IsFullDeflection(left) && IsFullDeflection(right))
        {
            sawWarmUpGlitch = true;
            Console.WriteLine($"  [{stopwatch.Elapsed.TotalSeconds,5:0.0}s] *** WARM-UP GLITCH LEAKED: "
                + $"L={left} R={right} of {pad.GamepadId} ***");
        }

        maxLeftMagnitude = Math.Max(maxLeftMagnitude, left.Magnitude);
        maxRightMagnitude = Math.Max(maxRightMagnitude, right.Magnitude);
        maxLeftTrigger = Math.Max(maxLeftTrigger, pad.LeftTrigger);
        maxRightTrigger = Math.Max(maxRightTrigger, pad.RightTrigger);

        PrintWhenChanged($"{pad.GamepadId} left", $"LEFT STICK  dir={left.Direction()}", $" {left} mag={left.Magnitude:0.00}");
        PrintWhenChanged($"{pad.GamepadId} right", $"RIGHT STICK dir={right.Direction()}", $" {right} mag={right.Magnitude:0.00}");
        PrintWhenChanged($"{pad.GamepadId} triggers",
            $"TRIGGERS    L {DescribeTrigger(pad.LeftTrigger)}, R {DescribeTrigger(pad.RightTrigger)}", "");
    }

    if (useWindow)
    {
        FocusWindow.Show(
            $"Keyboard focus        : {(hadFocus == true ? "this window has it" : "ELSEWHERE")}",
            $"Input without focus   : {(withoutFocus ? "ALLOWED" : "not allowed")}   (space bar switches)",
            $"Controllers           : {string.Join(", ", manager.ConnectedAdapters.Select(pad => pad.Name))}",
            $"Buttons down          : {string.Join(" ", manager.ConnectedAdapters.SelectMany(pad => pad.PressedButtons))}",
            $"Sticks                : {string.Join(" ", manager.ConnectedAdapters.Select(pad => $"L {pad.LeftStick} R {pad.RightStick}"))}",
            $"Triggers              : {string.Join(" ", manager.ConnectedAdapters.Select(pad => $"L {pad.LeftTrigger:0.00} R {pad.RightTrigger:0.00}"))}",
            $"Buttons not seen yet  : {DescribeMissingButtons(seenButtons)}",
            $"Time left             : {Math.Max(0, seconds - (int)stopwatch.Elapsed.TotalSeconds)} s   (close the window to end)");
    }

    Thread.Sleep(16);
}

Console.WriteLine();
Console.WriteLine("=== SUMMARY ===");
Console.WriteLine($"Frames polled        : {frames}");
Console.WriteLine($"Controllers at end   : {manager.ConnectedAdapters.Count}");
Console.WriteLine($"Hotplug transitions  : {hotplugEvents}");
Console.WriteLine($"Buttons seen         : {(seenButtons.Count > 0 ? string.Join(", ", seenButtons) : "(none)")}");
Console.WriteLine($"Buttons NOT seen     : {DescribeMissingButtons(seenButtons)}");
Console.WriteLine($"Max left-stick mag   : {maxLeftMagnitude:0.00}");
Console.WriteLine($"Max right-stick mag  : {maxRightMagnitude:0.00}");
Console.WriteLine($"Max left trigger     : {maxLeftTrigger:0.00}");
Console.WriteLine($"Max right trigger    : {maxRightTrigger:0.00}");
Console.WriteLine($"Resting-glitch seen  : {sawWarmUpGlitch}   <- must be False");

// Magnitude legitimately exceeds 1.0 on a diagonal, because X and Y are clamped independently.
// Call it out rather than leaving it to look like a defect.
if (maxLeftMagnitude > 1f || maxRightMagnitude > 1f)
{
    Console.WriteLine();
    Console.WriteLine("NOTE: a stick magnitude above 1.00 is EXPECTED, not a fault. X and Y are each");
    Console.WriteLine("      clamped to [-1, 1] independently, so a corner reaches up to 1.41. Clamp or");
    Console.WriteLine("      normalize before using Magnitude as a movement-speed scalar.");
}

if (usePump)
{
    Engine.Instance.Input.GamepadManager = null;
}

manager.Dispose();
manager.Dispose(); // idempotent by contract
Console.WriteLine();
Console.WriteLine("Disposed twice, cleanly.");

if (useWindow) { FocusWindow.Close(); }

return 0;

void TryRumble(SdlGamepadAdapter pad, string button)
{
    (float Low, float High, double Seconds)? effect = button switch
    {
        GamepadButtons.A => (0.8f, 0f, 1.0),
        GamepadButtons.B => (0f, 0.8f, 1.0),
        GamepadButtons.X => (0.8f, 0.8f, 1.0),
        GamepadButtons.Y => (0.6f, 0.6f, 5.0),
        GamepadButtons.LeftShoulder => (0f, 0f, 0.0),
        _ => null,
    };

    if (effect is { } wanted)
    {
        // As a game asks: through the engine when it has the manager, otherwise the gamepad itself.
        RumbleResult result = usePump
            ? Engine.Instance.Input.Rumble(wanted.Low, wanted.High, wanted.Seconds)
            : pad.Rumble(wanted.Low, wanted.High, wanted.Seconds);
        Console.WriteLine($"           RUMBLE low={wanted.Low:0.0} high={wanted.High:0.0} for {wanted.Seconds:0.0} s: {result}");
    }
}

// Says so when a value arrives while another program has the keyboard focus.
string Elsewhere() => hadFocus == false ? "   <- WITHOUT FOCUS" : "";

void PrintWhenChanged(string what, string state, string details)
{
    if (lastPrinted.TryGetValue(what, out string? last) && last == state) { return; }

    lastPrinted[what] = state;
    Console.WriteLine($"  [{stopwatch.Elapsed.TotalSeconds,5:0.0}s] {state}{details}{Elsewhere()}");
}

static string DescribeTrigger(float value)
    => value >= 1f ? "full" : value > 0.05f ? "partly" : "released";

static bool IsFullDeflection(CodeBrix.GameEngine.Input.Gamepad.GamepadStickState stick)
    => Math.Abs(stick.X) >= 1f && Math.Abs(stick.Y) >= 1f;

static string DescribeMissingButtons(SortedSet<string> seen)
{
    var missing = SdlGamepadButtons.All.Where(b => !seen.Contains(b)).ToArray();
    return missing.Length == 0 ? "(none - all 15 confirmed)" : string.Join(", ", missing);
}

static void PrintControllers(SdlGamepadManager manager)
{
    foreach (SdlGamepadAdapter pad in manager.ConnectedAdapters)
    {
        Console.WriteLine($"  GamepadId  : {pad.GamepadId}");
        Console.WriteLine($"  Name       : {pad.Name}");
        Console.WriteLine($"  InstanceId : {pad.InstanceId}");
        Console.WriteLine($"  IsConnected: {pad.IsConnected}");
        Console.WriteLine($"  Style      : {pad.Style}");
        Console.WriteLine($"  Labels     : {string.Join(", ", GamepadButtons.All.Select(button => $"{button}={GamepadLabels.GetLabel(pad, button)}"))}");
        Console.WriteLine($"  Rumble     : {(pad.HasRumble ? "yes (try it with --rumble)" : "no")}");
        Console.WriteLine($"  Mapping    : {pad.GetMappingString()}");
        Console.WriteLine();
    }
}

/// <summary>A window whose only purpose is to have, or not to have, the keyboard focus.</summary>
internal static unsafe class FocusWindow
{
    private static SDL_Window* _window;
    private static SDL_Renderer* _renderer;

    public static bool Open()
    {
        if (!SDL_InitSubSystem(SDL_InitFlags.SDL_INIT_VIDEO)) { return false; }

        _window = SDL_CreateWindow("padcheck", 1100, 260, 0);
        if (_window == null) { return false; }

        _renderer = SDL_CreateRenderer(_window, (Utf8String)null);
        return _renderer != null;
    }

    /// <summary>Shows lines of text in the window.</summary>
    public static void Show(params string[] lines)
    {
        SDL_SetRenderDrawColor(_renderer, 0, 0, 0, 255);
        SDL_RenderClear(_renderer);
        SDL_SetRenderDrawColor(_renderer, 255, 255, 255, 255);
        SDL_SetRenderScale(_renderer, 1.5f, 1.5f);

        for (int i = 0; i < lines.Length; i++) { SDL_RenderDebugText(_renderer, 10, 10 + (i * 19), lines[i]); }

        SDL_RenderPresent(_renderer);
    }

    /// <summary>Takes the waiting events and tells whether the window has the keyboard focus.</summary>
    public static bool HandleEvents(out bool switchSetting, out bool closed)
    {
        switchSetting = false;
        closed = false;

        SDL_Event e;
        while (SDL_PollEvent(&e))
        {
            closed |= e.Type is SDL_EventType.SDL_EVENT_QUIT or SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED;
            switchSetting ^= e.Type == SDL_EventType.SDL_EVENT_KEY_DOWN && !e.key.repeat && e.key.key == SDL_Keycode.SDLK_SPACE;
        }

        return SDL_GetKeyboardFocus() != null;
    }

    public static void Close()
    {
        SDL_DestroyRenderer(_renderer);
        SDL_DestroyWindow(_window);
        SDL_QuitSubSystem(SDL_InitFlags.SDL_INIT_VIDEO);
    }
}
