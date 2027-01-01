using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using CodeBrix.GameEngine.Assets.Providers;
using CodeBrix.GameEngine.Drawing;
using CodeBrix.GameEngine.Drawing.Tilesheets;
using CodeBrix.GameEngine.Files;
using CodeBrix.GameEngine.Physics.Collisions;
using CodeBrix.GameEngine.Skia;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.GameEngine.Assets.Tiled; //CodeBrix (not from Gondwana)
/// <summary>
/// Makes the tilesheets of a map: it opens the pictures, draws the variants of the tiles that the map asks for
/// into them, and registers them with one region per variant.
/// </summary>
/// <remarks>
/// <see cref="Prepare"/> finds everything that can refuse a map and changes nothing; <see cref="Register"/>
/// makes the sheets. A sheet that is registered under its key already is used as it is, because its picture
/// cannot be changed any more.
/// </remarks>
internal sealed class TiledTilesheetBuilder : IDisposable
{
    // A column of variants in a sheet gets no higher than this if there is more than one: a graphics card has a
    // limit for the height of a picture.
    private const int MaxColumnHeight = 8192;

    // The variants for the opacity and the tint of layers are left out when they would need more pixels than this.
    private const long MaxTintedPixels = 1L << 26;

    private const long MaxPixels = 1L << 28;

    private static readonly GfxSamplingOptions Nearest = new(GfxFilterMode.Nearest);
    private static readonly GfxSamplingOptions Linear = new(GfxFilterMode.Linear);

    private readonly TiledMap _map;
    private readonly string _mapKey;
    private readonly Func<TiledTileset, GfxBitmap>? _imageFor;
    private readonly TiledWarnings _warnings;
    private readonly List<Plan?> _plans = [];

    /// <summary>Creates the builder for one import.</summary>
    /// <param name="map">The map.</param>
    /// <param name="mapKey">What the names of the sheets begin with.</param>
    /// <param name="imageFor">Gives the picture of a tile set; null to open it by the function of the map.</param>
    /// <param name="warnings">Takes what could not be done exactly.</param>
    public TiledTilesheetBuilder(
        TiledMap map, string mapKey, Func<TiledTileset, GfxBitmap>? imageFor, TiledWarnings warnings)
    {
        _map = map;
        _mapKey = mapKey;
        _imageFor = imageFor;
        _warnings = warnings;
        Names = TakeNames(map.Tilesets);
        Index = new TiledTilesetIndex(map.Tilesets, Names);
    }

    /// <summary>Gets the names of the tile sets, each used once.</summary>
    public IReadOnlyList<string> Names { get; }

    /// <summary>Gets the tile sets by the numbers of their tiles.</summary>
    public TiledTilesetIndex Index { get; }

    private bool Hexagonal => _map.Orientation == TiledOrientation.Hexagonal;

    /// <summary>Gives the variant that a cell shows its tile in.</summary>
    /// <param name="set">The tile set of the cell.</param>
    /// <param name="gid">The cell.</param>
    /// <param name="layer">Its layer.</param>
    /// <returns>The variant.</returns>
    public TiledTileVariant VariantOf(TiledTilesetIndex.Entry set, uint gid, TiledTileLayer layer)
    {
        uint flips = TiledGid.GetFlipFlags(gid);
        if (!Hexagonal)
        {
            flips &= ~TiledGid.RotateHexagonal120Flag;
            if (set.Set.TileWidth != set.Set.TileHeight)
                flips &= ~TiledGid.FlipDiagonallyFlag;
        }

        uint color = _plans[set.Index] is { Untinted: true } ? TiledTileVariant.NoColor : ColorOf(layer);
        return new TiledTileVariant(flips, color);
    }

    /// <summary>Opens the pictures and draws the variants.</summary>
    public void Prepare()
    {
        foreach (var set in _map.Tilesets)
            Check(set);

        for (int index = 0; index < _map.Tilesets.Count; index++)
        {
            var set = _map.Tilesets[index];
            _plans.Add(set.IsImageCollection ? null : new Plan(set, LabelOf(set, index), $"{_mapKey}#{Names[index]}"));
        }

        CollectVariants();
        foreach (var plan in _plans)
        {
            if (plan is null)
                continue;
            if (TilesheetRegistry.Instance.TryGet(plan.SheetKey, out var sheet) && sheet is not null)
                plan.Registered = sheet;
            else
                Draw(plan);
        }
    }

