using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace CodeBrix.GameEngine.CardsAndDice.Cards;

/// <summary>A composed card: its SVG document, and how each text was set.</summary>
public sealed class ComposedCard
{
    internal ComposedCard(string svg, TextSvg title, TextSvg? value, TextSvg description)
    {
        Svg = svg; Title = title; Value = value; Description = description;
        Missing = title.Missing.Concat(value?.Missing ?? []).Concat(description.Missing).Distinct().ToArray();
    }

    /// <summary>The SVG document, for example for <see cref="Table.CardsAndDiceTable.RegisterSvg(string, string)"/>. All texts are outlines.</summary>
    public string Svg { get; }
    /// <summary>The title.</summary>
    public TextSvg Title { get; }
    /// <summary>The number, or <see langword="null"/> without one.</summary>
    public TextSvg? Value { get; }
    /// <summary>The description.</summary>
    public TextSvg Description { get; }
    /// <summary>The characters the typeface does not have, over all texts of the card, each once.</summary>
    public IReadOnlyList<Rune> Missing { get; }
    /// <summary>Whether the description did not fit and was cut.</summary>
    public bool IsDescriptionCut => Description.IsCut;
}
