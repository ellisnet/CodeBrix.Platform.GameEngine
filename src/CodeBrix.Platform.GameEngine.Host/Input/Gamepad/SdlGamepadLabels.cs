using CodeBrix.GameEngine.Input.Gamepad;
using CodeBrix.Sdl3;
using System;
using System.Collections.Generic;
using static CodeBrix.Sdl3.SDL3;

namespace CodeBrix.GameEngine.Host.Input.Gamepad;

/// <summary>
/// Turns what SDL knows about a gamepad into the names a player reads on its buttons.
/// </summary>
internal static unsafe class SdlGamepadLabels
{
    private static readonly string[] FaceButtons = [GamepadButtons.A, GamepadButtons.B, GamepadButtons.X, GamepadButtons.Y];

    /// <summary>Returns the style of a type of gamepad.</summary>
    internal static GamepadStyle StyleOf(SDL_GamepadType type) => type switch
    {
        SDL_GamepadType.SDL_GAMEPAD_TYPE_XBOX360 or SDL_GamepadType.SDL_GAMEPAD_TYPE_XBOXONE => GamepadStyle.Xbox,

        SDL_GamepadType.SDL_GAMEPAD_TYPE_PS3 or SDL_GamepadType.SDL_GAMEPAD_TYPE_PS4
            or SDL_GamepadType.SDL_GAMEPAD_TYPE_PS5 => GamepadStyle.PlayStation,

        SDL_GamepadType.SDL_GAMEPAD_TYPE_NINTENDO_SWITCH_PRO
            or SDL_GamepadType.SDL_GAMEPAD_TYPE_NINTENDO_SWITCH_JOYCON_LEFT
            or SDL_GamepadType.SDL_GAMEPAD_TYPE_NINTENDO_SWITCH_JOYCON_RIGHT
            or SDL_GamepadType.SDL_GAMEPAD_TYPE_NINTENDO_SWITCH_JOYCON_PAIR => GamepadStyle.Nintendo,

        _ => GamepadStyle.Generic,
    };

    /// <summary>Returns the labels that differ from those of the style, or that SDL knows for sure.</summary>
    internal static IReadOnlyDictionary<string, string> LabelsOf(SDL_Gamepad* gamepad, SDL_GamepadType type)
    {
        var labels = new Dictionary<string, string>(StringComparer.Ordinal);

        for (int i = 0; i < FaceButtons.Length; i++)
        {
            if (TextOf(SDL_GetGamepadButtonLabel(gamepad, (SDL_GamepadButton)i)) is { } text)
            {
                labels[FaceButtons[i]] = text;
            }
        }

        // The small buttons in the middle have had other names over the years.
        (string? back, string? start) = MiddleButtonsOf(type);
        if (back is not null) { labels[GamepadButtons.Back] = back; }
        if (start is not null) { labels[GamepadButtons.Start] = start; }

        return labels;
    }

    internal static string? TextOf(SDL_GamepadButtonLabel label) => label switch
    {
        SDL_GamepadButtonLabel.SDL_GAMEPAD_BUTTON_LABEL_A => "A",
        SDL_GamepadButtonLabel.SDL_GAMEPAD_BUTTON_LABEL_B => "B",
        SDL_GamepadButtonLabel.SDL_GAMEPAD_BUTTON_LABEL_X => "X",
        SDL_GamepadButtonLabel.SDL_GAMEPAD_BUTTON_LABEL_Y => "Y",
        SDL_GamepadButtonLabel.SDL_GAMEPAD_BUTTON_LABEL_CROSS => "Cross",
        SDL_GamepadButtonLabel.SDL_GAMEPAD_BUTTON_LABEL_CIRCLE => "Circle",
        SDL_GamepadButtonLabel.SDL_GAMEPAD_BUTTON_LABEL_SQUARE => "Square",
        SDL_GamepadButtonLabel.SDL_GAMEPAD_BUTTON_LABEL_TRIANGLE => "Triangle",
        _ => null,
    };

    internal static (string? Back, string? Start) MiddleButtonsOf(SDL_GamepadType type) => type switch
    {
        SDL_GamepadType.SDL_GAMEPAD_TYPE_XBOX360 => ("Back", "Start"),
        SDL_GamepadType.SDL_GAMEPAD_TYPE_PS3 => ("Select", "Start"),
        SDL_GamepadType.SDL_GAMEPAD_TYPE_PS5 => ("Create", "Options"),
        _ => (null, null),
    };
}