    /// <summary>Registers the sheets.</summary>
    /// <returns>One for each tile set of the map; null for one that holds a picture per tile.</returns>
    public IReadOnlyList<TiledImportedTileset?> Register() =>
        [.. _plans.Select((plan, index) => plan is null
            ? null
            : plan.Registered is { } sheet
                ? Adopt(plan, Names[index], sheet)
                : Register(plan, Names[index]))];

    /// <summary>Frees the pictures that did not become a sheet.</summary>
    public void Dispose()
    {
        foreach (var plan in _plans)
        {
            plan?.Bitmap?.Dispose();
            if (plan is not null)
                plan.Bitmap = null;
        }
    }

    private static uint ColorOf(TiledTileLayer layer)
    {
        uint tint = layer.TintColor is { } color
            ? ((uint)color.Alpha << 24) | ((uint)color.Red << 16) | ((uint)color.Green << 8) | color.Blue
            : TiledTileVariant.NoColor;
        // A layer with no opacity is hidden, and its tiles need no variant for that.
        if (layer.Opacity is <= 0f or >= 1f)
            return tint;
        uint alpha = (uint)MathF.Round((tint >> 24) * layer.Opacity);
        return (alpha << 24) | (tint & 0xFFFFFFu);
    }

    private static List<string> TakeNames(IReadOnlyList<TiledTileset> sets)
    {
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var next = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var names = new List<string>(sets.Count);
        for (int index = 0; index < sets.Count; index++)
        {
            string wanted = sets[index].Name.Length > 0 ? sets[index].Name : $"tileset-{index}";
            string name = wanted;
            int suffix = next.GetValueOrDefault(wanted, 2);
            while (!used.Add(name))
                name = $"{wanted}-{suffix++}";
            next[wanted] = suffix;
            names.Add(name);
        }

        return names;
    }

    private static string LabelOf(TiledTileset set, int index)
    {
        if (set.Source is not null)
            return $"Tiled tile set '{(set.DocumentPath.Length > 0 ? set.DocumentPath : set.Source)}'";
        return set.Name.Length > 0
            ? $"The inline Tiled tile set '{set.Name}'"
            : $"The inline Tiled tile set at position {index}";
    }

    private void Check(TiledTileset set)
    {
        if (!set.IsRead)
        {
            throw new InvalidOperationException(
                $"The tile set \"{set.Source}\" of the map was not read; call TiledMap.ReadTilesets before the import.");
        }

        if (set.IsImageCollection)
        {
            _warnings.Add(
                $"The tile set '{set.Name}' holds one image per tile (an image collection): no tilesheet was made of it.");
            return;
        }

        if (set.Columns <= 0)
        {
            throw new TiledMapException(
                $"The tile set '{set.Name}' declares no column count and no image size to work one out, so its tiles " +
                "cannot be located in its image.",
                set.DocumentPath);
        }

        Limit(set.TileWidth, 1, "tile width");
        Limit(set.TileHeight, 1, "tile height");
        Limit(set.Spacing, 0, "spacing");
        Limit(set.Margin, 0, "margin");

        void Limit(int value, int least, string what)
        {
            if (value < least || value > short.MaxValue)
            {
                throw new TiledMapException(
                    $"The tile set '{set.Name}' has a {what} of {value} pixels, which a tilesheet cannot have.",
                    set.DocumentPath);
            }
        }
    }

    // The variants are read from EVERY tile layer and not only from those that are imported, so that the regions of
    // a sheet depend on the map alone. A later import with another layer filter then finds what it needs.
    private void CollectVariants()
    {
        foreach (var layer in _map.TileLayers)
        {
            var seen = new HashSet<uint>();
            foreach (uint gid in layer.Gids)
            {
                if (!seen.Add(gid) || Index.Owner(gid) is not { } owner || _plans[owner.Index] is not { } plan)
                    continue;

                if (!Hexagonal && TiledGid.IsFlippedDiagonally(gid) && owner.Set.TileWidth != owner.Set.TileHeight)
                {
                    _warnings.Add(
                        $"{plan.Label} has tiles that are not square, so the diagonal flip of one or more of its cells " +
                        "was dropped; the tile is placed without it.");
                }

                plan.Variants.Add(VariantOf(owner, gid, layer));
            }
        }
    }

    private void Draw(Plan plan)
    {
        var source = plan.Bitmap = Decode(plan);
        Measure(plan, source);
        LimitVariants(plan, source);

        var variants = plan.Order();
        if (variants.Count == 1)
            return;

        plan.Bitmap = DrawVariants(plan, source, variants);
        source.Dispose();
    }

