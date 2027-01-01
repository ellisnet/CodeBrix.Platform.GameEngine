using System;
using System.Drawing;
using System.Threading;
using CodeBrix.GameEngine.Rendering;
using CodeBrix.GameEngine.Rendering.Backbuffers;
using CodeBrix.GameEngine.Rendering.Views;
using CodeBrix.GameEngine.Scenes;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.GameEngine.Drawing.Direct.DrawLists; //CodeBrix (not from Gondwana)

/// <summary>
/// A direct drawing that paints the last published <see cref="DrawListSnapshot"/> of a <see cref="DrawList"/> (or
/// of any snapshot source): on a scene layer (world pixels, scrolls with the camera; a pixel layer from
/// <c>Scene.AddPixelLayer</c> is the usual home) or on a view (screen pixels, a HUD or menu over everything).
/// </summary>
/// <remarks>
/// <para>
/// Commands are in the drawing's coordinate space, as for particles: world pixels in scene-layer mode, screen
/// pixels in view mode, clipped to the drawing's bounds. When the destination on screen is larger or smaller than
/// the bounds (camera zoom), the list is scaled with it.
/// </para>
/// <para>
/// Threading: the drawing only ever reads immutable snapshots. <see cref="Update"/> (engine thread, once per
/// rendered frame, after <c>AfterBackgroundTasksExecute</c> and the fixed steps) takes the source's latest
/// snapshot as <see cref="Current"/> and, when it changed, marks the drawing dirty so the CPU tier's
/// dirty-rectangle path repaints it (always dirty while the game keeps publishing, idle when it stops). Both tiers
/// paint <see cref="Current"/>, on the engine thread. A source function passed to a constructor is called on that
/// thread too, and must only read a published reference (as <see cref="DrawList.Published"/> does).
/// </para>
/// </remarks>
public sealed class DrawListDrawing : DirectDrawingBase
{
    private readonly Func<DrawListSnapshot?> _source;
    private readonly DrawListPainter _painter = new();
    private DrawListSnapshot _current = DrawListSnapshot.Empty;
    private long _targetVersion;

    /// <summary>Creates a drawing on a scene layer that paints a draw list's published snapshots.</summary>
    /// <param name="renderSurfaceHost">The render surface host.</param>
    /// <param name="sceneLayer">The scene layer.</param>
    /// <param name="worldBounds">The layer area to draw in, in world pixels.</param>
    /// <param name="list">The draw list.</param>
    /// <param name="nickname">An optional name for diagnostics.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="list"/> or <paramref name="renderSurfaceHost"/> is null.</exception>
    public DrawListDrawing(RenderSurfaceHostBase renderSurfaceHost, SceneLayer sceneLayer, Rectangle worldBounds, DrawList list,
        string? nickname = null)
        : this(renderSurfaceHost, sceneLayer, worldBounds, SourceOf(list), nickname)
    {
    }

    /// <summary>Creates a drawing on a view (screen space) that paints a draw list's published snapshots.</summary>
    /// <param name="renderSurfaceHost">The render surface host.</param>
    /// <param name="view">The view.</param>
    /// <param name="screenBounds">The screen area to draw in, in pixels.</param>
    /// <param name="list">The draw list.</param>
    /// <param name="nickname">An optional name for diagnostics.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="list"/> or <paramref name="renderSurfaceHost"/> is null.</exception>
    public DrawListDrawing(RenderSurfaceHostBase renderSurfaceHost, View view, Rectangle screenBounds, DrawList list,
        string? nickname = null)
        : this(renderSurfaceHost, view, screenBounds, SourceOf(list), nickname)
    {
    }

    /// <summary>
    /// Creates a drawing on a scene layer that paints whatever snapshot a source returns, for a game that publishes
    /// several lists together in one object of its own. The source is called on the engine thread: it must only read
    /// a published reference. A null result paints nothing.
    /// </summary>
    /// <param name="renderSurfaceHost">The render surface host.</param>
    /// <param name="sceneLayer">The scene layer.</param>
    /// <param name="worldBounds">The layer area to draw in, in world pixels.</param>
    /// <param name="source">Returns the latest published snapshot.</param>
    /// <param name="nickname">An optional name for diagnostics.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> or <paramref name="renderSurfaceHost"/> is null.</exception>
    public DrawListDrawing(RenderSurfaceHostBase renderSurfaceHost, SceneLayer sceneLayer, Rectangle worldBounds,
        Func<DrawListSnapshot?> source, string? nickname = null)
        : base(Checked(renderSurfaceHost, source), DirectDrawingMode.SceneLayer, sceneLayer, null, null, worldBounds, nickname)
    {
        _source = source;
    }

