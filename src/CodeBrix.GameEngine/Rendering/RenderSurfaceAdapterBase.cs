using CodeBrix.GraphicsCore.Skia;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.GameEngine.Rendering; //was previously: Gondwana.Rendering;
public abstract class RenderSurfaceAdapterBase
{
    private sealed class PresentationState(
        int bufferWidth, int bufferHeight, int adapterWidth, int adapterHeight, DevicePixels? device)
    {
        internal readonly int BufferWidth = bufferWidth, BufferHeight = bufferHeight;
        internal readonly int AdapterWidth = adapterWidth, AdapterHeight = adapterHeight;

        internal readonly DevicePixels? Device = device;

        // Both are kept, because the setting can change at any time, also by loading another configuration.
        private readonly PresentationTransform _fit =
            PresentationTransform.Fit(bufferWidth, bufferHeight, adapterWidth, adapterHeight);

        private readonly PresentationTransform _integerFit =
            FitInteger(bufferWidth, bufferHeight, adapterWidth, adapterHeight, device);

        internal PresentationTransform Transform => UsesIntegerScaling ? _integerFit : _fit;

        internal PresentationTransform FitImage(int width, int height) =>
            width == BufferWidth && height == BufferHeight ? Transform
            : UsesIntegerScaling ? FitInteger(width, height, AdapterWidth, AdapterHeight, Device)
            : PresentationTransform.Fit(width, height, AdapterWidth, AdapterHeight);

        private static bool UsesIntegerScaling => Engine.Instance.Configuration.IntegerScaling;

        private static PresentationTransform FitInteger(
            int bufferWidth, int bufferHeight, int adapterWidth, int adapterHeight, DevicePixels? device) =>
            adapterWidth <= 0 || adapterHeight <= 0 ? default
            : device is { } pixels
                ? PresentationTransform.FitInteger(bufferWidth, bufferHeight, pixels.Width, pixels.Height, pixels.PerUnit)
                : PresentationTransform.FitInteger(bufferWidth, bufferHeight, adapterWidth, adapterHeight);
    }

    // The size of the adapter in pixels of the display, for an adapter whose own units are others.
    private sealed record DevicePixels(float PerUnit, int Width, int Height);

    private readonly object _presentationSync = new();
    private PresentationState _presentation = new(1, 1, 0, 0, null);

    /// <summary>
    /// Gets a value indicating whether this adapter has had a usable layout size yet. It is
    /// <see langword="false"/> for an adapter constructed before its first layout pass (and while
    /// its size is reported as zero); the first valid size establishes the logical resolution once.
    /// </summary>
    internal bool InitialSizeAvailable { get; private set; }

    /// <summary>
    /// Gets the current immutable, aspect-preserving mapping of logical Backbuffer ScreenPx to the
    /// pixels of this adapter.
    /// </summary>
    /// <value>
    /// The transform used both to present the finished image and to normalize pointer input; a
    /// default transform (<see cref="PresentationTransform.Scale"/> of zero) while nothing can be
    /// presented.
    /// </value>
    public PresentationTransform Presentation => Volatile.Read(ref _presentation).Transform;

    /// <summary>
    /// Gets the scale currently applied when presenting the logical Backbuffer image on this
    /// adapter. Read-only: resizing the adapter changes presentation, never the Backbuffer.
    /// </summary>
    /// <value>The presentation scale, or zero while nothing can be presented.</value>
    public float PresentationScale => Presentation.Scale;

    internal void SetBackbufferSize(int width, int height)
    {
        lock (_presentationSync)
        {
            var state = _presentation;
            Volatile.Write(ref _presentation, new(width, height, state.AdapterWidth, state.AdapterHeight, state.Device));
        }
    }

