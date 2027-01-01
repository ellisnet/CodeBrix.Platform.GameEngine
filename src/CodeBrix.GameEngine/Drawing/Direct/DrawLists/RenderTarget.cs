using System;
using System.Collections.Generic;
using System.Threading;
using CodeBrix.GameEngine.Rendering.Backbuffers;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.GameEngine.Drawing.Direct.DrawLists; //CodeBrix (not from Gondwana)

/// <summary>
/// A picture of a fixed size that draw lists draw into, and that other lists then show like any image: a light map, a
/// mini-map, a panel that is drawn once and shown for a long time, a small picture shown large for a coarse-pixel look. It keeps
/// what was drawn into it until it is drawn into again.
/// </summary>
/// <remarks>
/// <para>
/// DRAW INTO IT with <c>DrawList.BeginTarget</c> and <c>DrawList.EndTarget</c>: the commands between them go into the target
/// when a <see cref="DrawListDrawing"/> takes the published list, once per published list. Or call <see cref="Draw"/>, which
/// does it at once and needs no drawing. SHOW IT with <c>DrawList.ImageTarget</c>, draw it on any canvas with
/// <see cref="DrawTo"/> (for example in an overlay of a 3D scene), or take a copy with <see cref="ToImage"/> or
/// <see cref="ToBitmap"/> (for example for a tilesheet, and so for sprites).
/// </para>
/// <para>
/// The pixels are in ordinary memory and are drawn by the CPU on both render tiers. So nothing is lost with a graphics device,
/// and both tiers show the same picture; a picture that changes is uploaded to the GPU again. Keep a target that is drawn
/// every frame as small as its use allows. One that is drawn rarely may be large.
/// </para>
/// <para>
/// Threading: draw into a target on one thread at a time (the lists of a game do that on the engine thread). Everything else
/// may be called on any thread: it sees the last finished picture, never a half-drawn one. Disposing is safe while lists still
/// name the target: they draw nothing for it.
/// </para>
/// </remarks>
public sealed class RenderTarget : IDisposable
{
    /// <summary>The largest width or height of a target.</summary>
    public const int MaxDimension = 8192;

    //Pictures that lists may still show are kept until the same painter draws here again. This bounds what painters leave
    //  behind that never do.
    private const int MaxReplaced = 16;

    private readonly Lock _gate = new();
    private readonly List<Picture> _replaced = new();
    private int _width;
    private int _height;
    private GfxSurface? _surface;
    private (int Width, int Height) _surfaceSize;
    private Picture _picture;
    private DrawListPainter? _painter;
    private object? _drawingOwner;      //not null while something draws here
    private long _drawingPass;
    private long _version;
    private bool _disposed;

    private readonly record struct Picture(GfxImage? Image, object? Owner, long Pass);

    /// <summary>Creates a target; it starts fully transparent.</summary>
    /// <param name="width">The width in pixels, from 1 to <see cref="MaxDimension"/>.</param>
    /// <param name="height">The height in pixels, from 1 to <see cref="MaxDimension"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a side is out of range.</exception>
    public RenderTarget(int width, int height)
    {
        Check(width, height);
        _width = width;
        _height = height;
    }

    /// <summary>Gets the width in pixels.</summary>
    public int Width => Volatile.Read(ref _width);

    /// <summary>Gets the height in pixels.</summary>
    public int Height => Volatile.Read(ref _height);

    /// <summary>Gets whether the target was disposed.</summary>
    public bool IsDisposed => Volatile.Read(ref _disposed);

    //Changes with every new picture
    internal long Version => Volatile.Read(ref _version);

    //For tests: how many finished pictures are held
    internal int PictureCount
    {
        get
        {
            lock (_gate)
                return _replaced.Count + (_picture.Image is null ? 0 : 1);
        }
    }

