using System;
using CodeBrix.GameEngine.Host.Input;
using CodeBrix.GameEngine.Rendering;
using CodeBrix.GameEngine.Rendering.Backbuffers;
using CodeBrix.Platform.UI.Graphics;
using Microsoft.UI.Xaml;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.GameEngine.Host.Rendering;

/// <summary>
/// A CodeBrix.Platform control that displays the game engine's rendered frames, drawing them directly on
/// the window. It owns the <see cref="RenderSurfaceHost{TBackbuffer}"/> that the engine renders into
/// (exposed via <see cref="Host"/>). On the CPU tier, the default, the paired
/// <see cref="CodeBrixPlatformBitmapRenderSurfaceAdapter"/> feeds it the latest backbuffer image. On the GPU
/// tier (<see cref="UseGpuRendering"/>) the frame is rendered on the window's own graphics device while the
/// window is painted.
/// </summary>
/// <remarks>
/// Place this control in a XAML page, create a <see cref="CodeBrix.GameEngine.Scenes.Scene"/>,
/// call <c>Host.Bind(scene)</c>, then start the engine — or derive a game host from
/// <see cref="Hosting.CodeBrixGameHost"/>, which performs that wiring for you.
/// </remarks>
public class GameSurfaceCanvas : GfxCanvasElement
{
    private readonly object _gate = new();
    private GfxImage? _currentImage;
    private long _currentImageId;
    private readonly WindowTexture _windowTexture = new();

    private RenderSurfaceAdapterBase? _adapter;
    private RenderSurfaceHost<BackbufferBase>? _host;
    private GameSurfaceCanvasPixelFramePresenter? _presenter;
    private bool _ensureFocusApplied;
    private bool _useGpuRendering;
    private bool _trackWindowSize;
    private int _renderWidth;
    private int _renderHeight;

    // Quiet period after the last SizeChanged before live presenting resumes.
    private const double ResizeSettleMilliseconds = 500;
    private readonly DispatcherTimer _resizeSettleTimer;
    private bool _isResizing;
    private bool _firstStarted;

    /// <summary>
    /// Occurs once, the first time this canvas reaches a non-zero layout size — the point at which the
    /// surface is laid out and ready. Consumers hook this to run their game-startup logic (for example,
    /// pinning the render resolution and starting the engine).
    /// </summary>
    public event FirstStartedEventHandler? FirstStarted;

