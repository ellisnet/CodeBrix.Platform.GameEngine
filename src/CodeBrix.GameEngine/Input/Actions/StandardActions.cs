using System;
using System.Numerics;
using CodeBrix.GameEngine.Input.Gamepad;

namespace CodeBrix.GameEngine.Input.Actions;

/// <summary>
/// The usual controls of a game, ready to use: names of actions, a profile that binds them to the keys and buttons most
/// players expect, and the reads for walking and looking around. A game adds to the profile, or changes it, with
/// <see cref="InputBindingProfile.Bind"/> and <see cref="InputBindingProfile.Rebind"/>.
/// </summary>
/// <example>
/// <code>
/// var input = new InputActionMap(StandardActions.CreateProfile()
///     .Rebind(StandardActions.Action1, InputBinding.Key(0x45), InputBinding.GamepadButton(GamepadButtons.X))
///     .Bind("Run", InputBinding.Key(0xA0), InputBinding.Key(0xA1), InputBinding.GamepadButton(GamepadButtons.RightShoulder)));
/// Vector2 walk = input.GetMove();
/// </code>
/// </example>
public static class StandardActions
{
    /// <summary>To the left: A, D-pad left. Read with <see cref="GetMove"/>, which adds the left stick.</summary>
    public const string MoveLeft = "MoveLeft";

    /// <summary>To the right: D, D-pad right.</summary>
    public const string MoveRight = "MoveRight";

    /// <summary>Ahead, or up: W, D-pad up.</summary>
    public const string MoveUp = "MoveUp";

    /// <summary>Back, or down: S, D-pad down.</summary>
    public const string MoveDown = "MoveDown";

    /// <summary>Look to the left: left arrow. Read with <see cref="GetLook"/>, which adds the right stick.</summary>
    public const string LookLeft = "LookLeft";

    /// <summary>Look to the right: right arrow.</summary>
    public const string LookRight = "LookRight";

    /// <summary>Look up: up arrow.</summary>
    public const string LookUp = "LookUp";

    /// <summary>Look down: down arrow.</summary>
    public const string LookDown = "LookDown";

    /// <summary>One entry to the left in a menu: left arrow, A, D-pad, left stick.</summary>
    public const string MenuLeft = "MenuLeft";

    /// <summary>One entry to the right in a menu: right arrow, D, D-pad, left stick.</summary>
    public const string MenuRight = "MenuRight";

    /// <summary>One entry up in a menu: up arrow, W, D-pad, left stick.</summary>
    public const string MenuUp = "MenuUp";

    /// <summary>One entry down in a menu: down arrow, S, D-pad, left stick.</summary>
    public const string MenuDown = "MenuDown";

    /// <summary>Yes, go on: Enter, space bar, the bottom face button.</summary>
    public const string Confirm = "Confirm";

    /// <summary>No, go back: Escape, Backspace, the right face button.</summary>
    public const string Back = "Back";

    /// <summary>Pause: Escape, P, the Start button.</summary>
    public const string Pause = "Pause";

    /// <summary>The first thing the figure does, often a jump: space bar, the bottom face button.</summary>
    public const string Action1 = "Action1";

    /// <summary>The second thing, often to take or to use: E, the left face button.</summary>
    public const string Action2 = "Action2";

    /// <summary>The third thing: Q, the right face button.</summary>
    public const string Action3 = "Action3";

    /// <summary>The fourth thing: R, the top face button.</summary>
    public const string Action4 = "Action4";

    /// <summary>Creates a new profile with all of these actions.</summary>
    /// <param name="name">The name of the profile.</param>
    /// <returns>The profile; it belongs to the caller, who can change it.</returns>
    public static InputBindingProfile CreateProfile(string name = "Standard") => new InputBindingProfile(name)
        .Bind(MoveLeft, InputBinding.Key('A'), InputBinding.DPad(StickDirection.Left))
        .Bind(MoveRight, InputBinding.Key('D'), InputBinding.DPad(StickDirection.Right))
        .Bind(MoveUp, InputBinding.Key('W'), InputBinding.DPad(StickDirection.Up))
        .Bind(MoveDown, InputBinding.Key('S'), InputBinding.DPad(StickDirection.Down))
        .Bind(LookLeft, InputBinding.Key(LeftArrow))
        .Bind(LookRight, InputBinding.Key(RightArrow))
        .Bind(LookUp, InputBinding.Key(UpArrow))
        .Bind(LookDown, InputBinding.Key(DownArrow))
        .Bind(MenuLeft, Menu(LeftArrow, 'A', StickDirection.Left))
        .Bind(MenuRight, Menu(RightArrow, 'D', StickDirection.Right))
        .Bind(MenuUp, Menu(UpArrow, 'W', StickDirection.Up))
        .Bind(MenuDown, Menu(DownArrow, 'S', StickDirection.Down))
        .Bind(Confirm, InputBinding.Key(Enter), InputBinding.Key(SpaceBar), InputBinding.GamepadButton(GamepadButtons.A))
        .Bind(Back, InputBinding.Key(Escape), InputBinding.Key(Backspace), InputBinding.GamepadButton(GamepadButtons.B))
        .Bind(Pause, InputBinding.Key(Escape), InputBinding.Key('P'), InputBinding.GamepadButton(GamepadButtons.Start))
        .Bind(Action1, InputBinding.Key(SpaceBar), InputBinding.GamepadButton(GamepadButtons.A))
        .Bind(Action2, InputBinding.Key('E'), InputBinding.GamepadButton(GamepadButtons.X))
        .Bind(Action3, InputBinding.Key('Q'), InputBinding.GamepadButton(GamepadButtons.B))
        .Bind(Action4, InputBinding.Key('R'), InputBinding.GamepadButton(GamepadButtons.Y));

    /// <summary>Reads where the player wants to go: the four move actions together with the left stick.</summary>
    /// <param name="map">The map, with a profile that binds the move actions.</param>
    /// <returns>X to the right and Y up (ahead), never longer than 1.</returns>
    public static Vector2 GetMove(this InputActionMap map) => Read(map, MoveLeft, MoveRight, MoveDown, MoveUp, GamepadStick.Left);

    /// <summary>Reads where the player wants to look: the four look actions together with the right stick.</summary>
    /// <param name="map">The map, with a profile that binds the look actions.</param>
    /// <returns>X to the right and Y up, never longer than 1.</returns>
    public static Vector2 GetLook(this InputActionMap map) => Read(map, LookLeft, LookRight, LookDown, LookUp, GamepadStick.Right);

    private const int Backspace = 0x08;
    private const int Enter = 0x0D;
    private const int Escape = 0x1B;
    private const int SpaceBar = 0x20;
    private const int LeftArrow = 0x25;
    private const int UpArrow = 0x26;
    private const int RightArrow = 0x27;
    private const int DownArrow = 0x28;

    private static InputBinding[] Menu(int arrow, int letter, StickDirection direction) =>
    [
        InputBinding.Key(arrow), InputBinding.Key(letter), InputBinding.DPad(direction),
        InputBinding.StickPush(GamepadStick.Left, direction),
    ];

    private static Vector2 Read(InputActionMap map, string left, string right, string down, string up, GamepadStick stick)
    {
        ArgumentNullException.ThrowIfNull(map);
        var value = new Vector2((float)map.GetAxis(left, right, stick), (float)map.GetAxis(down, up, stick, vertical: true));
        float length = value.Length();
        return length > 1f ? value / length : value;
    }
}