    /// <summary>Changes the size. Unless it is the same, the target is fully transparent again until it is drawn into.</summary>
    /// <param name="width">The width in pixels, from 1 to <see cref="MaxDimension"/>.</param>
    /// <param name="height">The height in pixels, from 1 to <see cref="MaxDimension"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a side is out of range.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the target was disposed.</exception>
    public void Resize(int width, int height)
    {
        Check(width, height);
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (width == _width && height == _height)
                return;

            Volatile.Write(ref _width, width);
            Volatile.Write(ref _height, height);
            DropPictures();
            if (_drawingOwner is null)
                DropSurface();
            Volatile.Write(ref _version, _version + 1);
        }
    }

    /// <summary>
    /// Draws a finished list into the target now, on the calling thread. The commands are in the target's pixels. Render targets
    /// that the list draws into itself are drawn first.
    /// </summary>
    /// <param name="list">The list, for example what <c>DrawList.Publish</c> returned.</param>
    /// <param name="clear">The color the target is cleared to first, or null to draw over what it holds.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="list"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the target was disposed.</exception>
    /// <exception cref="InvalidOperationException">Thrown when something else is drawing into the target.</exception>
    public void Draw(DrawListSnapshot list, GfxColor? clear)
    {
        ArgumentNullException.ThrowIfNull(list);
        ObjectDisposedException.ThrowIf(IsDisposed, this);

        var painter = Interlocked.Exchange(ref _painter, null) ?? new DrawListPainter();
        try
        {
            painter.PaintTargets(list, ImageFilterQuality.Low);
            if (!painter.PaintInto(this, list, clear, ImageFilterQuality.Low))
            {
                ObjectDisposedException.ThrowIf(IsDisposed, this);
                throw new InvalidOperationException("Something else is drawing into this render target.");
            }
        }
        finally
        {
            //Kept for the next time: it holds the fonts
            Interlocked.Exchange(ref _painter, painter)?.Dispose();
            if (IsDisposed)
                Interlocked.Exchange(ref _painter, null)?.Dispose();
        }
    }

    /// <summary>
    /// Draws the picture on a canvas, for drawing code of the game's own such as an overlay of a 3D scene. It may be called on
    /// any thread, also while the next picture is being drawn. A target that is disposed or still empty draws nothing.
    /// </summary>
    /// <param name="canvas">The canvas.</param>
    /// <param name="destination">Where the whole picture lands; it is stretched to this rectangle.</param>
    /// <param name="alpha">Opacity, 0 to 1.</param>
    /// <param name="filterQuality">How the picture is sampled when it is scaled.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="canvas"/> is null.</exception>
    public void DrawTo(GfxCanvas canvas, GfxRect destination, double alpha = 1,
        ImageFilterQuality filterQuality = ImageFilterQuality.Low)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (!(alpha > 0))
            return;

        using var paint = new GfxPaint { IsAntialias = true };
        paint.Color = GfxColors.White.WithAlpha((byte)(255 * Math.Min(alpha, 1)));
        DrawOn(canvas, null, destination, filterQuality.ToSamplingOptions(), paint);
    }

    /// <summary>Makes an image of the picture as it is now. Later drawing does not change it.</summary>
    /// <returns>The image, a copy that the caller owns and disposes.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the target was disposed.</exception>
    public GfxImage ToImage()
    {
        using var bitmap = ToBitmap();
        bitmap.SetImmutable();
        return GfxImage.FromBitmap(bitmap);
    }

    /// <summary>
    /// Makes a bitmap of the picture as it is now, for example for <c>TilesheetRegistry.Instance.LoadFromBitmap</c>, so that
    /// sprites and tiles can show it. Later drawing does not change it.
    /// </summary>
    /// <returns>The bitmap, a copy that the caller owns.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the target was disposed.</exception>
    public GfxBitmap ToBitmap()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            var bitmap = new GfxBitmap(new GfxImageInfo(_width, _height, GfxImageInfo.PlatformColorType, GfxAlphaType.Premul));
            using var canvas = new GfxCanvas(bitmap);
            canvas.Clear(GfxColors.Transparent);
            if (_picture.Image is { } image)
                canvas.DrawImage(image, 0, 0, GfxSamplingOptions.Default);
            return bitmap;
        }
    }

    /// <summary>Frees the pixels. Lists that still name the target draw nothing for it.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
                return;

            Volatile.Write(ref _disposed, true);
            DropPictures();
            if (_drawingOwner is null)
                DropSurface();      //otherwise when that drawing has ended
            Volatile.Write(ref _version, _version + 1);
        }

        Interlocked.Exchange(ref _painter, null)?.Dispose();
    }

    /// <summary>Starts to draw here; null when the target is disposed or already being drawn into.</summary>
    /// <param name="owner">Who draws. Pictures it made in an earlier pass are freed, apart from the last one.</param>
    /// <param name="pass">The pass of that owner: the work on one published list.</param>
    /// <param name="clear">The color to start with, or null for what is there.</param>
    internal GfxCanvas? BeginDrawing(object owner, long pass, GfxColor? clear)
    {
        lock (_gate)
        {
            if (_disposed || _drawingOwner is not null)
                return null;

            for (var i = _replaced.Count - 1; i >= 0; i--)
            {
                if (ReferenceEquals(_replaced[i].Owner, owner) && _replaced[i].Pass != pass)
                {
                    _replaced[i].Image?.Dispose();
                    _replaced.RemoveAt(i);
                }
            }

            if (_surface is null)
            {
                _surface = GfxSurface.Create(
                    new GfxImageInfo(_width, _height, GfxImageInfo.PlatformColorType, GfxAlphaType.Premul));
                if (_surface is null)
                    throw new InvalidOperationException($"No memory for a render target of {_width} x {_height}.");
                _surface.Canvas.Clear(GfxColors.Transparent);
                _surfaceSize = (_width, _height);
            }

            _drawingOwner = owner;
            _drawingPass = pass;
            if (clear is { } color)
                _surface.Canvas.Clear(color);
            return _surface.Canvas;
        }
    }

    /// <summary>Makes what was drawn since <see cref="BeginDrawing"/> the picture that everybody sees.</summary>
    internal void ShowDrawing()
    {
        lock (_gate)
        {
            //Resized while it was drawn into: this drawing has the old size
            if (_disposed || _surface is null || _drawingOwner is null || !SurfaceHasOurSize)
                return;

            var image = _surface.Snapshot();
            GpuTextureCache.NoteShortLived(image.UniqueId);
            if (_picture.Image is not null)
                _replaced.Add(_picture);
            if (_replaced.Count > MaxReplaced)
            {
                _replaced[0].Image?.Dispose();
                _replaced.RemoveAt(0);
            }

            _picture = new Picture(image, _drawingOwner, _drawingPass);
            Volatile.Write(ref _version, _version + 1);
        }
    }

    /// <summary>Ends what <see cref="BeginDrawing"/> started.</summary>
    internal void EndDrawing()
    {
        ShowDrawing();
        lock (_gate)
        {
            _drawingOwner = null;
            if (_disposed || !SurfaceHasOurSize)
                DropSurface();
        }
    }

    /// <summary>Gets the picture for a list that has to show exactly this one later, see <see cref="DrawOn"/>.</summary>
    internal GfxImage? CurrentPicture
    {
        get
        {
            lock (_gate)
                return _picture.Image;
        }
    }

    /// <summary>Gets whether the newest picture was drawn by an owner in a pass of its.</summary>
    internal bool HasPictureOf(object owner, long pass)
    {
        lock (_gate)
            return ReferenceEquals(_picture.Owner, owner) && _picture.Pass == pass;
    }

    /// <summary>Draws a picture of this target.</summary>
    /// <param name="canvas">The canvas.</param>
    /// <param name="wanted">A former <see cref="CurrentPicture"/>, or null for the newest picture. One that was freed since is
    /// replaced by the newest.</param>
    /// <param name="destination">Where it lands.</param>
    /// <param name="sampling">How it is scaled.</param>
    /// <param name="paint">The paint.</param>
    internal void DrawOn(GfxCanvas canvas, GfxImage? wanted, GfxRect destination, GfxSamplingOptions sampling, GfxPaint paint)
    {
        //Under the lock, because the pictures are freed under it
        lock (_gate)
        {
            var image = wanted is { } kept && kept.Handle != IntPtr.Zero ? kept : _picture.Image;
            if (image is not null)
                canvas.DrawImage(image, destination, sampling, paint);
        }
    }

    private bool SurfaceHasOurSize => _surfaceSize == (_width, _height);

    private static void Check(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(width, MaxDimension);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(height, MaxDimension);
    }

    private void DropPictures()
    {
        foreach (var picture in _replaced)
            picture.Image?.Dispose();

        _replaced.Clear();
        _picture.Image?.Dispose();
        _picture = default;
    }

    private void DropSurface()
    {
        _surface?.Dispose();
        _surface = null;
    }
}
