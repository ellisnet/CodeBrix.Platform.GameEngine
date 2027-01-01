using System.Drawing;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.GraphicsCore.Svg; //was previously: using Svg.Skia;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.Platform.GameEngine.Drawing; //was previously: Gondwana.Drawing;
/// <summary>
/// Represents a loaded SVG asset that can be rasterized into cached bitmaps at requested sizes.
/// </summary>
public sealed class SvgResource : IDisposable
{
    private readonly GfxPicture _picture;
    private readonly object _cacheLock = new();
    private readonly Dictionary<(int Width, int Height), GfxBitmap> _cachedBitmaps = new();
    private bool _disposed;

    private SvgResource(GfxPicture picture, SizeF intrinsicSize)
    {
        _picture = picture;
        IntrinsicSize = intrinsicSize;
    }

    /// <summary>
    /// Loads an SVG resource from a file path.
    /// </summary>
    /// <param name="path">The SVG file path.</param>
    /// <returns>A loaded <see cref="SvgResource"/> instance.</returns>
    public static SvgResource Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        using var stream = File.OpenRead(path);
        return Load(stream);
    }

    /// <summary>
    /// Loads an SVG resource from a stream.
    /// </summary>
    /// <param name="stream">The stream containing the SVG document. It is read from its current
    /// position; the caller keeps ownership and disposes it.</param>
    /// <returns>A loaded <see cref="SvgResource"/> instance.</returns>
    /// <remarks>
    /// This is the overload to use for an SVG that lives inside an archive or any other container
    /// that cannot hand out a file path.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when the stream is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the stream does not contain a parsable SVG document.</exception>
    public static SvgResource Load(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);

        var svg = new GfxSvg();
        svg.Load(stream);

        if (svg.Picture is null)
            throw new InvalidOperationException("Failed to parse SVG content.");

        var cull = svg.Picture.CullRect;
        var intrinsic = new SizeF(
            cull.Width > 0 ? cull.Width : 1f,
            cull.Height > 0 ? cull.Height : 1f);

        return new SvgResource(svg.Picture, intrinsic);
    }

    /// <summary>
    /// Gets the intrinsic (unscaled) SVG size in pixels.
    /// </summary>
    public SizeF IntrinsicSize { get; }

    /// <summary>
    /// Rasterizes this SVG to an explicit pixel size.
    /// </summary>
    /// <param name="width">Output width in pixels.</param>
    /// <param name="height">Output height in pixels.</param>
    /// <returns>A cached rasterized bitmap for the requested size.</returns>
    /// <remarks>
    /// The cache is keyed by output size. Repeated requests for the same size return the same bitmap instance.
    /// Cached bitmaps remain valid until this <see cref="SvgResource"/> is disposed.
    /// The document is rasterized from its own top-left corner, so one whose content an exporter left
    /// away from (0, 0) fills the requested size rather than coming out clipped, or empty when that
    /// content sits at negative coordinates.
    /// </remarks>
    public GfxBitmap Rasterize(int width, int height)
    {
        ThrowIfDisposed();

        if (width <= 0)
            throw new ArgumentOutOfRangeException(nameof(width), "Width must be greater than 0.");

        if (height <= 0)
            throw new ArgumentOutOfRangeException(nameof(height), "Height must be greater than 0.");

        lock (_cacheLock)
        {
            if (_cachedBitmaps.TryGetValue((width, height), out var cachedBitmap))
                return cachedBitmap;

            var bitmap = new GfxBitmap(width, height, GfxColorType.Bgra8888, GfxAlphaType.Premul);
            using var canvas = new GfxCanvas(bitmap);
            canvas.Clear(GfxColors.Transparent);

            var src = _picture.CullRect;
            if (src.Width <= 0 || src.Height <= 0)
            {
                src = new GfxRect(0, 0, Math.Max(1f, IntrinsicSize.Width), Math.Max(1f, IntrinsicSize.Height));
            }

            // An SVG document is not always anchored at the origin: content an exporter left away from
            // (0, 0) gives the picture a cull rectangle that starts somewhere else. Scaling first and
            // then translating in that scaled space puts the cull rectangle's top-left corner on the
            // bitmap's top-left corner; without the translate such a document rasterizes clipped, or
            // empty when its content sits at negative coordinates. An origin-anchored document
            // translates by nothing and is unaffected.
            canvas.Scale(width / src.Width, height / src.Height);
            canvas.Translate(-src.Left, -src.Top);
            canvas.DrawPicture(_picture);
            canvas.Flush();

            _cachedBitmaps[(width, height)] = bitmap;
            return bitmap;
        }
    }

    /// <summary>
    /// Rasterizes this SVG to its intrinsic size multiplied by a scale factor.
    /// </summary>
    /// <param name="scale">Scale factor where 1.0 maps to intrinsic size.</param>
    /// <returns>A cached rasterized bitmap for the requested scale.</returns>
    public GfxBitmap Rasterize(float scale = 1.0f)
    {
        ThrowIfDisposed();

        if (scale <= 0f)
            throw new ArgumentOutOfRangeException(nameof(scale), "Scale must be greater than 0.");

        int width = Math.Max(1, (int)MathF.Round(IntrinsicSize.Width * scale));
        int height = Math.Max(1, (int)MathF.Round(IntrinsicSize.Height * scale));
        return Rasterize(width, height);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
            return;

        lock (_cacheLock)
        {
            foreach (var bitmap in _cachedBitmaps.Values)
                bitmap.Dispose();

            _cachedBitmaps.Clear();
            _picture.Dispose();
            _disposed = true;
        }
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }
}