    private GfxBitmap Decode(Plan plan)
    {
        var image = plan.Set.Image!;
        GfxBitmap bitmap;
        if (_imageFor is not null)
        {
            bitmap = _imageFor(plan.Set)
                ?? throw new InvalidDataException($"{plan.Label} got no picture from the game for '{image.Source}'.");
        }
        else
        {
            using var stream = TiledXml.Open(
                new StreamOpener(_map.OpenFile ?? GameFiles.OpenRead),
                image.FileName,
                $"the image \"{image.Source}\"",
                plan.Set.DocumentPath);
            bitmap = GfxBitmap.Decode(stream)
                ?? throw new InvalidDataException($"{plan.Label} names the image '{image.Source}', which could not be decoded.");
        }

        if (image.TransparentColor is not { } transparent)
            return bitmap;

        plan.Bitmap = bitmap;
        var copy = new GfxBitmap(new GfxImageInfo(bitmap.Width, bitmap.Height, GfxColorType.Rgba8888, GfxAlphaType.Premul));
        using (var canvas = new GfxCanvas(copy))
        {
            canvas.Clear(GfxColors.Transparent);
            canvas.DrawBitmap(bitmap, 0f, 0f, Nearest);
        }

        bitmap.Dispose();
        plan.Bitmap = copy;
        copy.ApplyAlphaMask(transparent, 0);
        return copy;
    }

    // The engine cuts a region as the margin, then one tile with its padding after the other. So Tiled's margin is
    // the left and top margin of the region, and Tiled's spacing the right and bottom padding of each tile. The area
    // is one spacing wider and higher than the tiles, because the last tile of a row has no gap behind it in the
    // picture; it may reach past the picture, since every tile is inside.
    private void Measure(Plan plan, GfxBitmap source)
    {
        var set = plan.Set;
        long pitchX = set.TileWidth + set.Spacing;
        long pitchY = set.TileHeight + set.Spacing;
        long columns = set.Columns;
        long rows = set.TileCount > 0
            ? ((set.TileCount - 1L) / columns) + 1
            : Math.Max(1, (source.Height - set.Margin + set.Spacing) / pitchY);
        long tileCount = set.TileCount > 0 ? set.TileCount : columns * rows;
        long neededWidth = set.Margin + (columns * pitchX) - set.Spacing;
        long neededHeight = set.Margin + (rows * pitchY) - set.Spacing;

        if (source.Width < neededWidth || source.Height < neededHeight)
        {
            throw new TiledMapException(
                $"{plan.Label} declares {tileCount} tiles of {set.TileWidth} by {set.TileHeight} pixels in {columns} " +
                $"columns, which needs at least {neededWidth} by {neededHeight} pixels, but its image " +
                $"'{set.Image!.Source}' is {source.Width} by {source.Height} pixels.",
                set.DocumentPath);
        }

        if ((set.Image!.Width > 0 && set.Image.Width != source.Width)
            || (set.Image.Height > 0 && set.Image.Height != source.Height))
        {
            _warnings.Add(
                $"{plan.Label} declares its image as {set.Image.Width} by {set.Image.Height} pixels, but " +
                $"'{set.Image.Source}' is {source.Width} by {source.Height} pixels; the file decides.");
        }

        // All within the size of the picture plus one spacing, so they fit an int.
        plan.TileCount = (int)tileCount;
        plan.Block = new Size((int)(set.Margin + (columns * pitchX)), (int)(set.Margin + (rows * pitchY)));
        plan.Stride = new Size(Math.Max(source.Width, plan.Block.Width), Math.Max(source.Height, plan.Block.Height));
    }

    private void LimitVariants(Plan plan, GfxBitmap source)
    {
        long pixels = (long)plan.Stride.Width * plan.Stride.Height;
        long tinted = plan.Variants.Count(variant => variant.Color != TiledTileVariant.NoColor);
        if (tinted * pixels > MaxTintedPixels)
        {
            _warnings.Add(
                $"{plan.Label} has a picture of {source.Width} by {source.Height} pixels, which is too large to draw it " +
                "again for the opacity and the tint of the layers; its tiles were imported opaque and without a tint.");
            plan.Untinted = true;
            var flips = plan.Variants.Select(variant => variant with { Color = TiledTileVariant.NoColor }).ToHashSet();
            plan.Variants.Clear();
            plan.Variants.UnionWith(flips);
        }

        if (plan.Order().Count * pixels > MaxPixels)
        {
            throw new UnsupportedGameAssetException(
                $"{plan.Label} has a picture of {source.Width} by {source.Height} pixels and is used in " +
                $"{plan.Order().Count} flips and rotations, which needs a tilesheet larger than the engine makes.");
        }
    }