    /// <summary>
    /// Creates a drawing on a view (screen space) that paints whatever snapshot a source returns. The source is called
    /// on the engine thread: it must only read a published reference. A null result paints nothing.
    /// </summary>
    /// <param name="renderSurfaceHost">The render surface host.</param>
    /// <param name="view">The view.</param>
    /// <param name="screenBounds">The screen area to draw in, in pixels.</param>
    /// <param name="source">Returns the latest published snapshot.</param>
    /// <param name="nickname">An optional name for diagnostics.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> or <paramref name="renderSurfaceHost"/> is null.</exception>
    public DrawListDrawing(RenderSurfaceHostBase renderSurfaceHost, View view, Rectangle screenBounds,
        Func<DrawListSnapshot?> source, string? nickname = null)
        : base(Checked(renderSurfaceHost, source), DirectDrawingMode.View, null, view, screenBounds, null, nickname)
    {
        _source = source;
    }

    /// <summary>
    /// Gets or sets how pictures are sampled when scaled. Defaults to <see cref="ImageFilterQuality.Low"/> (linear,
    /// no mipmaps): mipmaps of a raster picture are rebuilt on every draw on the CPU tier, which costs far more than
    /// it improves sprites drawn near their own size.
    /// </summary>
    public ImageFilterQuality FilterQuality { get; set; } = ImageFilterQuality.Low;

    /// <summary>
    /// Gets the snapshot taken by the last <see cref="Update"/> (the one the CPU tier paints);
    /// <see cref="DrawListSnapshot.Empty"/> before the first update.
    /// </summary>
    public DrawListSnapshot Current => Volatile.Read(ref _current);

    //For tests
    internal int FontCount => _painter.FontCount;

    /// <summary>
    /// Advances fades and reveals, takes the source's latest snapshot as <see cref="Current"/>, draws what it draws into render
    /// targets (once per snapshot, also while this drawing is hidden), and marks the drawing dirty when the snapshot is a
    /// different one than before or a render target it shows has a new picture.
    /// </summary>
    /// <param name="tick">The engine tick.</param>
    public override void Update(long tick)
    {
        base.Update(tick);

        var latest = _source() ?? DrawListSnapshot.Empty;
        if (!ReferenceEquals(latest, _current))
        {
            _painter.PaintTargets(latest, FilterQuality);
            Volatile.Write(ref _current, latest);
            _targetVersion = latest.TargetVersion;
            ForceRefresh();
        }
        else if (latest.NamesTargets && latest.TargetVersion is var version && version != _targetVersion)
        {
            _targetVersion = version;
            ForceRefresh();
        }
    }

    /// <inheritdoc />
    protected override void OnDraw(BackbufferBase backbuffer, RectangleF destRectScreen)
    {
        var canvas = backbuffer.Canvas;
        if (canvas == null || destRectScreen.Width <= 0 || destRectScreen.Height <= 0)
            return;

        //The snapshot Update took, because it is the one the drawing was marked dirty for
        var snapshot = Volatile.Read(ref _current);
        if (snapshot.CommandArray.Length == 0)
            return;

        var source = Mode == DirectDrawingMode.SceneLayer ? WorldBounds : ScreenBounds;
        var scaleX = source.Width > 0 ? destRectScreen.Width / source.Width : 1f;
        var scaleY = source.Height > 0 ? destRectScreen.Height / source.Height : 1f;

        canvas.Save();
        canvas.ClipRect(new GfxRect(destRectScreen.Left, destRectScreen.Top, destRectScreen.Right, destRectScreen.Bottom));
        canvas.Translate(destRectScreen.Left, destRectScreen.Top);
        if (scaleX != 1f || scaleY != 1f)
            canvas.Scale(scaleX, scaleY);
        canvas.Translate(-source.Left, -source.Top);

        _painter.Paint(canvas, snapshot, FilterQuality);
        canvas.Restore();
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _painter.Dispose();
        }

        base.Dispose(disposing);
    }

    //Checks the source BEFORE the base constructor registers the drawing with DirectDrawingManager, so a rejected
    //  call never leaves a half-built drawing behind for the engine to update
    private static RenderSurfaceHostBase Checked(RenderSurfaceHostBase renderSurfaceHost, Func<DrawListSnapshot?> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return renderSurfaceHost;
    }

    private static Func<DrawListSnapshot?> SourceOf(DrawList list)
    {
        ArgumentNullException.ThrowIfNull(list);
        return () => list.Published;
    }
}