    /// <summary>
    /// Initializes a new instance of the <see cref="GameSurfaceCanvas"/> class.
    /// </summary>
    public GameSurfaceCanvas()
    {
        // What was made with the window's graphics device must not outlive the canvas's place in it.
        Unloaded += (_, _) => _windowTexture.Dispose();

        _resizeSettleTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ResizeSettleMilliseconds) };
        _resizeSettleTimer.Tick += OnResizeSettled;
        SizeChanged += OnSizeChanged;
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        // Raise FirstStarted once, when the surface first has a real (non-zero) size.
        if (!_firstStarted && ActualWidth > 0 && ActualHeight > 0)
        {
            _firstStarted = true;
            FirstStarted?.Invoke(this, new FirstStartedEventArgs(e.NewSize));
        }

        // A resize drag raises SizeChanged continuously. While it does, suppress live engine
        // presents (see SetImage) so a backlog of full-size blits doesn't pile up on the UI
        // thread and cause the "resize, go chunky, then catch up" behaviour; instead just re-blit
        // the last frame (letterboxed) at the new size. Live presenting resumes once the size
        // settles (no SizeChanged for ResizeSettleMilliseconds).
        _isResizing = true;
        _resizeSettleTimer.Stop();
        _resizeSettleTimer.Start();
        Invalidate();
    }

    private void OnResizeSettled(object? sender, object e)
    {
        _resizeSettleTimer.Stop();
        _isResizing = false;
        Invalidate();
    }

    /// <summary>
    /// Gets the engine render-surface host bound to this canvas. Create a
    /// <see cref="CodeBrix.GameEngine.Scenes.Scene"/> and call <c>Host.Bind(scene)</c>,
    /// then start the engine, to render into this control. The host's backbuffer is a
    /// <see cref="BitmapBackbuffer"/> (CpuRendering, the default) or a <see cref="GpuBackbuffer"/>
    /// when <see cref="UseGpuRendering"/> was set first.
    /// </summary>
    public RenderSurfaceHost<BackbufferBase> Host
    {
        get
        {
            EnsureHost();
            return _host!;
        }
    }

    /// <summary>
    /// Gets the render-surface adapter that feeds engine frames to this canvas: a
    /// <see cref="CodeBrixPlatformBitmapRenderSurfaceAdapter"/> (CpuRendering CPU, the default) or a
    /// <see cref="CodeBrixPlatformGpuRenderSurfaceAdapter"/> (GPU) when
    /// <see cref="UseGpuRendering"/> was set first.
    /// </summary>
    public RenderSurfaceAdapterBase RenderSurfaceAdapter
    {
        get
        {
            EnsureHost();
            return _adapter!;
        }
    }

    // The adapter this canvas already has, without creating the scene pipeline: the input adapters
    // need the presentation transform, but asking for it must not fix the render tier (or throw in
    // presenter mode) before the game has made its own choices.
    internal RenderSurfaceAdapterBase? CurrentRenderSurfaceAdapter => _adapter;

    /// <summary>
    /// Opts this canvas into GPU rendering: the engine's scene is drawn on the graphics device the window
    /// itself is drawn with, and shown without a detour over the CPU, instead of being rendered on the CPU
    /// (CpuRendering, the default). Set this before the first access to <see cref="Host"/>: it decides which
    /// host/adapter pair is created, and that choice cannot change afterwards. Letterboxing, resize
    /// behaviour, and input mapping are identical across tiers.
    /// </summary>
    /// <remarks>
    /// A new frame is rendered when the window is painted, so there are never more of them than the window
    /// shows, and none while it shows nothing. In a window that is drawn by the software renderer the
    /// adapter logs a warning and renders on the CPU.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// Thrown when changed after the scene pipeline has been created (the tier cannot change once
    /// the engine is rendering).
    /// </exception>
    public bool UseGpuRendering
    {
        get => _useGpuRendering;
        set
        {
            if (value == _useGpuRendering)
                return;

            if (_host is not null)
                throw new InvalidOperationException(
                    $"{nameof(UseGpuRendering)} must be set before the first access to {nameof(Host)}; " +
                    "the render tier cannot change once the scene pipeline exists.");

            _useGpuRendering = value;
        }
    }

    /// <summary>
    /// Pins the engine render resolution to a fixed size, independent of this control's on-screen size.
    /// Each frame is then scaled to fit the control while preserving the render aspect ratio, centered,
    /// with black letterbox/pillarbox bars where the control's aspect ratio differs.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This is the pinned-size way to choose a render resolution; it forwards to
    /// <see cref="RenderSurfaceHostBase.RequestRenderResolution"/>. The upstream way is
    /// <see cref="CodeBrix.GameEngine.Configuration.EngineConfiguration.RenderScale"/>, which
    /// derives the resolution from the surface size instead — a later change to it supersedes the
    /// pinned size.
    /// </para>
    /// <para>
    /// Safe to call before the first access to <see cref="Host"/> (that is, before the engine starts):
    /// the request is applied as soon as the host exists, and again at the first layout when the
    /// control does not have a size yet. Pass a non-positive width or height (the default) to leave
    /// the resolution to <c>RenderScale</c>.
    /// </para>
    /// </remarks>
    /// <param name="width">The fixed render width in pixels, or 0 to leave the resolution to <c>RenderScale</c>.</param>
    /// <param name="height">The fixed render height in pixels, or 0 to leave the resolution to <c>RenderScale</c>.</param>
    public void SetRenderResolution(int width, int height)
    {
        _renderWidth = width;
        _renderHeight = height;

        if (_host is not null && width > 0 && height > 0)
            _host.RequestRenderResolution(width, height);
    }

    /// <summary>
    /// Gets or sets a value indicating whether the engine render resolution follows this control's
    /// size, so a larger window renders more of the world instead of presenting the same image larger.
    /// </summary>
    /// <value>
    /// <see langword="false"/> by default: the resolution is established once, at the first layout,
    /// and every later resize is presentation only (the image is fitted, centered and letterboxed).
    /// </value>
    /// <remarks>
    /// This opt-in is specific to this engine port (it sets
    /// <see cref="RenderSurfaceHostBase.TrackAdapterSize"/>) and is the pre-decoupling behaviour:
    /// each resize reallocates the backbuffer, rescales the views and forces a full redraw. It
    /// supersedes <see cref="SetRenderResolution"/> on the next resize, so use one or the other.
    /// </remarks>
    public bool TrackWindowSize
    {
        get => _trackWindowSize;
        set
        {
            _trackWindowSize = value;

            if (_host is not null)
                _host.TrackAdapterSize = value;
        }
    }

    private void EnsureHost()
    {
        if (_host is not null)
            return;

        // Presenter mode and the scene pipeline are mutually exclusive per canvas — two
        // paths must never fight over one surface.
        if (_presenter is not null)
            throw new InvalidOperationException(
                $"This {nameof(GameSurfaceCanvas)} is in presenter mode ({nameof(UsePixelFramePresenter)}); its scene-pipeline {nameof(Host)} is unavailable.");

        if (_useGpuRendering)
        {
            var gpuAdapter = new CodeBrixPlatformGpuRenderSurfaceAdapter(this);
            _adapter = gpuAdapter;
            _host = new RenderSurfaceHost<BackbufferBase>(gpuAdapter, (w, h) => new GpuBackbuffer(w, h));
            gpuAdapter.AttachHost(_host);
        }
        else
        {
            _adapter = new CodeBrixPlatformBitmapRenderSurfaceAdapter(this);
            _host = new RenderSurfaceHost<BackbufferBase>(_adapter, (w, h) => new BitmapBackbuffer(w, h));
        }

        UpdateDevicePixels(_adapter);

        // Apply the choices made before the host existed. A pinned resolution requested while the
        // control has no layout size yet is deferred by the host until its first valid size.
        _host.TrackAdapterSize = _trackWindowSize;

        if (_renderWidth > 0 && _renderHeight > 0)
            _host.RequestRenderResolution(_renderWidth, _renderHeight);
    }

    /// <summary>
    /// Switches this canvas to presenter mode for software-rendered (framebuffer-style)
    /// games and returns its <see cref="PixelFramePresenter"/>: configure it, then hand it
    /// whole CPU-rendered frames once per tic from the game's own loop. This does NOT create
    /// the engine's scene/backbuffer pipeline — a framebuffer game never pays for it.
    /// </summary>
    /// <remarks>
    /// Presenter mode and the scene pipeline are mutually exclusive per canvas: after this
    /// call, touching <see cref="Host"/> or <see cref="RenderSurfaceAdapter"/> throws — and
    /// vice versa. Calling this again returns the same presenter.
    /// </remarks>
    public PixelFramePresenter UsePixelFramePresenter()
    {
        if (_presenter is { } existing)
            return existing;

        if (_host is not null)
            throw new InvalidOperationException(
                $"This {nameof(GameSurfaceCanvas)} already runs the scene pipeline ({nameof(Host)}); presenter mode is unavailable.");

        _presenter = new GameSurfaceCanvasPixelFramePresenter(this);
        return _presenter;
    }

    /// <summary>
    /// Makes this canvas reliably keyboard-focusable for game input: focusable as a tab
    /// stop, focused as soon as it is loaded, and re-focused whenever it is pointer-pressed —
    /// the same recipe the keyboard input adapter applies. Games that read the keyboard
    /// through their own path can call this once instead of rewriting the recipe. Idempotent.
    /// </summary>
    public void EnsureFocus()
    {
        if (_ensureFocusApplied)
            return;
        _ensureFocusApplied = true;

        IsTabStop = true;
        if (IsLoaded)
            Focus(FocusState.Programmatic);
        Loaded += (_, _) => Focus(FocusState.Programmatic);

        // Subscribed for handled presses too, so the refocus runs although the mouse adapter marks
        // the presses it reads handled.
        SurfacePointerEvents.Subscribe(this, PointerPressedEvent, (_, e) =>
        {
            if (SurfacePointerEvents.IsAvailable(e))
                Focus(FocusState.Programmatic);
        });
    }

    /// <summary>
    /// Hides or restores the pointer cursor while it is over this canvas, using the WinUI
    /// disposed-cursor hide convention on <see cref="UIElement.ProtectedCursor"/> (which only
    /// a subclass can reach — that is why this helper exists). Heads without cursor-hide
    /// support simply keep showing the cursor.
    /// </summary>
    /// <param name="hidden">True to hide the cursor over this canvas; false to restore the default.</param>
    public void SetPointerCursorHidden(bool hidden)
    {
        if (hidden)
        {
            // WinUI convention: a disposed InputCursor assigned to ProtectedCursor means "hide".
            var cursor = Microsoft.UI.Input.InputSystemCursor.Create(Microsoft.UI.Input.InputSystemCursorShape.Arrow);
            cursor.Dispose();
            ProtectedCursor = cursor;
        }
        else
        {
            ProtectedCursor = null;
        }
    }

    /// <summary>
    /// Converts a point in this canvas's element coordinates (as pointer events report them)
    /// to logical frame-buffer coordinates of the presenter's current configuration —
    /// pointer aiming across the letterbox mapping. Returns null when not in presenter mode
    /// or before the first painted frame; the result may lie outside the frame when the
    /// point is over the letterbox bars.
    /// </summary>
    /// <param name="canvasPoint">The point in this element's coordinate space.</param>
    public global::Windows.Foundation.Point? WindowToBuffer(global::Windows.Foundation.Point canvasPoint)
    {
        if (_presenter is not { } presenter)
            return null;

        var scale = XamlRoot?.RasterizationScale ?? 1.0;
        var mapped = presenter.WindowToBuffer(new GfxPoint((float)(canvasPoint.X * scale), (float)(canvasPoint.Y * scale)));
        return mapped is { } point ? new global::Windows.Foundation.Point(point.X, point.Y) : null;
    }

    /// <summary>
    /// Converts logical frame-buffer coordinates to this canvas's element coordinates (the
    /// inverse of <see cref="WindowToBuffer"/>). Returns null when not in presenter mode or
    /// before the first painted frame.
    /// </summary>
    /// <param name="bufferPoint">The point in logical frame coordinates.</param>
    public global::Windows.Foundation.Point? BufferToWindow(global::Windows.Foundation.Point bufferPoint)
    {
        if (_presenter is not { } presenter)
            return null;

        var scale = XamlRoot?.RasterizationScale ?? 1.0;
        var mapped = presenter.BufferToWindow(new GfxPoint((float)bufferPoint.X, (float)bufferPoint.Y));
        return mapped is { } point ? new global::Windows.Foundation.Point(point.X / scale, point.Y / scale) : null;
    }

    /// <summary>
    /// Sets the complete logical backbuffer image to be presented on the next paint. Called by the
    /// render-surface adapter on the UI thread.
    /// </summary>
    /// <remarks>
    /// The image is always a complete frame: this control repaints its whole surface on every paint,
    /// so a partial blit would leave the rest of it cleared. The engine's dirty rectangle therefore
    /// only decides how much of the backbuffer was re-rendered, not how much is presented.
    /// </remarks>
    /// <param name="image">The backbuffer image to present, or <c>null</c> to clear.</param>
    internal void SetImage(GfxImage? image)
    {
        lock (_gate)
        {
            _currentImage = image;
            _currentImageId++;
        }

        RequestPaint();
    }

    /// <summary>
    /// Repaints the canvas with the newest frame. Called on the UI thread.
    /// </summary>
    internal void RequestPaint()
    {

        // Don't push live engine frames while the window is actively resizing; the resize itself
        // re-blits the most recent frame at the new size. This is re-enabled when the size settles.
        if (!_isResizing)
            Invalidate();
    }

    /// <summary>
    /// The image to draw for a CPU-rendered frame: a texture when the window is drawn on the GPU.
    /// Called while the canvas is painted.
    /// </summary>
    internal GfxImage GetWindowImage(GfxImage frame, long frameId) => _windowTexture.For(GraphiteRecorder, frame, frameId);

    /// <summary>
    /// Tells an adapter how many pixels of the display this canvas has. The adapter works in layout units, and a
    /// whole-number scale has to count pixels.
    /// </summary>
    /// <param name="adapter">The adapter of this canvas.</param>
    internal void UpdateDevicePixels(RenderSurfaceAdapterBase adapter)
    {
        double scale = XamlRoot?.RasterizationScale ?? 1.0;

        if (!double.IsFinite(scale) || scale <= 0)
            scale = 1.0;

        adapter.SetDevicePixels((float)scale, (int)Math.Round(ActualWidth * scale), (int)Math.Round(ActualHeight * scale));
    }

    /// <inheritdoc />
    protected override void OnGraphiteContextGoingAway(GfxGpuContext context)
    {
        _windowTexture.Dispose();
        (_adapter as CodeBrixPlatformGpuRenderSurfaceAdapter)?.OnGraphicsContextGoingAway(context);
        Invalidate();
    }

    /// <inheritdoc />
    protected override void RenderOverride(GfxCanvas canvas, global::Windows.Foundation.Size area)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return;

        // Presenter mode: the presenter draws the game's latest CPU frame and the scene-host
        // path below stays untouched. It works in physical pixels, so that a pixel-perfect scale is
        // a whole number of the display's own pixels; this canvas has layout units.
        if (_presenter is { } presenter)
        {
            canvas.Clear(GfxColors.Black);

            var scale = (float)(XamlRoot?.RasterizationScale ?? 1.0);
            int restore = canvas.Save();

            try
            {
                canvas.Scale(1f / scale);
                presenter.DrawCurrentFrame(canvas, MathF.Round((float)area.Width * scale), MathF.Round((float)area.Height * scale));
            }
            finally
            {
                canvas.RestoreToCount(restore);
            }

            return;
        }

        // A window that went to another display can have another scale without another size.
        if (_adapter is not null)
            UpdateDevicePixels(_adapter);

        if (_adapter is CodeBrixPlatformGpuRenderSurfaceAdapter gpuAdapter)
        {
            gpuAdapter.Paint(canvas, GraphiteContext);
            return;
        }

        GfxImage? image;
        long imageId;
        lock (_gate)
        {
            image = _currentImage;
            imageId = _currentImageId;
        }

        if (image is null || _adapter is not { } adapter || adapter.Width <= 0 || adapter.Height <= 0)
        {
            canvas.Clear(GfxColors.Black);
            return;
        }

        // The engine owns the aspect-fit: the adapter's presentation transform is the same one that
        // normalizes pointer input, so what is drawn and what is clicked can never disagree. It is
        // expressed in layout units, which is what this canvas has and what pointer events report.
        // It draws the complete image into the letterboxed destination rectangle and clears the
        // margins, honouring EngineConfiguration.RenderScalingFilter.
        adapter.DrawImage(canvas, GetWindowImage(image, imageId), GfxColors.Black);
    }
}

/// <summary>
/// Provides data for the <see cref="GameSurfaceCanvas.FirstStarted"/> event.
/// </summary>
public sealed class FirstStartedEventArgs : EventArgs
{
    /// <summary>
    /// Initializes a new instance of the <see cref="FirstStartedEventArgs"/> class.
    /// </summary>
    /// <param name="newSize">The canvas size, in pixels, at the first non-zero layout.</param>
    public FirstStartedEventArgs(global::Windows.Foundation.Size newSize) => NewSize = newSize;

    /// <summary>
    /// Gets the canvas size, in pixels, at the first non-zero layout.
    /// </summary>
    public global::Windows.Foundation.Size NewSize { get; }
}

/// <summary>
/// Represents the method that handles the <see cref="GameSurfaceCanvas.FirstStarted"/> event.
/// </summary>
/// <param name="sender">The <see cref="GameSurfaceCanvas"/> that has reached its first layout size.</param>
/// <param name="e">The event data.</param>
public delegate void FirstStartedEventHandler(object sender, FirstStartedEventArgs e);
