using System;
using System.Globalization;
using CodeBrix.GameEngine.Input.Gamepad;
using CodeBrix.GameEngine.Input.Touch.Gestures;

namespace CodeBrix.GameEngine.Input.Actions; //CodeBrix (not from Gondwana)

/// <summary>
/// One physical input bound to an action in an <see cref="InputBindingProfile"/>: a keyboard key, a button of the mouse,
/// a gamepad button (the D-pad directions included), an analog stick pushed one way and read as a digital input, a button
/// on the screen, a tap or a swipe.
/// </summary>
/// <remarks>
/// Two bindings are equal when they read the same input; <see cref="DisplayName"/> does not take part.
/// </remarks>
public readonly struct InputBinding : IEquatable<InputBinding>
{
    /// <summary>The kind of input this binding reads.</summary>
    public InputBindingKind Kind { get; private init; }

    /// <summary>The key code of a <see cref="InputBindingKind.Key"/> binding; 0 otherwise.</summary>
    public int KeyCode { get; private init; }

    /// <summary>
    /// The name of the button of a <see cref="InputBindingKind.GamepadButton"/> or <see cref="InputBindingKind.VirtualButton"/>
    /// binding; <see langword="null"/> otherwise.
    /// </summary>
    public string? Button { get; private init; }

    /// <summary>The stick of a <see cref="InputBindingKind.StickDirection"/> binding.</summary>
    public GamepadStick Stick { get; private init; }

    /// <summary>
    /// The direction of a <see cref="InputBindingKind.StickDirection"/> or <see cref="InputBindingKind.DPadDiagonal"/>
    /// binding, two flags for a diagonal; <see cref="StickDirection.None"/> otherwise.
    /// </summary>
    public StickDirection Direction { get; private init; }

    /// <summary>The button of a <see cref="InputBindingKind.MouseButton"/> binding; none otherwise.</summary>
    public Mouse.MouseButton Mouse { get; private init; }

    /// <summary>Whether a <see cref="InputBindingKind.Gesture"/> binding is a tap or a swipe; <see langword="null"/> for other kinds.</summary>
    public GestureType? Gesture { get; private init; }

    /// <summary>The direction of a swipe; <see langword="null"/> for everything else.</summary>
    public SwipeDirection? SwipeDirection { get; private init; }

    /// <summary>An optional name for logs and prompts (for a key, "Enter" rather than its code).</summary>
    public string? DisplayName { get; private init; }

    /// <summary>Binds a keyboard key.</summary>
    /// <param name="keyCode">The key code, as the keyboard adapter's <see cref="Keyboard.IKeyboardAdapter.IsDown"/> takes it
    /// (with the Host package, a <c>VirtualKey</c> value cast to <see cref="int"/>).</param>
    /// <param name="displayName">An optional name for logs and prompts.</param>
    /// <returns>The binding.</returns>
    public static InputBinding Key(int keyCode, string? displayName = null) =>
        new() { Kind = InputBindingKind.Key, KeyCode = keyCode, DisplayName = displayName };

    /// <summary>Binds a gamepad button, held on ANY connected gamepad.</summary>
    /// <param name="button">The button name as the gamepad adapter reports it in
    /// <see cref="IGamepadAdapter.PressedButtons"/>, one of <see cref="GamepadButtons"/>.</param>
    /// <returns>The binding.</returns>
    /// <exception cref="ArgumentException"><paramref name="button"/> is null or empty.</exception>
    public static InputBinding GamepadButton(string button)
    {
        ArgumentException.ThrowIfNullOrEmpty(button);
        return new InputBinding { Kind = InputBindingKind.GamepadButton, Button = button };
    }

    /// <summary>
    /// Binds a D-pad direction. A single one is a <see cref="GamepadButton"/> binding named "DPadUp", "DPadDown", "DPadLeft"
    /// or "DPadRight" - the names the Host layer's gamepad adapter reports. A diagonal
    /// (<c>StickDirection.Up | StickDirection.Left</c>) is held while both of its directions are.
    /// </summary>
    /// <param name="direction">One direction, or two that are not opposite.</param>
    /// <returns>The binding.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="direction"/> is no direction or holds opposite ones.</exception>
    public static InputBinding DPad(StickDirection direction)
    {
        CheckDirection(direction);
        return direction switch
        {
            StickDirection.Up => GamepadButton(GamepadButtons.DPadUp),
            StickDirection.Down => GamepadButton(GamepadButtons.DPadDown),
            StickDirection.Left => GamepadButton(GamepadButtons.DPadLeft),
            StickDirection.Right => GamepadButton(GamepadButtons.DPadRight),
            _ => new InputBinding { Kind = InputBindingKind.DPadDiagonal, Direction = direction },
        };
    }

    /// <summary>
    /// Binds an analog stick pushed one way, read as a digital input on ANY connected gamepad: on past
    /// <see cref="InputActionMap.StickPressThreshold"/>, off again inside <see cref="InputActionMap.StickReleaseThreshold"/>,
    /// with the settle window <see cref="InputActionMap.StickSettleSeconds"/> after a release. A diagonal
    /// (<c>StickDirection.Up | StickDirection.Left</c>) is on while the stick is pushed both ways.
    /// </summary>
    /// <param name="stick">The stick.</param>
    /// <param name="direction">One direction, or two that are not opposite.</param>
    /// <returns>The binding.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="direction"/> is no direction or holds opposite ones.</exception>
    public static InputBinding StickPush(GamepadStick stick, StickDirection direction)
    {
        CheckDirection(direction);
        return new InputBinding { Kind = InputBindingKind.StickDirection, Stick = stick, Direction = direction };
    }

    /// <summary>Binds a button of the mouse. A finger on the screen does not count as one.</summary>
    /// <param name="button">The button, one only.</param>
    /// <returns>The binding.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="button"/> is not a single button.</exception>
    public static InputBinding MouseButton(Mouse.MouseButton button)
    {
        if (!Enum.IsDefined(button) || button == Input.Mouse.MouseButton.None)
            throw new ArgumentOutOfRangeException(nameof(button), button, "Use exactly one button of the mouse.");

        return new InputBinding { Kind = InputBindingKind.MouseButton, Mouse = button };
    }

    /// <summary>
    /// Binds a button on the screen (<see cref="InputActionMap.VirtualControls"/>) by its name. Unlike a
    /// <see cref="GamepadButton"/> binding it does not react to a real gamepad.
    /// </summary>
    /// <param name="name">The <see cref="Touch.VirtualButton.Name"/>.</param>
    /// <returns>The binding.</returns>
    /// <exception cref="ArgumentException"><paramref name="name"/> is null or empty.</exception>
    public static InputBinding VirtualButton(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        return new InputBinding { Kind = InputBindingKind.VirtualButton, Button = name };
    }

    /// <summary>
    /// Binds a tap anywhere on the screen that is not on one of the controls drawn there. The action is pressed and held for
    /// one step and released in the next.
    /// </summary>
    /// <returns>The binding.</returns>
    public static InputBinding Tap() => new() { Kind = InputBindingKind.Gesture, Gesture = GestureType.Tap };

    /// <summary>Binds a swipe in a direction. Like a <see cref="Tap"/>, it presses the action for one step.</summary>
    /// <param name="direction">The direction.</param>
    /// <returns>The binding.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="direction"/> is not a direction.</exception>
    public static InputBinding Swipe(SwipeDirection direction)
    {
        if (!Enum.IsDefined(direction))
            throw new ArgumentOutOfRangeException(nameof(direction), direction, "Use Up, Down, Left or Right.");

        return new InputBinding { Kind = InputBindingKind.Gesture, Gesture = GestureType.Swipe, SwipeDirection = direction };
    }

    /// <summary>The device kind this binding belongs to.</summary>
    public InputDeviceKind Device => Kind switch
    {
        InputBindingKind.Key or InputBindingKind.MouseButton => InputDeviceKind.KeyboardMouse,
        InputBindingKind.VirtualButton or InputBindingKind.Gesture => InputDeviceKind.Touch,
        _ => InputDeviceKind.Gamepad,
    };

    /// <summary>
    /// A short description for logs: "key Enter", "button A", "stick Left Up", "mouse Left", "touch bomb", "gesture Tap",
    /// "gesture Swipe Left".
    /// </summary>
    /// <returns>The description.</returns>
    public override string ToString() => Kind switch
    {
        InputBindingKind.Key => $"key {DisplayName ?? KeyCode.ToString(CultureInfo.InvariantCulture)}",
        InputBindingKind.GamepadButton => $"button {DisplayName ?? Button}",
        InputBindingKind.MouseButton => $"mouse {Mouse}",
        InputBindingKind.VirtualButton => $"touch {Button}",
        InputBindingKind.Gesture => SwipeDirection is { } swipe ? $"gesture Swipe {swipe}" : "gesture Tap",
        InputBindingKind.DPadDiagonal => $"dpad {StickDirectionNames.GetName(Direction)}",
        _ => $"stick {Stick} {StickDirectionNames.GetName(Direction)}",
    };

    /// <inheritdoc />
    public bool Equals(InputBinding other) =>
        Kind == other.Kind && KeyCode == other.KeyCode && string.Equals(Button, other.Button, StringComparison.Ordinal) &&
        Stick == other.Stick && Direction == other.Direction && Mouse == other.Mouse && Gesture == other.Gesture &&
        SwipeDirection == other.SwipeDirection;

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is InputBinding other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(Kind, KeyCode, Button, Stick, Direction, Mouse, SwipeDirection);

    /// <summary>Returns whether two bindings read the same input.</summary>
    /// <param name="left">The first binding.</param>
    /// <param name="right">The second binding.</param>
    /// <returns><see langword="true"/> if they are equal.</returns>
    public static bool operator ==(InputBinding left, InputBinding right) => left.Equals(right);

    /// <summary>Returns whether two bindings read different inputs.</summary>
    /// <param name="left">The first binding.</param>
    /// <param name="right">The second binding.</param>
    /// <returns><see langword="true"/> if they differ.</returns>
    public static bool operator !=(InputBinding left, InputBinding right) => !left.Equals(right);

    private static void CheckDirection(StickDirection direction)
    {
        if (!StickDirectionNames.IsUsable(direction))
        {
            throw new ArgumentOutOfRangeException(nameof(direction), direction,
                "Use one of Up, Down, Left or Right, or a diagonal of two that are not opposite.");
        }
    }
}
