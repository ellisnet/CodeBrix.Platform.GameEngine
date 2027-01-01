namespace CodeBrix.GameEngine.Input.Keyboard;

/// <summary>
/// The names of the keys in plain words, for hints on the screen ("Press the space bar" is made from "Space bar").
/// </summary>
public static class KeyNames
{
    /// <summary>Returns the name of a key.</summary>
    /// <param name="keyCode">The key code, as <see cref="IKeyboardAdapter.IsDown"/> takes it.</param>
    /// <returns>The name, such as "E", "Space bar", "Enter" or "Left arrow"; "Key 999" for a key without one.</returns>
    public static string GetName(int keyCode) => keyCode switch
    {
        >= 0x41 and <= 0x5A => ((char)keyCode).ToString(),
        >= 0x30 and <= 0x39 => ((char)keyCode).ToString(),
        >= 0x60 and <= 0x69 => "Number pad " + (keyCode - 0x60),
        >= 0x70 and <= 0x87 => "F" + (keyCode - 0x6F),
        0x01 => "Left mouse button",
        0x02 => "Right mouse button",
        0x04 => "Middle mouse button",
        0x08 => "Backspace",
        0x09 => "Tab",
        0x0D => "Enter",
        0x10 => "Shift",
        0x11 => "Ctrl",
        0x12 => "Alt",
        0x13 => "Pause",
        0x14 => "Caps Lock",
        0x1B => "Escape",
        0x20 => "Space bar",
        0x21 => "Page up",
        0x22 => "Page down",
        0x23 => "End",
        0x24 => "Home",
        0x25 => "Left arrow",
        0x26 => "Up arrow",
        0x27 => "Right arrow",
        0x28 => "Down arrow",
        0x2C => "Print screen",
        0x2D => "Insert",
        0x2E => "Delete",
        0x5B or 0x5C => "Windows key",
        0x5D => "Menu key",
        0x6A => "Number pad *",
        0x6B => "Number pad +",
        0x6D => "Number pad -",
        0x6E => "Number pad .",
        0x6F => "Number pad /",
        0x90 => "Num Lock",
        0x91 => "Scroll Lock",
        0xA0 => "Left Shift",
        0xA1 => "Right Shift",
        0xA2 => "Left Ctrl",
        0xA3 => "Right Ctrl",
        0xA4 => "Left Alt",
        0xA5 => "Right Alt",
        _ => "Key " + keyCode.ToString(System.Globalization.CultureInfo.InvariantCulture),
    };
}
