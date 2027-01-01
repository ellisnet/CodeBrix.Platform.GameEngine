using System.Drawing;
using Microsoft.Extensions.Logging;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.Platform.GameEngine.Drawing.Direct;
using CodeBrix.Platform.GameEngine.Effects;
using CodeBrix.Platform.GameEngine.Extensibility;
using CodeBrix.Platform.GameEngine.Rendering.Backbuffers;
using CodeBrix.Platform.GameEngine.Rendering.Views;
using CodeBrix.Platform.GameEngine.Scenes;
using CodeBrix.Platform.GameEngine.Skia;
using CodeBrix.Platform.GameEngine.Timers;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.Platform.GameEngine.Rendering; //was previously: Gondwana.Rendering;
/// <summary>
/// Hosts a render surface and manages rendering of a scene to a backbuffer of the specified type. Provides coordination
/// between the scene, views, and the underlying UI adapter for efficient rendering and presentation.
/// </summary>
/// <remarks>
/// RenderSurfaceHost&lt;TBackbuffer&gt; is responsible for managing the lifecycle of the backbuffer, handling
/// scene binding, and coordinating redraws based on scene and view changes. It supports partial or full redraws
/// depending on the state of the scene and the RedrawDirtyRectangleOnly property. The scene
/// is drawn, or for a GPU surface recorded, on the engine thread. Apart from
/// <see cref="RenderSurfaceHostBase.RequestRenderResolution"/> the class is not thread-safe.
/// </remarks>
/// <typeparam name="TBackbuffer">
/// The type of backbuffer used for rendering. Must inherit from <see cref="BackbufferBase"/>.
/// </typeparam>
public sealed class RenderSurfaceHost<TBackbuffer> : RenderSurfaceHostBase
    where TBackbuffer : BackbufferBase
{
    private TBackbuffer _backbuffer;
    private bool _resolutionEstablished;
    private int _logicalWidth, _logicalHeight;
    private int _presentationInvalidated = 1;
    private float _deferredRenderScale = float.NaN;
    private (int Width, int Height)? _deferredResolution;
    private Scene _scene = Scene.Empty;

    // Held while a GPU frame is recorded, so that the host is not disposed under it.
    private readonly object _recordingGate = new();

    // Held while a resolution is requested and published together.
    private readonly object _resolutionGate = new();

    // Differ while the render resolution is being changed. Written on the thread that asks for the change.
    private int _resolutionChangesStarted;
    private int _resolutionChangesFinished;

    private readonly RenderSurfaceAdapterBase _renderSurfaceAdapter;
    private readonly ViewManager _viewManager;

    /// <summary>
    /// Occurs when a scene is bound to or unbound from this render surface host.
    /// </summary>
    /// <remarks>
    /// This event fires after the scene binding operation completes. Event handlers receive information
    /// about the previously bound scene (if any) and the newly bound scene. Use this event to respond
    /// to scene changes, such as updating UI elements or resetting state that depends on the active scene.
    /// </remarks>
    public event EventHandler<RenderSurfaceHostBindEventArgs>? BindToScene;

    /// <summary>
    /// Occurs at the beginning of the backbuffer rendering process.
    /// </summary>
    public event Action? RenderBackbufferBegin;

    /// <summary>
    /// Occurs at the end of the backbuffer rendering process.
    /// </summary>
    public event Action? RenderBackbufferEnd;

    /// <summary>
    /// Occurs when a backbuffer render operation is skipped because the scene is not dirty.
    /// </summary>
    public event Action? RenderBackbufferNoOp;

    /// <summary>
    /// Occurs after all scene content (layers, sprites, and direct drawings) has been drawn to the
    /// backbuffer canvas for the current frame, but before the frame is finalised and presented to
    /// the display adapter.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Subscribe to this event to draw post-scene overlays or visual effects — such as color-grading
    /// filters, vignettes, bloom composites, or debug annotations — directly onto the fully-rendered
    /// canvas.  The canvas matrix is reset to identity and the clip covers the full surface at the
    /// point this event fires.  Save and restore canvas state around any operations that modify the
    /// matrix or clip region.
    /// </para>
    /// <para>
    /// <strong>This is the per-surface game-instance hook.</strong>  If you need the same capability
    /// from an engine-wide plugin, implement <see cref="IEnginePlugin.OnPostRenderCanvas"/> instead.
    /// </para>
    /// <para>
    /// Threading: raised on the engine thread, for CPU and GPU surfaces alike. On a GPU surface the canvas
    /// records the frame, which is drawn later on another thread: it has no
    /// <see cref="GfxCanvas.Surface"/>, no pixels can be read from it, and an image that exists on the GPU only
    /// cannot be drawn on it. Do not keep the canvas.
    /// </para>
    /// <para>
    /// This event is not raised when a frame is skipped (scene not dirty) or when the surface has
    /// no configured views.
    /// </para>
    /// </remarks>
    public event Action<GfxCanvas>? RenderBackbufferPostScene;

    private RenderSurfaceHost() : base() => _viewManager = new ViewManager(this);

    /// <summary>
    /// Initializes a new instance of the <see cref="RenderSurfaceHost{TBackbuffer}"/> class with the specified render surface adapter.
    /// </summary>
    /// <param name="renderSurfaceAdapter">The platform-specific adapter that provides the underlying rendering surface.</param>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="renderSurfaceAdapter"/> is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException">Thrown if the adapter has non-positive dimensions.</exception>
    public RenderSurfaceHost(RenderSurfaceAdapterBase renderSurfaceAdapter)
        : this(renderSurfaceAdapter, null)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="RenderSurfaceHost{TBackbuffer}"/> class with the specified
    /// render surface adapter and a factory that creates its backbuffer.
    /// </summary>
    /// <remarks>
    /// Use this overload when the concrete backbuffer type is chosen at run time — for example a
    /// host declared as <c>RenderSurfaceHost&lt;BackbufferBase&gt;</c> whose factory returns either a
    /// <see cref="Backbuffers.BitmapBackbuffer"/> (CPU) or a <see cref="Backbuffers.GpuBackbuffer"/> (GPU).
    /// The factory receives the adapter's initial width and height in pixels.
    /// </remarks>
    /// <param name="renderSurfaceAdapter">The platform-specific adapter that provides the underlying rendering surface.</param>
    /// <param name="backbufferFactory">
    /// A factory invoked once with the adapter's initial pixel dimensions to create the backbuffer,
    /// or <see langword="null"/> to create the default backbuffer for <typeparamref name="TBackbuffer"/>.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="renderSurfaceAdapter"/> is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException">Thrown if the adapter has non-positive dimensions.</exception>
    public RenderSurfaceHost(RenderSurfaceAdapterBase renderSurfaceAdapter, Func<int, int, TBackbuffer>? backbufferFactory) : this()
    {
        _renderSurfaceAdapter = renderSurfaceAdapter ?? throw new ArgumentNullException(nameof(renderSurfaceAdapter));

        // Adapter layout changes presentation; only the first valid layout establishes the
        // logical render resolution (and only while TrackAdapterSize is off).
        RenderSurfaceAdapter.Resized += OnRenderSurfaceAdapterResized;

        var w = RenderSurfaceAdapter.Width;
        var h = RenderSurfaceAdapter.Height;

        if (w <= 0 || h <= 0)
            throw new InvalidOperationException("RenderSurfaceAdapter has non-positive dimensions.");

        _resolutionEstablished = RenderSurfaceAdapter.InitialSizeAvailable;

        var scale = Engine.Instance.Configuration.RenderScale;

        _logicalWidth = _resolutionEstablished ? PresentationTransform.ScaleDimension(w, scale) : 1;
        _logicalHeight = _resolutionEstablished ? PresentationTransform.ScaleDimension(h, scale) : 1;

        _backbuffer = backbufferFactory is not null
            ? backbufferFactory(_logicalWidth, _logicalHeight)
            : CreateBackbuffer(_logicalWidth, _logicalHeight);

        RenderSurfaceAdapter.SetBackbufferSize(_logicalWidth, _logicalHeight);
        Backbuffer.BeginFrame();

        Backbuffer.SizeChanged += OnBackbufferSizeChanged;

        // The engine thread may be running: from here on it draws this host.
        _constructed = true;
        RenderSurfaceHostRegistry.OnConstructed();
    }

    private volatile bool _constructed;

    /// <inheritdoc />
    internal override bool IsConstructed => _constructed;

    private static TBackbuffer CreateBackbuffer(int width, int height)
    {
        var typeName = typeof(TBackbuffer).FullName;
        Console.WriteLine($"CreateBackbuffer called for type: {typeName}, dimensions: {width}x{height}");

        // Use explicit type checking instead of reflection to avoid trimming issues in browser/WASM
        if (typeof(TBackbuffer) == typeof(Backbuffers.BitmapBackbuffer))
        {
            Engine.Logger.LogInformation("Using explicit BitmapBackbuffer constructor for type {TypeName}", typeName);
            return (TBackbuffer)(object)new Backbuffers.BitmapBackbuffer(width, height);
        }

        if (typeof(TBackbuffer) == typeof(Backbuffers.GpuBackbuffer))
        {
            Engine.Logger.LogInformation("Using explicit GpuBackbuffer constructor for type {TypeName}", typeName);
            return (TBackbuffer)(object)new Backbuffers.GpuBackbuffer(width, height);
        }

        // Fallback to Activator for any other backbuffer types
        Engine.Logger.LogInformation("Falling back to Activator.CreateInstance for type {TypeName}", typeName);
        return (TBackbuffer)Activator.CreateInstance(typeof(TBackbuffer), width, height)!;
    }

    /// <summary>
    /// Gets the backbuffer used for off-screen rendering before presentation to the adapter.
    /// </summary>
    /// <value>
    /// The <see cref="BackbufferBase"/> instance managing the render target canvas and dirty-rectangle tracking.
    /// </value>
    /// <remarks>
    /// The backbuffer holds the rendered frame content and tracks which regions have changed since the last
    /// presentation. All rendering operations are performed on the backbuffer's canvas before being
    /// copied to the UI adapter during presentation.
    /// </remarks>
    public override BackbufferBase Backbuffer => _backbuffer;

    /// <inheritdoc />
    /// <remarks>
    /// This is the resolution the surface has been told to render at, which is published as soon as
    /// it is requested — before the rendering thread reallocates the backbuffer for it.
    /// </remarks>
    public override int LogicalWidth => _logicalWidth;

    /// <inheritdoc />
    /// <remarks>
    /// This is the resolution the surface has been told to render at, which is published as soon as
    /// it is requested — before the rendering thread reallocates the backbuffer for it.
    /// </remarks>
    public override int LogicalHeight => _logicalHeight;

    /// <summary>
    /// Gets the scene currently bound to this render surface host.
    /// </summary>
    /// <value>
    /// The <see cref="Scene"/> instance being rendered, or <see cref="Scene.Empty"/> if no scene is bound.
    /// </value>
    /// <remarks>
    /// The scene contains all layers, sprites, and direct drawings that are rendered each frame.
    /// Use <see cref="Bind"/> to change the active scene.
    /// </remarks>
    public override Scene Scene => _scene;

    /// <summary>
    /// Gets the platform-specific adapter that provides the underlying rendering surface.
    /// </summary>
    /// <value>
    /// The <see cref="RenderSurfaceAdapterBase"/> instance representing the UI control or window
    /// where rendered content is displayed.
    /// </value>
    /// <remarks>
    /// The adapter handles platform-specific presentation details and provides size/resize notifications.
    /// The backbuffer keeps its logical dimensions across adapter resizes; the adapter fits the
    /// complete image into its own size and centres it.
    /// </remarks>
    public override RenderSurfaceAdapterBase RenderSurfaceAdapter => _renderSurfaceAdapter;

    /// <summary>
    /// Gets the view manager that controls camera positions, viewports, and multi-view rendering.
    /// </summary>
    /// <value>
    /// The <see cref="ViewManager"/> instance managing all views associated with this render surface host.
    /// </value>
    /// <remarks>
    /// Use the view manager to create, configure, and remove views. Each view defines a viewport
    /// rectangle on the backbuffer, a camera position in the scene, and zoom/parallax settings.
    /// Views enable split-screen, picture-in-picture, and minimap rendering.
    /// </remarks>
    public override ViewManager ViewManager => _viewManager;

    /// <summary>
    /// Gets or sets a value indicating whether only the dirty (changed) regions of the backbuffer
    /// are presented to the adapter each frame.
    /// </summary>
    /// <value>
    /// <see langword="true"/> to present only dirty regions (default); <see langword="false"/> to
    /// present the entire backbuffer every frame.
    /// </value>
    /// <remarks>
    /// Enabling dirty-rectangle-only presentation improves performance by reducing the amount of
    /// data transferred to the UI adapter. Disable this when troubleshooting rendering issues or
    /// when the adapter does not support partial updates.
    /// </remarks>
    public bool RedrawDirtyRectangleOnly { get; set; } = true;

    /// <summary>
    /// Binds a scene to this render surface host, replacing any previously bound scene.
    /// </summary>
    /// <param name="newScene">The scene to bind. Must not be <see langword="null"/>.</param>
    /// <param name="limitCameraToWorldBoundPx">
    /// <see langword="true"/> to constrain all view cameras to the scene's world bounds;
    /// <see langword="false"/> to allow cameras to move freely beyond the scene boundaries.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="newScene"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">
    /// Thrown when <paramref name="newScene"/> is already bound to a different render surface host.
    /// A scene may be bound to at most one host; use several views on that host for multiple
    /// camera perspectives into the same scene.
    /// </exception>
    /// <remarks>
    /// <para>
    /// Binding a scene unregisters event handlers from the previous scene (if any), registers handlers
    /// with the new scene, and triggers a full refresh on the next frame. The <see cref="BindToScene"/>
    /// event fires after the binding operation completes.
    /// </para>
    /// <para>
    /// The new scene is claimed BEFORE the previous one is released, so a failed bind leaves this
    /// host on the scene it already had.
    /// </para>
    /// <para>
    /// If the specified scene is already bound, this method returns immediately without performing
    /// any operations.
    /// </para>
    /// </remarks>
    public void Bind(Scene newScene, bool limitCameraToWorldBoundPx = true)
    {
        if (newScene == null)
            throw new ArgumentNullException(nameof(newScene), "Cannot bind to null Scene.");

        if (ReferenceEquals(newScene, _scene))
            return;

        // Claim the new scene before releasing the old one. If another host owns it, Bind
        // fails without disturbing this host's current scene.
        newScene.BindRenderSurfaceHost(this);

        var oldScene = _scene;

        try
        {
            // Unregister from and release the old scene (if any).
            if (oldScene is not null && !ReferenceEquals(oldScene, Scene.Empty))
            {
                oldScene.SceneDisposing -= OnSourceDisposing;
                oldScene.UnbindRenderSurfaceHost(this);
            }

            _scene = newScene;

            ViewManager.BindToScene(_scene, limitCameraToWorldBoundPx);
            _scene.SceneDisposing += OnSourceDisposing;
            _scene.FullRefreshNeeded = true;
        }
        catch
        {
            // Release the failed new binding and restore the previous scene.
            newScene.UnbindRenderSurfaceHost(this);
            _scene = oldScene;

            if (oldScene is not null && !ReferenceEquals(oldScene, Scene.Empty))
            {
                oldScene.BindRenderSurfaceHost(this);
                oldScene.SceneDisposing += OnSourceDisposing;
            }

            throw;
        }

        BindToScene?.Invoke(this, new RenderSurfaceHostBindEventArgs(oldScene, _scene));
    }

    /// <inheritdoc />
    internal override bool RecordGpuFrame(long tick, bool always = false)
    {
        lock (_recordingGate)
        {
            if (_disposed || !Backbuffer.IsGpuThreadRendered)
                return false;

            if (!always && !Backbuffer.WantsFrame(HighResTimer.GetCurrentTick()))
                return false;

            for (int attempt = 0; attempt < 3; attempt++)
            {
                int changes = Volatile.Read(ref _resolutionChangesFinished);

                try
                {
                    RenderToBackbuffer(tick);
                }
                catch
                {
                    // A handler may have disposed this host.
                    _backbuffer?.CancelFrame();
                    throw;
                }

                if (_disposed)
                    return false;

                if (Volatile.Read(ref _resolutionChangesStarted) == changes)
                {
                    Backbuffer.EndFrame();
                    return true;
                }

                // The render resolution was changed while the frame was recorded, so its views and its size
                // may not belong together. It is not shown.
                Backbuffer.CancelFrame();

                if (!always)
                    break;
            }

            return false;
        }
    }

    /// <summary>
    /// Renders all visible scene layers for every configured view onto the backbuffer.
    /// Called as part of DoForegroundTasks().
    /// </summary>
    internal override void RenderToBackbuffer(long tick)
    {
        // Applies any pending logical-resolution request on the thread that renders this surface.
        Backbuffer.BeginFrame();

        RenderBackbufferBegin?.Invoke();

        // The bound scene can become null transiently on the engine thread — e.g. while a consumer
        // disposes one scene before binding its replacement, OnSourceDisposing clears _scene. There
        // is nothing to render in that window, so clear the surface and bail out rather than
        // dereferencing a null Scene, which would fault the entire engine cycle.
        if (Scene is null)
        {
            Backbuffer.ClearRect(new Rectangle(0, 0, Backbuffer.Width, Backbuffer.Height));
            RenderBackbufferEnd?.Invoke();
            return;
        }

        // A GPU frame can be dropped before it is shown, so each one is rendered completely
        // and the RefreshQueue is not used.
        if (Backbuffer.IsGpuThreadRendered)
        {
            RenderToBackbufferGpuFull(tick);
            RenderBackbufferEnd?.Invoke();
            return;
        }

        // The request is taken before anything is looked at: what another thread changes and requests from here
        // on is left for the next frame.
        var scene = Scene;
        bool fullRefresh = scene.TakeFullRefreshRequest();

        try
        {
            RenderToBackbufferDirtyRegions(tick, fullRefresh);
        }
        catch
        {
            // The engine goes on after an exception, and the next frame has to do what this one did not finish.
            if (fullRefresh)
                scene.FullRefreshNeeded = true;

            throw;
        }
    }

    /// <summary>
    /// Renders the regions of a bitmap surface that changed since the last frame, or all of it.
    /// </summary>
    private void RenderToBackbufferDirtyRegions(long tick, bool fullRefresh)
    {
        // One look at the views for the whole frame: another thread may change their order meanwhile.
        var views = ViewManager.Views;

        if (views.Count == 0)
        {
            Backbuffer.ClearRect(new Rectangle(0, 0, Backbuffer.Width, Backbuffer.Height));
            RenderBackbufferEnd?.Invoke();
            return;
        }

        // A view-level effect (fade, wipe, slide, shake) recomposes the whole surface every frame,
        // so the dirty-rectangle optimization is suspended for as long as one is running. Effects
        // that target only a scene layer keep dirty rects.
        bool fullViewComposition = views.Any(view => view.HasPresentationEffect)
            || Scene.VisibleSceneLayers.Any(layer => layer.WrapHorizontally || layer.WrapVertically);

        // 0) If there are no visible SceneLayers, just clear and publish the full frame.
        if (Scene.CountOfVisibleLayers == 0)
        {
            Backbuffer.ClearRect(new Rectangle(0, 0, Backbuffer.Width, Backbuffer.Height));
        }
        else
        {
            // 1) Handle full scene refresh once (camera moved, zoom changed, window resized, etc.):
            //    clear the ENTIRE backbuffer surface, then mark all layers dirty so they redraw.
            //    A running view effect takes the same route on every dirty frame; the full-surface
            //    clear below is the one this port already performs here, so it is not repeated.
            if (fullRefresh || (fullViewComposition && Scene.IsDirty))
            {
                // Clear the whole surface — NOT just the per-viewport dirty rects that
                // PreclearScreenAreas handles below (those are clipped to Viewport.TargetRectPx).
                // On a resize the viewport can shrink or move, and overlays (e.g. score labels)
                // reposition; without a full-surface clear, the pre-resize pixels outside the new
                // viewport survive as stale "ghosts" (frozen background, duplicated overlays).
                // ClearRect also unions the whole surface into the present dirty rectangle.
                Backbuffer.ClearRect(new Rectangle(0, 0, Backbuffer.Width, Backbuffer.Height));

                // this will mark the Scene.IsDirty flag as true
                EnqueueFullSceneRefresh();
            }
            else
            {
                // scene is not dirty, this frame is done...
                if (!Scene.IsDirty)
                {
                    RenderBackbufferNoOp?.Invoke();
                    return;
                }
            }
        }

        // 2) Render all views to Backbuffer. Draw layers back -> front (ascending Z).
        foreach (var view in views)
        {
            RenderContext.Push(view, tick);

            try
            {
                // 2.1) Force-refresh all DirectDrawings that overlay this view
                var overlays = DirectDrawingManager.Instance.GetDrawingsForView(view);
                foreach (var overlay in overlays)
                {
                    overlay.ForceRefresh();
                }

                // 2.2) identify dirty SCREEN areas across all layers for this view; every layer is
                //      drawn in all of them, because clearing them removes all layers there
                var dirtyScreenRects = CollectDirtyScreenArea(view);

                // 2.3) Clip to this view's viewport
                var vp = view.GetRenderViewportTargetRectPx();

                // clip inclusive to current viewport
                Backbuffer.Canvas.Save();
                Backbuffer.Canvas.ResetMatrix();
                Backbuffer.Canvas.ClipRect(vp.ToGfxRect(), GfxClipOperation.Intersect, antialias: false);

                // clip exclusive to higher Z-order views
                foreach (var blocker in views.Skip(views.IndexOf(view) + 1))
                {
                    // A view running a presentation effect no longer occludes what is under it.
                    if (!blocker.BlocksViewsBelow)
                        continue;

                    var overlap = Rectangle.Intersect(vp, blocker.GetRenderViewportTargetRectPx());
                    if (!overlap.IsEmpty)
                        Backbuffer.Canvas.ClipRect(overlap.ToGfxRect(), GfxClipOperation.Difference, antialias: false);
                }

                int viewPresentation = BeginPresentation(
                    view.GetPresentationBoundsPx(),
                    view.EffectOpacity,
                    view.EffectReveal,
                    view.EffectRevealDirection);

                if (viewPresentation > 0)
                {
                    if (fullViewComposition)
                    {
                        // The view background belongs inside the group so it fades, wipes, and
                        // slides with the rest of the view.
                        Backbuffer.ClearRect(view.GetPresentationBoundsPx().ToPixelAlignedRect());
                    }
                    else
                    {
                        // 2.4) Pre-clear dirty areas on backbuffer to Backbuffer.ClearColor
                        PreclearScreenAreas(dirtyScreenRects);
                    }

                    // 2.5) Render each visible layer's dirty regions for this view
                    //      this will draw SceneLayerTiles, Sprites, and SceneLayer-based DirectDrawings
                    var sceneLayers = Scene.VisibleSceneLayers;

                    for (int i = 0; i < sceneLayers.Count; i++)
                    {
                        var layer = sceneLayers[i];

                        int layerPresentation = BeginPresentation(
                            GetLayerPresentationBounds(view, layer),
                            layer.EffectOpacity,
                            layer.EffectReveal,
                            layer.EffectRevealDirection);

                        if (layerPresentation == 0)
                            continue;

                        RenderLayerDirtyRegions(view, layer, dirtyScreenRects);
                        EndPresentation(layerPresentation);
                    }

                    // 2.6) draw all View-based DirectDrawings for this view
                    for (int i = 0; i < overlays.Count; i++)
                        overlays[i].Draw(Backbuffer, overlays[i].GetDrawLocationScreen(view));

                    EndPresentation(viewPresentation);
                }

                // 2.7) Restore from viewport clip
                Backbuffer.Canvas.Restore();
            }
            finally
            {
                RenderContext.Pop();
            }
        }

        // 3) Clear layer queues now that we've consumed them (avoids re-drawing same tiles next frame)
        var drawnLayers = Scene.VisibleSceneLayers;
        for (int i = 0; i < drawnLayers.Count; i++)
            drawnLayers[i].RefreshQueue.ClearRefreshQueue();

        // Notify subscribers that all scene content has been drawn and the canvas is ready for
        // post-scene effects.  Fires before RenderBackbufferEnd so subscribers still have a
        // chance to draw into the canvas before it is presented to the adapter.
        InvokePostSceneCanvasHooks();

        RenderBackbufferEnd?.Invoke();
    }

    /// <summary>
    /// Full-surface rendering path used exclusively for GPU-rendered backbuffers
    /// (i.e. <see cref="GpuBackbuffer"/>).
    /// </summary>
    /// <remarks>
    /// <para>
    /// A frame of a GPU surface is recorded, and it is dropped when a newer one is finished before the
    /// window was painted. It must therefore be complete in itself, and cannot consist of the regions that
    /// changed since the one before.
    /// </para>
    /// <para>
    /// This method bypasses the <see cref="RefreshQueue"/> entirely: it clears and re-draws the
    /// full viewport for every frame. The GPU presents the whole surface in any case.
    /// </para>
    /// </remarks>
    private void RenderToBackbufferGpuFull(long tick)
    {
        // Guard against a transiently-null scene on the engine thread (see RenderToBackbuffer).
        if (Scene is null)
        {
            Backbuffer.ClearRect(new Rectangle(0, 0, Backbuffer.Width, Backbuffer.Height));
            return;
        }

        // Every frame is complete; the request is taken as on a bitmap surface.
        Scene.TakeFullRefreshRequest();

        // When there are no views at all, clear the whole surface and bail.
        // If there ARE views but no scene layers, we fall through so view-mode
        // DirectDrawings (e.g. a splash screen overlay) are still rendered.
        var views = ViewManager.Views;

        if (views.Count == 0)
        {
            Backbuffer.ClearRect(new Rectangle(0, 0, Backbuffer.Width, Backbuffer.Height));
            return;
        }

        // A single clear lets translucent, wiped, or translated views reveal the
        // views beneath them. Each view paints its own background as part of its
        // presentation group below.
        Backbuffer.ClearRect(new Rectangle(0, 0, Backbuffer.Width, Backbuffer.Height));

        foreach (var view in views)
        {
            RenderContext.Push(view, tick);

            try
            {
                // 1) View overlays are drawn unconditionally by this full-frame path.
                //    They must not enqueue dirty regions that GPU rendering never consumes.
                var overlays = DirectDrawingManager.Instance.GetDrawingsForView(view);

                var vp = view.GetRenderViewportTargetRectPx();

                // 2) Clip to this view's viewport, excluding areas covered by higher Z-order views.
                Backbuffer.Canvas.Save();
                Backbuffer.Canvas.ResetMatrix();
                Backbuffer.Canvas.ClipRect(vp.ToGfxRect(), GfxClipOperation.Intersect, antialias: false);

                foreach (var blocker in views.Skip(views.IndexOf(view) + 1))
                {
                    // A view running a presentation effect no longer occludes what is under it.
                    if (!blocker.BlocksViewsBelow)
                        continue;

                    var overlap = Rectangle.Intersect(vp, blocker.GetRenderViewportTargetRectPx());
                    if (!overlap.IsEmpty)
                        Backbuffer.Canvas.ClipRect(overlap.ToGfxRect(), GfxClipOperation.Difference, antialias: false);
                }

                int viewPresentation = BeginPresentation(
                    view.GetPresentationBoundsPx(),
                    view.EffectOpacity,
                    view.EffectReveal,
                    view.EffectRevealDirection);

                if (viewPresentation > 0)
                {
                    // 3) The view background belongs inside the group so it fades,
                    //    wipes, and slides with the rest of the view.
                    Backbuffer.ClearRect(view.GetPresentationBoundsPx().ToPixelAlignedRect());

                    // 4) Render every visible layer for the full viewport extent (layers are drawn
                    //    back-to-front by ascending Z-order, which VisibleSceneLayers already provides).
                    var sceneLayers = Scene.VisibleSceneLayers;

                    for (int i = 0; i < sceneLayers.Count; i++)
                    {
                        var layer = sceneLayers[i];

                        int layerPresentation = BeginPresentation(
                            GetLayerPresentationBounds(view, layer),
                            layer.EffectOpacity,
                            layer.EffectReveal,
                            layer.EffectRevealDirection);

                        if (layerPresentation == 0)
                            continue;

                        // Compute the world-space rect visible through this viewport for this layer,
                        // expanded by one tile in each direction to cover boundary rounding.
                        var layerWorldRectF = view.ScreenRectToWorldRect(layer, vp);
                        layerWorldRectF.Inflate(layer.TileWidth, layer.TileHeight);
                        var layerWorldRect = layerWorldRectF.ToPixelAlignedRect();

                        Backbuffer.DrawLayer(view, layer, layerWorldRect, vp);

                        EndPresentation(layerPresentation);
                    }

                    // 5) Render view-based DirectDrawings on top.
                    for (int i = 0; i < overlays.Count; i++)
                        overlays[i].Draw(Backbuffer, overlays[i].GetDrawLocationScreen(view));

                    EndPresentation(viewPresentation);
                }

                Backbuffer.Canvas.Restore();
            }
            finally
            {
                RenderContext.Pop();
            }
        }

        // Notify subscribers that all scene content has been drawn and the canvas is ready for
        // post-scene effects. The canvas records the frame that is then drawn on the GPU.
        InvokePostSceneCanvasHooks();
    }

    #region DrawRefreshQueueToBackbuffer helpers

    private void EnqueueFullSceneRefresh()
    {
        var layers = Scene.VisibleSceneLayers;

        foreach (var view in ViewManager.Views)
        {
            var viewport = view.Viewport;
            var screenRect = viewport.TargetRectPx;

            for (int i = 0; i < layers.Count; i++)
            {
                var layer = layers[i];

                // 1) Compute layer-specific visible world rect
                var layerWorldRect = view.ScreenRectToWorldRect(layer, screenRect);

                // 2) Expand world rect by **one full tile** in all directions.
                //    This compensates for fractional-layer motion (parallax),
                //    camera motion, and tile boundaries.
                int expandX = layer.TileWidth;
                int expandY = layer.TileHeight;

                layerWorldRect.Inflate(expandX, expandY);

                // 3) Round to ints and enqueue
                var worldRectInt = layerWorldRect.ToPixelAlignedRect();

                layer.RefreshQueue.AddWorldRect(worldRectInt);
            }
        }
    }

    private List<Rectangle> CollectDirtyScreenArea(View view)
    {
        var dirty = new List<Rectangle>(64);
        var viewportRect = view.GetRenderViewportTargetRectPx();

        foreach (var sceneLayer in Scene.VisibleSceneLayers)
        {
            var refreshQueue = sceneLayer.RefreshQueue;
            if (!refreshQueue.IsDirty)
                continue;

            foreach (var worldRect in refreshQueue.SnapshotWorldRects())
            {
                var screenRectF = view.WorldRectToScreenRect(sceneLayer, worldRect);
                var rect = Rectangle.Intersect(
                    screenRectF.ToPixelAlignedRect(),
                    viewportRect);

                if (rect.IsEmpty)
                    continue;

                dirty.AddDeduped(rect);
            }
        }

        return dirty.WithoutOverlaps();
    }

    // The rectangles do not overlap and lie inside the viewport of the view.
    private void PreclearScreenAreas(List<Rectangle> screenRects)
    {
        // Clear just these patches (overwrite with Backbuffer.ClearColor)
        foreach (var screenRect in screenRects)
            Backbuffer.ClearRect(screenRect);
    }

    // Draws one layer in exactly the areas that were cleared for the view. The rectangles are whole pixels
    // of the screen and do not overlap: a pixel that was drawn twice would show half-transparent content
    // twice, and one that was cleared but not drawn would stay empty.
    private void RenderLayerDirtyRegions(View view, SceneLayer layer, List<Rectangle> screenRects)
    {
        foreach (var screenRect in screenRects)
        {
            // The world rectangle is rounded outwards, so it finds everything that touches the area;
            // the clip to the area itself cuts off the rest.
            var worldRect = view.ScreenRectToWorldRect(layer, screenRect).ToPixelAlignedRect();

            if (worldRect.IsEmpty)
                continue;

            // draw tiles/sprites/direct drawings in this area
            Backbuffer.DrawDrawables(view, layer.GetDrawablesInWorldRect(worldRect), screenRect);
        }
    }

    /// <summary>
    /// Opens a canvas group for one presentation target (a view or one of its layers), applying
    /// that target's reveal clip and opacity.
    /// </summary>
    /// <param name="bounds">The screen-space bounds the target presents into.</param>
    /// <param name="opacity">The target's effect opacity; clamped to 0 through 1.</param>
    /// <param name="reveal">The target's effect reveal fraction; clamped to 0 through 1.</param>
    /// <param name="direction">The direction the reveal travels in.</param>
    /// <returns>
    /// The number of canvas saves to undo with <see cref="EndPresentation"/>, or 0 when the target
    /// is fully hidden — in which case nothing was saved and the caller must skip drawing it.
    /// </returns>
    private int BeginPresentation(
        RectangleF bounds,
        float opacity,
        float reveal,
        EffectDirection direction)
    {
        opacity = Math.Clamp(opacity, 0f, 1f);
        reveal = Math.Clamp(reveal, 0f, 1f);

        if (opacity <= 0.0001f || reveal <= 0.0001f || bounds.IsEmpty)
            return 0;

        int saveCount = 1;
        Backbuffer.Canvas.Save();

        if (reveal < 0.9999f)
        {
            RectangleF revealRect = EffectGeometry.GetRevealRect(bounds, direction, reveal);
            Backbuffer.Canvas.ClipRect(
                revealRect.ToGfxRect(),
                GfxClipOperation.Intersect,
                antialias: false);
        }

        if (opacity < 0.9999f)
        {
            using var paint = new GfxPaint
            {
                Color = new GfxColor(255, 255, 255, (byte)Math.Round(opacity * 255f))
            };

            Backbuffer.Canvas.SaveLayer(bounds.ToGfxRect(), paint);
            saveCount++;
        }

        return saveCount;
    }

    /// <summary>
    /// Closes the canvas group opened by <see cref="BeginPresentation"/>.
    /// </summary>
    /// <param name="saveCount">The value <see cref="BeginPresentation"/> returned.</param>
    private void EndPresentation(int saveCount)
    {
        while (saveCount-- > 0)
            Backbuffer.Canvas.Restore();
    }

    /// <summary>
    /// Gets the screen rectangle one scene layer presents into within a view, once the view's and
    /// the layer's own effect offsets are applied.
    /// </summary>
    /// <param name="view">The view being rendered.</param>
    /// <param name="layer">The scene layer being rendered inside that view.</param>
    /// <returns>The layer's presentation bounds, in screen pixels.</returns>
    private static RectangleF GetLayerPresentationBounds(View view, SceneLayer layer)
    {
        RectangleF viewport = view.GetRenderViewportTargetRectPx();
        PointF offset = view.GetEffectOffsetPx(layer);

        return new RectangleF(
            viewport.Left + offset.X,
            viewport.Top + offset.Y,
            viewport.Width,
            viewport.Height);
    }

    #endregion DrawRefreshQueueToBackbuffer helpers

    /// <summary>
    /// Renders the contents of the backbuffer to the associated UI adapter.
    /// Called as part of DoForegroundTasks().
    /// </summary>
    /// <remarks>This method finalizes the current frame on the backbuffer and renders its contents  to the
    /// adapter. If <see cref="RedrawDirtyRectangleOnly"/> is <see langword="true"/>, only the dirty rectangle is
    /// redrawn; otherwise, the entire backbuffer is rendered. After rendering, the dirty rectangle is reset, and the
    /// backbuffer is prepared for the next frame.</remarks>
    internal override void PresentBackbufferToAdapter()
    {
        if (RenderSurfaceAdapter is null)
            return;

        Backbuffer.EndFrame();

        // A presentation change (adapter resize, filter change, new logical resolution) has to
        // repaint the whole surface once, margins included, before dirty rectangles are enough again.
        if (RedrawDirtyRectangleOnly && Interlocked.Exchange(ref _presentationInvalidated, 0) == 0)
            PresentBackbufferRect();
        else
            PresentBackbufferAll();

        Backbuffer.ClearDirtyRectangle();
        Backbuffer.BeginFrame();
    }

    #region IDisposable

    private bool _disposed;

    /// <summary>
    /// Releases resources used by this <see cref="RenderSurfaceHost{TBackbuffer}"/> instance.
    /// Overrides <see cref="RenderSurfaceHostBase.Dispose(bool)"/>; the public parameterless
    /// <c>Dispose()</c> (with finalizer suppression) is inherited from the base.
    /// </summary>
    /// <param name="disposing">
    /// <see langword="true"/> to release both managed and unmanaged resources;
    /// <see langword="false"/> to release only unmanaged resources (called from finalizer).
    /// </param>
    /// <remarks>
    /// When <paramref name="disposing"/> is <see langword="true"/>, this method releases the bound
    /// scene (unsubscribing from its disposal event and giving up this host's claim on it) and the
    /// backbuffer, clearing both references; the base implementation is called either way.
    /// </remarks>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            // The engine thread may be recording a frame.
            lock (_recordingGate)
                DisposeCore(true);
        }
        else
        {
            DisposeCore(false);
        }
    }

    private void DisposeCore(bool disposing)
    {
        if (_disposed) return;

        base.Dispose(disposing);

        if (disposing)
        {
            // Release the scene claim (and its disposal subscription) before the backbuffer
            // goes away: the scene's dirty-region policy reads this host's backbuffer.
            if (_scene is not null)
            {
                _scene.SceneDisposing -= OnSourceDisposing;
                _scene.UnbindRenderSurfaceHost(this);

                // Reset to the shared null-object scene rather than null: a direct drawing that
                // outlives its host still reaches through Scene on refresh, and Scene.Empty keeps
                // that harmless while releasing the real scene.
                _scene = Scene.Empty;
            }

            // The host creates the backbuffer (via the factory) and is its only owner, so the
            // host is what has to dispose it. Merely dropping the reference - which is what this
            // did, despite the summary above always having said "releases the backbuffer" - left
            // a BitmapBackbuffer's GfxBitmap and GfxSurface to be reclaimed by finalizers instead
            // of deterministically, leaking two native Skia objects per host disposal.
            RenderSurfaceAdapter.Resized -= OnRenderSurfaceAdapterResized;

            if (_backbuffer is not null)
                _backbuffer.SizeChanged -= OnBackbufferSizeChanged;

            _backbuffer?.Dispose();
            _backbuffer = null;
        }

        _disposed = true;
    }

    // No finalizer here: RenderSurfaceHostBase already declares one and Dispose(bool) is virtual,
    // so a derived finalizer would only queue this instance for finalization a second time.

    #endregion IDisposable

    #region private methods

    private void OnSourceDisposing(Scene scene)
    {
        scene.SceneDisposing -= OnSourceDisposing;
        scene.UnbindRenderSurfaceHost(this);

        // Only clear the binding if the scene being disposed is the one we are currently bound to.
        // A consumer may dispose an old, already-unbound scene after binding its replacement; that
        // must not null out the live binding.
        if (ReferenceEquals(scene, _scene))
            _scene = null;
    }

    private void OnRenderSurfaceAdapterResized(RenderSurfaceAdapterResizedEventArgs args)
    {
        // The image is unchanged; only the rectangle it is presented into moved or resized.
        Interlocked.Exchange(ref _presentationInvalidated, 1);

        bool sizeAvailable = args.NewWidth > 0 && args.NewHeight > 0;

        if (float.IsFinite(_deferredRenderScale) && sizeAvailable)
            RequestRenderScale(_deferredRenderScale);

        // Port-only: an explicit resolution request made while the surface had no usable size.
        if (_deferredResolution is { } pending && sizeAvailable)
            RequestRenderResolution(pending.Width, pending.Height);

        if (!_resolutionEstablished && sizeAvailable)
        {
            _resolutionEstablished = true;
            RequestRenderScale(Engine.Instance.Configuration.RenderScale);
        }
        else if (TrackAdapterSize && sizeAvailable)
        {
            // Port-only opt-in: this surface's resolution follows its window.
            RequestRenderScale(Engine.Instance.Configuration.RenderScale);
        }
    }

    /// <inheritdoc />
    internal override void InvalidatePresentation() => Interlocked.Exchange(ref _presentationInvalidated, 1);

    /// <inheritdoc />
    internal override void RequestRenderScale(float scale)
    {
        if (!_resolutionEstablished || _disposed)
            return;

        var adapter = RenderSurfaceAdapter;

        // Zero-size requests are deferred until a valid presentation size exists.
        if (adapter.Width <= 0 || adapter.Height <= 0)
        {
            _deferredRenderScale = scale;
            return;
        }

        _deferredRenderScale = float.NaN;
        _deferredResolution = null;

        int width = PresentationTransform.ScaleDimension(adapter.Width, scale);
        int height = PresentationTransform.ScaleDimension(adapter.Height, scale);

        ChangeResolution(width, height);
    }

    /// <inheritdoc />
    public override void RequestRenderResolution(int width, int height)
    {
        base.RequestRenderResolution(width, height);

        if (_disposed)
            return;

        // An explicit resolution IS an established resolution: a later adapter resize must not
        // re-derive one from RenderScale (unless TrackAdapterSize asks for exactly that).
        _resolutionEstablished = true;

        var adapter = RenderSurfaceAdapter;

        // Wait for a surface that can actually present something: a host constructed before its
        // first layout pass carries a placeholder size, and a minimized one reports zero.
        if (!adapter.InitialSizeAvailable || adapter.Width <= 0 || adapter.Height <= 0)
        {
            // The size is already known even though there is nothing to present it on yet, so it is
            // published now: game code laying out in the pinned resolution must see it immediately.
            _deferredResolution = (width, height);
            PublishLogicalSize(width, height);
            return;
        }

        _deferredResolution = null;
        _deferredRenderScale = float.NaN;

        ChangeResolution(width, height);
    }

    /// <summary>
    /// Asks the backbuffer for another resolution and publishes it. A GPU frame that is being recorded meanwhile
    /// is not shown, see <see cref="RecordGpuFrame"/>.
    /// </summary>
    private void ChangeResolution(int width, int height)
    {
        bool changes = width != _logicalWidth || height != _logicalHeight;

        if (changes)
            Interlocked.Increment(ref _resolutionChangesStarted);

        try
        {
            lock (_resolutionGate)
            {
                Backbuffer.RequestResize(width, height);
                PublishLogicalSize(width, height);
            }
        }
        finally
        {
            if (changes)
                Interlocked.Increment(ref _resolutionChangesFinished);
        }
    }

    // Engine thread. Another resolution may have been requested, and published, since the backbuffer took this
    // one; that one counts, and the backbuffer is going to follow it.
    private void OnBackbufferSizeChanged(int width, int height)
    {
        lock (_resolutionGate)
        {
            if (!Backbuffer.HasPendingResize)
                PublishLogicalSize(width, height);
        }
    }

    /// <summary>
    /// Makes a logical resolution the one this surface renders in: the adapter fits that size, the
    /// views are scaled into it, and the next frame is a full redraw.
    /// </summary>
    /// <remarks>
    /// This runs as soon as the resolution is REQUESTED, not when the rendering thread reallocates
    /// the backbuffer for it, because views — and every view-mode drawing that clips itself to a
    /// view when it is created — must already see the resolution the game is laying out in. The
    /// backbuffer's own size-changed notification then finds nothing left to do.
    /// </remarks>
    /// <param name="width">The logical width in pixels.</param>
    /// <param name="height">The logical height in pixels.</param>
    private void PublishLogicalSize(int width, int height)
    {
        if (width == _logicalWidth && height == _logicalHeight)
            return;

        float scaleX = (float)width / _logicalWidth;
        float scaleY = (float)height / _logicalHeight;

        _logicalWidth = width;
        _logicalHeight = height;

        RenderSurfaceAdapter.SetBackbufferSize(width, height);

        // resize each View proportionally
        foreach (var view in ViewManager.Views)
        {
            var old = view.Viewport.TargetRectPx;

            view.Viewport.TargetRectPx = Rectangle.FromLTRB(
                (int)Math.Round(old.Left * scaleX),
                (int)Math.Round(old.Top * scaleY),
                (int)Math.Round(old.Right * scaleX),
                (int)Math.Round(old.Bottom * scaleY));
        }

        // The bound scene can be transiently null on the engine thread (see RenderToBackbuffer),
        // and a pending resolution change is applied before that guard runs.
        if (Scene is not null)
            Scene.FullRefreshNeeded = true;                 // full redraw next frame

        Interlocked.Exchange(ref _presentationInvalidated, 1);
    }

    private void PresentBackbufferAll()
    {
        if (Backbuffer == null)
            return;

        var img = Backbuffer.Snapshot();
        var src = new GfxRectI(0, 0, img.Width, img.Height);
        var dst = RenderSurfaceAdapter.Presentation.DestinationRect;

        // Post to UI thread
        Engine.Instance.UiDispatcher!.Post(() => RenderSurfaceAdapter.Present(img, src, dst));
    }

    private void PresentBackbufferRect()
    {
        if (Backbuffer == null)
            return;

        var dirty = Backbuffer.DirtyRectangle;
        if (dirty.IsEmpty)
            return;

        var bounds = new Rectangle(0, 0, Backbuffer.Width, Backbuffer.Height);
        var clamped = Rectangle.Intersect(dirty, bounds);
        if (clamped.IsEmpty)
            return;

        var img = Backbuffer.Snapshot();

        // Post to UI thread; the dirty rectangle is logical, so it is mapped into adapter space
        // with the same fit the complete image is presented with.
        Engine.Instance.UiDispatcher!.Post(() =>
            RenderSurfaceAdapter!.Present(img, clamped.ToGfxRectI(),
                PresentationTransform.Fit(img.Width, img.Height, RenderSurfaceAdapter.Width, RenderSurfaceAdapter.Height)
                    .ScreenRectToAdapterRect(clamped).ToGfxRect()));
    }

    private void InvokePostSceneCanvasHooks()
    {
        var hasSurfaceHandlers = RenderBackbufferPostScene is not null;
        var hasPlugins = EnginePluginRegistry.All.Count > 0;

        if (!hasSurfaceHandlers && !hasPlugins)
            return;

        if (!Backbuffer.IsGpuThreadRendered)
            Backbuffer.AddToBackbufferDirtyRectangle(new Rectangle(0, 0, Backbuffer.Width, Backbuffer.Height));

        if (hasSurfaceHandlers)
            RenderBackbufferPostScene?.Invoke(Backbuffer.Canvas);

        if (hasPlugins)
            EnginePluginRegistry.InvokePostRenderCanvas(Engine.Instance, this, Backbuffer.Canvas);
    }

    #endregion private methods
}
