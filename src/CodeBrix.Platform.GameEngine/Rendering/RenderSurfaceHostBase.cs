using CodeBrix.Platform.GameEngine.Effects;
using CodeBrix.Platform.GameEngine.Rendering.Backbuffers;
using CodeBrix.Platform.GameEngine.Rendering.Views;
using CodeBrix.Platform.GameEngine.Scenes;
using CodeBrix.GraphicsCore.Skia;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.Platform.GameEngine.Rendering; //was previously: Gondwana.Rendering;
/// <summary>
/// Represents a base class for hosting a render surface, providing functionality for managing rendering operations,
/// backbuffer access, and integration with platform-specific adapters.
/// </summary>
public abstract class RenderSurfaceHostBase : IDisposable
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RenderSurfaceHostBase"/> class and registers it
    /// with the <see cref="RenderSurfaceHostRegistry"/>.
    /// </summary>
    /// <remarks>
    /// Registration ensures the render surface host is tracked for lifecycle management and can be
    /// enumerated by other system components. The host's <see cref="Effects"/> manager is created
    /// here, so every host has one from the moment it exists.
    /// </remarks>
    protected RenderSurfaceHostBase()
    {
        Effects = new EffectsManager(this);
        RenderSurfaceHostRegistry.Register(this);
    }

    /// <summary>
    /// Gets whether the host can be used by the engine thread. A host whose constructor still has work to do after
    /// this class registered it returns <see langword="false"/> until that is done, and then calls
    /// <see cref="RenderSurfaceHostRegistry.OnConstructed"/>.
    /// </summary>
    internal virtual bool IsConstructed => true;

    /// <summary>
    /// Finalizes an instance of the <see cref="RenderSurfaceHostBase"/> class, ensuring resources
    /// are released when the object is garbage collected.
    /// </summary>
    ~RenderSurfaceHostBase() => Dispose(false);

    /// <summary>
    /// Gets the in-memory <see cref="BackbufferBase"/> associated with the current rendering context.
    /// </summary>
    public abstract BackbufferBase Backbuffer { get; }

    /// <summary>
    /// Gets the scale at which this surface's logical <see cref="Backbuffer"/> image is currently
    /// fitted into its render surface adapter.
    /// </summary>
    /// <value>
    /// The presentation scale, or <c>0</c> when there is no adapter or nothing can be presented
    /// yet. Read-only: the logical resolution follows
    /// <see cref="Configuration.EngineConfiguration.RenderScale"/> and
    /// <see cref="RequestRenderResolution"/>, never the size of the surface.
    /// </value>
    public float PresentationScale => RenderSurfaceAdapter?.PresentationScale ?? 0f;

    /// <summary>
    /// Gets the width, in logical Backbuffer ScreenPx, that this surface renders at — including a
    /// resolution change that has been requested but not yet applied by the rendering thread.
    /// </summary>
    /// <value>
    /// The established logical width. This is what views are sized from, so game code can lay out
    /// in the new resolution in the same breath as requesting it.
    /// </value>
    public virtual int LogicalWidth => Backbuffer.Width;

    /// <summary>
    /// Gets the height, in logical Backbuffer ScreenPx, that this surface renders at — including a
    /// resolution change that has been requested but not yet applied by the rendering thread.
    /// </summary>
    /// <value>The established logical height; the counterpart of <see cref="LogicalWidth"/>.</value>
    public virtual int LogicalHeight => Backbuffer.Height;

    /// <summary>
    /// Gets or sets a value indicating whether this surface's logical render resolution follows the
    /// size of its render surface adapter.
    /// </summary>
    /// <value>
    /// <see langword="false"/> by default: the resolution is established once and every later
    /// adapter resize changes presentation only (the image is fitted and centred). When
    /// <see langword="true"/>, every adapter resize re-establishes the resolution from the new
    /// adapter size and <see cref="Configuration.EngineConfiguration.RenderScale"/> — which
    /// reallocates the backbuffer, rescales views, and forces a full redraw on each resize.
    /// </value>
    /// <remarks>
    /// This opt-in is specific to this engine port; upstream always keeps the established
    /// resolution. Use it for a surface that is meant to expose more of the world as its window
    /// grows. It supersedes an explicit <see cref="RequestRenderResolution"/> on the next resize,
    /// so use one approach or the other for a given surface.
    /// </remarks>
    public bool TrackAdapterSize { get; set; }

    /// <summary>
    /// Establishes an explicit logical render resolution for this surface, independent of
    /// <see cref="Configuration.EngineConfiguration.RenderScale"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The request is applied on the thread that owns this surface's rendering, and the adapter
    /// then fits and centres that image at whatever size the surface happens to be. A request made
    /// while the adapter has no usable size (a minimized or not-yet-laid-out window) is deferred
    /// until it has one.
    /// </para>
    /// <para>
    /// This is specific to this engine port — it is how a host pins a surface to a fixed
    /// resolution, for example 1280x720 regardless of window size.
    /// <see cref="Configuration.EngineConfiguration.RenderScale"/> is the upstream way, and a later
    /// change to it supersedes the pinned resolution.
    /// </para>
    /// </remarks>
    /// <param name="width">The logical Backbuffer width in pixels; at least <c>1</c>.</param>
    /// <param name="height">The logical Backbuffer height in pixels; at least <c>1</c>.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="width"/> or <paramref name="height"/> is less than <c>1</c>.
    /// </exception>
    public virtual void RequestRenderResolution(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
    }

    internal virtual void RequestRenderScale(float scale) { }

    internal virtual void InvalidatePresentation() { }

    /// <summary>
    /// Gets the source <see cref="Scenes.Scene"/> used for rendering operations.
    /// </summary>
    public abstract Scene Scene { get; }

    /// <summary>
    /// Gets the platform-specific <see cref="RenderSurfaceAdapterBase"/> responsible
    /// for rendering the image from the <see cref="Backbuffer"/>.
    /// </summary>
    public abstract RenderSurfaceAdapterBase? RenderSurfaceAdapter { get; }

    /// <summary>
    /// Gets the view manager that controls camera positions, viewports, and multi-view rendering
    /// for this render surface host.
    /// </summary>
    /// <value>
    /// The <see cref="ViewManager"/> instance managing all views associated with this render surface host.
    /// </value>
    /// <remarks>
    /// The view manager enables split-screen, picture-in-picture, and minimap rendering by managing
    /// multiple views with independent cameras and viewports.
    /// </remarks>
    public abstract ViewManager ViewManager { get; }

    /// <summary>
    /// Gets the manager that owns presentation effects for this render surface.
    /// </summary>
    /// <value>
    /// The <see cref="EffectsManager"/> that runs fades, slides, wipes, zooms, and camera shake
    /// against the views this host owns and the layers of the scene it is bound to.
    /// </value>
    /// <remarks>
    /// Effects change presentation state only; they never move world objects, alter collision
    /// geometry, or change a scene layer's origin.
    /// </remarks>
    public EffectsManager Effects { get; }

    /// <summary>
    /// The frame the viewer was seeing at the moment the global engine pause
    /// (<see cref="Engine.Pause"/>) took effect: an immutable snapshot of this surface's
    /// backbuffer, captured before the <see cref="Engine.Paused"/> event is raised — so a
    /// pause handler can, for example, display a dimmed version of it as a pause screen.
    /// For GPU surfaces the capture is the newest recorded frame, drawn once more on the CPU (see
    /// <see cref="RenderSurfaceAdapterBase.CaptureLatestPresentedFrame"/>). <c>null</c> until
    /// the first pause, or when no frame of a GPU surface was recorded yet. The image is
    /// owned by the engine and remains valid until the next <see cref="Engine.Pause"/>
    /// capture; copy it to keep it longer.
    /// </summary>
    public GfxImage? LastFrameBeforePause { get; internal set; }

    /// <summary>
    /// Returns <see cref="LastFrameBeforePause"/> as a raw RGBA8888 bitmap (4 bytes per
    /// pixel in R,G,B,A memory order, row-major, unpremultiplied alpha) — the Skia-free
    /// shape imaging libraries load directly. See
    /// <see cref="Engine.LastFrameBeforePauseAsRgba"/> for the usage pattern.
    /// </summary>
    /// <param name="width">The bitmap width in pixels; 0 when the result is <c>null</c>.</param>
    /// <param name="height">The bitmap height in pixels; 0 when the result is <c>null</c>.</param>
    /// <returns>The RGBA8888 pixel bytes, or <c>null</c> when no frame has been captured.</returns>
    public byte[]? LastFrameBeforePauseAsRgba(out int width, out int height)
        => RgbaPixelExport.FromImage(LastFrameBeforePause, out width, out height);

    /// <summary>
    /// Draws the newest frame the engine has recorded on the GPU and returns a snapshot of the backbuffer.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Call it on the thread that owns the graphics context, from the paint callback of the adapter. A
    /// presenter that only draws the frame on a canvas should use
    /// <see cref="GpuRenderToCanvas(GfxCanvas)"/> instead: the snapshot is a copy of the whole surface.
    /// </para>
    /// <para>
    /// The pixels of a snapshot of a GPU surface cannot be read synchronously. The caller must dispose the
    /// image.
    /// </para>
    /// </remarks>
    /// <returns>
    /// The snapshot, or <see langword="null"/> when <see cref="BackbufferBase.IsGpuThreadRendered"/> is
    /// <see langword="false"/>. The image is empty when no frame was recorded yet.
    /// </returns>
    public GfxImage? GpuRenderAndSnapshot()
        => Backbuffer.IsGpuThreadRendered ? Backbuffer.Snapshot() : null;

    /// <summary>
    /// Draws the newest frame the engine has recorded on the GPU, and then on another canvas of the same
    /// graphics device, without copying it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Call it only from the paint callback of the adapter, with a canvas of the window whose graphics
    /// context the backbuffer uses. The frame is drawn through an aspect-preserving presentation
    /// transform, so a surface larger or smaller than the frame is fitted and centred.
    /// </para>
    /// <para>
    /// No game code runs here: the engine thread has recorded the frame. When there is no newer one - while the
    /// engine is paused, for example - the frame that was drawn last is drawn again.
    /// </para>
    /// </remarks>
    /// <param name="destinationCanvas">The canvas to draw the frame on.</param>
    /// <returns>
    /// <see langword="true"/> when a frame was drawn to <paramref name="destinationCanvas"/>;
    /// otherwise <see langword="false"/>, for example because none was recorded yet.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="destinationCanvas"/> is <see langword="null"/>.
    /// </exception>
    public bool GpuRenderToCanvas(GfxCanvas destinationCanvas)
        => GpuRenderToCanvas(destinationCanvas, Backbuffer.ClearColor, out _);

    internal bool GpuRenderToCanvas(GfxCanvas destinationCanvas, GfxColor marginColor, out bool isNewFrame)
    {
        ArgumentNullException.ThrowIfNull(destinationCanvas);

        isNewFrame = Backbuffer.IsGpuThreadRendered && Backbuffer.PlayNewestFrame();

        return Backbuffer.IsGpuThreadRendered && DrawCurrentFrame(destinationCanvas, marginColor);
    }

    /// <summary>
    /// Draws the frame that was drawn last on another canvas of the same graphics device, even when the engine
    /// has recorded a newer one.
    /// </summary>
    /// <remarks>
    /// Call it only from the paint callback of the adapter. The frame is drawn through an
    /// aspect-preserving presentation transform, and nothing is copied.
    /// </remarks>
    /// <param name="destinationCanvas">The canvas to draw the frame on.</param>
    /// <returns>
    /// <see langword="true"/> when the current frame was drawn; otherwise <see langword="false"/>.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="destinationCanvas"/> is <see langword="null"/>.
    /// </exception>
    public bool GpuDrawCurrentFrameToCanvas(GfxCanvas destinationCanvas)
    {
        ArgumentNullException.ThrowIfNull(destinationCanvas);

        return Backbuffer.IsGpuThreadRendered && DrawCurrentFrame(destinationCanvas, Backbuffer.ClearColor);
    }

    /// <summary>
    /// Records one frame of a GPU-rendered surface for the thread that draws it. Called by the engine loop, on the
    /// thread that renders CPU surfaces too.
    /// </summary>
    /// <param name="tick">The tick of the frame.</param>
    /// <param name="always">
    /// <see langword="true"/> to record even when nobody has taken the last frame yet.
    /// </param>
    /// <returns><see langword="true"/> when a frame was recorded.</returns>
    internal virtual bool RecordGpuFrame(long tick, bool always = false) => false;

    /// <summary>
    /// Draws the backbuffer onto <paramref name="canvas"/>, fitted into the adapter's size, filling the margins
    /// first.
    /// </summary>
    /// <remarks>
    /// The transform follows from the size of the frame itself. The adapter's own one already has a resolution
    /// that was requested but has not reached the screen.
    /// </remarks>
    private bool DrawCurrentFrame(GfxCanvas canvas, GfxColor marginColor)
    {
        var frame = Backbuffer.DrawnSize;
        var presentation = RenderSurfaceAdapter is { } adapter
            ? PresentationTransform.Fit(frame.Width, frame.Height, adapter.Width, adapter.Height)
            : default;

        canvas.Clear(marginColor);

        if (frame.IsEmpty)
            return false;

        if (presentation.Scale <= 0)
            return true;

        canvas.Save();

        try
        {
            canvas.Translate(presentation.DestinationRect.Left, presentation.DestinationRect.Top);
            canvas.Scale(presentation.Scale);

            return Backbuffer.DrawTo(canvas, RenderSurfaceAdapterBase.PresentationSampling);
        }
        finally
        {
            canvas.Restore();
        }
    }

    /// <summary>
    /// Returns a snapshot of the frame that was drawn last, even when the engine has recorded a newer one.
    /// </summary>
    /// <remarks>
    /// Call it on the thread that owns the graphics context. The snapshot is a copy of the whole surface; to
    /// draw the frame, <see cref="GpuDrawCurrentFrameToCanvas(GfxCanvas)"/> is cheaper. The caller must
    /// dispose the image.
    /// </remarks>
    /// <returns>
    /// The snapshot, or <see langword="null"/> when no frame was drawn yet or the surface is not GPU-rendered.
    /// </returns>
    public GfxImage? GpuSnapshotCurrentFrame()
    {
        return (Backbuffer as GpuBackbuffer)?.SnapshotSurface();
    }

    /// <summary>
    /// Renders all visible scene layers for every configured view onto the backbuffer.
    /// Called as part of DoForegroundTasks().
    /// </summary>
    internal abstract void RenderToBackbuffer(long tick);

    /// <summary>
    /// Runs as part of DoForegroundTasks(). This renders the DirtyRectangle
    /// area of the backbuffer to the adapter.
    /// </summary>
    internal abstract void PresentBackbufferToAdapter();

    /// <summary>
    /// Releases all resources used by this <see cref="RenderSurfaceHostBase"/> instance.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This method unregisters the render surface host from the <see cref="RenderSurfaceHostRegistry"/>
    /// and releases any managed resources. Derived classes should override <see cref="Dispose(bool)"/>
    /// to release additional resources specific to their implementation.
    /// </para>
    /// <para>
    /// After calling <see cref="Dispose()"/>, this instance should not be used. Calling
    /// <see cref="Dispose()"/> multiple times is safe and has no additional effect.
    /// </para>
    /// </remarks>
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Releases resources used by this <see cref="RenderSurfaceHostBase"/> instance and unregisters
    /// it from the <see cref="RenderSurfaceHostRegistry"/>.
    /// </summary>
    /// <param name="disposing">
    /// <see langword="true"/> to release both managed and unmanaged resources;
    /// <see langword="false"/> to release only unmanaged resources (called from finalizer).
    /// </param>
    /// <remarks>
    /// This method always unregisters the instance from the registry, and disposes the
    /// <see cref="Effects"/> manager when called from <see cref="Dispose()"/> — which cancels every
    /// running effect and restores the presentation state it captured. Derived classes should
    /// override this method to release additional resources but must call the base implementation
    /// to ensure proper unregistration.
    /// </remarks>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
            Effects.Dispose();

        RenderSurfaceHostRegistry.Unregister(this);
    }
}
