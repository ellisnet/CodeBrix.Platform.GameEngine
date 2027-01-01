using Campfire.Brix.Game.Play;
using Campfire.Brix.Game.Texts;
using CodeBrix.Platform.GameEngine;
using CodeBrix.Platform.GameEngine.Host.Input.Gamepad;
using CodeBrix.Platform.GameEngine.Input.Actions;
using CodeBrix.Platform.GameEngine.Input.Gamepad;
using System.Numerics;
using Windows.System;

namespace Campfire.Brix.Hosting;

/// <summary>
/// Turns keys, buttons and sticks into what the player does. The keyboard and every connected controller work side by
/// side; nobody has to choose. Engine thread, except <see cref="Press"/>.
/// </summary>
internal sealed class GameControls
{
    /// <summary>The action that starts and continues the game.</summary>
    public const string Confirm = "Confirm";

    /// <summary>The action that opens and closes the instructions.</summary>
    public const string Help = "Help";

    /// <summary>The action that starts a new game from the instructions.</summary>
    public const string Restart = "Restart";

    private const string Left = "Left";
    private const string Right = "Right";
    private const string Back = "Back";
    private const string Ahead = "Ahead";
    private const string LookLeft = "LookLeft";
    private const string LookRight = "LookRight";
    private const string LookDown = "LookDown";
    private const string LookUp = "LookUp";
    private const string Run = "Run";
    private const string Wood = "Wood";
    private const string Call = "Call";

    private readonly InputActionMap _map = new(new InputBindingProfile("Campfire")
        .Bind(Left, Key(VirtualKey.A), InputBinding.DPad(StickDirection.Left))
        .Bind(Right, Key(VirtualKey.D), InputBinding.DPad(StickDirection.Right))
        .Bind(Back, Key(VirtualKey.S), InputBinding.DPad(StickDirection.Down))
        .Bind(Ahead, Key(VirtualKey.W), InputBinding.DPad(StickDirection.Up))
        .Bind(LookLeft, Key(VirtualKey.Left))
        .Bind(LookRight, Key(VirtualKey.Right))
        .Bind(LookDown, Key(VirtualKey.Down))
        .Bind(LookUp, Key(VirtualKey.Up))
        .Bind(Run, Key(VirtualKey.Shift), Key(VirtualKey.LeftShift), Key(VirtualKey.RightShift), InputBinding.GamepadButton(SdlGamepadButtons.B), InputBinding.GamepadButton(SdlGamepadButtons.RightShoulder))
        .Bind(Wood, Key(VirtualKey.E), InputBinding.GamepadButton(SdlGamepadButtons.A))
        .Bind(Call, Key(VirtualKey.Space), InputBinding.GamepadButton(SdlGamepadButtons.X))
        .Bind(Confirm, Key(VirtualKey.Enter), Key(VirtualKey.Space), InputBinding.GamepadButton(SdlGamepadButtons.A), InputBinding.GamepadButton(SdlGamepadButtons.Start))
        .Bind(Help, Key(VirtualKey.Escape), Key(VirtualKey.F1), InputBinding.GamepadButton(SdlGamepadButtons.Start), InputBinding.GamepadButton(SdlGamepadButtons.Back))
        .Bind(Restart, Key(VirtualKey.R), InputBinding.GamepadButton(SdlGamepadButtons.Y)));

    /// <summary>Gets the device the player used last.</summary>
    public ControlDevice Device => _map.LastDevice == InputDeviceKind.Gamepad ? ControlDevice.Controller : ControlDevice.Keyboard;

    /// <summary>Begins to read the devices of the engine.</summary>
    /// <param name="engine">The engine.</param>
    public void Attach(Engine engine) => _map.Attach(engine);

    /// <summary>Presses the button of an action, as a click on the screen does. Any thread.</summary>
    /// <param name="action">The action.</param>
    public void Press(string action) => _map.SimulatePress(action);

    /// <summary>Reads what the player does in this step.</summary>
    /// <param name="seconds">The length of the step.</param>
    /// <returns>The input.</returns>
    public PlayerInput Read(double seconds)
    {
        _map.Update(seconds);
        return new PlayerInput
        {
            Walk = new Vector2(
                (float)_map.GetAxis(Left, Right, GamepadStick.Left),
                (float)_map.GetAxis(Back, Ahead, GamepadStick.Left, true)),
            Look = new Vector2(
                (float)_map.GetAxis(LookLeft, LookRight, GamepadStick.Right),
                (float)_map.GetAxis(LookDown, LookUp, GamepadStick.Right, true)),
            Run = _map.IsHeld(Run),
            Wood = _map.WasPressed(Wood),
            Call = _map.WasPressed(Call),
            Confirm = _map.WasPressed(Confirm),
            Help = _map.WasPressed(Help),
            Restart = _map.WasPressed(Restart),
        };
    }

    private static InputBinding Key(VirtualKey key) => InputBinding.Key((int)key);
}
