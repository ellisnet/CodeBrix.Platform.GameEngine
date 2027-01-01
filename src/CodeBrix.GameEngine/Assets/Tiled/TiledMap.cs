using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using CodeBrix.GameEngine.Assets.Providers;
using CodeBrix.GameEngine.Files;
using CodeBrix.GameEngine.Scenes;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.GameEngine.Assets.Tiled; //CodeBrix (not from Gondwana)
/// <summary>
/// A map of the Tiled editor (<c>.tmx</c>) with its tile sets (<c>.tsx</c> files, or parts of the map):
/// what the files say, as data. <see cref="ImportInto(string, Scene, TiledMapImportOptions)"/> makes
/// scene layers and tilesheets of it.
/// </summary>
/// <remarks>
/// <para>
/// Files are asked for by NAME, never by a path of the file system: by <see cref="GameFiles"/>, or by a
/// function of the game. A file that the map names is asked for under its name relative to the file that
/// names it, put together with that file's folder: the map <c>maps/town.tmx</c> with the tile set
/// <c>../sets/ground.tsx</c> asks for <c>sets/ground.tsx</c>.
/// </para>
/// <para>
/// Layer data may be written as CSV, as base64 (uncompressed, zlib or gzip) or as XML elements. Layer
/// groups are opened up: their layers are in the lists below, with the group's offset, opacity,
/// visibility and parallax worked in.
/// </para>
/// </remarks>
public sealed record TiledMap
{
    /// <summary>The most cells the engine reads into one tile layer.</summary>
    public const int MaxLayerCells = 1 << 22;

    /// <summary>The most cells the engine reads from one map, all tile layers together.</summary>
    public const int MaxMapCells = 2 * MaxLayerCells;

    /// <summary>
    /// The name of the region of an imported tilesheet that holds the tiles as they are in the picture. The regions
    /// for flips, rotations, opacity and tint begin with this name.
    /// </summary>
    public const string TilesRegionName = "tiles";

    /// <summary>Gets the name the map was read under; empty when it is unknown.</summary>
    public string DocumentPath { get; init; } = string.Empty;

    /// <summary>Gets the version of the map format, or <see langword="null"/>.</summary>
    public string? Version { get; init; }

    /// <summary>Gets the version of the editor that wrote the map, or <see langword="null"/>.</summary>
    public string? TiledVersion { get; init; }

    /// <summary>Gets how the cells lie.</summary>
    public TiledOrientation Orientation { get; init; }

    /// <summary>Gets the order in which Tiled draws the cells.</summary>
    public TiledRenderOrder RenderOrder { get; init; }

    /// <summary>Gets the number of columns. An infinite map says something here that means nothing.</summary>
    public int Width { get; init; }

    /// <summary>Gets the number of rows. An infinite map says something here that means nothing.</summary>
    public int Height { get; init; }

    /// <summary>Gets the width of a cell in pixels.</summary>
    public int TileWidth { get; init; }

    /// <summary>Gets the height of a cell in pixels.</summary>
    public int TileHeight { get; init; }

    /// <summary>Gets the length of the straight side of a hexagon in pixels, or <see langword="null"/>.</summary>
    public int? HexSideLength { get; init; }

    /// <summary>Gets the axis along which a staggered or hexagonal map moves every second line.</summary>
    public TiledStaggerAxis StaggerAxis { get; init; }

    /// <summary>Gets which lines a staggered or hexagonal map moves.</summary>
    public TiledStaggerIndex StaggerIndex { get; init; }

    /// <summary>Gets a value indicating whether the map has no fixed size. Each of its layers is as large as its cells need.</summary>
    public bool Infinite { get; init; }

    /// <summary>Gets the background colour, or <see langword="null"/>. An import leaves it to the game.</summary>
    public GfxColor? BackgroundColor { get; init; }

    /// <summary>Gets the custom properties of the map.</summary>
    public TiledProperties Properties { get; init; } = TiledProperties.Empty;

    /// <summary>Gets the tile sets, in the order of the map.</summary>
    public IReadOnlyList<TiledTileset> Tilesets { get; init; } = [];

    /// <summary>Gets the tile layers, the lowest first.</summary>
    public IReadOnlyList<TiledTileLayer> TileLayers { get; init; } = [];

    /// <summary>Gets the object layers, the lowest first.</summary>
    public IReadOnlyList<TiledObjectGroup> ObjectGroups { get; init; } = [];

    /// <summary>Gets the image layers, the lowest first.</summary>
    public IReadOnlyList<TiledImageLayer> ImageLayers { get; init; } = [];

    /// <summary>Gets what the engine cannot use or had to guess, in plain words. An import hands them on.</summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];

    // Opens the pictures of the tile sets; null for GameFiles.
    internal Func<string, Stream>? OpenFile { get; init; }

