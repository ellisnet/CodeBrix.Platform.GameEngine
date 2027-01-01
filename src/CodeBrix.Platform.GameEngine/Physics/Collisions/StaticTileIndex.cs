using System.Drawing;
using CodeBrix.Platform.GameEngine.Drawing;
using CodeBrix.Platform.GameEngine.Drawing.Collisions;
using CodeBrix.Platform.GameEngine.Drawing.Coordinates;
using CodeBrix.Platform.GameEngine.Drawing.Tilesheets;
using CodeBrix.Platform.GameEngine.Scenes;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.Platform.GameEngine.Physics.Collisions; //was previously: Gondwana.Physics.Collisions;
/// <summary>
/// Finds the fixed tiles near a place without walking all of them. World space is divided into square
/// buckets, each holding the numbers of the colliders that touch it. The number is the place of the
/// collider in the registry's own set, because the order in which overlapping solids are visited
/// decides how a sprite is pushed out of them.
/// </summary>
/// <remarks>
/// An index is a snapshot. The registry makes a new one when a static collider is added or removed,
/// when a tile changes its bounds, or when <see cref="Matches"/> says that the layer or a region of a
/// tilesheet has changed. The candidates are always tested against their live bounds by the caller.
/// </remarks>
internal sealed class StaticTileIndex
{
    private const int BucketSize = 64;
    private const int MaximumBuckets = 64;

    private readonly Dictionary<(int X, int Y), List<int>> _buckets = [];
    private readonly List<int> _always = [];
    private readonly List<int> _candidates = [];
    private readonly ICollider[] _colliders;
    private readonly Dictionary<(Tilesheet Sheet, string Region), (Size Size, Spacing Overhang)> _regions = [];
    private readonly (int Width, int Height, Point Origin, ISceneLayerCoordinates Coordinates) _geometry;

    /// <summary>
    /// Builds the index for the present static colliders of a layer.
    /// </summary>
    /// <param name="layer">The layer whose tiles are indexed.</param>
    /// <param name="colliders">The registry's static set, in its own order.</param>
    /// <param name="version">The registry's version before this call, kept for the registry.</param>
    internal StaticTileIndex(SceneLayer layer, HashSet<ICollider> colliders, int version)
    {
        Version = version;
        _geometry = GeometryOf(layer);
        _colliders = [.. colliders];

        for (int i = 0; i < _colliders.Length; i++)
        {
            // Only plain tiles of this layer tell the registry when they change. Any other static
            // collider may move without notice, so it stays a candidate everywhere.
            if (_colliders[i] is not TileCollider { Owner: SceneLayerTile tile } collider ||
                tile.GetType() != typeof(SceneLayerTile) ||
                !ReferenceEquals(tile.SceneLayer, layer) ||
                !ReferenceEquals(tile.Collider, collider) ||
                !TryGetRange(collider.BoundsWorldPx, out var range))
            {
                _always.Add(i);
                continue;
            }

            var frame = tile.CurrentFrame;
            if (frame.Tilesheet is not null)
                _regions[(frame.Tilesheet, frame.RegionName)] = (frame.TileSize, frame.Overhang);

            for (int y = range.Top; y < range.Bottom; y++)
            {
                for (int x = range.Left; x < range.Right; x++)
                {
                    if (!_buckets.TryGetValue((x, y), out var bucket))
                        _buckets.Add((x, y), bucket = []);

                    bucket.Add(i);
                }
            }
        }
    }

    /// <summary>Gets the registry version the index was built for.</summary>
    internal int Version { get; }

    /// <summary>Gets the collider with the given number.</summary>
    /// <param name="ordinal">A number from <see cref="Candidates"/>.</param>
    internal ICollider this[int ordinal] => _colliders[ordinal];

    /// <summary>
    /// Tells whether the tiles still are where they were when the index was built, as far as that
    /// depends on the layer and on the regions of their tilesheets.
    /// </summary>
    /// <param name="layer">The layer the index was built for.</param>
    internal bool Matches(SceneLayer layer)
    {
        if (_geometry != GeometryOf(layer))
            return false;

        // A region can be edited or replaced without a new frame for any tile.
        foreach (var (key, geometry) in _regions)
        {
            var region = key.Sheet.GetRegion(key.Region);
            if (geometry != (region?.TileSize ?? Size.Empty, region?.Overhang ?? Spacing.None))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Converts world bounds to a range of buckets.
    /// </summary>
    /// <param name="bounds">The bounds in world pixels.</param>
    /// <param name="range">The buckets the bounds touch; right and bottom are excluded.</param>
    /// <returns>
    /// <see langword="false"/> when the bounds are empty, not finite, or touch so many buckets that the
    /// index would not help.
    /// </returns>
    internal static bool TryGetRange(in Aabb bounds, out Rectangle range)
    {
        range = default;

        if (!(bounds.MinX >= int.MinValue && bounds.MinY >= int.MinValue &&
              bounds.MaxX <= int.MaxValue && bounds.MaxY <= int.MaxValue))
            return false;

        range = Rectangle.FromLTRB(
            (int)Math.Floor((double)bounds.MinX / BucketSize),
            (int)Math.Floor((double)bounds.MinY / BucketSize),
            (int)Math.Ceiling((double)bounds.MaxX / BucketSize),
            (int)Math.Ceiling((double)bounds.MaxY / BucketSize));

        return range.Width > 0 && range.Height > 0 && (long)range.Width * range.Height <= MaximumBuckets;
    }

    /// <summary>
    /// Gets the numbers of all colliders that may touch a range of buckets, each once and in the order
    /// of the registry. The list belongs to the index and is valid until the next call.
    /// </summary>
    /// <param name="range">The range from <see cref="TryGetRange"/>.</param>
    internal List<int> Candidates(Rectangle range)
    {
        _candidates.Clear();

        for (int y = range.Top; y < range.Bottom; y++)
        {
            for (int x = range.Left; x < range.Right; x++)
            {
                if (_buckets.TryGetValue((x, y), out var bucket))
                    _candidates.AddRange(bucket);
            }
        }

        // these are in order already
        if (_candidates.Count == 0)
            return _always;

        _candidates.AddRange(_always);
        _candidates.Sort();

        int count = 0;
        for (int i = 0; i < _candidates.Count; i++)
        {
            if (i == 0 || _candidates[i] != _candidates[i - 1])
                _candidates[count++] = _candidates[i];
        }

        _candidates.RemoveRange(count, _candidates.Count - count);
        return _candidates;
    }

    private static (int, int, Point, ISceneLayerCoordinates) GeometryOf(SceneLayer layer) =>
        (layer.TileWidth, layer.TileHeight, layer.OriginPx, layer.CoordinateSystem);
}
