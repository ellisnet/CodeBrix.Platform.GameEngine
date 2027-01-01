using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using CodeBrix.GameEngine.Assets.Providers;
using CodeBrix.GameEngine.Files;

namespace CodeBrix.GameEngine.Assets.Tiled; //CodeBrix (not from Gondwana)
/// <summary>Reads the documents of the Tiled editor into <see cref="TiledMap"/> and <see cref="TiledTileset"/>.</summary>
/// <remarks>
/// Layer groups and properties can stand in each other; <see cref="XmlTree.MaxDepth"/> keeps that within what the
/// stack holds.
/// </remarks>
internal static class TiledMapReader
{
    /// <summary>Reads a map. Tile sets in files of their own are only listed.</summary>
    /// <param name="document">The document.</param>
    /// <param name="documentPath">Its name.</param>
    /// <returns>The map.</returns>
    public static TiledMap ReadMap(TiledXml document, string? documentPath)
    {
        documentPath = (documentPath ?? string.Empty).Replace('\\', '/');
        var root = document.Root;
        var warnings = new TiledWarnings([]);
        bool infinite = TiledXml.Flag(root, "infinite", false);

        var sets = new List<TiledTileset>();
        foreach (var element in root.Elements().Where(element => element.Name.LocalName == "tileset"))
            sets.Add(ReadTilesetOfMap(document, element, documentPath));

        var layers = new Layers();
        ReadLayers(
            document, root, infinite, LayerContext.Root, layers, new TiledLayerData(document, warnings), warnings, documentPath);

        return new TiledMap
        {
            DocumentPath = documentPath,
            Version = TiledXml.Text(root, "version"),
            TiledVersion = TiledXml.Text(root, "tiledversion"),
            Orientation = ReadOrientation(document, root),
            RenderOrder = ReadRenderOrder(root, warnings),
            Width = infinite ? document.Count(root, "width") ?? 0 : document.Size(root, "width"),
            Height = infinite ? document.Count(root, "height") ?? 0 : document.Size(root, "height"),
            TileWidth = document.Size(root, "tilewidth"),
            TileHeight = document.Size(root, "tileheight"),
            HexSideLength = document.Count(root, "hexsidelength"),
            StaggerAxis = TiledXml.Text(root, "staggeraxis") == "x" ? TiledStaggerAxis.X : TiledStaggerAxis.Y,
            StaggerIndex = TiledXml.Text(root, "staggerindex") == "even" ? TiledStaggerIndex.Even : TiledStaggerIndex.Odd,
            Infinite = infinite,
            BackgroundColor = document.Color(root, "backgroundcolor"),
            Properties = ReadProperties(document, root),
            Tilesets = sets,
            TileLayers = layers.Tiles,
            ObjectGroups = layers.Objects,
            ImageLayers = layers.Images,
            Warnings = warnings.All,
        };
    }

    /// <summary>Reads a tile set from a document of its own.</summary>
    /// <param name="document">The document.</param>
    /// <param name="documentPath">Its name.</param>
    /// <param name="firstGid">The number of its first tile in the map.</param>
    /// <param name="source">How the map names it.</param>
    /// <returns>The tile set.</returns>
    public static TiledTileset ReadTileset(TiledXml document, string? documentPath, int firstGid, string? source)
    {
        documentPath = (documentPath ?? string.Empty).Replace('\\', '/');
        var set = ReadTileset(document, document.Root, documentPath);
        return set with
        {
            FirstGid = firstGid,
            Source = source,
            Name = set.Name.Length > 0 ? set.Name : StemOf(documentPath),
        };
    }

    private static TiledTileset ReadTilesetOfMap(TiledXml document, XElement element, string documentPath)
    {
        int firstGid = document.Size(element, "firstgid");
        if (TiledXml.Text(element, "source") is not { } source || string.IsNullOrWhiteSpace(source))
            return ReadTileset(document, element, documentPath) with { FirstGid = firstGid };

        string file = StreamOpener.NameIn(StreamOpener.FolderOf(documentPath), source);
        return new TiledTileset { FirstGid = firstGid, Source = source, DocumentPath = file, Name = StemOf(file), IsRead = false };
    }

