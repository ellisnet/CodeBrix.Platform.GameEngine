using System.Drawing;
using CodeBrix.Platform.GameEngine.Drawing;
using CodeBrix.Platform.GameEngine.Drawing.Coordinates;
using CodeBrix.Platform.GameEngine.Drawing.Sprites;
using CodeBrix.Platform.GameEngine.Drawing.Tilesheets;
using CodeBrix.Platform.GameEngine.Rendering.Views;
using CodeBrix.Platform.GameEngine.Scenes;
using CodeBrix.Platform.GameEngine.Skia;
using CodeBrix.Platform.GameEngine.Timers;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.Platform.GameEngine;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.Platform.GameEngine.Rendering.Backbuffers; //was previously: Gondwana.Rendering.Backbuffers;
/// <summary>
/// A backbuffer that is drawn on the GPU, on the Graphite context of the window it is shown in.
/// </summary>
/// <remarks>
/// <para>
/// <strong>Two threads, two halves.</strong> The engine thread records each frame: between
/// <see cref="BeginFrame"/> and <see cref="EndFrame"/> the drawing on <see cref="Canvas"/> becomes a list of
/// commands, and nothing is drawn yet. The thread that owns the graphics context plays the newest finished
/// frame onto the GPU surface while the window is painted. The pixels stay on the GPU. A frame that was
/// replaced before a paint took it is dropped, and neither thread waits for the other.
/// </para>
/// <para>
/// <strong>Without a graphics context</strong> - before the first <see cref="EnsureInitialized"/>, after
/// <see cref="ReleaseGpuSurface"/>, and always in a window that is drawn by the software renderer - the
/// frames are played onto an ordinary CPU surface.
/// </para>
/// <para>
/// <strong>Thread safety:</strong> <see cref="Canvas"/>, <see cref="BeginFrame"/>, <see cref="EndFrame"/> and the
/// drawing members belong to the engine thread; <see cref="EnsureInitialized"/> and
/// <see cref="Snapshot"/> to the thread that owns the context. <see cref="CaptureLastFrame"/>,
/// <see cref="ToByteArray"/>, <see cref="RequestResize"/> and the plain configuration properties can be used from
/// any thread.
/// </para>
/// </remarks>
public class GpuBackbuffer : BackbufferBase
{
    // An untaken frame of this age is recorded anew even when nobody seems to want it, so that no surface can
    // stall, and a window that comes back shows something recent.
    private static readonly long UntakenFrameLifetime = HighResTimer.TicksPerSecond / 10;

    // A window that has taken no frame for this long counts as one that is not painted.
    private static readonly long NotPaintedAfter = HighResTimer.TicksPerSecond / 2;

    private volatile bool _disposed;

    // Between the two threads.
    private readonly RenderFrameMailbox _frames = new();
    private long _lastTakenTick;

    // The recording half: engine thread.
    private readonly GfxPictureRecorder _frameRecorder = new();
    private GfxCanvas? _recordingCanvas;    // null between EndFrame and the next drawing

    // The playing half: the thread that owns the graphics context. The context is only borrowed.
    private RenderFrameMailbox.Slot? _shown;
    private GfxSurface? _surface;
    private int _surfaceWidth;
    private int _surfaceHeight;
    private bool _surfaceHasFrame;
    private GfxGpuContext? _context;
    private GfxGpuRecorder? _recorder;
    private GpuTextureCache? _textures;

    private sealed record Resolution(int Width, int Height);
    private Resolution? _requestedResolution;

    private int _targetFps = 60;

    // Frame counter used to compute the actual rendered FPS.
    // Incremented by the adapter through RecordFrame(); consumed atomically by the engine's CPS sampler.
    private long _frameCount;

