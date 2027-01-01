using System;
using System.Collections.Generic;
using System.Numerics;
using CodeBrix.GameEngine;
using CodeBrix.GameEngine.Input.Actions;
using CodeBrix.GameEngine.Input.Gamepad;
using CodeBrix.GameEngine.Input.Keyboard;
using EffectsDemo.Game.Play;

namespace EffectsDemo.Game.Hosting;

/// <summary>Turns keys, buttons and sticks into what somebody does. Keyboard and controller work side by side. Engine thread.</summary>
public sealed class DemoControls
{
    // A controller that was plugged in may show its names a moment later.
    private const double SecondsBetweenHelps = 0.5;

    private const string LookLeft = "LookLeft";
    private const string LookRight = "LookRight";
    private const string LookDown = "LookDown";
    private const string LookUp = "LookUp";
    private const string Nearer = "Nearer";
    private const string Farther = "Farther";
    private const string Up = "Up";
    private const string Down = "Down";
    private const string Less = "Less";
    private const string More = "More";
    private const string Press = "Press";
    private const string TogglePanel = "TogglePanel";
    private const string Tour = "Tour";
    private const string Sparks = "Sparks";
    private const string Burst = "Burst";
    private const string WetLog = "WetLog";
    private const string Orbit = "Orbit";

    // The numbers of the keys are the same on every system.
    private static readonly InputBindingProfile Bindings = new InputBindingProfile("EffectsDemo")
        .Bind(LookLeft, InputBinding.Key(37, "Left"))
        .Bind(LookRight, InputBinding.Key(39, "Right"))
        .Bind(LookDown, InputBinding.Key(40, "Down"))
        .Bind(LookUp, InputBinding.Key(38, "Up"))
        .Bind(Nearer, InputBinding.Key(33, "Page Up"), InputBinding.GamepadButton(GamepadButtons.RightShoulder))
        .Bind(Farther, InputBinding.Key(34, "Page Down"), InputBinding.GamepadButton(GamepadButtons.LeftShoulder))
        .Bind(Up, InputBinding.Key('W'), InputBinding.DPad(StickDirection.Up))
        .Bind(Down, InputBinding.Key('S'), InputBinding.DPad(StickDirection.Down))
        .Bind(Less, InputBinding.Key('A'), InputBinding.DPad(StickDirection.Left))
        .Bind(More, InputBinding.Key('D'), InputBinding.DPad(StickDirection.Right))
        .Bind(Press, InputBinding.Key(13, "Enter"), InputBinding.Key(32, "Space"), InputBinding.GamepadButton(GamepadButtons.A))
        .Bind(TogglePanel, InputBinding.Key('H'), InputBinding.GamepadButton(GamepadButtons.Y))
        .Bind(Tour, InputBinding.Key('T'), InputBinding.GamepadButton(GamepadButtons.Start))
        .Bind(Sparks, InputBinding.Key('F'), InputBinding.GamepadButton(GamepadButtons.X))
        .Bind(Burst, InputBinding.Key('B'), InputBinding.GamepadButton(GamepadButtons.B))
        .Bind(WetLog, InputBinding.Key('L'), InputBinding.GamepadButton(GamepadButtons.RightStick))
        .Bind(Orbit, InputBinding.Key('O'), InputBinding.GamepadButton(GamepadButtons.Back));

    private readonly InputActionMap _map;

    private double _helpAge;

    /// <summary>Creates the controls for the devices of the engine.</summary>
    public DemoControls()
        : this(new InputActionMap(Bindings))
    {
    }

    /// <summary>Creates the controls for other devices.</summary>
    /// <param name="keyboard">Gets the keyboard, or null for none.</param>
    /// <param name="gamepads">Gets the controllers, or null for none.</param>
    public DemoControls(Func<IKeyboardAdapter> keyboard, Func<IEnumerable<IGamepadAdapter>> gamepads)
        : this(new InputActionMap(Bindings, keyboard, gamepads))
    {
    }

    private DemoControls(InputActionMap map)
    {
        _map = map;
        foreach (string action in (string[])[Up, Down, Less, More])
            _map.SetRepeat(action, new InputRepeat(0.4, 0.09));
        Help = CreateHelp();
    }

    /// <summary>Gets what the page says about keys and buttons now.</summary>
    public DemoHelp Help { get; private set; }

    /// <summary>Begins to read the devices of the engine.</summary>
    /// <param name="engine">The engine.</param>
    public void Attach(Engine engine) => _map.Attach(engine);

    /// <summary>Reads what somebody does in this step.</summary>
    /// <param name="seconds">The length of the step.</param>
    /// <returns>The input.</returns>
    public DemoInput Read(double seconds)
    {
        _map.Update(seconds);
        _helpAge += seconds;
        if (_helpAge >= SecondsBetweenHelps)
        {
            _helpAge = 0d;
            Help = CreateHelp();
        }

        return new DemoInput
        {
            Look = new Vector2(
                (float)_map.GetAxis(LookLeft, LookRight, GamepadStick.Right),
                (float)_map.GetAxis(LookDown, LookUp, GamepadStick.Right, true)),
            Nearer = (float)_map.GetAxis(Farther, Nearer, GamepadStick.Left, true),
            Select = Steps(Up, Down),
            Change = Steps(Less, More),
            Press = _map.WasPressed(Press),
            TogglePanel = _map.WasPressed(TogglePanel),
            Tour = _map.WasPressed(Tour),
            Sparks = _map.WasPressed(Sparks),
            Burst = _map.WasPressed(Burst),
            WetLog = _map.WasPressed(WetLog),
            ToggleOrbit = _map.WasPressed(Orbit),
        };
    }

    private int Steps(string back, string on) => (_map.IsTriggered(on) ? 1 : 0) - (_map.IsTriggered(back) ? 1 : 0);

    private DemoHelp CreateHelp() => new(
        $"Camera: drag with the mouse and turn the wheel, keys {Key(LookLeft)}, {Key(LookRight)}, {Key(LookUp)}, {Key(LookDown)}, {Key(Nearer)} and {Key(Farther)}. "
            + $"On a controller: {Label(GamepadStick.Right)}, and {Label(GamepadStick.Left)} or {Button(Nearer)} and {Button(Farther)}.",
        $"Lines: {Key(Up)} and {Key(Down)} choose, {Key(Less)} and {Key(More)} change, {Key(Press)} presses. On a controller: D-pad and {Button(Press)}.",
        $"{Both(Tour)}: tour. {Both(Sparks)}: sparks. {Both(Burst)}: burst. {Both(WetLog)}: wet log. {Both(Orbit)}: go round. {Both(TogglePanel)}: panel.",
        Key(TogglePanel));

    private string Key(string action) => _map.GetActionLabel(action, InputDeviceKind.KeyboardMouse);

    private string Button(string action) => _map.GetActionLabel(action, InputDeviceKind.Gamepad);

    private string Both(string action) => Key(action) == Button(action) ? Key(action) : $"{Key(action)} or {Button(action)}";

    private static string Label(GamepadStick stick) => GamepadLabels.GetLabel(stick).ToLowerInvariant();
}
