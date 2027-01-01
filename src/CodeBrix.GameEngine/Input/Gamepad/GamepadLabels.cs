using System;
using CodeBrix.GameEngine.Input.Actions;

namespace CodeBrix.GameEngine.Input.Gamepad;

/// <summary>
/// What a player reads on a gamepad, as plain text for hints on the screen ("Press Cross to jump").
/// </summary>
public static class GamepadLabels
{
    /// <summary>Returns the label of a button on a connected gamepad: what its maker prints on it, as far as that is known.</summary>
    /// <param name="gamepad">The gamepad; <see langword="null"/> for none, which gives the generic labels.</param>
    /// <param name="button">The button, one of <see cref="GamepadButtons"/>.</param>
    /// <returns>The label.</returns>
    public static string GetLabel(IGamepadAdapter? gamepad, string button) =>
        gamepad?.GetButtonLabel(button) ?? GetLabel(gamepad?.Style ?? GamepadStyle.Generic, button);

    /// <summary>Returns the label of a button on a gamepad of some style.</summary>
    /// <param name="style">The style.</param>
    /// <param name="button">The button, one of <see cref="GamepadButtons"/>.</param>
    /// <returns>The label; a name that is not one of the standard buttons comes back as it is.</returns>
    public static string GetLabel(GamepadStyle style, string button)
    {
        ArgumentNullException.ThrowIfNull(button);
        return button switch
        {
            GamepadButtons.A => Pick(style, "A", "A", "Cross", "B"),
            GamepadButtons.B => Pick(style, "B", "B", "Circle", "A"),
            GamepadButtons.X => Pick(style, "X", "X", "Square", "Y"),
            GamepadButtons.Y => Pick(style, "Y", "Y", "Triangle", "X"),
            GamepadButtons.Back => Pick(style, "Back", "View", "Share", "Minus"),
            GamepadButtons.Guide => Pick(style, "Guide", "Xbox button", "PS button", "Home"),
            GamepadButtons.Start => Pick(style, "Start", "Menu", "Options", "Plus"),
            GamepadButtons.LeftStick => Pick(style, "Left stick press", "Left stick press", "L3", "Left stick press"),
            GamepadButtons.RightStick => Pick(style, "Right stick press", "Right stick press", "R3", "Right stick press"),
            GamepadButtons.LeftShoulder => Pick(style, "LB", "LB", "L1", "L"),
            GamepadButtons.RightShoulder => Pick(style, "RB", "RB", "R1", "R"),
            GamepadButtons.DPadUp => "D-pad up",
            GamepadButtons.DPadDown => "D-pad down",
            GamepadButtons.DPadLeft => "D-pad left",
            GamepadButtons.DPadRight => "D-pad right",
            _ => button,
        };
    }

    /// <summary>Returns the name of a stick: "Left stick" or "Right stick".</summary>
    /// <param name="stick">The stick.</param>
    /// <returns>The name.</returns>
    public static string GetLabel(GamepadStick stick) => stick == GamepadStick.Right ? "Right stick" : "Left stick";

    /// <summary>Returns the name of a push of a stick: "Left stick up", or "Left stick up left" for a diagonal.</summary>
    /// <param name="stick">The stick.</param>
    /// <param name="direction">The direction.</param>
    /// <returns>The name.</returns>
    public static string GetLabel(GamepadStick stick, StickDirection direction) =>
        $"{GetLabel(stick)} {StickDirectionNames.GetWords(direction)}";

    private static string Pick(GamepadStyle style, string generic, string xbox, string playStation, string nintendo) => style switch
    {
        GamepadStyle.Xbox => xbox,
        GamepadStyle.PlayStation => playStation,
        GamepadStyle.Nintendo => nintendo,
        _ => generic,
    };
}