    private static TiledTileset ReadTileset(TiledXml document, XElement element, string documentPath)
    {
        int tileWidth = document.Size(element, "tilewidth");
        int tileHeight = document.Size(element, "tileheight");
        int spacing = document.Count(element, "spacing") ?? 0;
        int margin = document.Count(element, "margin") ?? 0;
        int declaredColumns = document.Count(element, "columns") ?? 0;
        int columns = declaredColumns;
        int tileCount = document.Count(element, "tilecount") ?? 0;
        var image = ReadImage(document, TiledXml.Child(element, "image"), documentPath);

        if (image is { Width: > 0, Height: > 0 })
        {
            if (columns == 0)
                columns = Fit(image.Width, tileWidth);
            if (tileCount == 0)
                tileCount = (int)Math.Min((long)columns * Fit(image.Height, tileHeight), int.MaxValue);
        }

        var tiles = element.Elements()
            .Where(child => child.Name.LocalName == "tile")
            .Select(child => ReadTile(document, child, documentPath))
            .ToList();
        if (image is null && tileCount == 0 && tiles.Count > 0)
            tileCount = (int)Math.Min(tiles.Max(tile => tile.Id) + 1L, int.MaxValue);

        var offset = TiledXml.Child(element, "tileoffset");
        return new TiledTileset
        {
            DocumentPath = documentPath,
            Name = TiledXml.Text(element, "name") ?? string.Empty,
            TileWidth = tileWidth,
            TileHeight = tileHeight,
            Spacing = spacing,
            Margin = margin,
            TileCount = tileCount,
            Columns = columns,
            DeclaredColumns = declaredColumns,
            TileOffset = offset is null
                ? Point.Empty
                : new Point(document.Int(offset, "x") ?? 0, document.Int(offset, "y") ?? 0),
            ObjectAlignment = TiledXml.Text(element, "objectalignment"),
            Image = image,
            Tiles = tiles,
            Properties = ReadProperties(document, element),
        };

        int Fit(int size, int tile) =>
            (int)Math.Max(0, ((long)size + spacing - (2L * margin)) / ((long)tile + spacing));
    }

    private static TiledTile ReadTile(TiledXml document, XElement element, string documentPath)
    {
        int id = document.Count(element, "id") ?? throw document.Error("has a <tile> without an id.");
        var animation = TiledXml.Child(element, "animation");
        var collision = TiledXml.Child(element, "objectgroup");
        float probability = document.Number(element, "probability", float.NaN);

        return new TiledTile
        {
            Id = id,
            Type = TiledXml.Text(element, "type") ?? TiledXml.Text(element, "class"),
            Probability = float.IsNaN(probability) ? null : probability,
            Image = ReadImage(document, TiledXml.Child(element, "image"), documentPath),
            Animation = animation is null ? [] : [.. animation.Elements()
                .Where(frame => frame.Name.LocalName == "frame")
                .Select(frame => new TiledFrame(
                    document.Count(frame, "tileid") ?? throw document.Error($"has a picture of the animated tile {id} without a tileid."),
                    (document.Count(frame, "duration") ?? 0) / 1000d))],
            Collision = collision is null ? null : ReadObjectGroup(document, collision, LayerContext.Root, 0, new TiledWarnings([])),
            Properties = ReadProperties(document, element),
        };
    }

    private static TiledImage? ReadImage(TiledXml document, XElement? element, string documentPath)
    {
        if (element is null)
            return null;

        string source = TiledXml.Text(element, "source") ?? string.Empty;
        return new TiledImage
        {
            Source = source,
            FileName = source.Length == 0 ? string.Empty : StreamOpener.NameIn(StreamOpener.FolderOf(documentPath), source),
            Width = document.Count(element, "width") ?? 0,
            Height = document.Count(element, "height") ?? 0,
            TransparentColor = document.Color(element, "trans"),
        };
    }

