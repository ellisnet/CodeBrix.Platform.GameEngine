namespace CodeBrix.GameEngine.Input.Actions; //CodeBrix (not from Gondwana)

/// <summary>The kind of physical input an <see cref="InputBinding"/> reads.</summary>
public enum InputBindingKind
{
    /// <summary>A keyboard key, by key code (<see cref="Keyboard.IKeyboardAdapter.IsDown"/>).</summary>
    Key = 0,

    /// <summary>
    /// A gamepad button, by the name the gamepad adapter reports in
    /// <see cref="Gamepad.IGamepadAdapter.PressedButtons"/> (the D-pad directions are buttons too).
    /// </summary>
    GamepadButton = 1,

    /// <summary>An analog stick pushed in one direction or diagonally, read as a digital (on / off) input.</summary>
    StickDirection = 2,

    /// <summary>A button of the mouse (<see cref="Mouse.IMouseAdapter.PressedButtons"/>).</summary>
    MouseButton = 3,

    /// <summary>A button on the screen, by its <see cref="Touch.VirtualButton.Name"/>.</summary>
    VirtualButton = 4,

    /// <summary>A tap or a swipe on the screen.</summary>
    Gesture = 5,

    /// <summary>
    /// A diagonal of the D-pad: two of its directions held together. A single direction is a
    /// <see cref="GamepadButton"/>.
    /// </summary>
    DPadDiagonal = 6,
}
