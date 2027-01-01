namespace CodeBrix.GameEngine.CardsAndDice.Cards;

/// <summary>What a composed card shows, and how its texts are set. See <see cref="CardComposer"/>.</summary>
/// <param name="Title">The title at the top, on one or two lines; it shrinks to fit.</param>
/// <param name="Value">The number below the symbol, or <see langword="null"/> for none.</param>
public sealed record CardFace(string Title, long? Value = null)
{
    /// <summary>
    /// The SVG document of the symbol in the middle, drawn in the accent color, or <see langword="null"/> for none.
    /// <see cref="Assets.AssetCatalog.ReadSvg"/> gives that of a bundled symbol.
    /// </summary>
    public string? SymbolSvg { get; init; }
    /// <summary>The text at the bottom, wrapped in its box.</summary>
    public string Description { get; init; } = "";
    /// <summary>The color of the card: #rgb, #rgba, #rrggbb or #rrggbbaa.</summary>
    public string Background { get; init; } = "#182638";
    /// <summary>The color of the frame, the symbol and the texts: #rgb, #rgba, #rrggbb or #rrggbbaa.</summary>
    public string Accent { get; init; } = "#dfbb70";
    /// <summary>How the lines of the title sit. The default is centered.</summary>
    public CardTextAlign TitleAlign { get; init; } = CardTextAlign.Center;
    /// <summary>How the lines of the description sit. The default is centered.</summary>
    public CardTextAlign DescriptionAlign { get; init; } = CardTextAlign.Center;
    /// <summary>
    /// What happens when the description does not fit. The default is to shrink it to
    /// <see cref="CardComposer.DescriptionMinSize"/>.
    /// </summary>
    public TextOverflow DescriptionOverflow { get; init; } = TextOverflow.ShrinkTo(CardComposer.DescriptionMinSize);
    /// <summary>Whether a line may end between any two characters, for scripts written without spaces.</summary>
    public bool BreakAnywhere { get; init; }
}