    private static void ReadLayers(
        TiledXml document,
        XElement parent,
        bool infinite,
        LayerContext context,
        Layers layers,
        TiledLayerData data,
        TiledWarnings warnings,
        string documentPath)
    {
        foreach (var element in parent.Elements())
        {
            switch (element.Name.LocalName)
            {
                case "layer":
                    string name = TiledXml.Text(element, "name") ?? string.Empty;
                    var tiles = context.Within(document, element, null);
                    layers.Tiles.Add(data.Read(element, name, infinite) with
                    {
                        Id = document.Count(element, "id") ?? 0,
                        Name = name,
                        DocumentIndex = layers.Count,
                        GroupPath = context.Path,
                        Visible = tiles.Visible,
                        Opacity = Math.Clamp(tiles.Opacity, 0f, 1f),
                        OffsetX = tiles.OffsetX,
                        OffsetY = tiles.OffsetY,
                        ParallaxX = tiles.ParallaxX,
                        ParallaxY = tiles.ParallaxY,
                        TintColor = document.Color(element, "tintcolor"),
                        Properties = ReadProperties(document, element),
                    });
                    break;

                case "objectgroup":
                    layers.Objects.Add(ReadObjectGroup(document, element, context, layers.Count, warnings));
                    break;

                case "imagelayer":
                    var picture = ReadImageLayer(document, element, context, layers.Count, documentPath);
                    layers.Images.Add(picture);
                    warnings.Add(
                        $"Image layer '{picture.Name}' is listed but cannot be imported: the engine has no " +
                        "per-layer background image.");
                    break;

                case "group":
                    ReadLayers(
                        document,
                        element,
                        infinite,
                        context.Within(document, element, TiledXml.Text(element, "name") ?? string.Empty),
                        layers,
                        data,
                        warnings,
                        documentPath);
                    break;
            }
        }
    }

    private static TiledImageLayer ReadImageLayer(
        TiledXml document, XElement element, LayerContext context, int documentIndex, string documentPath)
    {
        var own = context.Within(document, element, null);
        return new TiledImageLayer
        {
            Id = document.Count(element, "id") ?? 0,
            Name = TiledXml.Text(element, "name") ?? string.Empty,
            DocumentIndex = documentIndex,
            GroupPath = context.Path,
            Image = ReadImage(document, TiledXml.Child(element, "image"), documentPath),
            Visible = own.Visible,
            Opacity = Math.Clamp(own.Opacity, 0f, 1f),
            OffsetX = own.OffsetX,
            OffsetY = own.OffsetY,
            ParallaxX = own.ParallaxX,
            ParallaxY = own.ParallaxY,
            RepeatX = TiledXml.Flag(element, "repeatx", false),
            RepeatY = TiledXml.Flag(element, "repeaty", false),
            Properties = ReadProperties(document, element),
        };
    }

    private static TiledObjectGroup ReadObjectGroup(
        TiledXml document, XElement element, LayerContext context, int documentIndex, TiledWarnings warnings)
    {
        var own = context.Within(document, element, null);
        return new TiledObjectGroup
        {
            Id = document.Count(element, "id") ?? 0,
            Name = TiledXml.Text(element, "name") ?? string.Empty,
            Objects = [.. element.Elements()
                .Where(child => child.Name.LocalName == "object")
                .Select(child => ReadObject(document, child, warnings))],
            Offset = new PointF(own.OffsetX, own.OffsetY),
            Visible = own.Visible,
            Opacity = Math.Clamp(own.Opacity, 0f, 1f),
            DocumentIndex = documentIndex,
            GroupPath = context.Path,
            Color = document.Color(element, "color"),
            DrawOrder = TiledXml.Text(element, "draworder"),
            Properties = ReadProperties(document, element),
        };
    }