    private GfxBitmap DrawVariants(Plan plan, GfxBitmap source, IReadOnlyList<TiledTileVariant> variants)
    {
        var set = plan.Set;
        plan.BlocksPerColumn = Math.Max(1, MaxColumnHeight / plan.Stride.Height);
        int across = ((variants.Count - 1) / plan.BlocksPerColumn) + 1;
        int down = Math.Min(variants.Count, plan.BlocksPerColumn);
        var result = new GfxBitmap(new GfxImageInfo(
            plan.Stride.Width * across, plan.Stride.Height * down, GfxColorType.Rgba8888, GfxAlphaType.Premul));

        try
        {
            using var canvas = new GfxCanvas(result);
            canvas.Clear(GfxColors.Transparent);
            canvas.DrawBitmap(source, 0f, 0f, Nearest);

            for (int block = 1; block < variants.Count; block++)
            {
                var variant = variants[block];
                var place = plan.PlaceOf(block);
                using var filter = variant.Color == TiledTileVariant.NoColor
                    ? null
                    : GfxColorFilter.CreateBlendMode(new GfxColor(variant.Color), GfxBlendMode.Modulate);
                using var paint = new GfxPaint();
                paint.ColorFilter = filter;

                if (variant.Flips == 0u)
                {
                    canvas.DrawBitmap(source, (float)place.X, place.Y, Nearest, paint);
                    continue;
                }

                // A turn by 60 degrees hits no pixel exactly.
                bool turned = Hexagonal
                    && (variant.Flips & (TiledGid.FlipDiagonallyFlag | TiledGid.RotateHexagonal120Flag)) != 0u;
                for (int tile = 0; tile < plan.TileCount; tile++)
                {
                    int x = set.Margin + (tile % set.Columns * (set.TileWidth + set.Spacing));
                    int y = set.Margin + (tile / set.Columns * (set.TileHeight + set.Spacing));
                    canvas.Save();
                    canvas.ClipRect(GfxRect.Create(place.X + x, place.Y + y, set.TileWidth, set.TileHeight));
                    canvas.Concat(variant.Matrix(
                        Hexagonal, place.X + x + (set.TileWidth / 2f), place.Y + y + (set.TileHeight / 2f)));
                    canvas.DrawBitmap(
                        source,
                        GfxRect.Create(x, y, set.TileWidth, set.TileHeight),
                        GfxRect.Create(set.TileWidth / -2f, set.TileHeight / -2f, set.TileWidth, set.TileHeight),
                        turned ? Linear : Nearest,
                        paint);
                    canvas.Restore();
                }
            }

            return result;
        }
        catch
        {
            result.Dispose();
            throw;
        }
    }

    private TiledImportedTileset Register(Plan plan, string name)
    {
        var set = plan.Set;
        var sheet = TilesheetRegistry.Instance.LoadFromBitmap(plan.SheetKey, plan.Bitmap!);
        plan.Bitmap = null; // it is the sheet's now
        var overhang = MeasureOverhang(set);
        var regions = new Dictionary<TiledTileVariant, string>();
        var variants = plan.Order();

        for (int block = 0; block < variants.Count; block++)
        {
            var region = sheet.AddRegion(
                variants[block].RegionName,
                new Rectangle(plan.PlaceOf(block), plan.Block),
                new Size(set.TileWidth, set.TileHeight),
                new Spacing(0, 0, set.Spacing, set.Spacing),
                new Spacing(set.Margin, set.Margin, 0, 0),
                overhang);
            SetCollisionShapes(plan, region, variants[block]);
            regions[variants[block]] = region.Name;
        }

        return new TiledImportedTileset(name, sheet, set.Columns, plan.TileCount, regions);
    }

    private TiledImportedTileset Adopt(Plan plan, string name, Tilesheet sheet)
    {
        var regions = new Dictionary<TiledTileVariant, string>();
        foreach (var variant in plan.Order())
        {
            if (sheet.GetRegion(variant.RegionName) is null)
            {
                _warnings.Add(
                    $"The tilesheet already registered as '{plan.SheetKey}' carries no region '{variant.RegionName}', so " +
                    "the map's cells that need it were left empty.");
                continue;
            }

            regions[variant] = variant.RegionName;
        }

        var tiles = sheet.GetRegion(TiledMap.TilesRegionName);
        int columns = tiles is { Columns: > 0 } ? tiles.Columns : plan.Set.Columns;
        if (columns != plan.Set.Columns)
        {
            _warnings.Add(
                $"The tilesheet already registered as '{plan.SheetKey}' lays its tiles out in {columns} columns, while " +
                $"{plan.Label} declares {plan.Set.Columns}; the registered sheet decides where a tile is.");
        }

        int count = columns * (tiles is { Rows: > 0 } ? tiles.Rows : 1);
        if (plan.Set.TileCount > 0)
            count = Math.Min(count, plan.Set.TileCount);
        return new TiledImportedTileset(name, sheet, columns, count, regions);
    }

