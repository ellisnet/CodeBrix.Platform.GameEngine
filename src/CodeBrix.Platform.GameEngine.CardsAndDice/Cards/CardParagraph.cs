using System.Collections.Generic;
using System.Text;

namespace CodeBrix.GameEngine.CardsAndDice.Cards;

/// <summary>A text laid out in its box. All positions count from the top left corner of the box, to the right and down.</summary>
public sealed class CardParagraph
{
    internal CardParagraph() { }

    /// <summary>The size of the text.</summary>
    public float Size { get; internal init; }
    /// <summary>The glyphs, line after line.</summary>
    public IReadOnlyList<CardGlyph> Glyphs { get; internal init; } = [];
    /// <summary>The lines.</summary>
    public IReadOnlyList<CardTextLine> Lines { get; internal init; } = [];
    /// <summary>How far the typeface reaches above a baseline.</summary>
    public float Ascent { get; internal init; }
    /// <summary>How far the typeface reaches below a baseline.</summary>
    public float Descent { get; internal init; }
    /// <summary>The distance from one baseline to the next.</summary>
    public float LineHeight { get; internal init; }
    /// <summary>The height from the top of the box to the end of the last line; zero without a line.</summary>
    public float Height { get; internal init; }
    /// <summary>The width of the widest line.</summary>
    public float ContentWidth { get; internal init; }
    /// <summary>Whether the limit of lines or of the height cut text off.</summary>
    public bool IsTruncated { get; internal init; }
    /// <summary>Whether the whole text fits: nothing cut, no word broken inside, and no line wider than the box.</summary>
    public bool Fits { get; internal init; }
    /// <summary>One past the last character that is shown.</summary>
    public int TextEnd { get; internal init; }
    /// <summary>The characters the typeface does not have, in the order of the text, each once.</summary>
    public IReadOnlyList<Rune> Missing { get; internal init; } = [];
}
