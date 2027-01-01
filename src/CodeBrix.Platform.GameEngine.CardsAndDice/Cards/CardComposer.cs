using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using CodeBrix.Platform.GameEngine.CardsAndDice.Assets;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.Platform.GameEngine.CardsAndDice.Cards;

/// <summary>Composes self-contained SVG card faces using embedded glyphs and customizable colors.</summary>
public static class CardComposer
{
    /// <summary>Creates a card with title, central symbol, description and value badge. Text is XML-escaped.</summary>
    /// <remarks>
    /// The texts are SVG text elements in the "sans-serif" font of the computer that draws the card: the card
    /// looks different from computer to computer, and searching that font takes time for every card. The overload
    /// that takes a typeface has neither disadvantage.
    /// </remarks>
    public static string Compose(string title, string symbolKey, int value, string description = "",
        string background = "#182638", string accent = "#dfbb70")
    {
        return Build(title, symbolKey, value, description, background, accent, (text, x, y, size) => new XElement(Svg + "text",
            new XAttribute("x", x), new XAttribute("y", y), new XAttribute("text-anchor", "middle"), new XAttribute("font-family", "sans-serif"),
            new XAttribute("font-size", size), new XAttribute("fill", accent), text));
    }
    /// <summary>
    /// Creates the same card with its texts as outlines of the given typeface. The SVG names no font, so none is
    /// searched when the card is drawn, and the card looks the same on every computer.
    /// </summary>
    /// <param name="typeface">
    /// The typeface that writes the texts, for example one loaded from a font file the game ships. It is only used
    /// during this call, and the caller keeps ownership. A character the typeface does not have is drawn as the
    /// typeface's own "missing character" sign; no other font is searched for it.
    /// </param>
    /// <param name="title">The title at the top of the card.</param>
    /// <param name="symbolKey">The <see cref="AssetCatalog"/> key of the symbol in the middle.</param>
    /// <param name="value">The number below the symbol.</param>
    /// <param name="description">The text at the bottom, wrapped to at most three lines.</param>
    /// <param name="background">The color of the card, as a CSS hex color.</param>
    /// <param name="accent">The color of the frame, the symbol and the texts, as a CSS hex color.</param>
    /// <returns>The SVG text of the card.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the typeface, the title or the description is null.</exception>
    /// <exception cref="ArgumentException">Thrown when a color is not a valid CSS hex color.</exception>
    public static string Compose(GfxTypeface typeface, string title, string symbolKey, int value, string description = "",
        string background = "#182638", string accent = "#dfbb70")
    {
        ArgumentNullException.ThrowIfNull(typeface);
        return Build(title, symbolKey, value, description, background, accent, (text, x, y, size) => Outline(typeface, text, x, y, size, accent));
    }

    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    // A text as one path, centered on x with its baseline on y; null (nothing) when it has no visible glyph.
    private static XElement? Outline(GfxTypeface typeface, string text, int x, int y, int size, string fill)
    {
        // The outlines are scaled with the card, so nothing may be fitted to the pixels of this size.
        using var font = new GfxFont(typeface, size) { Hinting = GfxFontHinting.None, Subpixel = true, LinearMetrics = true };
        using var path = font.GetTextPath(text, new GfxPoint(x - font.MeasureText(text) / 2, y));
        return path is null || path.IsEmpty ? null : new XElement(Svg + "path", new XAttribute("d", path.ToSvgPathData()), new XAttribute("fill", fill));
    }

    private static string Build(string title, string symbolKey, int value, string description, string background, string accent,
        Func<string, int, int, int, XElement?> text)
    {
        ArgumentNullException.ThrowIfNull(title); ArgumentNullException.ThrowIfNull(description);
        if (!GfxColor.TryParse(background, out _) || !GfxColor.TryParse(accent, out _))
            throw new ArgumentException("Colors must be valid CSS hex colors.");
        var symbol = XElement.Parse(AssetCatalog.ReadSvg(symbolKey));
        symbol.SetAttributeValue("x", 55); symbol.SetAttributeValue("y", 115);
        symbol.SetAttributeValue("width", 140); symbol.SetAttributeValue("height", 140);
        // Monochrome glyphs take the card's accent while preserving explicit 'none'.
        foreach (var e in symbol.DescendantsAndSelf())
            foreach (var attr in e.Attributes().Where(a => a.Name.LocalName is "fill" or "stroke").ToArray())
                if (attr.Value != "none") attr.Value = accent;
        var root = new XElement(Svg + "svg", new XAttribute("viewBox", "0 0 250 400"), new XAttribute("width", 250), new XAttribute("height", 400),
            new XElement(Svg + "rect", new XAttribute("x", 2), new XAttribute("y", 2), new XAttribute("width", 246), new XAttribute("height", 396), new XAttribute("rx", 16), new XAttribute("fill", background), new XAttribute("stroke", accent), new XAttribute("stroke-width", 3)),
            new XElement(Svg + "rect", new XAttribute("x", 13), new XAttribute("y", 13), new XAttribute("width", 224), new XAttribute("height", 374), new XAttribute("rx", 10), new XAttribute("fill", "none"), new XAttribute("stroke", accent)),
            text(title, 125, 57, 28), symbol, text(value.ToString(CultureInfo.InvariantCulture), 125, 310, 48));
        int line = 0;
        foreach (var part in Wrap(description, 25).Take(3)) root.Add(text(part, 125, 339 + line++ * 17, 12));
        return root.ToString(SaveOptions.DisableFormatting);
    }
    private static IEnumerable<string> Wrap(string text, int length)
    {
        string line = "";
        foreach (string word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        { if (line.Length + word.Length + 1 > length && line.Length > 0) { yield return line; line = ""; } line += (line.Length == 0 ? "" : " ") + word; }
        if (line.Length > 0) yield return line;
    }
}