    /// <summary>Reads a map and its tile sets. Pictures are opened only by an import.</summary>
    /// <param name="name">The name of the map, such as <c>maps/town.tmx</c>.</param>
    /// <param name="openFile">
    /// Opens a file by its name: the map, its tile sets and, in an import, their pictures.
    /// <see langword="null"/> for <see cref="GameFiles.OpenRead"/>. The engine disposes the streams.
    /// </param>
    /// <returns>The map.</returns>
    /// <exception cref="ArgumentException"><paramref name="name"/> is null or empty.</exception>
    /// <exception cref="FileNotFoundException">The map or one of its tile sets is not there.</exception>
    /// <exception cref="TiledMapException">A document is damaged, too large, or written in a way the engine does not know.</exception>
    public static TiledMap Read(string name, Func<string, Stream>? openFile = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        using var document = new StreamOpener(openFile ?? GameFiles.OpenRead).Open(name);
        return Read(document, name, openFile);
    }

    /// <summary>Reads a map from a stream, and its tile sets. Pictures are opened only by an import.</summary>
    /// <param name="document">The <c>.tmx</c> document. The stream stays open.</param>
    /// <param name="documentPath">The name of the map: the files it refers to are named relative to it.</param>
    /// <param name="openFile">
    /// Opens a file that the map refers to by its name: the tile sets and, in an import, their pictures.
    /// <see langword="null"/> for <see cref="GameFiles.OpenRead"/>. The engine disposes the streams.
    /// </param>
    /// <returns>The map.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="document"/> is null.</exception>
    /// <exception cref="FileNotFoundException">One of the tile sets is not there.</exception>
    /// <exception cref="TiledMapException">A document is damaged, too large, or written in a way the engine does not know.</exception>
    public static TiledMap Read(Stream document, string documentPath = "", Func<string, Stream>? openFile = null) =>
        TiledMapReader.ReadMap(TiledXml.Read(document, "map", documentPath), documentPath).ReadTilesets(openFile);

    /// <summary>
    /// Reads the text of a map and nothing else: a tile set in a file of its own is listed, but not read (see
    /// <see cref="TiledTileset.IsRead"/>). <see cref="ReadTilesets"/> reads them.
    /// </summary>
    /// <param name="xml">The text of the <c>.tmx</c> document.</param>
    /// <param name="documentPath">The name of the map: the files it refers to are named relative to it.</param>
    /// <returns>The map.</returns>
    /// <exception cref="TiledMapException">The document is damaged, too large, or written in a way the engine does not know.</exception>
    public static TiledMap Parse(string xml, string documentPath = "") =>
        TiledMapReader.ReadMap(TiledXml.Parse(xml, "map", documentPath), documentPath).WithTilesets(null);

    /// <summary>Reads the tile sets that were not read yet.</summary>
    /// <param name="openFile">
    /// Opens a file by its name: the tile sets and, in an import, their pictures. <see langword="null"/> for
    /// <see cref="GameFiles.OpenRead"/>. The engine disposes the streams.
    /// </param>
    /// <returns>The map with its tile sets.</returns>
    /// <exception cref="FileNotFoundException">One of the tile sets is not there.</exception>
    /// <exception cref="TiledMapException">A tile set is damaged, or the name of its file cannot be used.</exception>
    public TiledMap ReadTilesets(Func<string, Stream>? openFile = null)
    {
        var files = new StreamOpener(openFile ?? GameFiles.OpenRead);
        var sets = new List<TiledTileset>(Tilesets.Count);
        foreach (var set in Tilesets)
        {
            if (set.IsRead)
            {
                sets.Add(set);
                continue;
            }

            using var document = TiledXml.Open(files, set.DocumentPath, $"the tile set \"{set.Source}\"", DocumentPath);
            sets.Add(TiledMapReader.ReadTileset(
                TiledXml.Read(document, "tileset", set.DocumentPath), set.DocumentPath, set.FirstGid, set.Source));
        }

        return WithTilesets(sets) with { OpenFile = openFile };
    }

    /// <summary>Gives the tile set that a cell takes its tile from.</summary>
    /// <param name="gid">The cell, with or without its flips.</param>
    /// <returns>The tile set, or <see langword="null"/> for an empty cell or a number that belongs to none.</returns>
    public TiledTileset? TilesetFor(uint gid) => new TiledTilesetIndex(Tilesets).Find(gid, out _)?.Set;

    /// <summary>Gives what the map knows about the tile in a cell.</summary>
    /// <param name="gid">The cell, with or without its flips.</param>
    /// <returns>
    /// The tile, or <see langword="null"/> for an empty cell or a number that belongs to no tile set. Its layer name
    /// is empty and its column and row are 0.
    /// </returns>
    public TiledTileInfo? TileInfo(uint gid) => new TiledTilesetIndex(Tilesets).Describe(gid, string.Empty);

    /// <summary>Gives a tile layer by its name.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The first layer of that name, or <see langword="null"/>.</returns>
    public TiledTileLayer? FindTileLayer(string name) => TileLayers.FirstOrDefault(layer => layer.Name == name);

