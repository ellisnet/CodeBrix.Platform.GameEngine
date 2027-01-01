using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using CodeBrix.GameEngine.Assets.Providers;
using CodeBrix.GameEngine.Assets.Tiled;
using CodeBrix.GameEngine.KenneyAssets.Parsing;
using CodeBrix.GameEngine.KenneyAssets.Sources;
using CodeBrix.GameEngine.Scenes;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.GameEngine.KenneyAssets.Materialize;

/// <summary>
/// Imports a Tiled map asset of a Kenney bundle into a <see cref="Scene"/>. The import itself is the
/// engine's <see cref="TiledMap.ImportInto(string, Scene, Func{TiledTileset, GfxBitmap}, TiledMapImportOptions?)"/>;
/// this class finds the tile sets and images inside the bundle and holds the map to what this library
/// promises.
/// </summary>
/// <remarks>
/// <para>
/// What is imported: orthogonal and isometric, finite maps whose layer data is CSV or base64
/// (uncompressed, zlib or gzip); external and inline tile sets that cut their tiles from one grid image.
/// Everything else is refused with a message naming the feature - a hexagonal, staggered or infinite map,
/// a cell that shows a tile of a set holding one image per tile, and a tile set whose tiles are smaller
/// than the map's grid cell. A set holding one image per tile that no cell uses is left out with a
/// warning. Layer opacity, collision shapes and, on an orthogonal map, a tile offset that leaves the cell
/// on the opposite side are not reproduced, and a warning says so.
/// </para>
/// <para>
/// Repeating an import is only half idempotent, by design: a tilesheet already registered under its
/// key is adopted rather than rebuilt, but layers are always added to the scene the caller passed, so
/// importing the same map into the same scene twice gives that scene two sets of layers.
/// </para>
/// </remarks>
internal sealed class TiledMapImporter
{
    /// <summary>
    /// Imports a tile map asset into a scene.
    /// </summary>
    /// <param name="entry">The catalogued map asset; its kind must be <see cref="GameAssetKind.TiledMap"/>.</param>
    /// <param name="key">
    /// The registry key the map answers to. Every tilesheet the import registers is keyed
    /// <c>&lt;key&gt;#&lt;tile set name&gt;</c>.
    /// </param>
    /// <param name="scene">The scene that receives one layer per tile layer of the map.</param>
    /// <param name="options">
    /// Z-order, parallax, collision and filtering options, or <see langword="null"/> for the defaults.
    /// </param>
    /// <returns>The layers, tilesheets, object data and warnings the import produced.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="entry"/> or <paramref name="scene"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="key"/> is null, empty or whitespace.</exception>
    /// <exception cref="UnsupportedGameAssetException">
    /// Thrown when the asset is not a tile map, or when the map or one of its tile sets uses a feature
    /// the engine cannot represent.
    /// </exception>
    /// <exception cref="TiledMapParseException">
    /// Thrown when the map document cannot be read, or when a tile set's declared grid does not fit its
    /// image. The message names what was wrong.
    /// </exception>
    /// <exception cref="FileNotFoundException">
    /// Thrown when a tile set document or image cannot be resolved inside the bundle; the message names
    /// the path that could not be resolved.
    /// </exception>
    /// <exception cref="InvalidDataException">Thrown when a tile set image cannot be decoded.</exception>
    public TiledMapImport Import(
        KenneyAssetEntry entry, string key, Scene scene, TiledMapImportOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(scene);

        if (entry.Kind != GameAssetKind.TiledMap)
        {
            throw new UnsupportedGameAssetException(entry.Kind, key);
        }

        options ??= new TiledMapImportOptions();

        if (string.IsNullOrWhiteSpace(options.CollisionProfileName))
        {
            options = options with { CollisionProfileName = null };
        }

        IKenneyArchive archive = entry.Pack.Archive;
        TiledMap map = ReadMap(entry);
        List<string> warnings = [.. map.Warnings];

        map = map with
        {
            Tilesets = [.. map.Tilesets.Select((tileset, index) =>
                PrepareTileset(archive, map, tileset, index, warnings))],
            TileLayers = [.. map.TileLayers.Select(layer =>
                PrepareLayer(map, layer, options.LayerFilter?.Invoke(layer.Name) ?? true, warnings))],
        };
        map = map with { Warnings = warnings };

        return TiledMapParser.Translate(
            () => map.ImportInto(key, scene, tileset => Decode(archive, tileset), options), entry.Path);
    }

