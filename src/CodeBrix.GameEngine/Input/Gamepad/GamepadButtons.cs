using System.Collections.Generic;

namespace CodeBrix.GameEngine.Input.Gamepad;

/// <summary>
/// The names of the buttons of a gamepad, as <see cref="IGamepadAdapter.PressedButtons"/> and
/// <see cref="Actions.InputBinding.GamepadButton"/> use them on every system.
/// </summary>
/// <remarks>
/// The names mean POSITIONS, in the Xbox order: <see cref="A"/> is always the bottom one of the four face buttons,
/// whatever is printed on it. <see cref="GamepadLabels"/> tells what the player sees on the button.
/// </remarks>
public static class GamepadButtons
{
    /// <summary>The bottom face button.</summary>
    public const string A = "A";

    /// <summary>The right face button.</summary>
    public const string B = "B";

    /// <summary>The left face button.</summary>
    public const string X = "X";

    /// <summary>The top face button.</summary>
    public const string Y = "Y";

    /// <summary>The small button on the left of the middle: Back, View, Share, Create, Minus.</summary>
    public const string Back = "Back";

    /// <summary>The button with the logo in the middle.</summary>
    public const string Guide = "Guide";

    /// <summary>The small button on the right of the middle: Start, Menu, Options, Plus.</summary>
    public const string Start = "Start";

    /// <summary>The left stick pressed inward.</summary>
    public const string LeftStick = "LeftStick";

    /// <summary>The right stick pressed inward.</summary>
    public const string RightStick = "RightStick";

    /// <summary>The left shoulder button.</summary>
    public const string LeftShoulder = "LeftShoulder";

    /// <summary>The right shoulder button.</summary>
    public const string RightShoulder = "RightShoulder";

    /// <summary>The directional pad, up.</summary>
    public const string DPadUp = "DPadUp";

    /// <summary>The directional pad, down.</summary>
    public const string DPadDown = "DPadDown";

    /// <summary>The directional pad, left.</summary>
    public const string DPadLeft = "DPadLeft";

    /// <summary>The directional pad, right.</summary>
    public const string DPadRight = "DPadRight";

    /// <summary>Gets every name, always in the same order.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        A, B, X, Y,
        Back, Guide, Start,
        LeftStick, RightStick,
        LeftShoulder, RightShoulder,
        DPadUp, DPadDown, DPadLeft, DPadRight,
    ];
}