    /// <summary>Gives an object layer by its name.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The first layer of that name, or <see langword="null"/>.</returns>
    public TiledObjectGroup? FindObjectGroup(string name) => ObjectGroups.FirstOrDefault(group => group.Name == name);

    /// <summary>
    /// Gives the cell of the imported scene layer that a cell of the map came to. They differ in a staggered map and
    /// in a hexagonal map that moves the even lines, because the engine counts those grids in another way.
    /// </summary>
    /// <param name="layer">The tile layer of this map.</param>
    /// <param name="column">The column in the layer, from 0.</param>
    /// <param name="row">The row in the layer, from 0.</param>
    /// <returns>The column and row in the scene layer.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="layer"/> is null.</exception>
    /// <exception cref="UnsupportedGameAssetException">The engine has no grid for the map; see <see cref="ImportInto(string, Scene, TiledMapImportOptions)"/>.</exception>
    /// <exception cref="TiledMapException">The map is hexagonal and does not say how long the sides are.</exception>
    public Point EngineCell(TiledTileLayer layer, int column, int row)
    {
        ArgumentNullException.ThrowIfNull(layer);
        return TiledGridPlan.For(this, layer).Cell(column, row);
    }

    /// <summary>
    /// Adds the tile layers of the map to a scene and registers one tilesheet per tile set. The pictures are opened
    /// by the function the map was read with.
    /// </summary>
    /// <param name="mapKey">
    /// The name of the map in the tilesheet registry: the sheet of a tile set is called
    /// <c>&lt;mapKey&gt;#&lt;name of the tile set&gt;</c>. A sheet of that name that is there already is used as it is.
    /// </param>
    /// <param name="scene">The scene.</param>
    /// <param name="options">The options, or <see langword="null"/>.</param>
    /// <returns>The layers, tilesheets, objects and warnings.</returns>
    /// <exception cref="ArgumentException"><paramref name="mapKey"/> or the collision profile of the options is empty.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="scene"/> is null.</exception>
    /// <exception cref="FileNotFoundException">A picture is not there.</exception>
    /// <exception cref="InvalidDataException">A picture cannot be decoded.</exception>
    /// <exception cref="TiledMapException">A tile set does not fit its picture, or says too little about it.</exception>
    /// <exception cref="UnsupportedGameAssetException">
    /// The engine cannot show the map: a staggered map that moves columns, an infinite map that is not orthogonal,
    /// hexagons whose side is not half a tile, or a tile layer with tiles that have a picture of their own.
    /// </exception>
    /// <remarks>
    /// <para>
    /// Whatever refuses a map is found before anything is changed. Importing a map twice into a scene adds its
    /// layers twice.
    /// </para>
    /// <para>
    /// The flips and rotations of cells, and the opacity and the tint of a layer, are drawn into the sheet in
    /// advance as further regions. Tiles of another size than the cells and tile offsets go into the overhang of
    /// the regions. A tile with one plain rectangle as its collision shape collides with that rectangle.
    /// </para>
    /// </remarks>
    public TiledMapImport ImportInto(string mapKey, Scene scene, TiledMapImportOptions? options = null) =>
        TiledMapImporter.Import(this, mapKey, scene, options, null);

    /// <summary>
    /// Adds the tile layers of the map to a scene and registers one tilesheet per tile set, with pictures that the
    /// game hands over.
    /// </summary>
    /// <param name="mapKey">The name of the map in the tilesheet registry, as in the other overload.</param>
    /// <param name="scene">The scene.</param>
    /// <param name="imageFor">
    /// Gives the picture of a tile set as a new bitmap, which then belongs to the engine. It is not called for a
    /// tile set whose sheet is registered already.
    /// </param>
    /// <param name="options">The options, or <see langword="null"/>.</param>
    /// <returns>The layers, tilesheets, objects and warnings.</returns>
    /// <inheritdoc cref="ImportInto(string, Scene, TiledMapImportOptions)" path="/exception"/>
    /// <inheritdoc cref="ImportInto(string, Scene, TiledMapImportOptions)" path="/remarks"/>
    public TiledMapImport ImportInto(
        string mapKey, Scene scene, Func<TiledTileset, GfxBitmap> imageFor, TiledMapImportOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(imageFor);
        return TiledMapImporter.Import(this, mapKey, scene, options, imageFor);
    }

    // Puts the tile sets in place and, once they are all there, the tiles of the tile objects.
    private TiledMap WithTilesets(IReadOnlyList<TiledTileset>? sets)
    {
        sets ??= Tilesets;
        foreach (var set in sets)
        {
            if (!set.IsRead)
                return this with { Tilesets = sets };
        }

        var index = new TiledTilesetIndex(sets);
        var warnings = new TiledWarnings(Warnings);
        var groups = index.DescribeObjects(ObjectGroups, warnings);
        return this with { Tilesets = sets, ObjectGroups = groups, Warnings = warnings.All };
    }
}
