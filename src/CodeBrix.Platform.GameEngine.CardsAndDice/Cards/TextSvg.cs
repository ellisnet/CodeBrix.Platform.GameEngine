using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace CodeBrix.GameEngine.CardsAndDice.Cards;

/// <summary>A text written as SVG letter outlines, and what was cut or missing. See <see cref="CardComposer.ComposeTextSvg"/>.</summary>
public sealed class TextSvg
{
    internal TextSvg(string pathData, string fill, CardParagraph layout)
    {
        PathData = pathData; Layout = layout;
        Element = pathData.Length == 0 ? "" : $"<path d=\"{pathData}\" fill=\"{fill}\"/>";
    }

    /// <summary>The path data of all letters. Empty when no letter is visible.</summary>
    public string PathData { get; }
    /// <summary>One SVG path element with its color, to put into any SVG document. Empty when no letter is visible.</summary>
    public string Element { get; }
    /// <summary>The lines and glyphs, counted from the top left corner of the box.</summary>
    public CardParagraph Layout { get; }
    /// <summary>The size the text is written at; smaller than asked for when it was shrunk.</summary>
    public float Size => Layout.Size;
    /// <summary>Whether the text did not fit: a part is left out, or a word is broken inside.</summary>
    public bool IsCut => Layout.IsTruncated || Layout.Lines.Any(l => l.BrokenInsideWord);
    /// <summary>
    /// The characters the typeface does not have, each once. They are drawn as the typeface's "missing character" sign.
    /// </summary>
    public IReadOnlyList<Rune> Missing => Layout.Missing;
}