    /// <summary>
    /// Gets or sets the target frame rate associated with this GPU backbuffer.
    /// </summary>
    /// <remarks>
    /// This value is kept in sync with <see cref="CodeBrix.Platform.GameEngine.Configuration.EngineConfiguration.TargetFPS"/>
    /// (which propagates its value to all registered GPU backbuffers).  The engine's own foreground
    /// cycle — not the backbuffer — is responsible for throttling the frame rate; see
    /// <see cref="CodeBrix.Platform.GameEngine.Configuration.EngineConfiguration.TargetFPS"/> for details.
    /// </remarks>
    /// <value>
    /// The desired frames per second.  Negative values are clamped to zero.  The default is 60.
    /// </value>
    public int TargetFps
    {
        get => _targetFps;
        set => _targetFps = value < 0 ? 0 : value;
    }

    /// <summary>
    /// Gets or sets a value indicating whether vertical synchronisation (vsync) is enabled.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This property only applies to <see cref="GpuBackbuffer"/>; other backbuffer types ignore it.
    /// </para>
    /// <para>
    /// This value is kept in sync with <see cref="CodeBrix.Platform.GameEngine.Configuration.EngineConfiguration.VSync"/>
    /// (which propagates its value to all registered GPU backbuffers). It is a request to the adapter that
    /// presents this backbuffer. An adapter whose window is presented by the platform has no use for it.
    /// </para>
    /// </remarks>
    /// <value>
    /// <see langword="true"/> to synchronise presentation with the monitor refresh; otherwise
    /// <see langword="false"/>.  The default is <see langword="true"/>.
    /// </value>
    public bool VSync { get; set; } = true;

