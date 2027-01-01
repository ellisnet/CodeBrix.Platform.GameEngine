using System;
using System.Threading;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.GameEngine.Rendering;
using CodeBrix.GameEngine.Rendering.Backbuffers;
using CodeBrix.GameEngine.Timers;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;

namespace CodeBrix.GameEngine.Host.Rendering;

/// <summary>
/// GPU (GpuRendering) render-surface adapter: draws the frames the engine has recorded on the graphics device
/// the window itself is drawn with, while the window is painted, and the result on the window. The pixels never
/// leave the GPU. Letterboxing, resize behaviour, and <see cref="GameSurfaceCanvas.SetRenderResolution"/> are
/// identical to the CpuRendering (CPU) tier. Opt in with <see cref="GameSurfaceCanvas.UseGpuRendering"/>.
/// </summary>
/// <remarks>
/// <para>
/// The engine thread records a frame (see <see cref="GpuBackbuffer"/>) and then raises
/// <see cref="Engine.AfterFrameRender"/>. This adapter listens to it and asks the canvas for a paint, and the
/// paint draws the newest frame. A window is not painted more often than its display shows pictures, and that
/// also bounds the frames drawn here; a frame that no paint has taken is replaced by the next one.
/// A paint for another reason draws the current frame again. No game code runs in a paint.
/// </para>
/// <para>
/// In a window that is drawn by the software renderer, where there is no graphics context, the adapter
/// logs one warning and draws the frames on the <see cref="GpuBackbuffer"/>'s CPU surface, so a game never hard-fails.
/// When the graphics device is lost, the surface is made again on the window's new device, with the frame that was shown.
/// </para>
/// <para>
/// <see cref="GpuBackbuffer.VSync"/> has no effect on this adapter: the platform presents the window.
/// </para>
/// </remarks>
public sealed class CodeBrixPlatformGpuRenderSurfaceAdapter : RenderSurfaceAdapterBase, IDisposable
{
    private readonly GameSurfaceCanvas _canvas;

    private RenderSurfaceHostBase? _host;

    // The context the backbuffer has its surface on, and one that did not work. UI thread.
    private GfxGpuContext? _context;
    private GfxGpuContext? _failedContext;
    private bool _loggedUnavailable;

    // A paint was requested, at this tick, and has not come yet. Set on the UI thread; read on the engine thread.
    private volatile bool _paintPending;
    private long _paintRequestedTick;

    // A paint that has not come after this time is requested again.
    private static readonly long PaintRequestLifetime = HighResTimer.TicksPerSecond / 4;

    private int _tickScheduled;
    private bool _disposed;

    // True while the canvas is off the visual tree (window closing or page navigated away).
    // Set on the UI thread; read from the engine thread too, so volatile.
    private volatile bool _detached;

    /// <summary>
    /// Initializes a new instance of the <see cref="CodeBrixPlatformGpuRenderSurfaceAdapter"/> class.
    /// </summary>
    /// <remarks>
    /// The adapter always tracks the canvas size: that size is the presentation destination, not the
    /// render resolution. The render resolution is the host's, from
    /// <see cref="CodeBrix.GameEngine.Configuration.EngineConfiguration.RenderScale"/> or
    /// <see cref="GameSurfaceCanvas.SetRenderResolution"/>, and only a change to it reallocates the
    /// GPU render target.
    /// </remarks>
    /// <param name="canvas">The <see cref="GameSurfaceCanvas"/> this adapter presents to.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="canvas"/> is null.</exception>
    public CodeBrixPlatformGpuRenderSurfaceAdapter(GameSurfaceCanvas canvas)
        : base(
            Math.Max(1, (int)canvas.ActualWidth),
            Math.Max(1, (int)canvas.ActualHeight),
            HasLayoutSize(canvas))
    {
        _canvas = canvas ?? throw new ArgumentNullException(nameof(canvas));

        // A resize changes only where and how large the frame is presented, so the adapter follows
        // the control whatever the render resolution is.
        _canvas.SizeChanged += OnSizeChanged;

        // Stop driving frames, and give up the GPU surface, whenever the canvas leaves the visual tree,
        // and resume when it returns; see OnCanvasUnloaded.
        _canvas.Unloaded += OnCanvasUnloaded;
        _canvas.Loaded += OnCanvasLoaded;
    }

    // A canvas created but not laid out yet reports a zero size: the adapter then starts on a
    // placeholder, and the first real layout establishes the logical render resolution once.
    private static bool HasLayoutSize(GameSurfaceCanvas canvas)
        => canvas is not null && canvas.ActualWidth >= 1 && canvas.ActualHeight >= 1;