    private static TiledObject ReadObject(TiledXml document, XElement element, TiledWarnings warnings)
    {
        int id = document.Count(element, "id") ?? 0;
        uint gid = document.Gid(element, "gid");
        var shape = TiledShape.Rectangle;
        IReadOnlyList<PointF> points = [];
        TiledText? text = null;

        if (element.Attribute("gid") is not null)
        {
            shape = TiledShape.Tile;
        }
        else if (TiledXml.Child(element, "ellipse") is not null)
        {
            shape = TiledShape.Ellipse;
        }
        else if (TiledXml.Child(element, "point") is not null)
        {
            shape = TiledShape.Point;
        }
        else if (TiledXml.Child(element, "polygon") is { } polygon)
        {
            shape = TiledShape.Polygon;
            points = ReadPoints(document, polygon);
        }
        else if (TiledXml.Child(element, "polyline") is { } polyline)
        {
            shape = TiledShape.Polyline;
            points = ReadPoints(document, polyline);
        }
        else if (TiledXml.Child(element, "text") is { } writing)
        {
            shape = TiledShape.Text;
            text = ReadText(document, writing);
        }

        string? template = TiledXml.Text(element, "template");
        if (template is not null)
        {
            warnings.Add(
                $"Object {id} is made from the template '{template}', which is not read; the object has only the " +
                "values that the map writes at the object itself.");
        }

        return new TiledObject
        {
            Id = id,
            Name = TiledXml.Text(element, "name") ?? string.Empty,
            Type = TiledXml.Text(element, "type") ?? TiledXml.Text(element, "class") ?? string.Empty,
            Bounds = new RectangleF(
                document.Number(element, "x", 0f),
                document.Number(element, "y", 0f),
                document.Number(element, "width", 0f),
                document.Number(element, "height", 0f)),
            Rotation = document.Number(element, "rotation", 0f),
            Visible = TiledXml.Flag(element, "visible", true),
            Shape = shape,
            Points = points,
            Text = text,
            Gid = gid,
            Template = template,
            Properties = ReadProperties(document, element),
        };
    }

    private static TiledText ReadText(TiledXml document, XElement element) => new()
    {
        Text = element.Value,
        FontFamily = TiledXml.Text(element, "fontfamily"),
        PixelSize = document.Number(element, "pixelsize", 16f),
        Wrap = TiledXml.Flag(element, "wrap", false),
        Color = document.Color(element, "color") ?? GraphicsCore.Skia.GfxColors.Black,
        Bold = TiledXml.Flag(element, "bold", false),
        Italic = TiledXml.Flag(element, "italic", false),
        HorizontalAlignment = TiledXml.Text(element, "halign") ?? "left",
        VerticalAlignment = TiledXml.Text(element, "valign") ?? "top",
    };