    private static TiledMap ReadMap(KenneyAssetEntry entry)
    {
        if (entry.TiledMap is { } parsed) { return parsed; }

        //The pack index parses every .tmx while it catalogs, so a map that could not be read carries
        //  the reason. That message names the feature that was refused, which is what a caller needs.
        if (!string.IsNullOrEmpty(entry.TiledMapError))
        {
            throw new TiledMapParseException(entry.TiledMapError, entry.Path);
        }

        return TiledMapParser.ParseMap(entry.Pack.Archive.ReadText(entry.Path), entry.Path);
    }

    //Reads the tile set if it has a document of its own, finds its image in the bundle - the image's
    //  FileName is an archive path afterwards - and takes out what this library does not reproduce
    private static TiledTileset PrepareTileset(
        IKenneyArchive archive, TiledMap map, TiledTileset tileset, int index, List<string> warnings)
    {
        if (!tileset.IsRead) { tileset = ReadExternal(archive, map, tileset); }

        string label = Label(tileset, index);

        //The engine leaves such a tile set out with a warning, and refuses a layer that uses it
        if (tileset.IsImageCollection) { return tileset; }

        if (tileset.Image is not { Source.Length: > 0 } image)
        {
            throw new UnsupportedGameAssetException(
                $"{label} names no image, and an engine tilesheet cuts its tiles from one grid image.");
        }

        if (tileset.TileWidth < map.TileWidth || tileset.TileHeight < map.TileHeight)
        {
            throw new UnsupportedGameAssetException(
                $"{label} has {tileset.TileWidth} by {tileset.TileHeight} pixel tiles, which are " +
                $"smaller than the map's {map.TileWidth} by {map.TileHeight} pixel grid cell; a tile " +
                "set smaller than the grid cannot be imported.");
        }

        int shapes = tileset.Tiles.Count(tile => tile.HasCollisionShapes);

        if (shapes > 0)
        {
            warnings.Add(
                $"{label} gives {shapes} of its tiles their own collision shapes; an engine tile " +
                "collides as a rectangle, so the shapes were not imported.");
        }

        //An inline tile set's image is written relative to the map, an external one's relative to its
        //  own document. Resolution is strict on purpose: a bundle can hold several same-named images
        //  and guessing one would put the wrong art on the map.
        string imagePath = archive.ResolveDependencyPath(tileset.DocumentPath, image.Source)
            ?? throw new FileNotFoundException(
                $"{label} names the image '{image.Source}', which is not in '{archive.SourcePath}' " +
                $"relative to '{tileset.DocumentPath}' or any folder above it.",
                image.Source);

        return tileset with
        {
            Image = image with { FileName = imagePath, TransparentColor = null },
            TileOffset = map.Orientation == TiledOrientation.Orthogonal
                ? ClampTileOffset(map, tileset, label, warnings)
                : tileset.TileOffset,
            Tiles = shapes == 0
                ? tileset.Tiles
                : [.. tileset.Tiles.Select(tile => tile with { Collision = null })],
        };
    }

