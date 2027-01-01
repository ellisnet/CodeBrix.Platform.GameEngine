namespace CodeBrix.GameEngine.CardsAndDice.Cards;

/// <summary>One glyph of a text on a card, at its exact place.</summary>
/// <param name="GlyphId">The glyph in the typeface. Zero is its "missing character" sign.</param>
/// <param name="X">The origin of the glyph, to the right of the box's left edge.</param>
/// <param name="Y">The origin of the glyph, down from the box's top.</param>
/// <param name="Line">The index of its line.</param>
/// <param name="IsMissing">Whether it stands for a character the typeface does not have.</param>
public readonly record struct CardGlyph(ushort GlyphId, float X, float Y, int Line, bool IsMissing);
