namespace CodeBrix.GameEngine.CardsAndDice.Cards;

/// <summary>What happens when a text does not fit its box: <see cref="Cut"/> (the default) or <see cref="ShrinkTo"/>.</summary>
public readonly record struct TextOverflow
{
    private TextOverflow(float minimumSize) => MinimumSize = minimumSize;

    /// <summary>Keeps the size and cuts what does not fit. <see cref="TextSvg.IsCut"/> tells it.</summary>
    public static TextOverflow Cut => default;
    /// <summary>The smallest size the text may shrink to, or <see langword="null"/> when it is cut at its full size.</summary>
    public float? MinimumSize { get; }

    /// <summary>
    /// Shrinks the text, in steps of 1/64, until all of it fits. When it does not fit at the smallest size either, it
    /// is written at that size and cut; <see cref="TextSvg.IsCut"/> tells it. A smallest size that is not above zero
    /// and below the size of the box means no shrinking.
    /// </summary>
    /// <param name="minimumSize">The smallest size.</param>
    public static TextOverflow ShrinkTo(float minimumSize) => new(minimumSize);
}