    private static List<PointF> ReadPoints(TiledXml document, XElement element)
    {
        var points = new List<PointF>();
        string text = TiledXml.Text(element, "points") ?? string.Empty;
        foreach (string pair in text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            int comma = pair.IndexOf(',');
            if (comma < 0
                || !float.TryParse(pair.AsSpan(0, comma), NumberStyles.Float, CultureInfo.InvariantCulture, out float x)
                || !float.TryParse(pair.AsSpan(comma + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out float y)
                || !float.IsFinite(x)
                || !float.IsFinite(y))
            {
                throw document.Error($"has \"{pair}\" in the points of a <{element.Name.LocalName}>, which is not a point (x,y).");
            }

            points.Add(new PointF(x, y));
        }

        return points;
    }

    private static TiledProperties ReadProperties(TiledXml document, XElement parent)
    {
        if (TiledXml.Child(parent, "properties") is not { } element)
            return TiledProperties.Empty;

        var properties = new List<TiledProperty>();
        foreach (var child in element.Elements().Where(child => child.Name.LocalName == "property"))
        {
            string name = TiledXml.Text(child, "name") ?? throw document.Error("has a <property> without a name.");
            string typeName = TiledXml.Text(child, "type") ?? "string";
            var type = typeName switch
            {
                "int" => TiledPropertyType.Int,
                "float" => TiledPropertyType.Float,
                "bool" => TiledPropertyType.Bool,
                "color" => TiledPropertyType.Color,
                "file" => TiledPropertyType.File,
                "object" => TiledPropertyType.Object,
                "class" => TiledPropertyType.Class,
                _ => TiledPropertyType.String,
            };

            // A value of several lines is the text of the element instead of an attribute.
            string value = type == TiledPropertyType.Class ? string.Empty : TiledXml.Text(child, "value") ?? child.Value;
            bool good = type switch
            {
                TiledPropertyType.Int => value.Trim().Length > 0 && TiledProperties.TryReadInt(value, out _),
                TiledPropertyType.Object => TiledProperties.TryReadInt(value, out _),
                TiledPropertyType.Float => TiledProperties.TryReadDouble(value, out _),
                TiledPropertyType.Bool => TiledProperties.TryReadBool(value, out _),
                TiledPropertyType.Color => TiledProperties.TryReadColor(value, out _),
                _ => true,
            };
            if (!good)
                throw document.Error($"has the property '{name}' of the type '{typeName}', but it holds \"{value}\".");

            properties.Add(new TiledProperty
            {
                Name = name,
                Type = type,
                CustomType = TiledXml.Text(child, "propertytype"),
                Value = value,
                Members = type == TiledPropertyType.Class ? ReadProperties(document, child) : TiledProperties.Empty,
            });
        }

        return properties.Count == 0 ? TiledProperties.Empty : new TiledProperties(properties);
    }

    private static TiledOrientation ReadOrientation(TiledXml document, XElement root)
    {
        string name = TiledXml.Text(root, "orientation") ?? "orthogonal";
        return name.ToLowerInvariant() switch
        {
            "orthogonal" => TiledOrientation.Orthogonal,
            "isometric" => TiledOrientation.Isometric,
            "staggered" => TiledOrientation.Staggered,
            "hexagonal" => TiledOrientation.Hexagonal,
            _ => throw document.Error(
                $"uses the '{name}' orientation, which the engine does not know; orthogonal, isometric, staggered and " +
                "hexagonal maps can be read."),
        };
    }

    private static TiledRenderOrder ReadRenderOrder(XElement root, TiledWarnings warnings)
    {
        string? name = TiledXml.Text(root, "renderorder");
        switch (name)
        {
            case null or "" or "right-down":
                return TiledRenderOrder.RightDown;
            case "right-up":
                return TiledRenderOrder.RightUp;
            case "left-down":
                return TiledRenderOrder.LeftDown;
            case "left-up":
                return TiledRenderOrder.LeftUp;
            default:
                warnings.Add($"The render order '{name}' is not known; right-down was used.");
                return TiledRenderOrder.RightDown;
        }
    }

    private static string StemOf(string file)
    {
        string name = file[(file.LastIndexOf('/') + 1)..];
        int dot = name.LastIndexOf('.');
        return dot < 0 ? name : name[..dot];
    }

    private sealed class Layers
    {
        public List<TiledTileLayer> Tiles { get; } = [];

        public List<TiledObjectGroup> Objects { get; } = [];

        public List<TiledImageLayer> Images { get; } = [];

        public int Count => Tiles.Count + Objects.Count + Images.Count;
    }

    // What the layer groups round a layer add to it.
    private sealed record LayerContext(
        float OffsetX, float OffsetY, float Opacity, bool Visible, float ParallaxX, float ParallaxY, string[] Path)
    {
        public static readonly LayerContext Root = new(0f, 0f, 1f, true, 1f, 1f, []);

        // The values of a layer, or those of a group for the layers in it.
        public LayerContext Within(TiledXml document, XElement element, string? groupName)
        {
            var own = new LayerContext(
                OffsetX + document.Number(element, "offsetx", 0f),
                OffsetY + document.Number(element, "offsety", 0f),
                Opacity * document.Number(element, "opacity", 1f),
                Visible && TiledXml.Flag(element, "visible", true),
                ParallaxX * document.Number(element, "parallaxx", 1f),
                ParallaxY * document.Number(element, "parallaxy", 1f),
                groupName is null ? Path : [.. Path, groupName]);
            if (!float.IsFinite(own.OffsetX + own.OffsetY + own.Opacity + own.ParallaxX + own.ParallaxY))
                throw document.Error("has layer groups whose numbers together are too large.");
            return own;
        }
    }
}
