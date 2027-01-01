using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using CodeBrix.GameEngine.Files;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.GameEngine.Assets.Tiled; //CodeBrix (not from Gondwana)
/// <summary>Reads XML documents and their attributes, with an error that names the document and the attribute.</summary>
internal sealed class TiledXml
{
    private TiledXml(XElement root, string label, string documentPath)
    {
        Root = root;
        Label = label;
        DocumentPath = documentPath;
    }

    /// <summary>Gets the root element.</summary>
    public XElement Root { get; }

    /// <summary>Gets what the document is called in a message.</summary>
    public string Label { get; }

    /// <summary>Gets the name of the document.</summary>
    public string DocumentPath { get; }

    /// <summary>Reads a document from its text.</summary>
    /// <param name="xml">The text.</param>
    /// <param name="rootName">The name of the root element: map or tileset.</param>
    /// <param name="documentPath">The name of the document.</param>
    /// <returns>The document.</returns>
    public static TiledXml Parse(string? xml, string rootName, string? documentPath)
    {
        if (string.IsNullOrWhiteSpace(xml))
            throw new TiledMapException($"{LabelOf(rootName, documentPath)} is empty.", documentPath);

        return Load(() => XmlTree.Parse(xml), rootName, documentPath);
    }

    /// <summary>Reads a document from a stream, which stays open.</summary>
    /// <param name="document">The stream.</param>
    /// <param name="rootName">The name of the root element: map or tileset.</param>
    /// <param name="documentPath">The name of the document.</param>
    /// <returns>The document.</returns>
    public static TiledXml Read(Stream document, string rootName, string? documentPath)
    {
        ArgumentNullException.ThrowIfNull(document);
        return Load(() => XmlTree.Read(document), rootName, documentPath);
    }

    /// <summary>Opens a file that a document names.</summary>
    /// <param name="files">The files.</param>
    /// <param name="name">The name of the file.</param>
    /// <param name="what">What it is, for a message.</param>
    /// <param name="documentPath">The document that names it.</param>
    /// <returns>The stream.</returns>
    public static Stream Open(StreamOpener files, string name, string what, string documentPath)
    {
        try
        {
            if (name.Length == 0)
                throw new ArgumentException("The name is empty.");
            return files.Open(name);
        }
        catch (ArgumentException exception)
        {
            throw new TiledMapException(
                $"{LabelOf("map", documentPath)} names {what}, which cannot be opened as \"{name}\": {exception.Message}",
                documentPath,
                exception);
        }
    }

    /// <summary>Makes an error that names the document.</summary>
    /// <param name="message">What is wrong, as the rest of a sentence that begins with the document.</param>
    /// <param name="inner">What caused it.</param>
    /// <returns>The error.</returns>
    public TiledMapException Error(string message, Exception? inner = null) => new($"{Label} {message}", DocumentPath, inner);

    /// <summary>Gives the first child element of a name.</summary>
    /// <param name="element">The element.</param>
    /// <param name="name">The name.</param>
    /// <returns>The child, or null.</returns>
    public static XElement? Child(XElement element, string name) =>
        element.Elements().FirstOrDefault(child => child.Name.LocalName == name);

    /// <summary>Gives a text attribute.</summary>
    /// <param name="element">The element.</param>
    /// <param name="name">The name.</param>
    /// <returns>The text, or null.</returns>
    public static string? Text(XElement element, string name) => (string?)element.Attribute(name);

    /// <summary>Gives a switch; anything but 1, 0, true and false counts as not written.</summary>
    /// <param name="element">The element.</param>
    /// <param name="name">The name.</param>
    /// <param name="otherwise">The value when it is not written.</param>
    /// <returns>The switch.</returns>
    public static bool Flag(XElement element, string name, bool otherwise) => Text(element, name)?.Trim() switch
    {
        "1" or "true" => true,
        "0" or "false" => false,
        _ => otherwise,
    };

    /// <summary>Gives a whole number.</summary>
    /// <param name="element">The element.</param>
    /// <param name="name">The name.</param>
    /// <returns>The number, or null.</returns>
    public int? Int(XElement element, string name)
    {
        if (Text(element, name) is not { } text)
            return null;
        return int.TryParse(text.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int value)
            ? value
            : throw Error($"has {name}=\"{text}\" at <{element.Name.LocalName}>, which is not a whole number.");
    }

    /// <summary>Gives a whole number that is not negative.</summary>
    /// <param name="element">The element.</param>
    /// <param name="name">The name.</param>
    /// <returns>The number, or null.</returns>
    public int? Count(XElement element, string name) => Int(element, name) is not { } value
        ? null
        : value >= 0
            ? value
            : throw Error($"has {name}=\"{value}\" at <{element.Name.LocalName}>, which is not a whole number of 0 or more.");

    /// <summary>Gives a whole number that must be there and be 1 or more.</summary>
    /// <param name="element">The element.</param>
    /// <param name="name">The name.</param>
    /// <returns>The number.</returns>
    public int Size(XElement element, string name) => Count(element, name) switch
    {
        null => throw Error($"has no {name} at <{element.Name.LocalName}>."),
        0 => throw Error($"has {name}=\"0\" at <{element.Name.LocalName}>; it must be at least 1."),
        { } value => value,
    };

    /// <summary>Gives the number of a tile with its flips.</summary>
    /// <param name="element">The element.</param>
    /// <param name="name">The name.</param>
    /// <returns>The number; 0 when it is not written.</returns>
    public uint Gid(XElement element, string name)
    {
        if (Text(element, name) is not { } text)
            return 0;
        return uint.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out uint value)
            ? value
            : throw Error($"has {name}=\"{text}\" at <{element.Name.LocalName}>, which is not a global tile id.");
    }

    /// <summary>Gives a number.</summary>
    /// <param name="element">The element.</param>
    /// <param name="name">The name.</param>
    /// <param name="otherwise">The value when it is not written.</param>
    /// <returns>The number.</returns>
    public float Number(XElement element, string name, float otherwise)
    {
        if (Text(element, name) is not { } text)
            return otherwise;
        return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) && float.IsFinite(value)
            ? value
            : throw Error($"has {name}=\"{text}\" at <{element.Name.LocalName}>, which is not a number.");
    }

    /// <summary>Gives a colour.</summary>
    /// <param name="element">The element.</param>
    /// <param name="name">The name.</param>
    /// <returns>The colour, or null.</returns>
    public GfxColor? Color(XElement element, string name)
    {
        if (Text(element, name) is not { } text)
            return null;
        return TiledProperties.TryReadColor(text, out var color)
            ? color
            : throw Error($"has {name}=\"{text}\" at <{element.Name.LocalName}>, which is not a colour (#RRGGBB or #AARRGGBB).");
    }

    private static TiledXml Load(Func<XElement> read, string rootName, string? documentPath)
    {
        string label = LabelOf(rootName, documentPath);
        XElement root;
        try
        {
            root = read();
        }
        catch (XmlException exception)
        {
            throw new TiledMapException($"{label} is not valid XML: {exception.Message}", documentPath, exception);
        }

        if (root.Name.LocalName != rootName)
        {
            throw new TiledMapException(
                $"{label} is not a Tiled document: its root element is '{root.Name.LocalName}' rather than '{rootName}'.",
                documentPath);
        }

        return new TiledXml(root, label, documentPath ?? string.Empty);
    }

    private static string LabelOf(string rootName, string? documentPath)
    {
        string what = rootName == "map" ? "Tiled map" : "Tiled tile set";
        return string.IsNullOrEmpty(documentPath) ? $"The {what}" : $"{what} '{documentPath}'";
    }
}
