using System;
using System.Collections.Generic;
using System.Drawing;
using CodeBrix.Platform.GameEngine.Drawing;
using CodeBrix.Platform.GameEngine.Drawing.Coordinates;
using CodeBrix.Platform.GameEngine.Drawing.Tilesheets;

namespace CodeBrix.Platform.GameEngine.Scenes; //CodeBrix (not from Gondwana)

/// <summary>
/// Finds what a layer shows in a frame that is drawn completely, in drawing order, without sorting tiles that are
/// in order already.
/// </summary>
/// <remarks>
/// <para>
/// The order is that of <see cref="SceneLayer.GetDrawablesInWorldRect"/>. Within one Z-order the tiles come first,
/// because their position is fixed (<see cref="Tile.CompareTo"/>), then the sprites, then the drawings
/// (<see cref="DrawOrder"/>); so the tiles and the rest can be sorted apart and put together by their Z-orders.
/// </para>
/// <para>
/// <strong>What is kept.</strong> An orthogonal layer is in drawing order cell by cell, so nothing is kept for it:
/// the tiles are read from the grid in every frame. For the other layers the list of their tiles is kept, for as
/// long as it would come out the same. Sprites and drawings are looked up in every frame. The list says which
/// tiles are drawn, where in the world, and in which order; what a tile looks like, whether it is visible, and
/// where the camera puts it on the screen is asked in every frame.
/// </para>
/// </remarks>
internal sealed class LayerFrameQuery(SceneLayer layer)
{
    /// <summary>A tile of the kept list.</summary>
    /// <param name="Tile">The tile.</param>
    /// <param name="World">Its rectangle in the world, with its overhang and before it is repeated.</param>
    /// <param name="Instance">Its repetition on a wrapped layer.</param>
    internal readonly record struct Entry(SceneLayerTile Tile, Rectangle World, WrappedDrawable? Instance);

    /// <summary>Everything besides the tiles and their frames that decides which tiles are listed, and how.</summary>
    private readonly record struct Layout(
        Rectangle WorldRect,
        ISceneLayerCoordinates Coordinates,
        SceneLayerTile[,] Tiles,
        int TileWidth,
        int TileHeight,
        Point Origin,
        bool WrapsHorizontally,
        bool WrapsVertically,
        int Arrangement);

    private readonly record struct Source(Tilesheet Sheet, string RegionName, TilesheetRegion? Region, Spacing Overhang);

    private readonly record struct SortKey(int ZOrder, float Location, float X, long CreationNumber, float OffsetY, float OffsetX)
        : IComparable<SortKey>
    {
        public int CompareTo(SortKey other)
        {
            int result = ZOrder.CompareTo(other.ZOrder);

            if (result == 0)
                result = Location.CompareTo(other.Location);

            if (result == 0)
                result = X.CompareTo(other.X);

            if (result == 0)
                result = CreationNumber.CompareTo(other.CreationNumber);

            if (result == 0)
                result = OffsetY.CompareTo(other.OffsetY);

            return result == 0 ? OffsetX.CompareTo(other.OffsetX) : result;
        }
    }

    private sealed class KeptList
    {
        public Layout Layout;
        public Entry[] Entries = [];
        public long LastUse;
    }

    // One for each view that shows the layer; more views than this only list their tiles again.
    private const int MaxKeptLists = 4;

    // The limit of SceneLayer.GetDrawablesInWorldRect, too.
    private const int MaxInstances = 1_000_000;

    private readonly List<KeptList> _kept = [];
    private readonly List<Source> _sources = [];
    private readonly List<IDrawable> _others = [];
    private int _sourcesArrangement = -1;
    private long _uses;

    /// <summary>The number of times the tiles of the layer were listed. For tests.</summary>
    internal int ListCount { get; private set; }

    /// <summary>The visible sprites and drawings, in drawing order.</summary>
    internal List<IDrawable> Others => _others;

    /// <summary>
    /// Whether the tiles are to be read from <see cref="Cells"/> of the grid, row by row, rather than from
    /// <see cref="Tiles"/>.
    /// </summary>
    internal bool IsGrid { get; private set; }

    /// <summary>The grid cells to read, within the grid. The last ones are included.</summary>
    internal (int MinX, int MinY, int MaxX, int MaxY) Cells { get; private set; }

    /// <summary>The tiles in drawing order, visible or not.</summary>
    internal Entry[] Tiles { get; private set; } = [];

    /// <summary>
    /// Finds the content of the layer in a world rectangle.
    /// </summary>
    /// <param name="worldRect">The world rectangle, in pixels.</param>
    /// <exception cref="InvalidOperationException">
    /// Thrown when a wrapped layer is repeated too often within the rectangle.
    /// </exception>
    internal void Prepare(Rectangle worldRect)
    {
        bool wraps = layer.WrapHorizontally || layer.WrapVertically;
        IsGrid = false;
        Tiles = [];
        Cells = (0, 0, -1, -1);

        if (layer.IsPixelLayer)
        {
            // It has no tiles to draw.
        }
        else if (!wraps && layer.CoordinateSystem is OrthogonalCoordinates orthogonal && !layer.HasTileZOrders)
        {
            var (minX, minY, maxX, maxY) = orthogonal.GetCellRange(layer, worldRect);
            IsGrid = true;
            Cells = (
                Math.Max(minX, 0),
                Math.Max(minY, 0),
                Math.Min(maxX, layer.GridColumnCount - 1),
                Math.Min(maxY, layer.GridRowCount - 1));
        }
        else
        {
            Tiles = GetTiles(worldRect, wraps).Entries;
        }

        _others.Clear();

        if (wraps)
            layer.AddWrappedSpritesAndDrawings(_others, worldRect);
        else
            layer.AddSpritesAndDrawings(_others, worldRect);

        _others.Sort(wraps ? SceneLayer.WrappedDrawableOrder : SceneLayer.DrawableOrder);
    }

