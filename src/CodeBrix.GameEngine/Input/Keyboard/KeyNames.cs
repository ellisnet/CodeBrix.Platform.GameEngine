using System.Collections.Generic;
using CodeBrix.GameEngine.Input.Mouse;

namespace CodeBrix.GameEngine.Input.Keyboard;

/// <summary>
/// The names of the keys: in plain words for hints on the screen ("Press the space bar" is made from "Space bar"), and
/// as a saved control profile writes them (<see cref="Actions.InputProfileFormat"/>).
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
        0xBA => ";",
        0xBB => "=",
        0xBC => ",",
        0xBD => "-",
        0xBE => ".",
        0xBF => "/",
        0xC0 => "`",
        0xDB => "[",
        0xDC => "\\",
        0xDD => "]",
        0xDE => "'",
        0xE2 => "<",
        _ => "Key " + keyCode.ToString(System.Globalization.CultureInfo.InvariantCulture),
    };

    /// <summary>Returns the name of a button of the mouse.</summary>
    /// <param name="button">The button, one only.</param>
    /// <returns>The name, such as "Left mouse button".</returns>
    public static string GetName(MouseButton button) => $"{button} mouse button";

    /// <summary>
    /// Returns the name a saved control profile has for a key. Two engines share it, so it is never translated and never
    /// changes.
    /// </summary>
    /// <param name="keyCode">The key code.</param>
    /// <returns>The name, such as "A", "Number1", "Space", "LeftShift" or "Minus"; <see langword="null"/> for a key that
    /// has none.</returns>
    public static string? GetProfileName(int keyCode) => ProfileNames.GetValueOrDefault(keyCode);

    /// <summary>Returns the keys a name in a saved control profile stands for.</summary>
    /// <param name="profileName">The name, in exactly this spelling. Besides the names of <see cref="GetProfileName"/>
    /// those of the web are understood, such as "KeyA", "Digit1" and "ShiftLeft".</param>
    /// <returns>The key codes: one, the left and the right key for "Shift", "Control" and "Menu", or none for a name that is
    /// not known.</returns>
    public static IReadOnlyList<int> GetKeyCodes(string profileName) =>
        profileName is not null && KeyCodes.TryGetValue(profileName, out int[]? codes) ? codes : [];

    // The name of the key in a profile, the name browsers have for it, its code. The first name of a code is written.
    private static readonly (string Name, string WebName, int KeyCode)[] NamedKeys =
    [
        ("Left", "ArrowLeft", 0x25), ("Up", "ArrowUp", 0x26), ("Right", "ArrowRight", 0x27), ("Down", "ArrowDown", 0x28),
        ("Space", "Space", 0x20), ("Enter", "Enter", 0x0D), ("Escape", "Escape", 0x1B), ("Tab", "Tab", 0x09),
        ("Back", "Backspace", 0x08),
        ("LeftShift", "ShiftLeft", 0xA0), ("RightShift", "ShiftRight", 0xA1),
        ("LeftControl", "ControlLeft", 0xA2), ("RightControl", "ControlRight", 0xA3),
        ("LeftMenu", "AltLeft", 0xA4), ("RightMenu", "AltRight", 0xA5),
        ("LeftWindows", "MetaLeft", 0x5B), ("RightWindows", "MetaRight", 0x5C),
        ("CapitalLock", "CapsLock", 0x14), ("Insert", "Insert", 0x2D), ("Delete", "Delete", 0x2E),
        ("Home", "Home", 0x24), ("End", "End", 0x23), ("PageUp", "PageUp", 0x21), ("PageDown", "PageDown", 0x22),
        ("Add", "NumpadAdd", 0x6B), ("Subtract", "NumpadSubtract", 0x6D), ("Multiply", "NumpadMultiply", 0x6A),
        ("Divide", "NumpadDivide", 0x6F), ("Decimal", "NumpadDecimal", 0x6E),
        ("Application", "ContextMenu", 0x5D), ("Snapshot", "PrintScreen", 0x2C), ("Scroll", "ScrollLock", 0x91),
        ("Pause", "Pause", 0x13), ("NumberKeyLock", "NumLock", 0x90),

        // Keys without a name of their own in Windows. The Enter of the number pad has the code of the other one.
        ("NumpadEnter", "NumpadEnter", 0x0D),
        ("Minus", "Minus", 0xBD), ("Equal", "Equal", 0xBB), ("BracketLeft", "BracketLeft", 0xDB),
        ("BracketRight", "BracketRight", 0xDD), ("Backslash", "Backslash", 0xDC), ("Semicolon", "Semicolon", 0xBA),
        ("Quote", "Quote", 0xDE), ("Backquote", "Backquote", 0xC0), ("Comma", "Comma", 0xBC), ("Period", "Period", 0xBE),
        ("Slash", "Slash", 0xBF), ("IntlBackslash", "IntlBackslash", 0xE2),
    ];

    private static readonly Dictionary<int, string> ProfileNames = [];
    private static readonly Dictionary<string, int[]> KeyCodes = [];

    static KeyNames()
    {
        foreach (var (name, webName, keyCode) in NamedKeys)
            AddKey(name, webName, keyCode);

        for (char letter = 'A'; letter <= 'Z'; letter++)
            AddKey(letter.ToString(), "Key" + letter, letter);

        for (int digit = 0; digit <= 9; digit++)
        {
            AddKey("Number" + digit, "Digit" + digit, 0x30 + digit);
            AddKey("NumberPad" + digit, "Numpad" + digit, 0x60 + digit);
        }

        for (int number = 1; number <= 12; number++)
            AddKey("F" + number, "F" + number, 0x6F + number);

        AddPair("Shift", 0x10, 0xA0, 0xA1);
        AddPair("Control", 0x11, 0xA2, 0xA3);
        AddPair("Menu", 0x12, 0xA4, 0xA5);
    }

    private static void AddKey(string name, string webName, int keyCode)
    {
        ProfileNames.TryAdd(keyCode, name);
        KeyCodes[name] = [keyCode];
        KeyCodes[webName] = [keyCode];
    }

    // The code for either of two keys: read as both, because keyboards report the one that was pressed.
    private static void AddPair(string name, int keyCode, int left, int right)
    {
        ProfileNames[keyCode] = name;
        KeyCodes[name] = [left, right];
    }
}
