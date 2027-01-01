using System;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.Platform.GameEngine.Drawing.Tilesheets; //CodeBrix (not from Gondwana)

/// <summary>
/// One image with all frames of a tilesheet region, so that many tiles can be drawn in one go; or with a single
/// frame, for a region that is not worth more.
/// </summary>
/// <remarks>
/// Each frame has a border of one pixel that repeats its own edge. Where the edge of a tile falls exactly on the
/// middle of a screen pixel, the rounding of the GPU may read one pixel beside the frame, and must then find what
/// the frame's own image shows there and not the neighbour on the sheet.
/// </remarks>
internal sealed class TileAtlas : IDisposable
{
    private const int Border = 1;

    /// <summary>The largest width and height. Every graphics device takes images of this size.</summary>
    internal const int MaxSize = 4096;

    private readonly int _columns;
    private readonly int _regionColumns;
    private readonly bool[]? _hasFrame;     // null for a single frame, whose image belongs to somebody else
    private readonly GfxShader _shader;
    private bool _disposed;

    private TileAtlas(GfxImage image, bool[]? hasFrame, int columns, int regionColumns, int frameWidth, int frameHeight)
    {
        Image = image;
        _hasFrame = hasFrame;
        _columns = columns;
        _regionColumns = regionColumns;
        FrameWidth = frameWidth;
        FrameHeight = frameHeight;
        TexelNudge = Math.Max(image.Width, image.Height) / (float)(1 << 21);
        _shader = image.ToShader(GfxShaderTileMode.Clamp, GfxShaderTileMode.Clamp, GfxSamplingOptions.Default);
        Paint = new GfxPaint { Shader = _shader };
    }

    /// <summary>The image with all frames.</summary>
    public GfxImage Image { get; }

    /// <summary>The paint that fills triangles from <see cref="Image"/>, without smoothing.</summary>
    private GfxPaint Paint { get; }

    /// <summary>
    /// What is added to a position in <see cref="Image"/>. At a zoom of one half the middle of a screen pixel falls
    /// exactly between two pixels of the image, and the rounding of the GPU would take now the one and now the other.
    /// This is a little more than that rounding, and makes it the later one, which a single image shows, too.
    /// </summary>
    public float TexelNudge { get; }

    /// <summary>The width of a frame, in pixels.</summary>
    public int FrameWidth { get; }

    /// <summary>The height of a frame, in pixels.</summary>
    public int FrameHeight { get; }

    /// <summary>Whether the atlas was disposed.</summary>
    internal bool IsDisposed => _disposed;

    /// <summary>Whether the atlas holds all frames of its region, and not a single one.</summary>
    public bool IsWhole => _hasFrame is not null;

    /// <summary>
    /// Finds the place of a frame in <see cref="Image"/>, without its border.
    /// </summary>
    /// <param name="xTile">The frame's column in the region.</param>
    /// <param name="yTile">The frame's row in the region.</param>
    /// <param name="x">The left edge.</param>
    /// <param name="y">The upper edge.</param>
    /// <returns><see langword="false"/> when the region has no such frame.</returns>
    public bool TryFind(int xTile, int yTile, out int x, out int y)
    {
        x = 0;
        y = 0;

        if (_hasFrame is null)
            return true;

        int index = yTile * _regionColumns + xTile;

        if ((uint)xTile >= (uint)_regionColumns || (uint)index >= (uint)_hasFrame.Length || !_hasFrame[index])
            return false;

        var (row, column) = Math.DivRem(index, _columns);
        x = column * (FrameWidth + 2 * Border) + Border;
        y = row * (FrameHeight + 2 * Border) + Border;
        return true;
    }

    /// <summary>
    /// Puts the frames of a region together.
    /// </summary>
    /// <param name="slices">The frames of the region.</param>
    /// <returns>The atlas, or <see langword="null"/> when there are no frames or they do not fit.</returns>
    public static TileAtlas? Create(TilesheetRegionSlice?[,] slices)
    {
        int regionColumns = slices.GetLength(0);
        int count = slices.Length;
        GfxImage? first = null;

        foreach (var slice in slices)
        {
            if (slice.HasValue)
            {
                first = slice.Value.Image;
                break;
            }
        }

        if (first is null)
            return null;

        int cellWidth = first.Width + 2 * Border;
        int cellHeight = first.Height + 2 * Border;
        int columns = Math.Min(regionColumns, MaxSize / cellWidth);

        if (columns == 0)
            return null;

        int rows = (count + columns - 1) / columns;

        if (rows * cellHeight > MaxSize)
        {
            columns = MaxSize / cellWidth;
            rows = (count + columns - 1) / columns;

            if (rows * cellHeight > MaxSize)
                return null;
        }

        using var bitmap = new GfxBitmap(first.Info.WithSize(columns * cellWidth, rows * cellHeight));
        var target = bitmap.GetPixelSpan();
        target.Clear();
        var hasFrame = new bool[count];
        int pixelBytes = bitmap.BytesPerPixel;
        int frameBytes = first.Width * pixelBytes;

        for (int index = 0; index < count; index++)
        {
            if (slices[index % regionColumns, index / regionColumns] is not { } slice)
                continue;

            using var pixels = slice.Image.PeekPixels();

            if (pixels is null)
                return null;

            hasFrame[index] = true;
            var source = pixels.GetPixelSpan();
            int left = index % columns * cellWidth * pixelBytes;
            int top = index / columns * cellHeight;

            for (int y = 0; y < cellHeight; y++)
            {
                var from = source.Slice(Math.Clamp(y - Border, 0, first.Height - 1) * pixels.RowBytes, frameBytes);
                var to = target.Slice((top + y) * bitmap.RowBytes + left, cellWidth * pixelBytes);
                from[..pixelBytes].CopyTo(to);
                from.CopyTo(to[pixelBytes..]);
                from[^pixelBytes..].CopyTo(to[^pixelBytes..]);
            }
        }

        bitmap.SetImmutable();      // the image can then share the pixels
        return new TileAtlas(GfxImage.FromBitmap(bitmap), hasFrame, columns, regionColumns, first.Width, first.Height);
    }

    /// <summary>
    /// Makes an atlas of one frame's own image. It needs no border: beside its edge an image repeats it.
    /// </summary>
    /// <param name="frame">The image. It stays the property of the caller.</param>
    /// <returns>The atlas.</returns>
    public static TileAtlas ForFrame(GfxImage frame)
        => new(frame, hasFrame: null, columns: 0, regionColumns: 0, frame.Width, frame.Height);

    /// <summary>
    /// Fills triangles from this atlas. The canvas that records them keeps the image for itself, so the atlas can be
    /// disposed before the recorded frame is drawn. A tilesheet can be disposed on another thread while a frame is
    /// recorded; then nothing is drawn.
    /// </summary>
    /// <param name="canvas">The canvas.</param>
    /// <param name="triangles">The triangles, with their places in <see cref="Image"/>.</param>
    public void Draw(GfxCanvas canvas, GfxVertices triangles)
    {
        lock (_shader)
        {
            if (!_disposed)
                canvas.DrawVertices(triangles, GfxBlendMode.Modulate, Paint);
        }
    }

    /// <summary>Releases the image, if it was made for this atlas.</summary>
    public void Dispose()
    {
        lock (_shader)
        {
            if (_disposed)
                return;

            _disposed = true;
            Paint.Dispose();
            _shader.Dispose();

            if (IsWhole)
                Image.Dispose();
        }
    }
}
