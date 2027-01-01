using System;
using System.Collections.Generic;
using System.Linq;
using CodeBrix.GameEngine.Assets.Providers;

namespace CodeBrix.GameEngine.Assets.Tiled; //CodeBrix (not from Gondwana)
/// <summary>Finds the tile set of a cell, quickly also for a map with very many tile sets.</summary>
internal sealed class TiledTilesetIndex
{
    private readonly Entry[] _byFirstGid;

    /// <summary>Creates the index.</summary>
    /// <param name="sets">The tile sets of the map.</param>
    /// <param name="names">The names to report the tile sets under; <see langword="null"/> for their own.</param>
    public TiledTilesetIndex(IReadOnlyList<TiledTileset> sets, IReadOnlyList<string>? names = null)
    {
        _byFirstGid = [.. sets
            .Select((set, index) => new Entry(set, index, names is null ? set.Name : names[index]))
            .OrderBy(entry => entry.Set.FirstGid)];
    }

    /// <summary>A tile set with its place in the map.</summary>
    /// <param name="Set">The tile set.</param>
    /// <param name="Index">Its place in the list of the map.</param>
    /// <param name="Name">The name to report it under.</param>
    public sealed record Entry(TiledTileset Set, int Index, string Name)
    {
        private Dictionary<int, TiledTile>? _tiles;

        /// <summary>Gives what the document says about a tile.</summary>
        /// <param name="tileId">The number within the set.</param>
        /// <returns>The tile, or null.</returns>
        public TiledTile? Tile(int tileId)
        {
            if (_tiles is null)
            {
                _tiles = new Dictionary<int, TiledTile>(Set.Tiles.Count);
                foreach (var tile in Set.Tiles)
                    _tiles[tile.Id] = tile;
            }

            return _tiles.GetValueOrDefault(tileId);
        }
    }

    /// <summary>Finds the tile set that a number belongs to; the number may still be past its end.</summary>
    /// <param name="gid">The cell, with or without its flips.</param>
    /// <returns>The tile set, or null.</returns>
    public Entry? Owner(uint gid)
    {
        uint id = TiledGid.GetTileId(gid);
        if (id == 0)
            return null;

        int low = 0;
        int high = _byFirstGid.Length;
        while (low < high)
        {
            int middle = (low + high) / 2;
            if (_byFirstGid[middle].Set.FirstGid <= id)
                low = middle + 1;
            else
                high = middle;
        }

        return low == 0 ? null : _byFirstGid[low - 1];
    }

    /// <summary>Finds the tile of a cell.</summary>
    /// <param name="gid">The cell, with or without its flips.</param>
    /// <param name="tileId">The number of the tile within its set.</param>
    /// <returns>The tile set, or null when no tile set holds the tile.</returns>
    public Entry? Find(uint gid, out int tileId)
    {
        tileId = 0;
        if (Owner(gid) is not { } owner)
            return null;

        tileId = (int)TiledGid.GetTileId(gid) - owner.Set.FirstGid;
        return owner.Set.Holds(tileId) ? owner : null;
    }

    /// <summary>Describes the tile of a cell.</summary>
    /// <param name="gid">The cell.</param>
    /// <param name="layerName">The name of its layer.</param>
    /// <param name="column">The column.</param>
    /// <param name="row">The row.</param>
    /// <returns>The description, or null when no tile set holds the tile.</returns>
    public TiledTileInfo? Describe(uint gid, string layerName, int column = 0, int row = 0)
    {
        if (Find(gid, out int tileId) is not { } owner)
            return null;

        var tile = owner.Tile(tileId);
        return new TiledTileInfo
        {
            LayerName = layerName,
            Column = column,
            Row = row,
            GlobalTileId = (int)TiledGid.GetTileId(gid),
            LocalTileId = tileId,
            TilesetName = owner.Name,
            TileType = tile?.Type,
            TileProperties = tile?.Properties ?? TiledProperties.Empty,
            TilesetProperties = owner.Set.Properties,
            FlippedHorizontally = TiledGid.IsFlippedHorizontally(gid),
            FlippedVertically = TiledGid.IsFlippedVertically(gid),
            FlippedDiagonally = TiledGid.IsFlippedDiagonally(gid),
            RotatedHexagonal120 = TiledGid.IsRotatedHexagonal120(gid),
        };
    }

    /// <summary>Gives the tile objects the tiles they show.</summary>
    /// <param name="groups">The object layers.</param>
    /// <param name="warnings">Takes the objects whose tile does not exist.</param>
    /// <returns>The object layers with their tiles.</returns>
    public IReadOnlyList<TiledObjectGroup> DescribeObjects(IReadOnlyList<TiledObjectGroup> groups, TiledWarnings warnings)
    {
        return [.. groups.Select(group => group.Objects.Any(item => !TiledGid.IsEmpty(item.Gid))
            ? group with { Objects = [.. group.Objects.Select(item => WithTile(group, item))] }
            : group)];

        TiledObject WithTile(TiledObjectGroup group, TiledObject item)
        {
            if (TiledGid.IsEmpty(item.Gid))
                return item;

            var tile = Describe(item.Gid, group.Name);
            if (tile is null)
            {
                warnings.Add(
                    $"Object {item.Id} of object layer '{group.Name}' draws global tile id " +
                    $"{TiledGid.GetTileId(item.Gid)}, which none of the map's tile sets holds; the object is " +
                    "reported without its tile.");
            }

            return item with { Tile = tile };
        }
    }
}

/// <summary>A list of warnings that takes every message once.</summary>
internal sealed class TiledWarnings
{
    private readonly List<string> _all = [];
    private readonly HashSet<string> _seen = new(StringComparer.Ordinal);

    /// <summary>Creates the list.</summary>
    /// <param name="warnings">What it starts with.</param>
    public TiledWarnings(IEnumerable<string> warnings)
    {
        foreach (string warning in warnings)
            Add(warning);
    }

    /// <summary>Gets the warnings in order.</summary>
    public IReadOnlyList<string> All => _all;

    /// <summary>Adds a warning unless it is there.</summary>
    /// <param name="message">The message.</param>
    public void Add(string message)
    {
        if (_seen.Add(message))
            _all.Add(message);
    }
}