    // Tiled puts a tile that is not as large as a cell on the bottom left corner of the cell, and the tile offset
    // moves it from there. The overhang says how far the picture goes beyond the cell on each side; it is negative
    // where the picture ends inside.
    private Spacing MeasureOverhang(TiledTileset set)
    {
        int x = Math.Clamp(set.TileOffset.X, -short.MaxValue, short.MaxValue);
        int y = Math.Clamp(set.TileOffset.Y, -short.MaxValue, short.MaxValue);
        return new Spacing(-x, set.TileHeight - _map.TileHeight - y, set.TileWidth - _map.TileWidth + x, y);
    }

    private void SetCollisionShapes(Plan plan, TilesheetRegion region, TiledTileVariant variant)
    {
        var set = plan.Set;
        int dropped = 0;
        foreach (var tile in set.Tiles)
        {
            if (!tile.HasCollisionShapes || tile.Id >= plan.TileCount)
                continue;

            bool turned = Hexagonal
                && (variant.Flips & (TiledGid.FlipDiagonallyFlag | TiledGid.RotateHexagonal120Flag)) != 0u;
            if (tile.Collision!.Objects is not [{ Shape: TiledShape.Rectangle, Rotation: 0f } shape]
                || shape.Bounds.Width <= 0f || shape.Bounds.Height <= 0f || turned)
            {
                dropped++;
                continue;
            }

            region.SetFrameCollisionAdjust(
                tile.Id % set.Columns, tile.Id / set.Columns, InsetsOf(shape.Bounds, variant.Flips, set));
        }

        if (dropped > 0)
        {
            _warnings.Add(
                $"{plan.Label} gives {dropped} of its tiles collision shapes other than one plain rectangle; an engine " +
                "tile collides as a rectangle, so the shapes were not imported.");
        }
    }

    // How far the shape is inside the picture of the tile on each side, after the flips of the variant.
    private static CollisionAdjust InsetsOf(RectangleF shape, uint flips, TiledTileset set)
    {
        if ((flips & TiledGid.FlipDiagonallyFlag) != 0u)
            shape = new RectangleF(shape.Y, shape.X, shape.Height, shape.Width);
        float left = shape.X;
        float top = shape.Y;
        float right = set.TileWidth - shape.Right;
        float bottom = set.TileHeight - shape.Bottom;
        if ((flips & TiledGid.FlipHorizontallyFlag) != 0u)
            (left, right) = (right, left);
        if ((flips & TiledGid.FlipVerticallyFlag) != 0u)
            (top, bottom) = (bottom, top);
        return new CollisionAdjust(Whole(top), Whole(bottom), Whole(left), Whole(right));

        static int Whole(float value) => (int)Math.Clamp(MathF.Round(value), -1e6f, 1e6f);
    }

    private sealed class Plan(TiledTileset set, string label, string sheetKey)
    {
        public TiledTileset Set { get; } = set;

        public string Label { get; } = label;

        public string SheetKey { get; } = sheetKey;

        public HashSet<TiledTileVariant> Variants { get; } = [];

        public bool Untinted { get; set; }

        public Tilesheet? Registered { get; set; }

        public GfxBitmap? Bitmap { get; set; }

        public int TileCount { get; set; }

        public Size Block { get; set; }

        public Size Stride { get; set; }

        public int BlocksPerColumn { get; set; } = 1;

        // The plain tiles first, then the flips, then what has a colour.
        public IReadOnlyList<TiledTileVariant> Order() =>
            [TiledTileVariant.Plain, .. Variants
                .Where(variant => variant != TiledTileVariant.Plain)
                .OrderBy(variant => variant.Color != TiledTileVariant.NoColor)
                .ThenBy(variant => variant.Color)
                .ThenBy(variant => variant.Flips)];

        public Point PlaceOf(int block) =>
            new(block / BlocksPerColumn * Stride.Width, block % BlocksPerColumn * Stride.Height);
    }
}
