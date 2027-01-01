using Campfire.Brix.Game.Play;
using CodeBrix.GameEngine;
using CodeBrix.GameEngine.Input.Actions;
using CodeBrix.GameEngine.Input.Gamepad;
using CodeBrix.GameEngine.Input.Keyboard;
using CodeBrix.GameEngine.Screens;
using System.Linq;
using System.Threading;

namespace Campfire.Brix.Hosting;

/// <summary>
/// Turns keys, buttons and sticks into what the player does, and tells their names. The keyboard and every connected
/// controller work side by side; nobody has to choose. Engine thread, except <see cref="Choose"/>.
/// </summary>
internal sealed class GameControls
{
    /// <summary>The action that runs.</summary>
    public const string Run = "Run";

    /// <summary>The action that takes wood and puts it down.</summary>
    public const string Wood = "Wood";

    /// <summary>The action that calls the friends.</summary>
    public const string Call = "Call";

    /// <summary>The action that opens and closes the instructions.</summary>
    public const string Help = "Help";

    /// <summary>The action that starts a new game from the instructions.</summary>
    public const string Restart = "Restart";

    private const int ShiftKey = 0x10;
    private const int EscapeKey = 0x1B;
    private const int SpaceKey = 0x20;
    private const int F1Key = 0x70;

    // Walking and looking are the usual ones: W, A, S, D, the arrow keys, the direction pad and both sticks.
    private readonly InputActionMap _map = new(StandardActions.CreateProfile("Campfire")
        .Bind(Run, InputBinding.Key(ShiftKey), InputBinding.Key(0xA0), InputBinding.Key(0xA1), InputBinding.GamepadButton(GamepadButtons.B), InputBinding.GamepadButton(GamepadButtons.RightShoulder))
        .Bind(Wood, InputBinding.Key('E'), InputBinding.GamepadButton(GamepadButtons.A))
        .Bind(Call, InputBinding.Key(SpaceKey), InputBinding.GamepadButton(GamepadButtons.X))
        .Bind(Help, InputBinding.Key(EscapeKey), InputBinding.Key(F1Key), InputBinding.GamepadButton(GamepadButtons.Start), InputBinding.GamepadButton(GamepadButtons.Back))
        .Bind(Restart, InputBinding.Key('R'), InputBinding.GamepadButton(GamepadButtons.Y)))
    {
        CountStickAsUse = true,
    };

    private Engine _engine;
    private IGamepadAdapter _pad;
    private int _choice;

    /// <summary>Gets whether the player used a controller last.</summary>
    public bool IsController => _map.LastDevice == InputDeviceKind.Gamepad;

    /// <summary>Begins to read the devices of the engine.</summary>
    /// <param name="engine">The engine.</param>
    public void Attach(Engine engine)
    {
        _engine = engine;
        _map.Attach(engine);
    }

    /// <summary>Does what a button on a screen of the game does, in the next step. Any thread.</summary>
    /// <param name="choice">The button.</param>
    public void Choose(ScreenChoice choice) => Interlocked.Exchange(ref _choice, (int)choice);

    /// <summary>Reads what the player does in this step.</summary>
    /// <param name="seconds">The length of the step.</param>
    /// <returns>The input.</returns>
    public PlayerInput Read(double seconds)
    {
        _map.Update(seconds);
        string last = _engine.Input.LastGamepadId;
        if (_pad?.GamepadId != last)
            _pad = _engine.Input.GamepadManager?.ConnectedAdapters.FirstOrDefault(pad => pad.GamepadId == last);

        var choice = (ScreenChoice)Interlocked.Exchange(ref _choice, 0);
        return new PlayerInput
        {
            Walk = _map.GetMove(),
            Look = _map.GetLook(),
            Run = _map.IsHeld(Run),
            Wood = _map.WasPressed(Wood),
            Call = _map.WasPressed(Call),
            Confirm = choice == ScreenChoice.Confirm,
            Help = _map.WasPressed(Help),
            Restart = choice == ScreenChoice.Restart || _map.WasPressed(Restart),
        };
    }

    /// <summary>Gets the name of the key or button for an action, on the device the player used last.</summary>
    /// <param name="action">The action.</param>
    /// <returns>The name, such as "E" or "Cross".</returns>
    public string NameOf(string action) => NameOf(action, IsController);

    /// <summary>Gets the name of the key or button for an action.</summary>
    /// <param name="action">The action.</param>
    /// <param name="isController">Whether to name the button of the controller, and not the key.</param>
    /// <returns>The name.</returns>
    public string NameOf(string action, bool isController)
    {
        InputDeviceKind device = isController ? InputDeviceKind.Gamepad : InputDeviceKind.KeyboardMouse;
        InputBinding binding = _map.Profile.GetBindings(action).First(binding => binding.Device == device);
        return isController ? NameOfButton(binding.Button) : KeyNames.GetName(binding.KeyCode);
    }

    /// <summary>Gets what is written on a button of the controller. Without one it is that of an Xbox controller.</summary>
    /// <param name="button">The button.</param>
    /// <returns>The name.</returns>
    public string NameOfButton(string button) =>
        _pad is null ? GamepadLabels.GetLabel(GamepadStyle.Xbox, button) : GamepadLabels.GetLabel(_pad, button);

    /// <summary>Creates the table of all controls.</summary>
    /// <returns>The table.</returns>
    public GameControlsTable CreateTable() => new GameControlsTable()
        .Add("Walk", GamepadLabels.GetLabel(GamepadStick.Left), "W, A, S and D")
        .Add("Look around", GamepadLabels.GetLabel(GamepadStick.Right), "Arrow keys")
        .Add("Run", "Hold " + NameOf(Run, true), "Hold " + NameOf(Run, false))
        .Add("Pick up or put down wood", NameOf(Wood, true), NameOf(Wood, false))
        .Add("Call your friends", NameOf(Call, true), NameOf(Call, false))
        .Add("This page, and pause", NameOf(Help, true), NameOf(Help, false));
}

/// <summary>What the player can choose on a screen of the game.</summary>
internal enum ScreenChoice
{
    /// <summary>Nothing.</summary>
    None,

    /// <summary>Start, go on, or play again.</summary>
    Confirm,

    /// <summary>Begin a new game.</summary>
    Restart,
}