    /// <summary>
    /// Tells the adapter how large it is in pixels of the display. An adapter whose <see cref="Width"/> and
    /// <see cref="Height"/> are in other units, such as the layout units of a window on a display with a high
    /// resolution, calls it whenever one of the values changes;
    /// <see cref="Configuration.EngineConfiguration.IntegerScaling"/> needs it. Without it one unit of the adapter
    /// is one pixel.
    /// </summary>
    /// <param name="devicePixelsPerUnit">How many pixels of the display one unit of the adapter has.</param>
    /// <param name="deviceWidth">The width of the adapter in pixels of the display.</param>
    /// <param name="deviceHeight">The height of the adapter in pixels of the display.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="devicePixelsPerUnit"/> is not finite, or is not greater than zero.
    /// </exception>
    protected internal void SetDevicePixels(float devicePixelsPerUnit, int deviceWidth, int deviceHeight)
    {
        if (!float.IsFinite(devicePixelsPerUnit) || devicePixelsPerUnit <= 0)
            throw new ArgumentOutOfRangeException(nameof(devicePixelsPerUnit));

        lock (_presentationSync)
        {
            var state = _presentation;

            if (state.Device is { } device
                && device.PerUnit == devicePixelsPerUnit && device.Width == deviceWidth && device.Height == deviceHeight)
                return;

            Volatile.Write(ref _presentation, new(state.BufferWidth, state.BufferHeight, state.AdapterWidth,
                state.AdapterHeight, new(devicePixelsPerUnit, deviceWidth, deviceHeight)));
        }
    }

    /// <summary>
    /// Fits an image of any size into this adapter, by the same rules as <see cref="Presentation"/>.
    /// </summary>
    internal PresentationTransform FitImage(int width, int height) => Volatile.Read(ref _presentation).FitImage(width, height);

    /// <summary>
    /// Converts a position in adapter pixels to logical Backbuffer ScreenPx, the space every
    /// engine input API works in.
    /// </summary>
    /// <remarks>
    /// Positions outside the presented image keep their outside coordinates (they are not clamped)
    /// so a captured pointer, a drag, and a leave notification stay routable.
    /// </remarks>
    /// <param name="adapterPx">The position in adapter pixels.</param>
    /// <returns>The position in logical Backbuffer ScreenPx.</returns>
    public Point AdapterPxToScreenPx(PointF adapterPx)
    {
        Presentation.TryAdapterPxToScreenPx(adapterPx, out var screen);

        // Floor is essential: a fractional negative margin must not truncate to the edge pixel zero.
        return new Point((int)Math.Floor(screen.X), (int)Math.Floor(screen.Y));
    }

    /// <summary>
    /// Presents a complete Backbuffer image on this adapter's canvas, using the same transform as
    /// pointer normalization, after clearing the margins.
    /// </summary>
    /// <param name="canvas">The adapter canvas to draw on.</param>
    /// <param name="image">The complete logical Backbuffer image.</param>
    /// <param name="clearColor">The color the letterbox or pillarbox margins are cleared to.</param>
    public void DrawImage(GfxCanvas canvas, GfxImage image, GfxColor clearColor)
    {
        // A queued CPU snapshot may precede an explicit resolution change. Fit that complete
        // image using the same authoritative calculation until its replacement arrives.
        var transform = FitImage(image.Width, image.Height);

        canvas.Clear(clearColor);

        if (transform.Scale <= 0)
            return;

        canvas.DrawImage(image, transform.DestinationRect, PresentationSampling);
    }

    internal static GfxSamplingOptions PresentationSampling => new(
        Engine.Instance.Configuration.RenderScalingFilter == RenderScalingFilter.NearestNeighbor
            ? GfxFilterMode.Nearest
            : GfxFilterMode.Linear);

    /// <summary>
    /// Occurs when the render surface adapter is resized.
    /// </summary>
    /// <remarks>
    /// This event is raised when the <see cref="Width"/> or <see cref="Height"/> properties change,
    /// providing both the old and new dimensions in the event arguments.
    /// </remarks>
    public event Action<RenderSurfaceAdapterResizedEventArgs>? Resized;

    /// <summary>
    /// Gets the current width of the render surface in pixels.
    /// </summary>
    /// <value>The width of the render surface.</value>
    public int Width
    {
        get => Volatile.Read(ref _presentation).AdapterWidth;
        protected set => SetDestinationSize(value, Height);
    }

