using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using CodeBrix.GameEngine.Assets;
using CodeBrix.GameEngine.Files;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.GameEngine.Drawing.Tilesheets; //CodeBrix (not from Gondwana)
/// <summary>One picture of a <see cref="TextureAtlas"/>.</summary>
/// <param name="Name">The name, usually that of the file the picture was made from, such as <c>beam0.png</c>.</param>
/// <param name="Area">Where the picture is in the image of the atlas.</param>
/// <param name="Trim">
/// If empty space was cut off round the picture: the whole picture as it was, in pixels from the corner of
/// <paramref name="Area"/>. X and Y are 0 or negative. <see langword="null"/> if nothing was cut off.
/// </param>
public sealed record SubTexture(string Name, Rectangle Area, Rectangle? Trim = null);

/// <summary>
/// An XML texture atlas: one image that holds many pictures, and a document that says where each of them is
/// (<c>&lt;TextureAtlas imagePath="..."&gt;</c> with a <c>&lt;SubTexture name=".." x=".." y=".." width=".." height=".."/&gt;</c>
/// for each picture).
/// </summary>
/// <remarks>
/// <see cref="RegisterTilesheet(string)"/> makes a tilesheet with one region for each picture. What is wrong with a
/// single picture does not stop the atlas: the picture is left out and <see cref="Warnings"/> says so.
/// </remarks>
public sealed record TextureAtlas
{
    /// <summary>Gets the name the document was read under; empty when it is unknown.</summary>
    public string DocumentPath { get; init; } = string.Empty;

    /// <summary>Gets the path of the image as the document writes it; empty when it names none.</summary>
    public string ImagePath { get; init; } = string.Empty;

    /// <summary>
    /// Gets the name to open the image by: <see cref="ImagePath"/> put together with the folder of the document, with
    /// forward slashes and without "." and "..".
    /// </summary>
    public string ImageFileName =>
        ImagePath.Length == 0 ? string.Empty : StreamOpener.NameIn(StreamOpener.FolderOf(DocumentPath), ImagePath);

    /// <summary>Gets the pictures, in the order of the document. No two have the same name.</summary>
    public IReadOnlyList<SubTexture> SubTextures { get; init; } = [];

    /// <summary>Gets the pictures that were left out because an earlier one has the same name.</summary>
    public IReadOnlyList<SubTexture> Repeated { get; init; } = [];

    /// <summary>Gets what was left out, and why.</summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];

    // Opens the image; null for GameFiles.
    internal Func<string, Stream>? OpenFile { get; init; }

    /// <summary>Reads an atlas. The image is opened only by <see cref="RegisterTilesheet(string)"/>.</summary>
    /// <param name="name">The name of the document, such as <c>images/ships.xml</c>.</param>
    /// <param name="openFile">
    /// Opens a file by its name: the document, and later the image. <see langword="null"/> for
    /// <see cref="GameFiles.OpenRead"/>. The engine disposes the streams.
    /// </param>
    /// <returns>The atlas.</returns>
    /// <exception cref="ArgumentException"><paramref name="name"/> is null or empty.</exception>
    /// <exception cref="FileNotFoundException">The document is not there.</exception>
    /// <exception cref="InvalidDataException">The document is not a texture atlas.</exception>
    public static TextureAtlas Read(string name, Func<string, Stream>? openFile = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        using var document = new StreamOpener(openFile ?? GameFiles.OpenRead).Open(name);
        return Read(document, name, openFile);
    }

    /// <summary>Reads an atlas from a stream. The image is opened only by <see cref="RegisterTilesheet(string)"/>.</summary>
    /// <param name="document">The document. The stream stays open.</param>
    /// <param name="documentPath">The name of the document: the image is named relative to it.</param>
    /// <param name="openFile">Opens the image by its name; <see langword="null"/> for <see cref="GameFiles.OpenRead"/>.</param>
    /// <returns>The atlas.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="document"/> is null.</exception>
    /// <exception cref="InvalidDataException">The document is not a texture atlas.</exception>
    public static TextureAtlas Read(Stream document, string documentPath = "", Func<string, Stream>? openFile = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        return Load(() => XmlTree.Read(document), documentPath) with { OpenFile = openFile };
    }

    /// <summary>Reads an atlas from its text.</summary>
    /// <param name="xml">The text of the document.</param>
    /// <param name="documentPath">The name of the document: the image is named relative to it.</param>
    /// <returns>The atlas.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="xml"/> is null.</exception>
    /// <exception cref="InvalidDataException">The text is not a texture atlas.</exception>
    public static TextureAtlas Parse(string xml, string documentPath = "")
    {
        ArgumentNullException.ThrowIfNull(xml);
        return Load(() => XmlTree.Parse(xml), documentPath);
    }

    /// <summary>Gives a picture by its name.</summary>
    /// <param name="name">The name; upper and lower case count.</param>
    /// <returns>The picture, or <see langword="null"/> when there is none.</returns>
    public SubTexture? Find(string name) => SubTextures.FirstOrDefault(picture => picture.Name == name);

    /// <summary>
    /// Opens the image and registers a tilesheet: the default region is the whole image, and each picture is a region
    /// of its own name with one frame. The draw lists know the pictures by the same two names.
    /// </summary>
    /// <param name="sheetName">The name of the tilesheet. A sheet of that name that is there already is replaced.</param>
    /// <returns>The tilesheet.</returns>
    /// <exception cref="ArgumentException"><paramref name="sheetName"/> is null or empty.</exception>
    /// <exception cref="InvalidOperationException">The document names no image.</exception>
    /// <exception cref="FileNotFoundException">The image is not there.</exception>
    /// <exception cref="InvalidDataException">The image cannot be decoded.</exception>
    /// <remarks>
    /// A picture that reaches beyond the image gets no region. The regions have the size that is in the image; where
    /// empty space was cut off, <see cref="SubTexture.Trim"/> says how much.
    /// </remarks>
    public Tilesheet RegisterTilesheet(string sheetName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sheetName);
        if (ImagePath.Length == 0)
            throw new InvalidOperationException($"{LabelOf(DocumentPath)} names no image; hand the image over as a bitmap.");

