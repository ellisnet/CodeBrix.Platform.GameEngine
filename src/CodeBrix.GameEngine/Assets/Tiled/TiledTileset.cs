using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using CodeBrix.GameEngine.Assets.Providers;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.GameEngine.Assets.Tiled; //CodeBrix (not from Gondwana)
/// <summary>A picture that a Tiled map or tile set names.</summary>
public sealed record TiledImage
{
    /// <summary>Gets the path as it is written, relative to the document that names it.</summary>
    public string Source { get; init; } = string.Empty;

    /// <summary>
    /// Gets the name to open the picture by: <see cref="Source"/> put together with the folder of the
    /// document that names it, with forward slashes and without "." and "..".
    /// </summary>
    public string FileName { get; init; } = string.Empty;

    /// <summary>Gets the width the document declares in pixels, or 0.</summary>
    public int Width { get; init; }

    /// <summary>Gets the height the document declares in pixels, or 0.</summary>
    public int Height { get; init; }

    /// <summary>Gets the colour that stands for "transparent" in the picture, or <see langword="null"/>.</summary>
    public GfxColor? TransparentColor { get; init; }
}

/// <summary>One picture of an animated tile.</summary>
/// <param name="TileId">The number of the tile within its tile set.</param>
/// <param name="DurationSeconds">How long it is shown.</param>
public readonly record struct TiledFrame(int TileId, double DurationSeconds);

/// <summary>What a tile set says about one of its tiles.</summary>
public sealed record TiledTile
{
    /// <summary>Gets the number of the tile within its tile set.</summary>
    public required int Id { get; init; }

    /// <summary>Gets the type or class of the tile, or <see langword="null"/>.</summary>
    public string? Type { get; init; }

    /// <summary>Gets how likely the editor picks the tile when it chooses at random, or <see langword="null"/>.</summary>
    public double? Probability { get; init; }

    /// <summary>Gets the tile's own picture in a tile set that holds one picture per tile; otherwise <see langword="null"/>.</summary>
    public TiledImage? Image { get; init; }

    /// <summary>Gets the pictures of an animated tile, in order; empty when the tile stands still.</summary>
    public IReadOnlyList<TiledFrame> Animation { get; init; } = [];

    /// <summary>Gets the collision shapes of the tile in pixels from its top left corner, or <see langword="null"/>.</summary>
    public TiledObjectGroup? Collision { get; init; }

    /// <summary>Gets a value indicating whether the tile has collision shapes.</summary>
    public bool HasCollisionShapes => Collision is { Objects.Count: > 0 };

    /// <summary>Gets the custom properties of the tile.</summary>
    public TiledProperties Properties { get; init; } = TiledProperties.Empty;
}

/// <summary>A tile set of a Tiled map: a file of its own (<c>.tsx</c>) or a part of the map.</summary>
public sealed record TiledTileset
{
    /// <summary>Gets the number that the first tile of the set has in the map.</summary>
    public int FirstGid { get; init; } = 1;

    /// <summary>Gets the path of the tile set's own file as the map writes it, or <see langword="null"/> for a part of the map.</summary>
    public string? Source { get; init; }

    /// <summary>
    /// Gets the name of the document the tile set stands in: its own file, or the map. Empty when it is unknown.
    /// </summary>
    public string DocumentPath { get; init; } = string.Empty;

    /// <summary>
    /// Gets a value indicating whether the tile set was read. <see langword="false"/> only for a file of its own in
    /// a map that was read by itself; see <see cref="TiledMap.Parse"/> and <see cref="TiledMap.ReadTilesets"/>.
    /// </summary>
    public bool IsRead { get; init; } = true;

    /// <summary>Gets the name, or the name of the file without its extension; empty when there is neither.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Gets the width of a tile in pixels.</summary>
    public int TileWidth { get; init; }

    /// <summary>Gets the height of a tile in pixels.</summary>
    public int TileHeight { get; init; }

    /// <summary>Gets the gap between two tiles in the picture, in pixels.</summary>
    public int Spacing { get; init; }

    /// <summary>Gets the margin round the tiles in the picture, in pixels.</summary>
    public int Margin { get; init; }

    /// <summary>Gets the number of tiles, or 0 when the document neither says it nor the size of its picture.</summary>
    public int TileCount { get; init; }

    /// <summary>Gets the number of tiles in a row, or 0 when the document neither says it nor the size of its picture.</summary>
    public int Columns { get; init; }

    /// <summary>
    /// Gets the number of columns that the document itself states; 0 when it states none, and <see cref="Columns"/>
    /// was worked out from the size of the picture.
    /// </summary>
    public int DeclaredColumns { get; init; }

    /// <summary>Gets how far the tiles are drawn from their place, in pixels.</summary>
    public Point TileOffset { get; init; }

    /// <summary>Gets which point of a tile an object that shows it stands on, or <see langword="null"/>.</summary>
    public string? ObjectAlignment { get; init; }

    /// <summary>Gets the picture the tiles are cut from, or <see langword="null"/>.</summary>
    public TiledImage? Image { get; init; }

    /// <summary>Gets the tiles the document says something about.</summary>
    public IReadOnlyList<TiledTile> Tiles { get; init; } = [];

    /// <summary>Gets the custom properties of the tile set.</summary>
    public TiledProperties Properties { get; init; } = TiledProperties.Empty;

    /// <summary>Gets a value indicating whether the set holds one picture per tile instead of one picture with all tiles.</summary>
    public bool IsImageCollection => IsRead && Image is null;

    /// <summary>Reads a tile set from its text. Pictures are not opened.</summary>
    /// <param name="xml">The text of the <c>.tsx</c> document.</param>
    /// <param name="documentPath">The name of the document: the pictures are named relative to it.</param>
    /// <returns>The tile set.</returns>
    /// <exception cref="TiledMapException">The text is not a Tiled tile set, or it is damaged.</exception>
    public static TiledTileset Parse(string xml, string documentPath = "") =>
        TiledMapReader.ReadTileset(TiledXml.Parse(xml, "tileset", documentPath), documentPath, 1, null);

    /// <summary>Reads a tile set from a stream. Pictures are not opened.</summary>
    /// <param name="document">The <c>.tsx</c> document. The stream stays open.</param>
    /// <param name="documentPath">The name of the document: the pictures are named relative to it.</param>
    /// <returns>The tile set.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="document"/> is null.</exception>
    /// <exception cref="TiledMapException">The document is not a Tiled tile set, or it is damaged.</exception>
    public static TiledTileset Read(Stream document, string documentPath = "") =>
        TiledMapReader.ReadTileset(TiledXml.Read(document, "tileset", documentPath), documentPath, 1, null);

    /// <summary>Gives what the document says about a tile.</summary>
    /// <param name="tileId">The number of the tile within the set.</param>
    /// <returns>The tile, or <see langword="null"/> when the document says nothing about it.</returns>
    public TiledTile? FindTile(int tileId)
    {
        foreach (var tile in Tiles)
        {
            if (tile.Id == tileId)
                return tile;
        }

        return null;
    }

    // Whether the set has such a tile, as far as the document tells.
    internal bool Holds(int tileId) =>
        tileId >= 0 && (TileCount == 0 || tileId < TileCount || (IsImageCollection && FindTile(tileId) is not null));
}
