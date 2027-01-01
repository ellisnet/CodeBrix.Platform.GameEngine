using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.GameEngine.CardsAndDice.Cards;

public static partial class CardComposer
{
    /// <summary>The width of a card, in the units of its SVG.</summary>
    public const float CardWidth = 250;
    /// <summary>The height of a card, in the units of its SVG.</summary>
    public const float CardHeight = 400;
    /// <summary>The size of the title of a <see cref="CardFace"/>.</summary>
    public const float TitleSize = 28;
    /// <summary>The smallest size the title of a <see cref="CardFace"/> shrinks to.</summary>
    public const float TitleMinSize = 12;
    /// <summary>The size of the number of a <see cref="CardFace"/>.</summary>
    public const float ValueSize = 48;
    /// <summary>The size of the description of a <see cref="CardFace"/>.</summary>
    public const float DescriptionSize = 12;
    /// <summary>The smallest size the description of a <see cref="CardFace"/> shrinks to by default.</summary>
    public const float DescriptionMinSize = 7;

    private const float ValueMinSize = 16;
    private static readonly XNamespace XLink = "http://www.w3.org/1999/xlink";

    /// <summary>The box of the title of a <see cref="CardFace"/>, for at most two lines.</summary>
    public static GfxRect TitleBox => GfxRect.Create(22, 24, 206, 52);
    /// <summary>The box of the symbol of a <see cref="CardFace"/>.</summary>
    public static GfxRect SymbolBox => GfxRect.Create(55, 108, 140, 140);
    /// <summary>The box of the number of a <see cref="CardFace"/>, for one line.</summary>
    public static GfxRect ValueBox => GfxRect.Create(22, 254, 206, 60);
    /// <summary>The box of the description of a <see cref="CardFace"/>.</summary>
    public static GfxRect DescriptionBox => GfxRect.Create(24, 318, 202, 62);

    /// <summary>
    /// Creates a card whose texts are measured and set in boxes, as outlines of the given typeface: aligned, shrunk
    /// or cut when they do not fit, with a report of what was cut and which characters the typeface does not have.
    /// </summary>
    /// <remarks>
    /// The title shrinks to <see cref="TitleMinSize"/> to fit two lines, and the number shrinks to fit one line. The
    /// description follows <see cref="CardFace.DescriptionOverflow"/>.
    /// </remarks>
    /// <param name="typeface">The typeface that writes the texts. It is only used during this call, and the caller keeps ownership.</param>
    /// <param name="face">What the card shows.</param>
    /// <returns>The card.</returns>
    /// <exception cref="ArgumentException">A color is not a CSS hex color, or the symbol is not an SVG document.</exception>
    public static ComposedCard Compose(GfxTypeface typeface, CardFace face)
    {
        ArgumentNullException.ThrowIfNull(typeface); ArgumentNullException.ThrowIfNull(face);
        ArgumentNullException.ThrowIfNull(face.Title, nameof(face)); ArgumentNullException.ThrowIfNull(face.Description, nameof(face));
        CheckColor(face.Background, nameof(face)); CheckColor(face.Accent, nameof(face));
        var symbol = face.SymbolSvg is { } text ? SymbolElement(text, face.Accent) : null;
        using var layout = new CardTextLayout(typeface);
        var title = ComposeText(layout, face.Title, Box(TitleBox, TitleSize, face.TitleAlign, 2, TextOverflow.ShrinkTo(TitleMinSize)));
        var value = face.Value is { } number
            ? ComposeText(layout, number.ToString(CultureInfo.InvariantCulture), Box(ValueBox, ValueSize, CardTextAlign.Center, 1, TextOverflow.ShrinkTo(ValueMinSize)))
            : null;
        var description = ComposeText(layout, face.Description, Box(DescriptionBox, DescriptionSize, face.DescriptionAlign, null, face.DescriptionOverflow));
        var root = new XElement(Svg + "svg", new XAttribute(XNamespace.Xmlns + "xlink", XLink.NamespaceName),
            new XAttribute("viewBox", "0 0 250 400"), new XAttribute("width", CardWidth), new XAttribute("height", CardHeight),
            new XElement(Svg + "rect", new XAttribute("x", 2), new XAttribute("y", 2), new XAttribute("width", 246), new XAttribute("height", 396), new XAttribute("rx", 16), new XAttribute("fill", face.Background), new XAttribute("stroke", face.Accent), new XAttribute("stroke-width", 3)),
            new XElement(Svg + "rect", new XAttribute("x", 13), new XAttribute("y", 13), new XAttribute("width", 224), new XAttribute("height", 374), new XAttribute("rx", 10), new XAttribute("fill", "none"), new XAttribute("stroke", face.Accent)),
            PathElement(title), symbol, PathElement(value), PathElement(description));
        return new(root.ToString(SaveOptions.DisableFormatting), title, value, description);

        CardTextBox Box(GfxRect bounds, float size, CardTextAlign align, int? maxLines, TextOverflow overflow) =>
            new(bounds.Left, bounds.Top, bounds.Width, size)
            {
                Height = bounds.Height, Align = align, MaxLines = maxLines, Overflow = overflow,
                BreakAnywhere = face.BreakAnywhere, Fill = face.Accent,
            };
        XElement? PathElement(TextSvg? set) => set is null || set.PathData.Length == 0 ? null
            : new XElement(Svg + "path", new XAttribute("d", set.PathData), new XAttribute("fill", face.Accent));
    }

