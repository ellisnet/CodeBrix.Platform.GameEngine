using System.Drawing;
using Microsoft.Extensions.Logging;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.GameEngine.Assets;
using CodeBrix.GameEngine.Assets.Providers;
using CodeBrix.GameEngine.Physics.Collisions;
using CodeBrix.GameEngine.Skia;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.GameEngine.Drawing.Tilesheets; //was previously: Gondwana.Drawing.Tilesheets;
/// <summary>
/// Represents a tilesheet image and metadata for rendering tiles.
/// </summary>
public sealed class Tilesheet : IDisposable
{
    /// <summary>
    /// Occurs when this tilesheet is disposed.
    /// </summary>
    public event Action<Tilesheet>? Disposed;

    // Name lookup for Regions, kept in step by AddRegion and RemoveRegion so that GetRegion does
    // not have to scan. Regions is a public list, so the index is only ever a cache: each entry
    // remembers the position it was built from, a lookup checks that the position still holds the
    // same region, and the index is rebuilt whenever the list moved underneath it.
    private readonly Dictionary<string, (int Position, TilesheetRegion Region)> _regionIndex =
        new(StringComparer.OrdinalIgnoreCase);
    private int _indexedRegionCount = -1;

    #region ctors

    private Tilesheet() { }

    /// <summary>
    /// Initializes a new instance of the <see cref="Tilesheet"/> class with the specified name and bitmap.
    /// </summary>
    /// <param name="name">The name to assign to this tilesheet.</param>
    /// <param name="bitmap">The bitmap containing the tilesheet image.</param>
    /// <param name="addDefaultRegion">If true, adds a default region covering the entire bitmap. Defaults to true.</param>
    internal Tilesheet(string name, GfxBitmap bitmap, bool addDefaultRegion = true)
    {
        Name = name;
        GfxBitmap = bitmap ?? throw new ArgumentNullException(nameof(bitmap));

        if (addDefaultRegion)
            AddDefaultRegion();
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Tilesheet"/> class by loading an image from a stream.
    /// </summary>
    /// <param name="name">The name to assign to this tilesheet.</param>
    /// <param name="stream">The stream containing the image data.</param>
    /// <param name="addDefaultRegion">If true, adds a default region covering the entire bitmap. Defaults to true.</param>
    /// <exception cref="ArgumentException">Thrown when the stream contains invalid image data.</exception>
    internal Tilesheet(string name, Stream stream, bool addDefaultRegion = true)
        : this(name, GfxBitmap.Decode(stream) ?? throw new ArgumentException("Invalid image stream."), addDefaultRegion) { }

    /// <summary>
    /// Initializes a new instance of the <see cref="Tilesheet"/> class by loading an image from a file.
    /// </summary>
    /// <param name="name">The name to assign to this tilesheet.</param>
    /// <param name="file">The path to the image file.</param>
    /// <param name="addDefaultRegion">If true, adds a default region covering the entire bitmap. Defaults to true.</param>
    /// <exception cref="ArgumentException">Thrown when the file is not a valid image.</exception>
    internal Tilesheet(string name, string file, bool addDefaultRegion = true)
        : this(name, GfxBitmap.Decode(file) ?? throw new ArgumentException($"Invalid image file: {file}"), addDefaultRegion)
    {
        ImageFilePath = file;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Tilesheet"/> class by loading an image from an assets file.
    /// </summary>
    /// <param name="resFile">The assets file containing the tilesheet image.</param>
    /// <param name="entryName">The name of the asset entry within the assets file.</param>
    /// <param name="addDefaultRegion">If true, adds a default region covering the entire bitmap. Defaults to true.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="resFile"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="entryName"/> is null or whitespace, or when the asset cannot be decoded.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the asset entry does not exist or returns a null data stream.</exception>
    internal Tilesheet(AssetsFile resFile, string entryName, bool addDefaultRegion = true)
    {
        if (resFile is null)
            throw new ArgumentNullException(nameof(resFile));

        if (string.IsNullOrWhiteSpace(entryName))
            throw new ArgumentException("Asset entry name must be a non-empty string.", nameof(entryName));

        AssetIdentifier = new AssetsFileIdentifier(resFile, AssetTypes.Image, entryName);

        using var assetStream = AssetIdentifier.Data
            ?? throw new InvalidOperationException(
                $"Tilesheet asset '{entryName}' could not be loaded from AssetsFile '{resFile.FilePath}'. " +
                "The asset entry does not exist or returned a null data stream."
            );

        GfxBitmap = GfxBitmap.Decode(assetStream)
            ?? throw new ArgumentException(
                $"Failed to decode tilesheet bitmap from asset '{entryName}' in AssetsFile '{resFile.FilePath}'. " +
                "The asset data is corrupt or not a supported image format."
            );

        Name = entryName;

        if (addDefaultRegion)
            AddDefaultRegion();
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Tilesheet"/> class by copying settings from a base tilesheet
    /// and loading a new image from a file.
    /// </summary>
    /// <remarks>
    /// Collision and navigation settings of regions and frames are copied along with the region layout.
    /// </remarks>
    /// <param name="baseSheet">The tilesheet whose settings should be copied.</param>
    /// <param name="name">The name to assign to this tilesheet.</param>
    /// <param name="file">The path to the image file.</param>
    internal Tilesheet(Tilesheet baseSheet, string name, string file)
    {
        if (baseSheet is null)
            throw new ArgumentNullException(nameof(baseSheet));

        Name = name;

        GfxBitmap = GfxBitmap.Decode(file)
            ?? throw new ArgumentException($"Invalid image file: {file}");

        ImageFilePath = file;
        ValueBag = new(baseSheet.ValueBag);

        // do not add DefaultRegion since we'll copy the regions from the base sheet
        foreach (var region in baseSheet.Regions)
        {
            var copiedRegion = AddRegion(
                region.Name,
                region.Area,
                region.TileSize,
                region.TilePadding,
                region.RegionMargin,
                region.Overhang,
                region.CollisionAdjust,
                region.CollisionType);

            copiedRegion.Navigation = region.Navigation;

            for (int y = 0; y < region.Rows; y++)
            {
                for (int x = 0; x < region.Columns; x++)
                {
                    if (region.TryGetFrameCollisionAdjustOverride(x, y, out var frameCollisionAdjust))
                        copiedRegion.SetFrameCollisionAdjust(x, y, frameCollisionAdjust);

                    if (region.TryGetFrameCollisionTypeOverride(x, y, out var frameCollisionType))
                        copiedRegion.SetFrameCollisionType(x, y, frameCollisionType);

                    if (region.GetFrameNavigationOverride(x, y) is { } frameNavigation)
                        copiedRegion.SetFrameNavigation(x, y, frameNavigation);
                }
            }
        }
    }

    #endregion ctors

    /// <summary>
    /// Gets the bitmap containing the tilesheet image.
    /// This may be a modified version if alpha masking or premultiplication has been applied.
    /// </summary>
    public GfxBitmap GfxBitmap { get; private set; } = null!;

    /// <summary>
    /// Gets the original bitmap before any alpha masking or premultiplication was applied.
    /// Returns <see langword="null"/> if no modifications have been made.
    /// </summary>
    public GfxBitmap? GfxBitmapOriginal { get; private set; } = null;

    /// <summary>
    /// Gets or sets the name of this tilesheet.
    /// Changing the name updates the tilesheet's registration in the <see cref="TilesheetRegistry"/>.
    /// </summary>
    public string Name { get; internal set; } = string.Empty;

    /// <summary>
    /// Gets the regions that define tile layouts within this tilesheet.
    /// Each region may define its own area, tile size, spacing, and overhang settings.
    /// </summary>
    public List<TilesheetRegion> Regions { get; private set; } = new();

    /// <summary>
    /// Gets the default region from the tilesheet.
    /// </summary>
    public TilesheetRegion DefaultRegion => this[TilesheetRegion.DefaultRegionName];

    /// <summary>
    /// Gets or sets the value bag for storing arbitrary typed values associated with this tilesheet.
    /// </summary>
    public TypedValueBag ValueBag { get; set; } = new();

    /// <summary>
    /// Gets the asset identifier if this tilesheet was loaded from an assets file.
    /// Returns <see langword="null"/> if the tilesheet was loaded from another source.
    /// </summary>
    public AssetsFileIdentifier? AssetIdentifier { get; private set; }

    /// <summary>
    /// Gets the file path of the image file if this tilesheet was loaded from a file.
    /// Returns an empty string if the tilesheet was loaded from another source.
    /// </summary>
    public string ImageFilePath { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the name under which the function of the game opened the image, when the tilesheet was loaded from a
    /// definition in a stream; otherwise <see langword="null"/>. Only a state that is saved to a stream uses it.
    /// </summary>
    internal string? ImageName { get; init; }

    /// <summary>
    /// Gets the color used for alpha masking, if <see cref="ApplyMask"/> has been called.
    /// Returns <see langword="null"/> if no mask has been applied.
    /// </summary>
    public GfxColor? MaskColor { get; private set; } = null;

    /// <summary>
    /// Gets the tolerance value used when applying the alpha mask.
    /// This determines how closely pixels must match the mask color to be made transparent.
    /// </summary>
    public byte MaskTolerance { get; private set; } = 5;

    /// <summary>
    /// Gets a value indicating whether the bitmap has been premultiplied with its alpha channel.
    /// This is <see langword="true"/> after calling <see cref="ApplyMask"/> or <see cref="ApplyPremultiplyAlpha"/>.
    /// </summary>
    public bool Premultiplied { get; private set; } = false;

    #region public methods

    /// <summary>
    /// Adds a region to this tilesheet.
    /// </summary>
    /// <param name="name">The name to assign to this region.</param>
    /// <param name="area">The rectangular area of the source image occupied by this region.</param>
    /// <param name="tileSize">The size of each individual tile in this region.</param>
    /// <param name="tilePadding">The horizontal and vertical spacing between tiles in this region.</param>
    /// <param name="regionMargin">The margin around the region.</param>
    /// <param name="overhangPixels">The overhang dimensions for tiles in this region.</param>
    /// <param name="collisionAdjust">
    /// The collision adjustment every frame in the region inherits until it is given an explicit
    /// override. Defaults to <see cref="CollisionAdjust.None"/>.
    /// </param>
    /// <param name="collisionType">
    /// The collision type every frame in the region inherits until it is given an explicit
    /// override. Defaults to <see cref="TileCollisionType.None"/>.
    /// </param>
    /// <returns>The newly created <see cref="TilesheetRegion"/>.</returns>
    /// <exception cref="ArgumentException">Thrown when the region name is null, whitespace, or already exists.</exception>
    public TilesheetRegion AddRegion(
        string name,
        Rectangle area,
        Size tileSize,
        Spacing? tilePadding = null,
        Spacing? regionMargin = null,
        Spacing? overhangPixels = null,
        CollisionAdjust? collisionAdjust = null,
        TileCollisionType collisionType = TileCollisionType.None)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Region name must be a non-empty string.", nameof(name));

        if (GetRegion(name) != null)
            throw new ArgumentException($"A tilesheet region named '{name}' already exists.", nameof(name));

        var region = new TilesheetRegion(
            this,
            name,
            area,
            tileSize,
            tilePadding ?? Spacing.None,
            regionMargin ?? Spacing.None,
            overhangPixels ?? Spacing.None,
            collisionAdjust ?? CollisionAdjust.None,
            collisionType);

        Regions.Add(region);
        _regionIndex[region.Name] = (Regions.Count - 1, region);
        _indexedRegionCount = Regions.Count;

        return region;
    }

    /// <summary>
    /// Retrieves the tilesheet region with the specified name.
    /// </summary>
    /// <param name="name">The name of the region to retrieve.</param>
    /// <returns>
    /// The matching <see cref="TilesheetRegion"/>, or <see langword="null"/> if no matching region exists.
    /// If multiple regions have the same name, only the first match will be returned.
    /// </returns>
    public TilesheetRegion? GetRegion(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return null;

        if (_indexedRegionCount != Regions.Count)
            SyncRegionIndex();

        if (_regionIndex.TryGetValue(name, out var entry))
        {
            if (IsCurrentIndexEntry(entry))
                return entry.Region;

            // The entry no longer matches the list, so the list was changed directly. Rebuild and
            // take the answer from the fresh index.
            SyncRegionIndex();

            if (_regionIndex.TryGetValue(name, out entry) && IsCurrentIndexEntry(entry))
                return entry.Region;
        }

        foreach (var region in Regions)
        {
            if (string.Equals(region.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                SyncRegionIndex();
                return region;
            }
        }

        return null;
    }

    /// <summary>
    /// Removes the tilesheet region with the specified name.
    /// </summary>
    /// <param name="name">The name of the region to remove.</param>
    /// <param name="dispose">Whether the removed region should be disposed.</param>
    /// <returns>
    /// <see langword="true"/> if a matching region was found and removed; otherwise, <see langword="false"/>.
    /// </returns>
    public bool RemoveRegion(string name, bool dispose = true)
    {
        var region = GetRegion(name);

        if (region == null)
            return false;

        Regions.Remove(region);

        // Removing from the middle shifts the positions of everything after it, so drop the index
        // and let the next lookup rebuild it.
        InvalidateRegionIndex();

        if (dispose)
            region.Dispose();

        return true;
    }

    /// <summary>
    /// Returns a <see cref="Frame"/> representing the tile at the given
    /// region and sheet coordinates.
    /// </summary>
    /// <param name="regionName">The name of the tilesheet region.</param>
    /// <param name="x">Zero-based tile column index within the region.</param>
    /// <param name="y">Zero-based tile row index within the region.</param>
    public Frame GetFrame(string regionName, int x, int y) => new Frame(this, regionName, x, y);

    /// <summary>
    /// Returns a <see cref="Frame"/> representing the tile at the default
    /// region and sheet coordinates.
    /// </summary>
    /// <param name="x">Zero-based tile column index within the region.</param>
    /// <param name="y">Zero-based tile row index within the region.</param>
    public Frame GetFrame(int x, int y) => new Frame(this, TilesheetRegion.DefaultRegionName, x, y);

    /// <summary>
    /// Applies an alpha mask to the tilesheet, making pixels matching the specified color transparent,
    /// and then premultiplies the alpha channel.
    /// </summary>
    /// <param name="maskColor">The color to treat as transparent. If <see langword="null"/>, defaults to white.</param>
    /// <param name="tolerance">The tolerance for color matching (0-255). Lower values require closer matches.</param>
    /// <exception cref="ArgumentException">Thrown when the bitmap is null or empty.</exception>
    public void ApplyMask(GfxColor? maskColor = null, byte tolerance = 5)
    {
        if (GfxBitmap == null || GfxBitmap.IsEmpty)
            throw new ArgumentException("Invalid bitmap.");

        var targetColor = maskColor ?? GfxColors.White;

        MaskColor = targetColor;
        MaskTolerance = tolerance;
        Premultiplied = true;

        ClearTileCache();

        // ensure the bitmap actually supports alpha
        if (GfxBitmap.Info.AlphaType == GfxAlphaType.Opaque)
        {
            var info = new GfxImageInfo(
                GfxBitmap.Width,
                GfxBitmap.Height,
                GfxBitmap.Info.ColorType,
                GfxAlphaType.Premul
            );

            var withAlpha = new GfxBitmap(info);
            using (var canvas = new GfxCanvas(withAlpha))
            {
                canvas.DrawBitmap(GfxBitmap, 0, 0, GfxSamplingOptions.Default);
            }

            GfxBitmap.Dispose();
            GfxBitmap = withAlpha;
        }

        GfxBitmapOriginal?.Dispose();
        GfxBitmapOriginal = GfxBitmap.Copy();

        GfxBitmap.ApplyAlphaMask(targetColor, tolerance);
        GfxBitmap = GfxBitmap.PremultiplyAlpha();

        BuildTileCache();
    }

    /// <summary>
    /// Premultiplies the alpha channel of the bitmap, improving rendering performance and quality.
    /// Preserves the original bitmap in <see cref="GfxBitmapOriginal"/> before applying the operation.
    /// </summary>
    /// <exception cref="ArgumentException">Thrown when the bitmap is null or empty.</exception>
    public void ApplyPremultiplyAlpha()
    {
        if (GfxBitmap == null || GfxBitmap.IsEmpty)
            throw new ArgumentException("Invalid bitmap.");

        Premultiplied = true;

        ClearTileCache();

        GfxBitmapOriginal?.Dispose();
        GfxBitmapOriginal = GfxBitmap.Copy();

        GfxBitmap = GfxBitmap.PremultiplyAlpha();

        BuildTileCache();
    }

    /// <summary>
    /// Encodes the tilesheet bitmap to a byte array in the specified image format.
    /// </summary>
    /// <param name="format">The image format to encode to. Defaults to PNG.</param>
    /// <param name="quality">The encoding quality (0-100). Defaults to 100 (highest quality).</param>
    /// <returns>A byte array containing the encoded image data.</returns>
    /// <exception cref="ArgumentException">Thrown when the bitmap is null or empty.</exception>
    public byte[] ToByteArray(GfxEncodedImageFormat format = GfxEncodedImageFormat.Png, int quality = 100)
    {
        if (GfxBitmap == null || GfxBitmap.IsEmpty)
            throw new ArgumentException("Invalid bitmap.");

        return GfxBitmap.EncodeBitmapToBytes(format, quality);
    }

    /// <summary>
    /// Persists this tilesheet's source image to a file and promotes the tilesheet from a
    /// runtime-only bitmap to a file-backed tilesheet.
    /// </summary>
    /// <param name="imageFilePath">The destination image file path.</param>
    /// <param name="format">The image format to encode to. Defaults to PNG.</param>
    /// <param name="quality">The encoding quality (0-100). Defaults to 100 (highest quality).</param>
    /// <remarks>
    /// When masking or alpha premultiplication has transformed the runtime bitmap, the original
    /// source bitmap is persisted; the matching definition metadata reapplies that transformation
    /// when the tilesheet is loaded again. Any existing <see cref="AssetIdentifier"/> is cleared.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when this instance has been disposed.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="imageFilePath"/> is null or whitespace.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="quality"/> is outside 0-100.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the tilesheet has no valid bitmap to persist.</exception>
    public void PersistImageToFile(
        string imageFilePath,
        GfxEncodedImageFormat format = GfxEncodedImageFormat.Png,
        int quality = 100)
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(Tilesheet));

        if (string.IsNullOrWhiteSpace(imageFilePath))
            throw new ArgumentException("Image file path must be a non-empty string.", nameof(imageFilePath));

        if (quality is < 0 or > 100)
        {
            throw new ArgumentOutOfRangeException(
                nameof(quality),
                quality,
                "Image encoding quality must be between 0 and 100.");
        }

        if (GfxBitmap == null || GfxBitmap.IsEmpty)
            throw new InvalidOperationException("Tilesheet does not contain a valid bitmap to persist.");

        var fullPath = Path.GetFullPath(imageFilePath);
        var directory = Path.GetDirectoryName(fullPath);

        if (!string.IsNullOrWhiteSpace(directory))
            Directory.CreateDirectory(directory);

        var sourceBitmap = GfxBitmapOriginal ?? GfxBitmap;

        File.WriteAllBytes(fullPath, sourceBitmap.EncodeBitmapToBytes(format, quality));

        ImageFilePath = fullPath;
        AssetIdentifier = null;
    }

    /// <summary>
    /// Retrieves the image for the tile at the specified region and coordinates.
    /// </summary>
    /// <param name="regionName">The name of the tilesheet region.</param>
    /// <param name="x">The zero-based tile column index within the region.</param>
    /// <param name="y">The zero-based tile row index within the region.</param>
    /// <returns>
    /// The <see cref="GfxImage"/> for the specified tile, or <see langword="null"/> if the region or coordinates
    /// are out of bounds or the tile cache is not initialized.
    /// </returns>
    public GfxImage? GetImage(string regionName, int x, int y)
    {
        var region = GetRegion(regionName);

        if (region == null)
            return null;

        return region.GetImage(x, y);
    }

    /// <summary>
    /// Retrieves the bitmap for the tile at the specified region and coordinates.
    /// </summary>
    /// <param name="regionName">The name of the tilesheet region.</param>
    /// <param name="x">The zero-based tile column index within the region.</param>
    /// <param name="y">The zero-based tile row index within the region.</param>
    /// <returns>
    /// The <see cref="GfxBitmap"/> for the specified tile, or <see langword="null"/> if the region or coordinates
    /// are out of bounds or the tile cache is not initialized.
    /// </returns>
    public GfxBitmap? GetBitmap(string regionName, int x, int y)
    {
        var region = GetRegion(regionName);

        if (region == null)
            return null;

        return region.GetBitmap(x, y);
    }

    /// <summary>
    /// Retrieves all tile bitmaps from the tilesheet as a dictionary indexed by their region and coordinates.
    /// </summary>
    /// <returns>
    /// A dictionary where keys are (regionName, x, y) tuples representing tile coordinates and values are the
    /// corresponding <see cref="GfxBitmap"/> instances.
    /// </returns>
    public Dictionary<(string regionName, int x, int y), GfxBitmap> GetAllBitmaps()
    {
        var tiles = new Dictionary<(string regionName, int x, int y), GfxBitmap>();

        foreach (var region in Regions)
        {
            var regionTiles = region.GetAllBitmaps();

            foreach (var tile in regionTiles)
            {
                tiles[(region.Name, tile.Key.x, tile.Key.y)] = tile.Value;
            }
        }

        return tiles;
    }

    /// <summary>
    /// Retrieves all tile images from the tilesheet as a dictionary indexed by their region and coordinates.
    /// </summary>
    /// <returns>
    /// A dictionary where keys are (regionName, x, y) tuples representing tile coordinates and values are the
    /// corresponding <see cref="GfxImage"/> instances.
    /// </returns>
    public Dictionary<(string regionName, int x, int y), GfxImage> GetAllImages()
    {
        var tiles = new Dictionary<(string regionName, int x, int y), GfxImage>();

        foreach (var region in Regions)
        {
            var regionTiles = region.GetAllImages();

            foreach (var tile in regionTiles)
            {
                tiles[(region.Name, tile.Key.x, tile.Key.y)] = tile.Value;
            }
        }

        return tiles;
    }

    #endregion public methods

    #region indexers

    /// <summary>
    /// Gets the tilesheet region with the specified name.
    /// </summary>
    /// <param name="regionName">The name of the region to retrieve.</param>
    /// <returns>The matching <see cref="TilesheetRegion"/>.</returns>
    /// <exception cref="ArgumentException">Thrown when no region with the specified name exists.</exception>
    public TilesheetRegion this[string regionName] =>
        GetRegion(regionName)
        ?? throw new ArgumentException(
            $"No tilesheet region named '{regionName}' exists."
            + KeySuggestions.DidYouMean(regionName, () => Regions.Select(region => region.Name)),
            nameof(regionName));

    /// <summary>
    /// Returns a <see cref="Frame"/> representing the tile at the given
    /// region and sheet coordinates.
    /// </summary>
    /// <param name="regionName">The name of the tilesheet region.</param>
    /// <param name="x">Zero-based tile column index within the region.</param>
    /// <param name="y">Zero-based tile row index within the region.</param>
    /// <returns>A <see cref="Frame"/> representing the specified tile.</returns>
    public Frame this[string regionName, int x, int y] => GetFrame(regionName, x, y);

    /// <summary>
    /// Returns a <see cref="Frame"/> representing the tile at the default
    /// region and sheet coordinates.
    /// </summary>
    /// <param name="x">Zero-based tile column index within the region.</param>
    /// <param name="y">Zero-based tile row index within the region.</param>
    /// <returns>A <see cref="Frame"/> representing the specified tile.</returns>
    public Frame this[int x, int y] => GetFrame(x, y);

    #endregion indexers

    #region private methods

    private void BuildTileCache()
    {
        foreach (var region in Regions)
        {
            region.BuildTileCache();
        }
    }

    private void ClearTileCache()
    {
        foreach (var region in Regions)
        {
            region.ClearTileCache();
        }
    }

    /// <summary>
    /// Adds a default region covering the entire tilesheet image.
    /// </summary>
    /// <param name="tileSize">The size of each individual tile in the default region.</param>
    /// <param name="tilePadding">The padding between tiles in the default region.</param>
    /// <param name="regionMargin">The margin around the default region.</param>
    /// <param name="overhangPixels">The overhang dimensions for tiles in the default region.</param>
    /// <param name="collisionAdjust">The collision adjustment inherited by every frame in the default region.</param>
    /// <param name="collisionType">The collision type inherited by every frame in the default region.</param>
    private void AddDefaultRegion(
        Size? tileSize = null,
        Spacing? tilePadding = null,
        Spacing? regionMargin = null,
        Spacing? overhangPixels = null,
        CollisionAdjust? collisionAdjust = null,
        TileCollisionType collisionType = TileCollisionType.None)
    {
        AddRegion(
            TilesheetRegion.DefaultRegionName,
            new Rectangle(0, 0, GfxBitmap.Width, GfxBitmap.Height),
            tileSize ?? Size.Empty,
            tilePadding ?? Spacing.None,
            regionMargin ?? Spacing.None,
            overhangPixels ?? Spacing.None,
            collisionAdjust ?? CollisionAdjust.None,
            collisionType);
    }

    private bool IsCurrentIndexEntry((int Position, TilesheetRegion Region) entry)
    {
        return (uint)entry.Position < (uint)Regions.Count
            && ReferenceEquals(Regions[entry.Position], entry.Region);
    }

    private void InvalidateRegionIndex()
    {
        _regionIndex.Clear();
        _indexedRegionCount = -1;
    }

    private void SyncRegionIndex()
    {
        _regionIndex.Clear();

        for (int position = 0; position < Regions.Count; position++)
        {
            var region = Regions[position];

            if (region is null || string.IsNullOrWhiteSpace(region.Name))
                continue;

            // first match wins, which is the documented behaviour of GetRegion
            _regionIndex.TryAdd(region.Name, (position, region));
        }

        _indexedRegionCount = Regions.Count;
    }

    #endregion private methods

    // --- IDisposable pattern ---
    private bool _disposed;

    /// <summary>
    /// Releases all resources used by this tilesheet, including cached tiles, bitmaps,
    /// and registration in the <see cref="TilesheetRegistry"/>.
    /// </summary>
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    private void Dispose(bool disposing)
    {
        if (_disposed) return;
        _disposed = true;

        if (disposing)
        {
            // clean up tile cache
            foreach (var region in Regions)
            {
                region.Dispose();
            }

            Regions.Clear();
            InvalidateRegionIndex();

            // dispose the main bitmaps
            GfxBitmap?.Dispose();
            GfxBitmapOriginal?.Dispose();

            try
            {
                Disposed?.Invoke(this);
            }
            catch (Exception ex)
            {
                Engine.Logger.LogError(ex, "Error during Tilesheet Disposed event handling.");
            }

            // break delegate references
            Disposed = null;
        }

        // no unmanaged resources to free
    }
}