    /// <summary>
    /// Whether the engine's frames are rendered on the GPU. <see langword="null"/> until the canvas was
    /// painted once; <see langword="false"/> means the window has no graphics context and the frames are
    /// rendered on the CPU.
    /// </summary>
    public bool? IsGpuInitialized { get; private set; }

    /// <summary>
    /// Attaches the render-surface host whose <see cref="GpuBackbuffer"/> this adapter drives,
    /// and starts listening for the engine's frame notifications. Called by
    /// <see cref="GameSurfaceCanvas"/> when it creates the host/adapter pair.
    /// </summary>
    /// <param name="host">The host that owns the GPU backbuffer this adapter renders.</param>
    internal void AttachHost(RenderSurfaceHostBase host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));

        // Frame notifications only flow while the canvas is in the visual tree; if the host is
        // (unusually) created while the canvas is unloaded, OnCanvasLoaded arms them later.
        if (!_detached)
            Engine.Instance.AfterFrameRender += OnAfterFrameRender;
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_disposed)
            return;

        var w = (int)_canvas.ActualWidth;
        var h = (int)_canvas.ActualHeight;
        if (w > 0 && h > 0)
        {
            _canvas.UpdateDevicePixels(this);
            SetDestinationSize(w, h);
        }
    }

    // UI thread. The canvas left the visual tree: the window is closing or the page navigated
    // away. Two things must happen NOW rather than at Dispose time:
    //  * Frame driving must stop. The engine may well keep cycling (stopping it is the
    //    application's call, not this adapter's), and every AfterFrameRender would keep posting
    //    to the dispatcher — after the last window closes, that continuous posting can keep a
    //    head's message loop from ever draining its queue and exiting.
    //  * The GPU surface must be given up while the window's graphics context still exists: an
    //    element that is not in a window is not told when the context goes away.
    // The canvas coming back (OnCanvasLoaded) re-arms frame driving, and the next paint makes the
    // surface again.
    private void OnCanvasUnloaded(object sender, RoutedEventArgs e)
    {
        if (_disposed || _detached)
            return;

        _detached = true; // an already-queued GpuTick becomes a no-op
        Engine.Instance.AfterFrameRender -= OnAfterFrameRender;
        ReleaseGpu();
    }

    // UI thread. The canvas re-entered the visual tree after a detach: resume frame driving.
    // The GPU surface is made again by the first paint, which knows the window's graphics context.
    private void OnCanvasLoaded(object sender, RoutedEventArgs e)
    {
        if (_disposed || !_detached)
            return;

        _detached = false;
        _paintPending = false;
        if (_host is not null)
            Engine.Instance.AfterFrameRender += OnAfterFrameRender;
    }

    // Engine thread, once per engine frame. Coalesce to a single queued GPU tick so a slow UI thread never
    // accumulates a backlog. While a requested paint has not come yet there is nothing to ask for: it will
    // draw the newest frame there is then. A window that is hidden or minimized may drop a request, so an old
    // one is repeated.
    private void OnAfterFrameRender()
    {
        if (_disposed || _host?.Backbuffer is not GpuBackbuffer { HasNewFrame: true })
            return;

        if (_paintPending
            && HighResTimer.GetCurrentTick() - Interlocked.Read(ref _paintRequestedTick) < PaintRequestLifetime)
            return;

        if (Interlocked.CompareExchange(ref _tickScheduled, 1, 0) != 0)
            return;

        var dispatcherQueue = _canvas.DispatcherQueue;
        if (dispatcherQueue is null || !dispatcherQueue.TryEnqueue(GpuTick))
            Interlocked.Exchange(ref _tickScheduled, 0);
    }

    private void GpuTick()
    {
        Interlocked.Exchange(ref _tickScheduled, 0);

        if (_disposed || _detached)
            return;

        Interlocked.Exchange(ref _paintRequestedTick, HighResTimer.GetCurrentTick());
        _paintPending = true;
        _canvas.RequestPaint();
    }

    /// <summary>
    /// Draws the engine's newest frame on the window. Called by the canvas on the UI thread, while the window is painted.
    /// </summary>
    /// <param name="canvas">The window's canvas, in the layout units of the <see cref="GameSurfaceCanvas"/>.</param>
    /// <param name="context">
    /// The graphics context of the window, or <see langword="null"/> when it is drawn by the software renderer.
    /// </param>
    internal void Paint(GfxCanvas canvas, GfxGpuContext? context)
    {
        _paintPending = false;

        if (_disposed || _detached || _host?.Backbuffer is not GpuBackbuffer backbuffer)
        {
            canvas.Clear(GfxColors.Black);
            return;
        }

        try
        {
            PrepareBackbuffer(backbuffer, context);
            _host.GpuRenderToCanvas(canvas, GfxColors.Black, out bool isNewFrame);

            if (isNewFrame)
                backbuffer.RecordFrame();
        }
        catch (Exception ex)
        {
            Engine.Logger.LogError(ex, "GPU rendering frame failed.");
        }
    }

    // UI thread. Puts the backbuffer on the window's graphics context, or on the CPU when there is none.
    private void PrepareBackbuffer(GpuBackbuffer backbuffer, GfxGpuContext? context)
    {
        if (context is not null && !ReferenceEquals(context, _failedContext))
        {
            try
            {
                backbuffer.EnsureInitialized(context);

                if (!ReferenceEquals(_context, context))
                {
                    _context = context;
                    IsGpuInitialized = true;
                    _loggedUnavailable = false;

                    // Logged so that which renderer is in use is obvious from the log alone.
                    Engine.Logger.LogInformation("GPU rendering initialized (backend: {Backend}).", context.Backend);
                }

                return;
            }
            catch (Exception ex)
            {
                _failedContext = context;
                Engine.Logger.LogWarning(ex, "GPU rendering initialization failed; rendering on the CPU instead.");
            }
        }
        else if (context is null && !_loggedUnavailable)
        {
            _loggedUnavailable = true;
            Engine.Logger.LogWarning(
                "GPU rendering is unavailable in this window, because it is drawn by the software renderer; rendering on the CPU instead.");
        }

        IsGpuInitialized = false;
        _context = null;

        if (backbuffer.IsOnGpu)
            backbuffer.ReleaseGpuSurface();
    }

    /// <summary>
    /// Gives up what was made with a graphics context. The canvas calls it before the context goes away.
    /// </summary>
    /// <param name="context">The context that is going away.</param>
    internal void OnGraphicsContextGoingAway(GfxGpuContext context)
    {
        if (ReferenceEquals(context, _context))
            ReleaseGpu();

        if (ReferenceEquals(context, _failedContext))
            _failedContext = null;
    }

    /// <inheritdoc />
    /// <remarks>
    /// Not used: the engine loop never presents GPU surfaces, and this adapter draws its frames on the window
    /// itself. An image that is handed over is only disposed.
    /// </remarks>
    public override void Present(GfxImage bufferImage, GfxRectI bufferRect, GfxRect destRect) => bufferImage.Dispose();

    /// <inheritdoc />
    /// <remarks>
    /// Draws the newest recorded frame once more on the CPU, because the pixels on the GPU cannot be read
    /// synchronously. Safe to call from the engine thread during the pause transition. The caller owns (and
    /// must dispose) the returned image.
    /// </remarks>
    public override GfxImage? CaptureLatestPresentedFrame()
        => _disposed ? null : (_host?.Backbuffer as GpuBackbuffer)?.CaptureLastFrame();

    /// <inheritdoc />
    /// <remarks>
    /// The engine has recorded one frame after its <see cref="Engine.Paused"/> handlers ran, so what they changed
    /// in the scene (a pause overlay, for example) is in it.
    /// </remarks>
    public override void PresentPausedFrame(RenderSurfaceHostBase host)
    {
        if (_disposed || !ReferenceEquals(host, _host))
            return;

        _canvas.RequestPaint();
    }

    // UI thread. The next paint makes the surface again.
    private void ReleaseGpu()
    {
        _context = null;

        try
        {
            if (_host?.Backbuffer is GpuBackbuffer { IsOnGpu: true } backbuffer)
                backbuffer.ReleaseGpuSurface();
        }
        catch (Exception ex)
        {
            Engine.Logger.LogWarning(ex, "GPU backbuffer surface teardown failed.");
        }
    }

    /// <summary>
    /// Releases the adapter's resources: unhooks the engine and canvas events and gives up the GPU surface.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;

        Engine.Instance.AfterFrameRender -= OnAfterFrameRender;
        _canvas.SizeChanged -= OnSizeChanged;
        _canvas.Unloaded -= OnCanvasUnloaded;
        _canvas.Loaded -= OnCanvasLoaded;

        ReleaseGpu();
    }
}
