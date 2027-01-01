using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.GameEngine.Input.Touch;

/// <summary>
/// The colours and lines of the controls on the screen. Change it with "with":
/// <c>controls.Look = controls.Look with { Outline = GfxColors.Gold, FontKey = "menu" };</c>
/// </summary>
public sealed record VirtualControlsLook
{
    /// <summary>Gets the inside of a stick, and of a button that is not pressed.</summary>
    public GfxColor Base { get; init; } = new(0, 0, 0, 70);

    /// <summary>Gets the knob of a stick.</summary>
    public GfxColor Knob { get; init; } = new(255, 255, 255, 120);

    /// <summary>Gets the inside of a pressed button, and of the knob of a stick that is held.</summary>
    public GfxColor Pressed { get; init; } = new(255, 255, 255, 170);

    /// <summary>Gets the outlines.</summary>
    public GfxColor Outline { get; init; } = new(255, 255, 255, 170);

    /// <summary>Gets the labels.</summary>
    public GfxColor Label { get; init; } = new(255, 255, 255, 230);

    /// <summary>Gets the labels on pressed buttons.</summary>
    public GfxColor PressedLabel { get; init; } = new(0, 0, 0, 230);

    /// <summary>Gets the width of the outlines, as a share of the radius of a button; 0 for none.</summary>
    public float OutlineWidth { get; init; } = 0.05f;

    /// <summary>Gets how much of everything is seen, 0 to 1.</summary>
    public float Opacity { get; init; } = 1f;

    /// <summary>
    /// Gets the key of the font of the labels in <see cref="Rendering.Text.FontManager"/>. Without a font, or while it is
    /// not loaded, the buttons have no labels: fonts of the system are never used.
    /// </summary>
    public string? FontKey { get; init; }

    /// <summary>Gets the height of the letters, as a share of the radius of a button. Long labels are made smaller.</summary>
    public float LabelSize { get; init; } = 0.9f;
}
