using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using CodeBrix.GameEngine.Assets.Providers;
using CodeBrix.GameEngine.Assets.Tiled;

namespace CodeBrix.GameEngine.KenneyAssets.Parsing;

/// <summary>
/// Reads the Tiled map (<c>.tmx</c>) and tile set (<c>.tsx</c>) documents of a Kenney bundle with the
/// engine's own <see cref="TiledMap"/> and <see cref="TiledTileset"/>, and then holds them to what this
/// library promises for a bundle.
/// </summary>
/// <remarks>
/// <para>
/// The engine reads more than this library imports. A hexagonal, staggered or infinite map, a map
/// without tile layers or tile sets, and layer data in chunks or XML elements are refused here with a
/// <see cref="TiledMapParseException"/> that names the feature; the layers inside a layer group are left
/// out with a warning.
/// </para>
/// <para>
/// A tile set in a file of its own is listed but not read: the pack index reads every one of them by
/// itself, and the importer reads those of the map it imports.
/// </para>
/// </remarks>
internal static class TiledMapParser
{
    private const string SupportedEncodings =
        "supported encodings are CSV and base64 (uncompressed, zlib or gzip)";

    /// <summary>
    /// Parses a Tiled map document.
    /// </summary>
    /// <param name="xmlText">The full text of the <c>.tmx</c> document.</param>
    /// <param name="documentPath">The archive path of the document, used in messages and carried on the result.</param>
    /// <returns>The parsed map.</returns>
    /// <exception cref="TiledMapParseException">Thrown when the text is not a Tiled map, or uses a feature that cannot be imported.</exception>
    public static TiledMap ParseMap(string? xmlText, string? documentPath = null)
    {
        TiledMap map = Translate(() => TiledMap.Parse(xmlText!, documentPath ?? string.Empty), documentPath);
        string label = string.IsNullOrEmpty(documentPath) ? "The Tiled map" : $"Tiled map '{documentPath}'";

        if (map.Orientation is not (TiledOrientation.Orthogonal or TiledOrientation.Isometric))
        {
            throw new TiledMapParseException(
                $"{label} uses the '{map.Orientation.ToString().ToLowerInvariant()}' orientation; only " +
                "orthogonal and isometric maps can be imported.",
                documentPath);
        }

        if (map.Infinite)
        {
            throw new TiledMapParseException(
                $"{label} is an infinite map; only finite maps can be imported.", documentPath);
        }

        if (map.Tilesets.Count == 0)
        {
            throw new TiledMapParseException($"{label} references no tile sets.", documentPath);
        }

        foreach (TiledTileset tileset in map.Tilesets.Where(tileset => tileset.IsRead))
        {
            CheckTileset(tileset, documentPath);
        }

        map = WithoutLayerGroups(map);

        if (map.TileLayers.Count == 0)
        {
            throw new TiledMapParseException($"{label} holds no tile layers.", documentPath);
        }

        foreach (TiledTileLayer layer in map.TileLayers)
        {
            if (layer.IsChunked)
            {
                throw new TiledMapParseException(
                    $"{label} layer '{layer.Name}' stores its tiles in chunks, which only an infinite map " +
                    "does; only finite maps can be imported.",
                    documentPath);
            }

            if (layer.Encoding.Length == 0)
            {
                throw new TiledMapParseException(
                    $"{label} layer '{layer.Name}' stores its tiles as unencoded XML elements; " +
                    $"{SupportedEncodings}.",
                    documentPath);
            }
        }

        return map;
    }

    /// <summary>
    /// Attempts to parse a Tiled map document, handing back the rejection message instead of throwing.
    /// </summary>
    /// <param name="xmlText">The full text of the <c>.tmx</c> document.</param>
    /// <param name="documentPath">The archive path of the document, used in the message and carried on the result.</param>
    /// <param name="map">The parsed map when the method returns <see langword="true"/>.</param>
    /// <param name="error">The reason the document was rejected when the method returns <see langword="false"/>.</param>
    /// <returns><see langword="true"/> when the document parsed; otherwise <see langword="false"/>.</returns>
    /// <remarks>
    /// This is the form the pack index uses: one unreadable map in a bundle must not stop the rest of
    /// the bundle from being cataloged.
    /// </remarks>
    public static bool TryParseMap(
        string? xmlText,
        string? documentPath,
        [NotNullWhen(true)] out TiledMap? map,
        [NotNullWhen(false)] out string? error)
    {
        try
        {
            map = ParseMap(xmlText, documentPath);
            error = null;
            return true;
        }
        catch (TiledMapParseException exception)
        {
            map = null;
            error = exception.Message;
            return false;
        }
    }

