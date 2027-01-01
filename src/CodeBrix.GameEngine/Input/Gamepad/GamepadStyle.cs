namespace CodeBrix.GameEngine.Input.Gamepad;

/// <summary>Whose names are printed on the buttons of a gamepad.</summary>
public enum GamepadStyle
{
    /// <summary>Not known: A, B, X and Y, with Back and Start in the middle.</summary>
    Generic = 0,

    /// <summary>A gamepad in the style of Xbox: A, B, X and Y.</summary>
    Xbox = 1,

    /// <summary>A gamepad in the style of PlayStation: cross, circle, square and triangle.</summary>
    PlayStation = 2,

    /// <summary>A gamepad in the style of Nintendo: A is on the right and B at the bottom.</summary>
    Nintendo = 3,
}