    /// <summary>
    /// Initializes a new instance of the <see cref="GpuBackbuffer"/> class with the specified dimensions.
    /// </summary>
    /// <param name="width">The initial width of the backbuffer in pixels.</param>
    /// <param name="height">The initial height of the backbuffer in pixels.</param>
    public GpuBackbuffer(int width, int height)
        : base(width, height)
    {
        // Apply the current engine configuration defaults for the settings this backbuffer
        // explicitly copies at construction time: TargetFps and VSync.
        var config = Engine.Instance.Configuration;
        TargetFps = config.TargetFPS;
        VSync = config.VSync;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Always <see langword="true"/>: the engine loop only records the frames of this surface, and the platform
    /// adapter draws them.
    /// </remarks>
    public override bool IsGpuThreadRendered => true;

    /// <summary>
    /// Gets whether the backbuffer has a GPU surface now, rather than its CPU surface.
    /// </summary>
    internal bool IsOnGpu => _recorder is not null;

    /// <summary>
    /// Whether a finished frame is waiting to be drawn. Any thread.
    /// </summary>
    internal bool HasNewFrame => _frames.TryGetWaiting(out _);

    /// <summary>The frames that were finished, those that were dropped, and the slots in use. Any thread.</summary>
    internal (long Published, long Dropped, int InUse) FrameCounters => _frames.Counters;

    /// <summary>The number of drawing commands in the newest finished frame. For tests.</summary>
    internal int NewestFrameOperations
    {
        get
        {
            using var frame = _frames.RetainNewest();
            return frame?.OperationCount ?? 0;
        }
    }

    /// <summary>
    /// Tells the engine whether it should record a frame now.
    /// </summary>
    /// <remarks>
    /// With a <see cref="TargetFps"/> every frame the engine asks for is recorded, so that a paint finds the
    /// newest. Without one the engine runs as fast as it can, and a frame is recorded only when the last one was
    /// taken; anything else would be work for frames nobody sees. The same goes for a window that is not
    /// painted. An untaken frame that has become old is replaced in both cases, so nothing depends on a paint
    /// that never comes.
    /// </remarks>
    /// <param name="now">The current tick of the <see cref="HighResTimer"/>.</param>
    internal override bool WantsFrame(long now)
    {
        if (!_frames.TryGetWaiting(out long producedTick))
            return true;

        if (now - producedTick >= UntakenFrameLifetime)
            return true;

        return TargetFps > 0 && now - Interlocked.Read(ref _lastTakenTick) < NotPaintedAfter;
    }

    /// <summary>
    /// Gives up the GPU surface and everything else made with the context, so that a later
    /// <see cref="EnsureInitialized"/> can start again on another context. The newest frame is kept and is
    /// drawn again on the next surface.
    /// </summary>
    /// <remarks>
    /// The adapter calls it when its canvas leaves the visual tree and before the window's graphics device
    /// goes away. Call it on the thread that owns the context, while the context still exists. No-op after
    /// <see cref="Dispose"/>.
    /// </remarks>
    internal void ReleaseGpuSurface()
    {
        if (_disposed) return;

        DisposeSurface();
        DisposeRecorder();
    }

    /// <summary>
    /// Queues an explicit logical resolution change, applied by the next <see cref="BeginFrame"/> on the engine
    /// thread. The surface follows when the first frame of that size is drawn.
    /// </summary>
    /// <param name="width">The new logical width in pixels.</param>
    /// <param name="height">The new logical height in pixels.</param>
    /// <remarks>
    /// Multiple requests are coalesced; only the most recent one is applied. Adapter resizing must
    /// never call this: a window resize changes presentation only.
    /// </remarks>
    protected internal override void RequestResize(int width, int height)
        => Interlocked.Exchange(ref _requestedResolution, new(width, height));

    /// <inheritdoc/>
    internal override bool HasPendingResize => Volatile.Read(ref _requestedResolution) is not null;

    /// <summary>
    /// Makes the backbuffer draw its frames on the GPU, on <paramref name="context"/>.
    /// </summary>
    /// <remarks>
    /// Call it on the thread that owns the context, from the paint callback, before the frame is drawn. It does
    /// nothing when the backbuffer uses that context already. The size of the surface is that of the frame that
    /// is drawn: neither a window resize nor a change of the render resolution needs a call here.
    /// </remarks>
    /// <param name="context">The window's Graphite context. It is borrowed: the backbuffer never disposes it.</param>
    /// <returns>
    /// <see langword="true"/> when the backbuffer uses another context now; otherwise <see langword="false"/>.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> is <see langword="null"/>.</exception>
    public bool EnsureInitialized(GfxGpuContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (_disposed || ReferenceEquals(_context, context))
            return false;

        DisposeSurface();
        DisposeRecorder();

        try
        {
            CreateRecorder(context);
            CreateSurface(_shown?.Frame?.Width ?? Width, _shown?.Frame?.Height ?? Height);
        }
        catch
        {
            // Stay usable: the caller can go on without the context, on a CPU surface.
            DisposeSurface();
            DisposeRecorder();
            throw;
        }

        return true;
    }

    /// <summary>
    /// Gets the canvas for drawing operations. It records the frame, so it belongs to no surface
    /// (its <see cref="GfxCanvas.Surface"/> is <see langword="null"/>) and it is a different object in every
    /// frame: ask for it each time. An image that exists on the GPU only cannot be drawn on it.
    /// </summary>
    public override GfxCanvas Canvas
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            return _recordingCanvas ??= _frameRecorder.BeginRecording(new GfxRect(0, 0, Width, Height));
        }
    }

    /// <summary>
    /// Starts to record a new frame, after applying a pending logical resolution request. What was recorded
    /// since the last <see cref="EndFrame"/> is forgotten.
    /// </summary>
    protected internal override void BeginFrame()
    {
        if (_disposed) return;

        CancelFrame();

        var request = Interlocked.Exchange(ref _requestedResolution, null);

        if (request is { Width: > 0, Height: > 0 } && (request.Width != Width || request.Height != Height))
            UpdateSize(request.Width, request.Height);

        var c = Canvas;
        c.Clear(ClearColor);    // the frame does not depend on the one that was drawn before it
        c.Save();
        c.ClipRect(new GfxRect(0, 0, Width, Height));
    }

    /// <summary>
    /// Finishes the frame that is being recorded and hands it to the thread that draws it.
    /// </summary>
    protected internal override void EndFrame()
    {
        if (_disposed || _recordingCanvas is null)
            return;

        _recordingCanvas = null;
        var commands = _frameRecorder.EndRecording();
        var slot = _frames.TryBeginBuild();

        if (slot is null)
        {
            commands.Dispose();
            return;
        }

        _frames.Publish(slot, new RenderFrameSnapshot(commands, HighResTimer.GetCurrentTick(), Width, Height));
    }

    /// <summary>
    /// Forgets the frame that is being recorded.
    /// </summary>
    internal override void CancelFrame()
    {
        if (_recordingCanvas is null)
            return;

        _recordingCanvas = null;
        _frameRecorder.EndRecording().Dispose();
    }

    /// <summary>
    /// Draws the newest finished frame on the surface, if the surface does not hold it already. Call it on the
    /// thread that owns the graphics context.
    /// </summary>
    /// <returns><see langword="true"/> when that frame was not drawn before.</returns>
    internal override bool PlayNewestFrame()
    {
        if (_disposed)
            return false;

        var newer = _frames.TryAcquire(_shown);

        if (newer is not null)
        {
            _shown = newer;
            Interlocked.Exchange(ref _lastTakenTick, HighResTimer.GetCurrentTick());
        }

        // Another surface has nothing on it yet and gets the frame that is shown once more.
        if (_shown?.Frame is { } frame && (newer is not null || !_surfaceHasFrame))
            Play(frame);

        return newer is not null;
    }

    private void Play(RenderFrameSnapshot frame)
    {
        if (_surface is null || _surfaceWidth != frame.Width || _surfaceHeight != frame.Height)
        {
            DisposeSurface();
            CreateSurface(frame.Width, frame.Height);
        }

        _textures?.BeginFrame();
        frame.Replay(_surface!.Canvas);

        if (_recorder is null)
            _surface.Flush();
        else
            SubmitRecordedWork();

        _surfaceHasFrame = true;
    }

    /// <summary>
    /// Hands what the recorder holds to the GPU, ahead of the window's own frame that will draw this surface.
    /// </summary>
    private void SubmitRecordedWork()
    {
        using var recording = _recorder!.Snap();

        if (recording is null)
            throw new InvalidOperationException("The GPU frame could not be recorded.");

        var status = _context!.InsertRecording(recording);

        if (status != GfxGpuInsertStatus.Success)
            throw new InvalidOperationException($"The GPU did not take the frame ({status}).");

        _context.Submit();
    }

    /// <summary>
    /// Returns the newest finished frame as a raster image, drawn once more on the CPU.
    /// </summary>
    /// <remarks>
    /// Can be called from any thread and never waits for the GPU. The result is what the CPU renderer makes of
    /// the same drawing: edges can differ from the GPU's by their anti-aliasing.
    /// </remarks>
    /// <returns>
    /// The image, which the caller owns, or <see langword="null"/> when no frame was finished yet.
    /// </returns>
    internal GfxImage? CaptureLastFrame()
    {
        using var frame = _frames.RetainNewest();

        if (frame is null)
            return null;

        using var surface = GfxSurface.Create(CpuInfo(frame.Width, frame.Height));

        if (surface is null)
            return null;

        frame.Replay(surface.Canvas);
        return surface.Snapshot();
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The newest finished frame is drawn once more on the CPU, because the pixels of a Graphite surface cannot
    /// be read synchronously. Before the first frame the image is empty.
    /// </remarks>
    public override byte[] ToByteArray(GfxEncodedImageFormat format = GfxEncodedImageFormat.Png, int quality = 100)
    {
        using var image = CaptureLastFrame() ?? EmptyImage();
        using var data = image.Encode(format, quality);
        return data.ToArray();
    }

    private GfxImage EmptyImage()
    {
        using var surface = GfxSurface.Create(CpuInfo(Width, Height));
        surface.Canvas.Clear(ClearColor);
        return surface.Snapshot();
    }

    /// <inheritdoc/>
    internal override Size DrawnSize => _surfaceHasFrame ? new Size(_surfaceWidth, _surfaceHeight) : default;

    /// <inheritdoc/>
    internal override bool DrawTo(GfxCanvas canvas, GfxSamplingOptions sampling)
    {
        if (_disposed || _surface is null || !_surfaceHasFrame)
            return false;

        // The surface's own texture is drawn; a snapshot would copy it first.
        _surface.Draw(canvas, 0, 0, sampling);
        return true;
    }

    /// <summary>
    /// Draws a single tile frame to the backbuffer at the specified screen location.
    /// </summary>
    /// <param name="tile">The tile to render.</param>
    /// <param name="destRectScreen">The destination rectangle in screen coordinates.</param>
    /// <remarks>
    /// Drawable types apply their own visual transforms (such as sprite rotation) before calling this method.
    /// </remarks>
    protected internal override void DrawTileFrame(Tile tile, RectangleF destRectScreen)
    {
        var image = tile.CurrentFrame.GfxImage;
        if (image is null) return;

        Canvas.DrawImage(image, destRectScreen.ToGfxRect(), GfxSamplingOptions.Default);
    }

    // ── Layers, with their tiles in batches ──────────────────────────────────

    private readonly TileBatcher _tiles = new();
    private readonly List<(Tile Tile, WrappedDrawable? Instance)> _markedTiles = [];
    private long _layerPass;

    /// <summary>
    /// Gets or sets whether the tiles of a layer are drawn in batches. <see langword="null"/>, the default, means on
    /// the GPU only: on a CPU surface triangles bring nothing. Tests and measurements set it to compare the two.
    /// </summary>
    internal bool? DrawsTilesInBatches { get; set; }

    /// <inheritdoc/>
    internal override void DrawLayer(View view, SceneLayer layer, Rectangle worldRect, Rectangle clipRect)
    {
        // A derived backbuffer may draw its tiles in its own way.
        if (!(DrawsTilesInBatches ?? IsOnGpu) || GetType() != typeof(GpuBackbuffer))
        {
            base.DrawLayer(view, layer, worldRect, clipRect);
            return;
        }

        var canvas = Canvas;
        canvas.Save();
        canvas.ClipRect(clipRect.ToGfxRect());
        _tiles.Clear();
        _markedTiles.Clear();

        var pass = new TilePass(
            ++_layerPass,
            view.GetScreenMap(layer),
            layer.ShowGridLines || layer.ShowCollisionBoxes,
            layer.CoordinateSystemType != CoordinateSystemTypes.Orthogonal);
        var query = layer.FrameQuery;

        query.Prepare(worldRect);

        if (query.IsGrid)
            DrawGrid(view, layer, query, worldRect, pass);
        else
            DrawListed(view, layer, query, pass);

        _tiles.Flush(canvas);
        PostDrawTiles(view, _markedTiles);
        _markedTiles.Clear();
        canvas.Restore();
    }

    /// <summary>What is the same for all tiles of a layer in a view.</summary>
    private readonly record struct TilePass(long Number, LayerScreenMap Map, bool MarksAllTiles, bool TilesOverlap);

    private void DrawGrid(View view, SceneLayer layer, LayerFrameQuery query, Rectangle worldRect, TilePass pass)
    {
        var others = query.Others;
        int next = 0;

        // All tiles have the Z-order 0, and what stands at the same Z-order is drawn after them.
        while (next < others.Count && others[next].ZOrder < 0)
            DrawOther(view, others[next++]);

        var cells = query.Cells;
        var tiles = layer.TileArray;
        int width = layer.TileWidth;
        int height = layer.TileHeight;
        var origin = layer.OriginPx;
        var region = default(RegionLookup);

        for (int y = cells.MinY; y <= cells.MaxY; y++)
        {
            int top = height * y - origin.Y;

            for (int x = cells.MinX; x <= cells.MaxX; x++)
            {
                var tile = tiles[x, y];

                if (tile is null || !tile.visible)
                    continue;

                var world = new Rectangle(width * x - origin.X, top, width, height);
                region.Find(tile);

                if (!region.Overhang.IsEmpty)
                    world = TileBounds.ApplyOverhang(world, region.Overhang, include: true);

                if (world.IntersectsWith(worldRect))
                    DrawTile(tile, null, world, ref region, pass);
            }
        }

        while (next < others.Count)
            DrawOther(view, others[next++]);
    }

    private void DrawListed(View view, SceneLayer layer, LayerFrameQuery query, TilePass pass)
    {
        var others = query.Others;
        int next = 0;
        int nextZOrder = others.Count > 0 ? others[0].ZOrder : int.MaxValue;
        var region = default(RegionLookup);

        foreach (var entry in query.Tiles)
        {
            // What stands at the Z-order of a tile is drawn after it.
            while (nextZOrder < entry.Tile.zOrder)
            {
                DrawOther(view, others[next++]);
                nextZOrder = next < others.Count ? others[next].ZOrder : int.MaxValue;
            }

            if (!entry.Tile.visible)
                continue;

            region.Find(entry.Tile);

            if (entry.Instance is null)
            {
                DrawTile(entry.Tile, null, entry.World, ref region, pass);
                continue;
            }

            using var scope = entry.Instance.Enter(view);
            DrawTile(entry.Tile, entry.Instance, entry.World, ref region, pass with { Map = view.GetScreenMap(layer) });
        }

        while (next < others.Count)
            DrawOther(view, others[next++]);
    }

    private void DrawTile(SceneLayerTile tile, WrappedDrawable? instance, Rectangle world, ref RegionLookup region, in TilePass pass)
    {
        if (pass.MarksAllTiles || tile.enableFog)
            _markedTiles.Add((tile, instance));

        if (region.Region is null)
            return;

        int column = tile.frame.XTile;
        int row = tile.frame.YTile;
        var atlas = region.Atlas ?? region.Region.GetAtlas(pass.Number, column, row);

        if (atlas is null)
            return;

        if (atlas.IsWhole)
            region.Atlas = atlas;

        if (!atlas.TryFind(column, row, out int x, out int y))
            return;

        var map = pass.Map;
        _tiles.Add(
            Canvas, atlas, x, y,
            map.X(world.Left), map.Y(world.Top), map.X(world.Right), map.Y(world.Bottom),
            pass.TilesOverlap || !region.Overhang.IsEmpty);
    }

    private void DrawOther(View view, IDrawable entry)
    {
        _tiles.Flush(Canvas);
        var instance = entry as WrappedDrawable;
        var drawable = instance?.Owner ?? entry;
        using var scope = instance?.Enter(view);

        if (!drawable.Visible)
            return;

        var destRectScreen = drawable.GetDrawLocationScreen(view);

        if (drawable is Sprite sprite)
            destRectScreen = sprite.ApplyJiggleToDestRect(destRectScreen);

        drawable.Draw(this, destRectScreen);

        if (drawable is Tile tile)
            _markedTiles.Add((tile, instance));
    }

    /// <summary>
    /// The tilesheet region of a tile's frame. Neighbours mostly have the same, and it is looked up by name.
    /// </summary>
    private struct RegionLookup
    {
        private Tilesheet? _sheet;
        private string? _name;

        public TilesheetRegion? Region;
        public TileAtlas? Atlas;
        public Spacing Overhang;

        public void Find(SceneLayerTile tile)
        {
            ref readonly var frame = ref tile.frame;

            if (ReferenceEquals(frame.Tilesheet, _sheet) && ReferenceEquals(frame.RegionName, _name))
                return;

            _sheet = frame.Tilesheet;
            _name = frame.RegionName;
            Atlas = null;
            Region = _sheet?.GetRegion(_name);
            Overhang = Region?.Overhang ?? Spacing.None;
        }
    }

    /// <summary>
    /// Draws the newest finished frame and returns an immutable snapshot of it. Before the first frame the image
    /// is empty.
    /// </summary>
    /// <remarks>
    /// Call it on the thread that owns the graphics context. On the GPU it copies the surface into a texture of
    /// its own, whose pixels cannot be read synchronously. To only draw the surface somewhere, use
    /// <see cref="RenderSurfaceHostBase.GpuDrawCurrentFrameToCanvas(GfxCanvas)"/>, which copies nothing. The
    /// caller must dispose the returned image.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown if the backbuffer has been disposed.</exception>
    protected internal override GfxImage Snapshot()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        PlayNewestFrame();
        return SnapshotSurface() ?? EmptyImage();
    }

    /// <summary>
    /// Returns a snapshot of the frame that is on the surface, or <see langword="null"/> when there is none. The
    /// same rules as for <see cref="Snapshot"/> apply.
    /// </summary>
    internal GfxImage? SnapshotSurface()
    {
        if (_disposed || _surface is null || !_surfaceHasFrame)
            return null;

        var image = _surface.Snapshot();

        // The copy is work of this backbuffer's recorder, and whoever draws the image uses another one.
        if (_recorder is not null)
            SubmitRecordedWork();

        return image;
    }

    // ── Actual FPS tracking ──────────────────────────────────────────────────

    /// <summary>
    /// Records that one new frame has been drawn.  Called by the platform adapter for every
    /// frame it takes, so the engine can compute the actual rendered FPS.
    /// </summary>
    public void RecordFrame() => Interlocked.Increment(ref _frameCount);

    /// <summary>
    /// Returns the number of frames recorded since the last call and atomically resets the
    /// counter to zero.  Called by the engine's CPS sampler on the background thread.
    /// </summary>
    internal long ConsumeFrameCount() => Interlocked.Exchange(ref _frameCount, 0);

    // ── Surface creation helpers ─────────────────────────────────────────────

    private void CreateRecorder(GfxGpuContext context)
    {
        // Without a provider Graphite leaves out every raster image that is drawn.
        var textures = new GpuTextureCache();
        _recorder = context.CreateRecorder(-1, textures.Provide, textures.Dispose);

        if (_recorder is null)
        {
            textures.Dispose();
            throw new InvalidOperationException("The graphics context made no recorder.");
        }

        _textures = textures;
        _context = context;
    }

    private void CreateSurface(int width, int height)
    {
        _surface = _recorder is null
            ? GfxSurface.Create(CpuInfo(width, height))
            : GfxSurface.Create(_recorder, new GfxImageInfo(width, height, GfxColorType.Rgba8888, GfxAlphaType.Premul));

        if (_surface is null)
            throw new InvalidOperationException($"Failed to create a {nameof(GpuBackbuffer)} surface ({width}x{height}).");

        _surfaceWidth = width;
        _surfaceHeight = height;
    }

    private static GfxImageInfo CpuInfo(int width, int height)
        => new(width, height, GfxColorType.Bgra8888, GfxAlphaType.Premul);

    private void DisposeSurface()
    {
        _surface?.Dispose();
        _surface = null;
        _surfaceHasFrame = false;
    }

    private void DisposeRecorder()
    {
        _recorder?.Dispose();       // disposes the uploaded images first
        _recorder = null;
        _textures = null;

        // Forget the context as well, so that a release is followed by a real re-initialization when the
        // SAME context comes back: EnsureInitialized skips identical context-and-size pairs.
        _context = null;
    }

    /// <summary>
    /// Releases all resources used by this <see cref="GpuBackbuffer"/>. No frame may be recorded or drawn at the
    /// same time.
    /// </summary>
    public override void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        base.Dispose();
        CancelFrame();
        _frameRecorder.Dispose();
        _frames.Dispose();

        if (_shown is not null)
            _frames.Release(_shown);

        _shown = null;
        DisposeSurface();
        DisposeRecorder();
    }
}