    /// <summary>
    /// Writes a text into a box as outlines of the given typeface, for card artwork of the game's own: put
    /// <see cref="TextSvg.Element"/> into its SVG.
    /// </summary>
    /// <remarks>
    /// Lines break at a line break and after spaces (never at a no-break space), or between any two characters with
    /// <see cref="CardTextBox.BreakAnywhere"/>. Spaces at the end of a line do not count for its width and alignment.
    /// A word that is wider than the box is broken inside. There is no hyphenation and no justification, and text of
    /// both writing directions on one line is not reordered.
    /// </remarks>
    /// <param name="typeface">The typeface that writes the text. It is only used during this call, and the caller keeps ownership.</param>
    /// <param name="text">The text. It is measured with the kerning and the ligatures of the typeface.</param>
    /// <param name="box">The box.</param>
    /// <returns>The outlines, the lines, and what was cut or missing.</returns>
    /// <exception cref="ArgumentException">A number of the box is not usable, or its color is not a CSS hex color.</exception>
    public static TextSvg ComposeTextSvg(GfxTypeface typeface, string text, CardTextBox box)
    {
        ArgumentNullException.ThrowIfNull(typeface); ArgumentNullException.ThrowIfNull(text); ArgumentNullException.ThrowIfNull(box);
        using var layout = new CardTextLayout(typeface);
        return ComposeText(layout, text, box);
    }

    private static TextSvg ComposeText(CardTextLayout layout, string text, CardTextBox box)
    {
        if (!float.IsFinite(box.Left) || !float.IsFinite(box.Top) || !float.IsFinite(box.Width) || !float.IsFinite(box.Size) || box.Width <= 0 || box.Size <= 0)
            throw new ArgumentException("A text box needs a finite position and a positive width and size.", nameof(box));
        if (box.Height is { } height && (!float.IsFinite(height) || height < 0) || box.MaxLines < 0)
            throw new ArgumentException("The height and the number of lines of a text box must be zero or more.", nameof(box));
        if (!Enum.IsDefined(box.Align)) throw new ArgumentException("Unknown alignment.", nameof(box));
        CheckColor(box.Fill, nameof(box));
        var paragraph = box.Overflow.MinimumSize is { } min && float.IsFinite(min) && min > 0 && min < box.Size
            ? layout.Fit(text, min, box)
            : layout.Layout(text, box.Size, box);
        return new(layout.PathData(paragraph, box.Left, box.Top), box.Fill, paragraph);
    }

    private static void CheckColor(string color, string parameter)
    {
        ArgumentNullException.ThrowIfNull(color, parameter);
        if (color.Length is not (4 or 5 or 7 or 9) || color[0] != '#' || !color.Skip(1).All(char.IsAsciiHexDigit))
            throw new ArgumentException($"\"{color}\" is not a CSS hex color (#rgb, #rgba, #rrggbb or #rrggbbaa).", parameter);
    }

    // The symbol as a nested svg element in its box. Editor data (attributes of other namespaces) is left out.
    private static XElement SymbolElement(string text, string accent)
    {
        XElement root;
        try
        {
            using var reader = XmlReader.Create(new StringReader(text), new() { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null });
            root = XElement.Load(reader, LoadOptions.PreserveWhitespace);
        }
        catch (XmlException problem) { throw new ArgumentException("The symbol is not an SVG document.", "face", problem); }
        if (root.Name.LocalName != "svg") throw new ArgumentException($"The symbol is not an SVG document: its root is <{root.Name.LocalName}>.", "face");
        var symbol = Recolored(root, accent);
        var box = SymbolBox;
        symbol.SetAttributeValue("x", null); symbol.SetAttributeValue("y", null);
        symbol.SetAttributeValue("width", null); symbol.SetAttributeValue("height", null);
        symbol.Add(new XAttribute("x", box.Left), new XAttribute("y", box.Top), new XAttribute("width", box.Width), new XAttribute("height", box.Height));
        return symbol;
    }

    // Monochrome symbols take the accent color; an explicit "none" stays.
    private static XElement Recolored(XElement element, string accent) => new(Svg + element.Name.LocalName,
        element.Attributes()
            .Where(a => !a.IsNamespaceDeclaration && (a.Name.Namespace == XNamespace.None || a.Name.Namespace == XLink || a.Name.Namespace == XNamespace.Xml))
            .Select(a => new XAttribute(a.Name, a.Name.Namespace == XNamespace.None && a.Name.LocalName is "fill" or "stroke" && a.Value.Trim() != "none" ? accent : a.Value)),
        element.Nodes().Select(object? (n) => n switch { XElement e => Recolored(e, accent), XText t => t.Value, _ => null }));
}