    private KeptList GetTiles(Rectangle worldRect, bool wraps)
    {
        // Looks at the sheets first: that can notice a change, too.
        int arrangement = CheckSources();
        var layout = new Layout(
            worldRect,
            layer.CoordinateSystem,
            layer.TileArray,
            layer.TileWidth,
            layer.TileHeight,
            layer.OriginPx,
            layer.WrapHorizontally,
            layer.WrapVertically,
            arrangement);
        KeptList? oldest = null;

        foreach (var kept in _kept)
        {
            if (kept.Layout.Equals(layout))
            {
                kept.LastUse = ++_uses;
                return kept;
            }

            if (oldest is null || kept.LastUse < oldest.LastUse)
                oldest = kept;
        }

        if (_kept.Count < MaxKeptLists)
        {
            oldest = new KeptList();
            _kept.Add(oldest);
        }

        // Not valid until it is complete: listing can throw for a layer that cannot be repeated.
        oldest!.Layout = default;
        ListTiles(oldest, worldRect, wraps);
        oldest.Layout = layout;
        oldest.LastUse = ++_uses;
        ListCount++;
        return oldest;
    }

    /// <summary>
    /// Finds out whether the frames of all tiles still have the overhang they had. A game can change it on the
    /// tilesheet region, without touching a tile.
    /// </summary>
    /// <returns>The number of the present arrangement of the tiles.</returns>
    private int CheckSources()
    {
        if (_sourcesArrangement == layer.TileArrangement)
        {
            bool same = true;

            foreach (var source in _sources)
            {
                var region = source.Sheet.GetRegion(source.RegionName);

                if (ReferenceEquals(region, source.Region) && (region is null || region.Overhang.Equals(source.Overhang)))
                    continue;

                same = false;
                break;
            }

            if (same)
                return _sourcesArrangement;

            layer.TilesRearranged();
        }

        // Read before the tiles: a change that comes in between is seen by the next frame.
        int arrangement = layer.TileArrangement;
        _sources.Clear();
        Tilesheet? lastSheet = null;
        string? lastName = null;

        foreach (var tile in layer.TileArray)
        {
            if (tile is null)
                continue;

            var frame = tile.frame;

            if (frame.Tilesheet is null || (ReferenceEquals(frame.Tilesheet, lastSheet) && ReferenceEquals(frame.RegionName, lastName)))
                continue;

            lastSheet = frame.Tilesheet;
            lastName = frame.RegionName;

            if (_sources.Exists(source => ReferenceEquals(source.Sheet, lastSheet) && source.RegionName == lastName))
                continue;

            var region = lastSheet.GetRegion(lastName);
            _sources.Add(new Source(lastSheet, lastName, region, region?.Overhang ?? Spacing.None));
        }

        return _sourcesArrangement = arrangement;
    }

    private void ListTiles(KeptList kept, Rectangle worldRect, bool wraps)
    {
        var entries = new List<Entry>();
        var keys = new List<SortKey>();

        if (wraps)
        {
            var period = layer.GetPeriod();

            foreach (var tile in layer.TileArray)
            {
                if (tile is null)
                    continue;

                var world = tile.DrawLocationWorld;
                int top = world.Top + tile.Overhang.Top;

                foreach (var offset in period.Offsets(world, worldRect))
                {
                    if (entries.Count == MaxInstances)
                        throw new InvalidOperationException("Too many visible wrapped instances.");

                    entries.Add(new Entry(tile, world, new WrappedDrawable(tile, layer, offset)));
                    keys.Add(new SortKey(tile.zOrder, top + offset.Y, world.Left + offset.X, tile.CreationNumber, offset.Y, offset.X));
                }
            }
        }
        else
        {
            var queryRect = layer.GetQueryRect(worldRect);

            foreach (var tile in layer.CoordinateSystem.GetSceneLayerTilesInPixelRange(layer, worldRect, includeOverhang: true))
            {
                var world = tile.DrawLocationWorld;

                if (!world.IntersectsWith(queryRect))
                    continue;

                entries.Add(new Entry(tile, world, null));
                keys.Add(new SortKey(tile.zOrder, world.Top + tile.Overhang.Top, tile.sceneLayerCoordinates.X, tile.CreationNumber, 0, 0));
            }
        }

        var sortKeys = keys.ToArray();
        kept.Entries = entries.ToArray();
        bool sorted = true;

        for (int i = 1; i < sortKeys.Length && sorted; i++)
            sorted = sortKeys[i - 1].CompareTo(sortKeys[i]) <= 0;

        if (!sorted)
            Array.Sort(sortKeys, kept.Entries);
    }
}