    /// <summary>
    /// Parses a Tiled tile set document.
    /// </summary>
    /// <param name="xmlText">The full text of the <c>.tsx</c> document.</param>
    /// <param name="documentPath">The archive path of the document, used in messages and carried on the result.</param>
    /// <returns>The parsed tile set.</returns>
    /// <exception cref="TiledMapParseException">Thrown when the text is not a Tiled tile set, or lacks the geometry needed to cut tiles.</exception>
    public static TiledTileset ParseTileset(string? xmlText, string? documentPath = null)
    {
        TiledTileset tileset = Translate(
            () => TiledTileset.Parse(xmlText!, documentPath ?? string.Empty), documentPath);
        CheckTileset(tileset, documentPath);
        return tileset;
    }

    /// <summary>
    /// Attempts to parse a Tiled tile set document, handing back the rejection message instead of
    /// throwing.
    /// </summary>
    /// <param name="xmlText">The full text of the <c>.tsx</c> document.</param>
    /// <param name="documentPath">The archive path of the document, used in the message and carried on the result.</param>
    /// <param name="tileset">The parsed tile set when the method returns <see langword="true"/>.</param>
    /// <param name="error">The reason the document was rejected when the method returns <see langword="false"/>.</param>
    /// <returns><see langword="true"/> when the document parsed; otherwise <see langword="false"/>.</returns>
    public static bool TryParseTileset(
        string? xmlText,
        string? documentPath,
        [NotNullWhen(true)] out TiledTileset? tileset,
        [NotNullWhen(false)] out string? error)
    {
        try
        {
            tileset = ParseTileset(xmlText, documentPath);
            error = null;
            return true;
        }
        catch (TiledMapParseException exception)
        {
            tileset = null;
            error = exception.Message;
            return false;
        }
    }

    /// <summary>
    /// Runs something that reads or imports a Tiled document, and hands its failure on as the exception
    /// type this library promises.
    /// </summary>
    /// <typeparam name="T">What is read.</typeparam>
    /// <param name="read">Reads it.</param>
    /// <param name="documentPath">The archive path of the document, used when the failure names none.</param>
    /// <returns>What was read.</returns>
    /// <exception cref="TiledMapParseException">Thrown when the document cannot be read.</exception>
    public static T Translate<T>(Func<T> read, string? documentPath)
    {
        try
        {
            return read();
        }
        catch (TiledMapException exception) when (exception is not TiledMapParseException)
        {
            throw new TiledMapParseException(
                exception.Message,
                string.IsNullOrEmpty(exception.DocumentPath) ? documentPath : exception.DocumentPath,
                exception);
        }
    }

    private static void CheckTileset(TiledTileset tileset, string? documentPath)
    {
        string label = !string.IsNullOrEmpty(documentPath)
            ? $"Tiled tile set '{documentPath}'"
            : tileset.Name.Length == 0 ? "The Tiled tile set" : $"Tiled tile set '{tileset.Name}'";

        if (tileset.Image is null && !tileset.Tiles.Any(tile => tile.Image is not null))
        {
            throw new TiledMapParseException($"{label} declares no image.", documentPath);
        }

        //The engine works a missing column count out from the size of the image, if that is stated
        if (tileset.Image is not null && tileset.Columns <= 0)
        {
            throw new TiledMapParseException(
                $"{label} declares no column count and no image size to work one out, so its tiles cannot be " +
                "located in its image.",
                documentPath);
        }
    }

    //The layers inside a group are left out, and the positions of the others are counted without them
    private static TiledMap WithoutLayerGroups(TiledMap map)
    {
        List<string> groups =
        [
            .. map.TileLayers.Select(layer => layer.GroupPath)
                .Concat(map.ObjectGroups.Select(layer => layer.GroupPath))
                .Concat(map.ImageLayers.Select(layer => layer.GroupPath))
                .Where(path => path.Count > 0)
                .Select(path => path[0])
                .Distinct(StringComparer.Ordinal),
        ];

        if (groups.Count == 0) { return map; }

        List<TiledTileLayer> tileLayers = [.. map.TileLayers.Where(layer => layer.GroupPath.Count == 0)];
        List<TiledObjectGroup> objectGroups = [.. map.ObjectGroups.Where(layer => layer.GroupPath.Count == 0)];
        List<TiledImageLayer> imageLayers = [.. map.ImageLayers.Where(layer => layer.GroupPath.Count == 0)];
        List<int> kept =
        [
            .. tileLayers.Select(layer => layer.DocumentIndex)
                .Concat(objectGroups.Select(layer => layer.DocumentIndex))
                .Concat(imageLayers.Select(layer => layer.DocumentIndex))
                .Order(),
        ];

        return map with
        {
            TileLayers =
                [.. tileLayers.Select(layer => layer with { DocumentIndex = kept.BinarySearch(layer.DocumentIndex) })],
            ObjectGroups =
                [.. objectGroups.Select(layer => layer with { DocumentIndex = kept.BinarySearch(layer.DocumentIndex) })],
            ImageLayers =
                [.. imageLayers.Select(layer => layer with { DocumentIndex = kept.BinarySearch(layer.DocumentIndex) })],
            Warnings =
            [
                .. map.Warnings,
                .. groups.Select(name =>
                    $"Layer group '{name}' and the layers inside it were not imported: nested layer groups are " +
                    "not supported."),
            ],
        };
    }
}
