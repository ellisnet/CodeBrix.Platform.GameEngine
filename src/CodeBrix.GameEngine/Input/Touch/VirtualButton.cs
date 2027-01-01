using System;
using System.Numerics;

namespace CodeBrix.GameEngine.Input.Touch;

/// <summary>A button on the screen. It acts like a button of a gamepad.</summary>
public sealed class VirtualButton : VirtualControl
{
    // A finger that slid off is taken to be still on the button up to here, so that it does not flicker at the edge.
    private const float SlideReach = 1.3f;

    private bool _pressedSinceSample;
    private bool _wasPressed;

    /// <summary>Creates a button.</summary>
    /// <param name="button">
    /// The button of a gamepad it acts as, one of <see cref="Gamepad.GamepadButtons"/>: every action bound to that button
    /// reacts. Any other name works too, when an action is bound to it with
    /// <see cref="Actions.InputBinding.VirtualButton"/> or <see cref="Actions.InputBinding.GamepadButton"/>; no real
    /// gamepad has such a button.
    /// </param>
    /// <param name="label">The text on it, short plain text such as "A" or "Jump"; empty for none.</param>
    /// <param name="corner">The corner of the screen it belongs to.</param>
    /// <param name="offset">How far its middle is from the corner, inwards: a share of the shorter side of the screen.</param>
    /// <param name="radius">Its radius, a share of the same side.</param>
    public VirtualButton(string button, string label, ScreenCorner corner, Vector2 offset, float radius = 0.075f)
        : base(corner, offset, radius)
    {
        ArgumentException.ThrowIfNullOrEmpty(button);
        Button = button;
        Name = button;
        Label = label ?? string.Empty;
    }

    /// <summary>Gets the button of a gamepad it acts as.</summary>
    public string Button { get; }

    /// <summary>
    /// Gets the name an <see cref="Actions.InputBinding.VirtualButton"/> binding finds it by: that of <see cref="Button"/>,
    /// unless another one is given.
    /// </summary>
    public string Name { get; init; }

    /// <summary>Gets or sets the text on it.</summary>
    public string Label { get; set; }

    /// <summary>
    /// Gets or sets whether the button is let go when the finger slides off it, and pressed again when the finger comes
    /// back. At first <see langword="false"/>: it stays pressed until the finger is lifted, which forgives a thumb that
    /// wanders in the heat of the game.
    /// </summary>
    public bool ReleasesWhenLeft { get; set; }

    /// <summary>Gets whether the button is pressed.</summary>
    public bool IsPressed { get; private set; }

    internal override void Hold(int touchId, Vector2 position)
    {
        TouchId = touchId;
        Press();
    }

    internal override void Move(Vector2 position)
    {
        if (!ReleasesWhenLeft)
            return;

        float distance = Vector2.Distance(position, Center);
        if (IsPressed && distance > ScreenRadius * SlideReach)
            IsPressed = false;
        else if (!IsPressed && distance <= ScreenRadius)
            Press();
    }

    internal override void Release()
    {
        TouchId = null;
        IsPressed = false;
    }

    /// <summary>Lets go without a trace: a press nobody has read yet is forgotten too.</summary>
    internal void Forget() => _pressedSinceSample = false;

    /// <summary>
    /// Returns whether the button is pressed, or was for a moment since the last call. One that came up and went down again
    /// since then is up for this call and down for the next one, so that the second press counts.
    /// </summary>
    internal bool Sample()
    {
        bool isPressedAgain = _pressedSinceSample && _wasPressed;
        bool pressed = !isPressedAgain && (IsPressed || _pressedSinceSample);
        _pressedSinceSample = isPressedAgain;
        _wasPressed = pressed;
        return pressed;
    }

    private void Press()
    {
        IsPressed = true;
        _pressedSinceSample = true;
    }
}
