using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using CodeBrix.GameEngine.Assets.Providers;
using CodeBrix.GameEngine.Drawing;
using CodeBrix.GameEngine.Physics.Collisions;
using CodeBrix.GameEngine.Scenes;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.GameEngine.Assets.Tiled; //CodeBrix (not from Gondwana)
/// <summary>Makes scene layers and tilesheets of a <see cref="TiledMap"/>.</summary>
/// <remarks>
/// <para>
/// Everything that can refuse a map is looked at first; only then are sheets registered and layers added.
/// </para>
/// <para>
/// The collision type of a tile comes from the tilesheet where it can: the first cell that uses a frame decides
/// what the frame collides as, and every other cell takes it from there. Only a cell for which the selector of the
/// game answers differently gets a type of its own.
/// </para>
/// </remarks>
internal static class TiledMapImporter
{
    // The pixels of a layer are counted in int.
    private const long MaxLayerExtent = 1 << 30;

    // One import at a time: two threads that import maps with the same key would both draw a sheet, and registering
    // the second one would dispose the first while the tiles of the first map still show it.
    private static readonly Lock Gate = new();

    /// <summary>Imports a map.</summary>
    /// <param name="map">The map.</param>
    /// <param name="mapKey">What the names of the sheets begin with.</param>
    /// <param name="scene">The scene.</param>
    /// <param name="options">The options, or null.</param>
    /// <param name="imageFor">Gives the picture of a tile set; null to open it by the function of the map.</param>
    /// <returns>What was made.</returns>
    public static TiledMapImport Import(
        TiledMap map, string mapKey, Scene scene, TiledMapImportOptions? options, Func<TiledTileset, GfxBitmap>? imageFor)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mapKey);
        ArgumentNullException.ThrowIfNull(scene);
        options ??= new TiledMapImportOptions();
        if (options.CollisionProfileName is { } profile)
        {
            if (string.IsNullOrWhiteSpace(profile))
                throw new ArgumentException("The collision profile name of a Tiled import must not be empty.", nameof(options));
            // A layer looks these up when it gets the profile; a group that is missing must show up before that.
            var found = scene.CollisionProfiles.Get(profile);
            _ = found.ResolveCollisionGroup(scene.CollisionGroups);
            _ = found.ResolveCollidesWith(scene.CollisionGroups);
        }

        lock (Gate)
        {
            var warnings = new TiledWarnings(map.Warnings);
            using var builder = new TiledTilesheetBuilder(map, mapKey, imageFor, warnings);
            var layers = new List<(TiledTileLayer Layer, TiledGridPlan Plan)>();
            CheckGrid(map);
            foreach (var layer in map.TileLayers)
            {
                if (options.LayerFilter is not null && !options.LayerFilter(layer.Name))
                    continue;
                CheckTiles(layer, builder.Index);
                layers.Add((layer, Plan(map, layer)));
            }

            builder.Prepare();

            // From here on, things change.
            var session = new Session(map, scene, options, warnings, builder, builder.Register());
            return new TiledMapImport
            {
                Scene = scene,
                Layers = [.. layers.Select(entry => session.AddLayer(entry.Layer, entry.Plan))],
                LayerNames = [.. layers.Select(entry => entry.Layer.Name)],
                Tilesheets = [.. session.Sets.Where(set => set is not null).Select(set => set!.Sheet)],
                ObjectGroups = options.ImportObjectLayers ? builder.Index.DescribeObjects(map.ObjectGroups, warnings) : [],
                ImageLayers = map.ImageLayers,
                MapSizePx = TiledGridPlan.MapSize(map),
                TileSize = new Size(map.TileWidth, map.TileHeight),
                CoordinateSystem = layers.Count > 0 ? layers[0].Plan.System : TiledGridPlan.SystemOf(map),
                AnimatedTiles = session.AnimatedTiles(),
                Warnings = warnings.All,
            };
        }
    }

    // The map may have been made by the game and not by the reader, so nothing about its numbers is certain.
    private static void CheckGrid(TiledMap map)
    {
        if (map.TileWidth is < 1 or > short.MaxValue || map.TileHeight is < 1 or > short.MaxValue)
        {
            throw new TiledMapException(
                $"The cells of the Tiled map are {map.TileWidth} by {map.TileHeight} pixels, which a scene layer cannot have.",
                map.DocumentPath);
        }
    }

    private static TiledGridPlan Plan(TiledMap map, TiledTileLayer layer)
    {
        if (layer.Width < 0 || layer.Height < 0 || (long)layer.Width * layer.Height != layer.Gids.Length)
        {
            throw new TiledMapException(
                $"The tile layer '{layer.Name}' is {layer.Width} x {layer.Height} cells large, but it holds " +
                $"{layer.Gids.Length} cells.",
                map.DocumentPath);
        }

        var plan = TiledGridPlan.For(map, layer);
        long columns = (long)layer.Width + plan.ExtraColumns;
        long rows = (long)layer.Height + plan.ExtraRows;
        if (columns * rows > TiledMap.MaxLayerCells)
        {
            throw new TiledMapException(
                $"The tile layer '{layer.Name}' ({layer.Width} x {layer.Height} cells) needs {columns} x {rows} cells in " +
                $"the engine, more than the {TiledMap.MaxLayerCells} cells a layer may have.",
                map.DocumentPath);
        }

        if (columns * map.TileWidth > MaxLayerExtent || rows * map.TileHeight > MaxLayerExtent
            || Math.Abs(plan.OriginX) > MaxLayerExtent || Math.Abs(plan.OriginY) > MaxLayerExtent)
        {
            throw new TiledMapException(
                $"The tile layer '{layer.Name}' reaches further than {MaxLayerExtent} pixels.", map.DocumentPath);
        }

        return plan;
    }

    private static void CheckTiles(TiledTileLayer layer, TiledTilesetIndex index)
    {
        var seen = new HashSet<uint>();
        foreach (uint gid in layer.Gids)
        {
            if (seen.Add(gid) && index.Find(gid, out _) is { Set.IsImageCollection: true } owner)
            {
                throw new UnsupportedGameAssetException(
                    $"The tile layer '{layer.Name}' uses the tile set '{owner.Name}', which holds one image per tile (an " +
                    "image collection); an engine tilesheet cuts its tiles from one grid image.");
            }
        }
    }

    private readonly record struct TileKey(int Set, TiledTileVariant Variant, int TileId);

    // What all cells with one number in one layer have in common.
    private sealed record Placement(
        Frame Frame, TiledTileInfo Info, TileKey Key, TiledImportedTileset Set, TiledTile? Tile);

    private sealed class Session(
        TiledMap map,
        Scene scene,
        TiledMapImportOptions options,
        TiledWarnings warnings,
        TiledTilesheetBuilder builder,
        IReadOnlyList<TiledImportedTileset?> sets)
    {
        private readonly Dictionary<TileKey, TileCollisionType> _frameCollisionTypes = [];
        private readonly Dictionary<TileKey, (TiledAnimatedTile Tile, List<SceneLayerTile> Cells)> _animated = [];

        public IReadOnlyList<TiledImportedTileset?> Sets => sets;

        public IReadOnlyList<TiledAnimatedTile> AnimatedTiles() =>
            [.. _animated.Values.Select(entry => entry.Tile with { Tiles = entry.Cells })];

        public SceneLayer AddLayer(TiledTileLayer layer, TiledGridPlan plan)
        {
            // A layer of an infinite map may be without any cell; a scene layer may not.
            var sceneLayer = scene.AddLayer(
                columnCount: Math.Max(layer.Width + plan.ExtraColumns, 1),
                rowCount: Math.Max(layer.Height + plan.ExtraRows, 1),
                width: map.TileWidth,
                height: map.TileHeight,
                zOrder: options.ZOrderBase + layer.DocumentIndex,
                parallax: ParallaxOf(layer),
                coordinateSystem: plan.System);

            sceneLayer.Visible = layer.Visible && layer.Opacity > 0f;

            // The origin of a scene layer is taken OFF the place of its tiles.
            sceneLayer.OriginPx = new Point(-Whole(plan.OriginX + layer.OffsetX), -Whole(plan.OriginY + layer.OffsetY));
            if (options.CollisionProfileName is { } profile)
                sceneLayer.DefaultTileCollisionProfile = profile;

            var placements = new Dictionary<uint, Placement?>();
            int index = 0;
            for (int row = 0; row < layer.Height; row++)
            {
                for (int column = 0; column < layer.Width; column++, index++)
                {
                    uint gid = layer.Gids[index];
                    if (TiledGid.IsEmpty(gid))
                        continue;
                    if (!placements.TryGetValue(gid, out var placement))
                        placements[gid] = placement = Place(layer, gid);
                    if (placement is not null)
                        Assign(sceneLayer, plan.Cell(column, row), placement, column, row);
                }
            }

            return sceneLayer;
        }

        private static int Whole(double value) => (int)Math.Clamp(Math.Round(value), -MaxLayerExtent, MaxLayerExtent);

        private float ParallaxOf(TiledTileLayer layer)
        {
            if (layer.ParallaxX != layer.ParallaxY)
            {
                warnings.Add(
                    $"Layer '{layer.Name}' scrolls at {layer.ParallaxX} horizontally and {layer.ParallaxY} vertically; the " +
                    "engine has one parallax factor per layer, so the horizontal one was used.");
            }

            // A layer that says nothing about parallax takes the value of the options.
            return layer.ParallaxX == 1f && layer.ParallaxY == 1f ? options.Parallax : layer.ParallaxX;
        }

        private Placement? Place(TiledTileLayer layer, uint gid)
        {
            uint globalTileId = TiledGid.GetTileId(gid);
            if (builder.Index.Owner(gid) is not { } owner || sets[owner.Index] is not { } set)
            {
                warnings.Add(
                    $"Global tile id {globalTileId} belongs to none of the map's tile sets; every cell holding it was left " +
                    "empty.");
                return null;
            }

            int tileId = (int)globalTileId - owner.Set.FirstGid;
            if (!set.Contains(tileId))
            {
                warnings.Add(
                    $"Global tile id {globalTileId} is past the end of tile set '{set.Name}', which holds {set.TileCount} " +
                    "tiles; every cell holding it was left empty.");
                return null;
            }

            // The sheet of a tile set that was registered before may lack a region; the builder has said so.
            var variant = builder.VariantOf(owner, gid, layer);
            if (!set.Regions.TryGetValue(variant, out string? region))
                return null;

            var tile = owner.Tile(tileId);
            return new Placement(
                new Frame(set.Sheet, region, tileId % set.Columns, tileId / set.Columns),
                new TiledTileInfo
                {
                    LayerName = layer.Name,
                    GlobalTileId = (int)globalTileId,
                    LocalTileId = tileId,
                    TilesetName = set.Name,
                    TileType = tile?.Type,
                    TileProperties = tile?.Properties ?? TiledProperties.Empty,
                    TilesetProperties = owner.Set.Properties,
                    FlippedHorizontally = TiledGid.IsFlippedHorizontally(gid),
                    FlippedVertically = TiledGid.IsFlippedVertically(gid),
                    FlippedDiagonally = TiledGid.IsFlippedDiagonally(gid),
                    RotatedHexagonal120 = TiledGid.IsRotatedHexagonal120(gid),
                },
                new TileKey(owner.Index, variant, tileId),
                set,
                tile);
        }

        private void Assign(SceneLayer sceneLayer, Point cell, Placement placement, int column, int row)
        {
            if (sceneLayer[cell.X, cell.Y] is not { } tile)
                return;

            bool firstUse = !_frameCollisionTypes.TryGetValue(placement.Key, out var frameType);
            var cellType = frameType;
            if (firstUse || options.CollisionSelector is not null)
            {
                var info = placement.Info with { Column = column, Row = row };
                cellType = options.CollisionSelector is { } selector ? selector(info) : TiledCollisionDefaults.Resolve(info);
            }

            if (firstUse)
            {
                frameType = cellType;
                _frameCollisionTypes[placement.Key] = frameType;
                if (frameType != TileCollisionType.None)
                {
                    placement.Set.Sheet.GetRegion(placement.Frame.RegionName)
                        ?.SetFrameCollisionType(placement.Frame.XTile, placement.Frame.YTile, frameType);
                }
            }

            tile.CurrentFrame = placement.Frame;
            if (cellType != frameType)
                tile.CollisionType = cellType;
            if (placement.Tile is { Animation.Count: > 0 })
                Animate(placement, tile);
        }

        private void Animate(Placement placement, SceneLayerTile tile)
        {
            if (!_animated.TryGetValue(placement.Key, out var entry))
            {
                entry = (
                    new TiledAnimatedTile
                    {
                        Tilesheet = placement.Set.Sheet,
                        LocalTileId = placement.Key.TileId,
                        Frames = [.. placement.Tile!.Animation
                            .Where(frame => placement.Set.Contains(frame.TileId))
                            .Select(frame => new TiledAnimatedFrame(
                                new Frame(
                                    placement.Set.Sheet,
                                    placement.Frame.RegionName,
                                    frame.TileId % placement.Set.Columns,
                                    frame.TileId / placement.Set.Columns),
                                frame.DurationSeconds))],
                    },
                    []);
                _animated[placement.Key] = entry;
            }

            entry.Cells.Add(tile);
        }
    }
}
