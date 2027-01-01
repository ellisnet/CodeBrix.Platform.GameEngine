using System;
using System.Linq;
using CodeBrix.GameEngine.Input.Gamepad;

namespace CodeBrix.GameEngine.Input.Actions;

/// <summary>Directions as the profile format and the input log write them: "Up", or "Up|Left" for a diagonal.</summary>
internal static class StickDirectionNames
{
    private static readonly StickDirection[] Singles =
        [StickDirection.Up, StickDirection.Down, StickDirection.Left, StickDirection.Right];

    /// <summary>Returns whether a stick or a D-pad can be pushed this way: one direction, or two that are not opposite.</summary>
    public static bool IsUsable(StickDirection direction)
    {
        const StickDirection vertical = StickDirection.Up | StickDirection.Down;
        const StickDirection horizontal = StickDirection.Left | StickDirection.Right;
        return direction != StickDirection.None
            && (direction & ~(vertical | horizontal)) == 0
            && (direction & vertical) != vertical
            && (direction & horizontal) != horizontal;
    }

    public static string GetName(StickDirection direction) => Join(direction, "|");

    /// <summary>Returns the direction in words: "up", or "up left".</summary>
    public static string GetWords(StickDirection direction) => Join(direction, " ").ToLowerInvariant();

    /// <summary>Reads a name; <see langword="null"/> for text that is none, or for no direction one could push.</summary>
    public static StickDirection? Parse(string name)
    {
        var direction = StickDirection.None;
        foreach (string part in name.Split('|', StringSplitOptions.TrimEntries))
        {
            switch (part)
            {
                case "Up": direction |= StickDirection.Up; break;
                case "Down": direction |= StickDirection.Down; break;
                case "Left": direction |= StickDirection.Left; break;
                case "Right": direction |= StickDirection.Right; break;
                case "None": break;
                default: return null;
            }
        }

        return IsUsable(direction) ? direction : null;
    }

    private static string Join(StickDirection direction, string separator) => direction == StickDirection.None
        ? nameof(StickDirection.None)
        : string.Join(separator, Singles.Where(single => (direction & single) != 0));
}