        using var stream = new StreamOpener(OpenFile ?? GameFiles.OpenRead).Open(ImageFileName);
        var image = GfxBitmap.Decode(stream)
            ?? throw new InvalidDataException($"{LabelOf(DocumentPath)} names the image '{ImagePath}', which could not be decoded.");
        return RegisterTilesheet(sheetName, image);
    }

    /// <summary>Registers a tilesheet as the other overload does, with an image that the game hands over.</summary>
    /// <param name="sheetName">The name of the tilesheet. A sheet of that name that is there already is replaced.</param>
    /// <param name="image">The image. It belongs to the tilesheet afterwards.</param>
    /// <returns>The tilesheet.</returns>
    /// <exception cref="ArgumentException"><paramref name="sheetName"/> is null or empty.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="image"/> is null.</exception>
    public Tilesheet RegisterTilesheet(string sheetName, GfxBitmap image)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sheetName);
        ArgumentNullException.ThrowIfNull(image);

        var whole = new Rectangle(0, 0, image.Width, image.Height);
        var sheet = TilesheetRegistry.Instance.LoadFromBitmap(sheetName, image);
        foreach (var picture in SubTextures)
        {
            // Region names take no notice of upper and lower case, and "default" is the whole image.
            if (IsInside(picture.Area, whole) && sheet.GetRegion(picture.Name) is null)
                sheet.AddRegion(picture.Name, picture.Area, picture.Area.Size);
        }

        return sheet;
    }

    /// <summary>Gives the pictures that reach beyond an image of a size and so get no region in a tilesheet.</summary>
    /// <param name="imageSize">The size of the image.</param>
    /// <returns>The pictures; empty when all are inside.</returns>
    public IReadOnlyList<SubTexture> OutsideOf(Size imageSize)
    {
        var whole = new Rectangle(Point.Empty, imageSize);
        return [.. SubTextures.Where(picture => !IsInside(picture.Area, whole))];
    }

    private static bool IsInside(Rectangle area, Rectangle whole) =>
        area.X >= 0 && area.Y >= 0
        && (long)area.X + area.Width <= whole.Width && (long)area.Y + area.Height <= whole.Height;

    private static TextureAtlas Load(Func<XElement> read, string? documentPath)
    {
        documentPath = (documentPath ?? string.Empty).Replace('\\', '/');
        XElement root;
        try
        {
            root = read();
        }
        catch (XmlException exception)
        {
            throw new InvalidDataException($"{LabelOf(documentPath)} is not valid XML: {exception.Message}", exception);
        }

        if (!root.Name.LocalName.Equals("TextureAtlas", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException(
                $"{LabelOf(documentPath)} is not a texture atlas: its root element is '{root.Name.LocalName}' rather than " +
                "'TextureAtlas'.");
        }

        var warnings = new List<string>();
        string imagePath = (string?)root.Attribute("imagePath") ?? string.Empty;
        if (imagePath.Length == 0)
            warnings.Add("The atlas names no image.");

        var pictures = new List<SubTexture>();
        var repeated = new List<SubTexture>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        int index = -1;
        foreach (var element in root.Elements()
            .Where(element => element.Name.LocalName.Equals("SubTexture", StringComparison.OrdinalIgnoreCase)))
        {
            index++;
            string name = ((string?)element.Attribute("name") ?? string.Empty).Trim();
            if (name.Length == 0)
                warnings.Add($"The picture {index} has no name and was left out.");
            else if (Whole(element, "x") is not { } x || Whole(element, "y") is not { } y
                || Whole(element, "width") is not { } width || Whole(element, "height") is not { } height)
                warnings.Add($"The picture '{name}' lacks a whole number for x, y, width or height and was left out.");
            else if (width <= 0 || height <= 0)
                warnings.Add($"The picture '{name}' has a size of {width} x {height} and was left out.");
            else
                (names.Add(name) ? pictures : repeated).Add(
                    new SubTexture(name, new Rectangle(x, y, width, height), TrimOf(element)));

            if (name.Length > 0 && (string?)element.Attribute("rotated") == "true")
                warnings.Add($"The picture '{name}' lies turned in the image, which is not read; it will be shown turned.");
        }

        foreach (var picture in repeated)
            warnings.Add($"The picture '{picture.Name}' appears more than once; the first one is used.");

        return new TextureAtlas
        {
            DocumentPath = documentPath,
            ImagePath = imagePath,
            SubTextures = pictures,
            Repeated = repeated,
            Warnings = warnings,
        };
    }

    private static Rectangle? TrimOf(XElement element) =>
        Whole(element, "frameX") is { } x && Whole(element, "frameY") is { } y
        && Whole(element, "frameWidth") is { } width && Whole(element, "frameHeight") is { } height
            ? new Rectangle(x, y, width, height)
            : null;

    private static int? Whole(XElement element, string name) =>
        int.TryParse((string?)element.Attribute(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
            ? value
            : null;

    private static string LabelOf(string documentPath) =>
        documentPath.Length == 0 ? "The texture atlas" : $"The texture atlas '{documentPath}'";
}
