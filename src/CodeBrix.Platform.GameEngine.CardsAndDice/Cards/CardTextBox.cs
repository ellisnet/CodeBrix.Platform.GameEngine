namespace CodeBrix.GameEngine.CardsAndDice.Cards;

/// <summary>
/// A box for a text on a card: its place and width in the units of the card's SVG, and how the text is set in it. See
/// <see cref="CardComposer.ComposeTextSvg"/>.
/// </summary>
/// <param name="Left">The left edge.</param>
/// <param name="Top">The top edge.</param>
/// <param name="Width">The width. No line is wider, except a single character that is wider than the box.</param>
/// <param name="Size">The size of the text; the largest one when it may shrink.</param>
public sealed record CardTextBox(float Left, float Top, float Width, float Size)
{
    /// <summary>The height; the last line ends above the bottom. <see langword="null"/> (the default) sets no limit.</summary>
    public float? Height { get; init; }
    /// <summary>How each line sits in the width. The default is centered.</summary>
    public CardTextAlign Align { get; init; } = CardTextAlign.Center;
    /// <summary>The largest number of lines. <see langword="null"/> (the default) sets no limit.</summary>
    public int? MaxLines { get; init; }
    /// <summary>What happens when the text does not fit. The default is to cut it.</summary>
    public TextOverflow Overflow { get; init; } = TextOverflow.Cut;
    /// <summary>Whether a line may end between any two characters, for scripts written without spaces.</summary>
    public bool BreakAnywhere { get; init; }
    /// <summary>The color of the letters: #rgb, #rgba, #rrggbb or #rrggbbaa. The default is black.</summary>
    public string Fill { get; init; } = "#000000";
}
