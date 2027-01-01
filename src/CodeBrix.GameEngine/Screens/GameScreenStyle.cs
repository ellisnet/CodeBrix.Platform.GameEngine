using System.Drawing;

namespace CodeBrix.GameEngine.Screens;

/// <summary>The looks of the screens. All sizes are in the units of the page.</summary>
public sealed class GameScreenStyle
{
    /// <summary>Gets or sets the font as the page names it; <see langword="null"/> for the font of the page.</summary>
    public string? FontFamily { get; set; }

    /// <summary>
    /// Gets or sets whether the title and the line under it are in the middle. The default is
    /// <see langword="false"/>; the title of a screen at the bottom is always in the middle.
    /// </summary>
    public bool CentersTitle { get; set; }

    /// <summary>Gets or sets the colour behind the texts.</summary>
    public Color Background { get; set; } = Color.FromArgb(0xE6, 0x0A, 0x10, 0x1C);

    /// <summary>Gets or sets the colour of the line around the screen.</summary>
    public Color Border { get; set; } = Color.FromArgb(0x60, 0xFF, 0xB4, 0x5A);

    /// <summary>Gets or sets the colour that lies over the whole game while a screen is open. The default is none.</summary>
    public Color Shade { get; set; } = Color.Transparent;

    /// <summary>Gets or sets the colour of the texts.</summary>
    public Color Text { get; set; } = Color.FromArgb(0xFF, 0xF4, 0xEC, 0xDD);

    /// <summary>Gets or sets the colour of the title and the headings.</summary>
    public Color Heading { get; set; } = Color.FromArgb(0xFF, 0xFF, 0xB4, 0x5A);

    /// <summary>Gets or sets the colour of the buttons.</summary>
    public Color Button { get; set; } = Color.FromArgb(0xFF, 0xC2, 0x62, 0x1C);

    /// <summary>Gets or sets the colour of the buttons with <see cref="GameScreenButton.IsSecondary"/>.</summary>
    public Color SecondaryButton { get; set; } = Color.FromArgb(0xFF, 0x39, 0x46, 0x5C);

    /// <summary>Gets or sets the colour of a button under the pointer.</summary>
    public Color PointedButton { get; set; } = Color.FromArgb(0xFF, 0xE0, 0x7A, 0x2C);

    /// <summary>Gets or sets the colour of a button while it is pressed.</summary>
    public Color PressedButton { get; set; } = Color.FromArgb(0xFF, 0x9A, 0x4A, 0x12);

    /// <summary>Gets or sets the colour of the text on the buttons.</summary>
    public Color ButtonText { get; set; } = Color.White;

    /// <summary>Gets or sets the colour of the line around the selected button. It is there when a screen has several.</summary>
    public Color Selection { get; set; } = Color.FromArgb(0xFF, 0xFF, 0xF4, 0xE0);

    /// <summary>Gets or sets the size of the title.</summary>
    public double TitleSize { get; set; } = 34;

    /// <summary>Gets or sets the size of the headings.</summary>
    public double HeadingSize { get; set; } = 19;

    /// <summary>Gets or sets the size of the texts.</summary>
    public double TextSize { get; set; } = 16;

    /// <summary>Gets or sets the size of the line below the title, of texts in the middle, and of the buttons.</summary>
    public double LargeTextSize { get; set; } = 18;

    /// <summary>Gets or sets the radius of the corners of the screen.</summary>
    public double CornerRadius { get; set; } = 16;

    /// <summary>Gets or sets the radius of the corners of the buttons.</summary>
    public double ButtonCornerRadius { get; set; } = 4;
}