    /// <summary>
    /// Gets the current height of the render surface in pixels.
    /// </summary>
    /// <value>The height of the render surface.</value>
    public int Height
    {
        get => Volatile.Read(ref _presentation).AdapterHeight;
        protected set => SetDestinationSize(Width, value);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="RenderSurfaceAdapterBase"/> class with the specified dimensions.
    /// </summary>
    /// <param name="destWidth">The initial width of the render surface in pixels.</param>
    /// <param name="destHeight">The initial height of the render surface in pixels.</param>
    protected RenderSurfaceAdapterBase(int destWidth, int destHeight)
        : this(destWidth, destHeight, initialSizeAvailable: true)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="RenderSurfaceAdapterBase"/> class whose initial
    /// layout may still be pending.
    /// </summary>
    /// <param name="destWidth">The initial — or placeholder — width of the render surface in pixels.</param>
    /// <param name="destHeight">The initial — or placeholder — height of the render surface in pixels.</param>
    /// <param name="initialSizeAvailable">
    /// <see langword="false"/> for a surface constructed before its first layout pass; the first
    /// valid size then establishes the logical render resolution, once.
    /// </param>
    protected RenderSurfaceAdapterBase(int destWidth, int destHeight, bool initialSizeAvailable)
    {
        SetDestinationSize(destWidth, destHeight);
        InitialSizeAvailable = initialSizeAvailable;
    }

    /// <summary>
    /// Sets the destination size of the render surface and raises the <see cref="Resized"/> event if the dimensions have changed.
    /// </summary>
    /// <param name="destWidth">The new width of the render surface in pixels.</param>
    /// <param name="destHeight">The new height of the render surface in pixels.</param>
    /// <remarks>
    /// If the dimensions and the availability of a usable size are both unchanged, this method
    /// returns without raising the <see cref="Resized"/> event. The first valid layout raises the
    /// event even when its dimensions match the placeholder the adapter was constructed with.
    /// </remarks>
    protected void SetDestinationSize(int destWidth, int destHeight)
    {
        var sizeAvailable = destWidth > 0 && destHeight > 0;

        if (destWidth == Width && destHeight == Height && InitialSizeAvailable == sizeAvailable)
            return;

        var oldWidth = Width;
        var oldHeight = Height;

        InitialSizeAvailable = sizeAvailable;

        lock (_presentationSync)
        {
            var state = _presentation;
            Volatile.Write(ref _presentation, new(state.BufferWidth, state.BufferHeight, destWidth, destHeight, state.Device));
        }

        Resized?.Invoke(new RenderSurfaceAdapterResizedEventArgs(this, oldWidth, oldHeight, Width, Height));
    }

    /// <summary>
    /// Presents the specified portion of the Backbuffer image to the destination rectangle on the RenderSurfaceAdapter.
    /// </summary>
    /// <remarks>The method maps the specified region of the buffer image to the destination rectangle,
    /// scaling or transforming as necessary. Callers must ensure that the dimensions and coordinates of <paramref
    /// name="bufferRect"/> and <paramref name="destRect"/> are valid.</remarks>
    /// <param name="bufferImage">The source image from which to present. Cannot be <see langword="null"/>.</param>
    /// <param name="bufferRect">The rectangular region of the buffer image to present. Coordinates are in the buffer image's space.</param>
    /// <param name="destRect">The rectangular region in the destination space where the presented content will be drawn.</param>
    public abstract void Present(GfxImage bufferImage, GfxRectI bufferRect, GfxRect destRect);

    /// <summary>
    /// Returns an independent CPU image of the newest frame, or <see langword="null"/> when the adapter has none
    /// (the base implementation). The engine calls this during <see cref="Engine.Pause"/> for GPU surfaces -
    /// whose pixels cannot be read on the engine thread - so that
    /// <see cref="RenderSurfaceHostBase.LastFrameBeforePause"/> can be captured for them too. The caller owns
    /// the returned image and disposes it; implementations must therefore return a copy that stays valid after
    /// the adapter presents its next frame.
    /// </summary>
    /// <returns>A caller-owned image of the newest frame, or <see langword="null"/>.</returns>
    public virtual GfxImage? CaptureLatestPresentedFrame() => null;

    /// <summary>
    /// Asks the adapter of a GPU-rendered surface to draw the newest recorded frame while the engine is
    /// paused. The engine records that frame at the end of the pause transition, after the
    /// <see cref="Engine.Paused"/> event handlers have run, and posts this call to the UI thread, so that
    /// scene changes those handlers made (for example, a pause overlay) become visible, as they do on CPU
    /// surfaces. The base implementation does nothing; an adapter for CPU surfaces never needs this.
    /// </summary>
    /// <param name="host">The render-surface host whose frame is to be shown.</param>
    public virtual void PresentPausedFrame(RenderSurfaceHostBase host) { }
}