    private static TiledTileset ReadExternal(IKenneyArchive archive, TiledMap map, TiledTileset reference)
    {
        string path = archive.ResolveDependencyPath(map.DocumentPath, reference.Source)
            ?? throw new FileNotFoundException(
                $"Tiled map '{map.DocumentPath}' references the tile set '{reference.Source}', which is not " +
                $"in '{archive.SourcePath}' relative to the map or any folder above it.",
                reference.Source ?? string.Empty);

        return TiledMapParser.ParseTileset(archive.ReadText(path), path) with
        {
            FirstGid = reference.FirstGid,
            Source = reference.Source,
        };
    }

    //A tile stands on the bottom left corner of its cell, moved by the tile offset. Its picture is kept
    //  over the whole cell: it may go beyond it, but not leave it on one side.
    private static Point ClampTileOffset(
        TiledMap map, TiledTileset tileset, string label, List<string> warnings)
    {
        Point offset = tileset.TileOffset;
        Point clamped = new(
            Math.Clamp(offset.X, map.TileWidth - tileset.TileWidth, 0),
            Math.Clamp(offset.Y, 0, tileset.TileHeight - map.TileHeight));

        if (clamped != offset)
        {
            warnings.Add(
                $"{label} has a tile offset of {offset.X}, {offset.Y} pixels that would place its tiles " +
                "outside the cell on the opposite side; the offset was clamped, so those tiles sit at the " +
                "edge of their cell instead.");
        }

        return clamped;
    }

    private static TiledTileLayer PrepareLayer(
        TiledMap map, TiledTileLayer layer, bool isImported, List<string> warnings)
    {
        if (isImported && layer.Opacity <= 0f)
        {
            warnings.Add(
                $"Layer '{layer.Name}' has an opacity of {layer.Opacity} in the map; the engine has no " +
                "per-layer opacity, so the layer was imported hidden.");
        }
        else if (isImported && layer.Opacity < 1f)
        {
            warnings.Add(
                $"Layer '{layer.Name}' has an opacity of {layer.Opacity} in the map; the engine has no " +
                "per-layer opacity, so the layer was imported fully opaque.");
        }

        if (layer.Width != map.Width || layer.Height != map.Height)
        {
            if (isImported)
            {
                warnings.Add(
                    $"Layer '{layer.Name}' is {layer.Width} by {layer.Height} tiles while the map's grid is " +
                    $"{map.Width} by {map.Height}; only the cells inside the map's grid were imported.");
            }

            layer = CropToGrid(map, layer);
        }

        return layer with { Visible = layer.Visible && layer.Opacity > 0f, Opacity = 1f, TintColor = null };
    }

    private static TiledTileLayer CropToGrid(TiledMap map, TiledTileLayer layer)
    {
        if ((long)map.Width * map.Height > TiledMap.MaxLayerCells)
        {
            throw new TiledMapParseException(
                $"Tiled map '{map.DocumentPath}' is {map.Width} by {map.Height} tiles, more than the " +
                $"{TiledMap.MaxLayerCells} the engine reads into one layer.",
                map.DocumentPath);
        }

        uint[] gids = new uint[map.Width * map.Height];

        for (int row = 0; row < Math.Min(map.Height, layer.Height); row++)
        {
            Array.Copy(
                layer.Gids, row * layer.Width, gids, row * map.Width, Math.Min(map.Width, layer.Width));
        }

        return layer with { Width = map.Width, Height = map.Height, Gids = gids };
    }

    private static GfxBitmap Decode(IKenneyArchive archive, TiledTileset tileset)
    {
        string imagePath = tileset.Image!.FileName;
        using Stream stream = archive.Open(imagePath);

        return GfxBitmap.Decode(stream)
            ?? throw new InvalidDataException(
                $"The Tiled tile set '{tileset.Name}' names the image '{imagePath}', which could not be " +
                "decoded.");
    }

    private static string Label(TiledTileset tileset, int index)
    {
        if (tileset.Source is not null) { return $"Tiled tile set '{tileset.DocumentPath}'"; }

        return tileset.Name.Length > 0
            ? $"The inline Tiled tile set '{tileset.Name}'"
            : $"The inline Tiled tile set at position {index}";
    }
}
