using CodeBrix.Platform.GameEngine.Drawing;
using CodeBrix.Platform.GameEngine.Drawing.Coordinates;
using CodeBrix.Platform.GameEngine.Drawing.Sprites;
using CodeBrix.Platform.GameEngine.Rendering.Views;
using CodeBrix.Platform.GameEngine.Scenes;
using CodeBrix.Platform.GameEngine.Skia;
using Microsoft.Extensions.Logging;
using CodeBrix.GraphicsCore.Skia;
using System.Drawing;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.Platform.GameEngine.Rendering.Backbuffers; //was previously: Gondwana.Rendering.Backbuffers;
/// <summary>
/// Represents a base class for managing a graphical backbuffer, and is the in-memory surface where
/// rendering operations are performed before being presented to the display.
/// </summary>
/// <remarks>This abstract class serves as the foundation for backbuffer implementations, offering methods and
/// properties to facilitate rendering operations, manage graphical state, and interact with graphical elements such as
/// tiles. Derived classes must implement the <see cref="Canvas"/>, <see cref="DrawTileFrame(Tile, RectangleF)"/>, and <see
/// cref="Snapshot"/> members to define specific rendering behavior.</remarks>
public abstract class BackbufferBase : IDisposable
{
    private int _width;
    private int _height;

    private BackbufferBase()
    { }

    /// <summary>
    /// Initializes a new instance of the <see cref="BackbufferBase"/> class with the specified dimensions.
    /// </summary>
    /// <param name="width">The width of the backbuffer in pixels.</param>
    /// <param name="height">The height of the backbuffer in pixels.</param>
    /// <remarks>
    /// This constructor establishes the initial size of the backbuffer. Derived classes can override
    /// <see cref="RequestResize"/> to implement dynamic resizing behavior if needed.
    /// </remarks>
    protected BackbufferBase(int width, int height)
        : this()
    {
        _width = width;
        _height = height;
    }

    /// <summary>
    /// Gets the canvas used for drawing operations on this backbuffer.
    /// </summary>
    /// <value>
    /// An <see cref="GfxCanvas"/> instance that provides the drawing surface for rendering operations.
    /// </value>
    /// <remarks>
    /// <para>
    /// Derived classes must implement this property to provide access to the underlying drawing canvas.
    /// All rendering operations, including tiles, sprites, and direct drawing instances, are performed
    /// on this canvas.
    /// </para>
    /// <para>
    /// The canvas should be configured with appropriate coordinate transformations, clipping regions,
    /// and rendering states before drawing operations begin.
    /// </para>
    /// </remarks>
    public abstract GfxCanvas Canvas { get; }

    /// <summary>
    /// Creates an immutable snapshot of the current backbuffer contents as an <see cref="GfxImage"/>.
    /// </summary>
    /// <returns>
    /// An <see cref="GfxImage"/> representing the current state of the backbuffer. The caller is responsible
    /// for disposing this image when no longer needed.
    /// </returns>
    /// <remarks>
    /// <para>
    /// Derived classes must implement this method to capture the current backbuffer contents as an image.
    /// This is typically used for:
    /// </para>
    /// <list type="bullet">
    /// <item><description>Presenting the backbuffer to the display adapter</description></item>
    /// <item><description>Saving screenshots or exporting rendered content</description></item>
    /// <item><description>Creating texture atlases or sprite sheets from rendered content</description></item>
    /// </list>
    /// <para>
    /// The returned image is a point-in-time snapshot and will not reflect subsequent rendering operations.
    /// </para>
    /// </remarks>
    protected internal abstract GfxImage Snapshot();

    /// <summary>
    /// Prepares the backbuffer for a new rendering frame.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Derived classes must implement this method to perform any initialization required at the start
    /// of each frame, such as:
    /// </para>
    /// <list type="bullet">
    /// <item><description>Clearing the canvas or specific regions</description></item>
    /// <item><description>Resetting transformation matrices</description></item>
    /// <item><description>Setting up render states</description></item>
    /// <item><description>Initializing performance counters or diagnostics</description></item>
    /// </list>
    /// <para>
    /// This method is called by the rendering system before any drawable content is rendered to the backbuffer.
    /// </para>
    /// </remarks>
    protected internal abstract void BeginFrame();

    /// <summary>
    /// Draws a single tile frame to the backbuffer at the specified screen location.
    /// </summary>
    /// <param name="tile">The <see cref="Tile"/> to render, containing the source graphics and rendering properties.</param>
    /// <param name="destRectScreen">
    /// The destination rectangle in screen pixel coordinates where the tile should be drawn.
    /// This rectangle defines the position and size of the rendered tile on the backbuffer.
    /// </param>
    /// <remarks>
    /// <para>
    /// Derived classes must implement this method to handle the actual rendering of tile graphics
    /// to the canvas. Drawable types apply their own visual transforms before invoking this method.
    /// The implementation should:
    /// </para>
    /// <list type="bullet">
    /// <item><description>Extract the appropriate tile frame from the tile's tilesheet</description></item>
    /// <item><description>Apply backend-specific sampling and blending behavior</description></item>
    /// <item><description>Draw the tile graphics to the destination rectangle</description></item>
    /// <item><description>Handle edge cases such as missing graphics or invalid tile data</description></item>
    /// </list>
    /// <para>
    /// This method is called for each visible tile during the rendering pass and should be optimized
    /// for performance as it may be invoked hundreds or thousands of times per frame.
    /// </para>
    /// </remarks>
    protected internal abstract void DrawTileFrame(Tile tile, RectangleF destRectScreen);

    /// <summary>
    /// Finalizes the current rendering frame and prepares the backbuffer for presentation.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Derived classes must implement this method to perform any cleanup or finalization required
    /// at the end of each frame, such as:
    /// </para>
    /// <list type="bullet">
    /// <item><description>Flushing pending draw operations</description></item>
    /// <item><description>Recording performance metrics</description></item>
    /// <item><description>Preparing the backbuffer for presentation to the display adapter</description></item>
    /// <item><description>Cleaning up temporary rendering resources</description></item>
    /// </list>
    /// <para>
    /// This method is called by the rendering system after all drawable content has been rendered
    /// to the backbuffer and before the backbuffer is presented to the UI adapter.
    /// </para>
    /// </remarks>
    protected internal abstract void EndFrame();

    /// <summary>
    /// Gets or sets the paint object used to render fog effects.
    /// </summary>
    public GfxPaint FogPaint { get; set; } = new()
    {
        Color = new GfxColor(0, 0, 0, 128),
        IsAntialias = true
    };

    /// <summary>
    /// Gets or sets the paint settings used to render grid lines.
    /// </summary>
    public GfxPaint GridLinePaint { get; set; } = new()
    {
        Color = GfxColors.White,
        IsStroke = true,
        StrokeWidth = 1
    };

    /// <summary>
    /// Gets or sets the paint settings used to render collision boxes.
    /// </summary>
    public GfxPaint CollisionBoxPaint { get; set; } = new()
    {
        Color = GfxColors.Green,
        IsStroke = true,
        StrokeWidth = 1
    };

    /// <summary>
    /// Gets the current Backbuffer width in a thread-safe manner.
    /// </summary>
    public int Width => Volatile.Read(ref _width);

    /// <summary>
    /// Gets the current Backbuffer height in a thread-safe manner.
    /// </summary>
    public int Height => Volatile.Read(ref _height);

    /// <summary>
    /// Requests that the backbuffer be resized to the specified dimensions.
    /// </summary>
    /// <param name="width">The new width in pixels.</param>
    /// <param name="height">The new height in pixels.</param>
    /// <remarks>
    /// <para>
    /// Derived classes can override this method to implement backbuffer resizing behavior, such as
    /// reallocating graphics resources, updating render targets, or adjusting viewport settings.
    /// The base implementation is a no-op.
    /// </para>
    /// <para>
    /// Implementations should call <see cref="UpdateSize"/> after successfully resizing to ensure
    /// the <see cref="Width"/> and <see cref="Height"/> properties reflect the new dimensions and
    /// the <see cref="SizeChanged"/> event is raised.
    /// </para>
    /// <para>
    /// Resizing is an explicit logical-resolution request. Window and adapter resizing only
    /// changes presentation and must not request Backbuffer resizing.
    /// </para>
    /// </remarks>
    protected internal virtual void RequestResize(int width, int height)
    { /* no-op by default */ }

    /// <summary>
    /// Occurs when the backbuffer dimensions change.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This event is raised when <see cref="UpdateSize"/> is called, typically after a successful
    /// resize operation. Subscribers can use this event to respond to size changes by:
    /// </para>
    /// <list type="bullet">
    /// <item><description>Adjusting camera viewports or projection matrices</description></item>
    /// <item><description>Updating UI layout or HUD elements</description></item>
    /// <item><description>Reallocating size-dependent resources</description></item>
    /// <item><description>Triggering a full scene refresh</description></item>
    /// </list>
    /// <para>
    /// The event provides the new width and height as parameters.
    /// </para>
    /// </remarks>
    protected internal event Action<int, int>? SizeChanged;

    /// <summary>
    /// Updates the stored backbuffer dimensions and raises the <see cref="SizeChanged"/> event.
    /// </summary>
    /// <param name="width">The new width in pixels.</param>
    /// <param name="height">The new height in pixels.</param>
    /// <remarks>
    /// <para>
    /// This method should be called by derived classes after successfully resizing the backbuffer
    /// to ensure that the <see cref="Width"/> and <see cref="Height"/> properties are updated
    /// in a thread-safe manner and subscribers are notified of the size change.
    /// </para>
    /// <para>
    /// The method uses volatile writes to ensure visibility across threads and raises the
    /// <see cref="SizeChanged"/> event with the new dimensions.
    /// </para>
    /// </remarks>
    protected void UpdateSize(int width, int height)
    {
        Volatile.Write(ref _width, width);
        Volatile.Write(ref _height, height);

        SizeChanged?.Invoke(width, height);
    }

    /// <summary>
    /// Union of all rectangle areas redrawn on the current frame, to be rendered to the UI adapter.
    /// <para />***** IMPORTANT: DirtyRectangle is ALWAYS in logical Backbuffer ScreenPx. *****
    /// </summary>
    protected internal Rectangle DirtyRectangle { get; private set; }

    private GfxColor _clearColor = GfxColors.Black;
    protected readonly GfxPaint _fillPaint = new()
    {
        IsAntialias = false,
        BlendMode = GfxBlendMode.Src,
        Style = GfxPaintStyle.Fill,
    };

    /// <summary>
    /// Gets or sets the color used to clear the drawing surface.
    /// </summary>
    public GfxColor ClearColor
    {
        get => _clearColor;
        set
        {
            _clearColor = value;
            _fillPaint.Color = value;
        }
    }

    internal void ClearRect(Rectangle rectPx)
    {
        if (rectPx.IsEmpty)
            return;

        _fillPaint.Color = ClearColor;

        // Screen-pixel space
        Canvas.Save();
        Canvas.ResetMatrix();

        // Rect is expected to be in the current canvas coordinate space.
        Canvas.DrawRect(rectPx.ToGfxRect(), _fillPaint);

        // Mark the area as dirty so it gets presented to the UI adapter. GPU surfaces always
        // present the full backbuffer and do not maintain dirty regions.
        if (!IsGpuThreadRendered)
            AddToBackbufferDirtyRectangle(rectPx);

        Canvas.Restore();
    }

    /// <summary>
    /// Draws what a layer shows in a world rectangle, for a frame that is drawn completely.
    /// </summary>
    /// <param name="view">The view that shows the layer.</param>
    /// <param name="layer">The layer.</param>
    /// <param name="worldRect">The world rectangle, in pixels.</param>
    /// <param name="clipRect">The part of the backbuffer to draw on.</param>
    internal virtual void DrawLayer(View view, SceneLayer layer, Rectangle worldRect, Rectangle clipRect)
        => DrawDrawables(view, layer.GetDrawablesInWorldRect(worldRect), clipRect);

    internal void DrawDrawables(View view, IEnumerable<IDrawable> drawables, Rectangle clipRect)
    {
        Canvas.Save();
        Canvas.ClipRect(clipRect.ToGfxRect());

        var tiles = new List<(Tile Tile, WrappedDrawable? Instance)>();

        foreach (var entry in drawables)
        {
            var instance = entry as WrappedDrawable;
            var drawable = instance?.Owner ?? entry;
            using var scope = instance?.Enter(view);
            if (!drawable.Visible)
                continue;

            var destRectScreen = drawable.GetDrawLocationScreen(view);
            var sprite = drawable as Sprite;

            if (sprite is not null)
            {
                destRectScreen = sprite.ApplyJiggleToDestRect(destRectScreen);
            }
            drawable.Draw(this, destRectScreen);

            // GPU surfaces always present the complete backbuffer. Avoid calculating visual
            // bounds just to pass them to dirty-region tracking that the GPU path never consumes.
            if (!IsGpuThreadRendered)
            {
                // A rotated sprite paints outside its destination rectangle, so the presented
                // dirty region has to cover the rotated bounds instead.
                var dirtyRectScreen = sprite is not null
                    ? sprite.GetVisualBoundsScreen(destRectScreen)
                    : destRectScreen;

                AddToBackbufferDirtyRectangle(dirtyRectScreen.ToPixelAlignedRect());
            }

            if (drawable is Tile tile)
                tiles.Add((tile, instance));
        }

        PostDrawTiles(view, tiles);

        Canvas.Restore();
    }

    private protected void PostDrawTiles(View view, List<(Tile Tile, WrappedDrawable? Instance)> tiles)
    {
        foreach (var entry in tiles)
        {
            var tile = entry.Tile;
            using var scope = entry.Instance?.Enter(view);
            var layer = tile.SceneLayer;
            bool drawFog = tile.EnableFog;
            bool drawGrid = layer.ShowGridLines && tile.Visible && tile.IsPositionFixed;
            bool drawCollision = layer.ShowCollisionBoxes && tile.Visible && tile.CollisionsEnabled;

            if (!drawFog && !drawGrid && !drawCollision)
                continue;

            // Orthogonal grid outlines are rectangles. Avoid building two transient point arrays
            // and performing four point-wise world-to-screen transforms for every fixed tile.
            // Rectangle conversion uses the same view transform while preserving the grid cell
            // bounds (includeOverhang: false) used by the polygon path below.
            if (drawGrid
                && !drawFog
                && layer.CoordinateSystemType == CoordinateSystemTypes.Orthogonal)
            {
                var worldRect = layer.CoordinateSystem.GetPixelRangeForTile(tile, includeOverhang: false);
                var screenRect = view.WorldRectToScreenRect(layer, worldRect);
                Canvas.DrawRect(screenRect.ToGfxRect(), GridLinePaint);

                if (drawCollision)
                {
                    var colRectScreenFast = tile.GetCollisionAreaScreen(view).ToGfxRect();
                    Canvas.DrawRect(colRectScreenFast, CollisionBoxPaint);
                }

                continue;
            }

            // Polygon geometry is only needed for fog or non-orthogonal grid outlines.
            if (drawFog || drawGrid)
            {
                // WORLD -> SCREEN conversion
                var worldPts = tile.OutlinePointsWorld;
                var ptsScreen = new GfxPoint[worldPts.Length];

                for (int i = 0; i < worldPts.Length; i++)
                {
                    var p = worldPts[i];
                    var sp = view.WorldPxToScreenPx(
                        layer,
                        new PointF(p.X, p.Y)
                    );

                    ptsScreen[i] = new GfxPoint(sp.X, sp.Y);
                }

                if (drawFog)
                {
                    using var builder = new GfxPathBuilder();
                    builder.AddPoly(ptsScreen, close: true);
                    using var path = builder.Snapshot();
                    Canvas.DrawPath(path, FogPaint);
                }

                if (drawGrid && ptsScreen.Length > 0)
                {
                    // close the polygon
                    var enclosed = new GfxPoint[ptsScreen.Length + 1];
                    Array.Copy(ptsScreen, enclosed, ptsScreen.Length);
                    enclosed[^1] = ptsScreen[0];
                    Canvas.DrawPoints(GfxPointMode.Polygon, enclosed, GridLinePaint);
                }
            }

            if (drawCollision)
            {
                var colRectScreen = tile.GetCollisionAreaScreen(view).ToGfxRect();
                Canvas.DrawRect(colRectScreen, CollisionBoxPaint);
            }
        }
    }

    /// <summary>
    /// ***** IMPORTANT: should ALWAYS be in logical Backbuffer ScreenPx. *****
    /// This is used to signal to the UI adapter what needs to be repainted.
    /// No-op for GPU-rendered backbuffers: the adapter always presents the full surface,
    /// so there is no partial-blit dirty region to track.
    /// </summary>
    protected internal void AddToBackbufferDirtyRectangle(Rectangle area)
    {
        if (IsGpuThreadRendered || area.IsEmpty)
            return;

        area.Inflate(area.Width, area.Height);

        DirtyRectangle = DirtyRectangle.IsEmpty
            ? area
            : Rectangle.Union(DirtyRectangle, area);
    }

    /// <summary>
    /// Clears the dirty rectangle tracking, resetting it to empty.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This method should be called after the backbuffer has been successfully presented to the
    /// UI adapter to reset dirty region tracking for the next frame. The dirty rectangle accumulates
    /// all regions that have been modified during rendering and must be cleared at the start of
    /// each frame or after presentation.
    /// </para>
    /// <para>
    /// Failure to clear the dirty rectangle will result in incorrect dirty region tracking and
    /// potential over-rendering or visual artifacts.
    /// </para>
    /// </remarks>
    protected internal void ClearDirtyRectangle()
    {
        DirtyRectangle = Rectangle.Empty;
    }

    /// <summary>
    /// Converts the current image to a byte array in the specified format and quality.
    /// </summary>
    /// <remarks>This method creates a snapshot of the current image and encodes it into the specified format.
    /// The resulting byte array can be used for saving the image to a file, transmitting it over a network, or other
    /// purposes requiring a binary representation of the image.</remarks>
    /// <param name="format">The format to encode the image in. The default is <see cref="GfxEncodedImageFormat.Png"/>.</param>
    /// <param name="quality">The quality of the encoded image, ranging from 0 (lowest quality) to 100 (highest quality). This parameter is
    /// ignored for formats that do not support quality settings. The default is 100.</param>
    /// <returns>A byte array containing the encoded image data.</returns>
    public virtual byte[] ToByteArray(GfxEncodedImageFormat format = GfxEncodedImageFormat.Png, int quality = 100)
    {
        using var image = Snapshot();
        using var data = image.Encode(format, quality);
        return data.ToArray();
    }

    /// <summary>
    /// Gets a value indicating whether the frames of this backbuffer are drawn by the thread that owns the
    /// graphics context rather than by the engine thread.
    /// </summary>
    /// <remarks>
    /// When <see langword="true"/>, the engine thread records each frame and does not present it. The platform
    /// adapter draws the newest one from its paint callback, via
    /// <see cref="RenderSurfaceHostBase.GpuRenderToCanvas(GfxCanvas)"/>.
    /// </remarks>
    public virtual bool IsGpuThreadRendered => false;

    /// <summary>
    /// Whether a size passed to <see cref="RequestResize"/> has not been applied yet.
    /// </summary>
    internal virtual bool HasPendingResize => false;

    /// <summary>
    /// Tells the engine whether it should render a frame of a GPU-rendered surface now.
    /// </summary>
    /// <param name="now">The current tick of the high-resolution timer.</param>
    internal virtual bool WantsFrame(long now) => true;

    /// <summary>
    /// Forgets the frame that was begun, when the backbuffer can do so.
    /// </summary>
    internal virtual void CancelFrame() { }

    /// <summary>
    /// Draws the newest finished frame, for a backbuffer whose frames are finished on another thread than the
    /// one that draws them.
    /// </summary>
    /// <returns><see langword="true"/> when that frame was not drawn before.</returns>
    internal virtual bool PlayNewestFrame() => false;

    /// <summary>
    /// Gets the size of what <see cref="DrawTo"/> draws. It can differ from <see cref="Width"/> and
    /// <see cref="Height"/> while a change of the resolution has not reached the screen.
    /// </summary>
    internal virtual Size DrawnSize => new(Width, Height);

    /// <summary>
    /// Draws the current contents of this backbuffer at the origin of a canvas.
    /// </summary>
    /// <param name="canvas">The canvas to draw on.</param>
    /// <param name="sampling">How the pixels are sampled when the canvas scales them.</param>
    /// <returns><see langword="false"/> when there is nothing to draw.</returns>
    internal virtual bool DrawTo(GfxCanvas canvas, GfxSamplingOptions sampling)
    {
        using var image = Snapshot();
        canvas.DrawImage(image, 0, 0, sampling);
        return true;
    }

    /// <summary>
    /// Releases all resources used by the <see cref="BackbufferBase"/> instance.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This method disposes of managed resources including paint objects used for fog effects,
    /// grid lines, collision boxes, and fill operations. Derived classes can override this method
    /// to dispose of additional resources but should call the base implementation to ensure
    /// proper cleanup of base class resources.
    /// </para>
    /// <para>
    /// After disposal, the backbuffer should not be used for further rendering operations.
    /// </para>
    /// </remarks>
    public virtual void Dispose()
    {
        _fillPaint.Dispose();
        FogPaint.Dispose();
        GridLinePaint.Dispose();
        CollisionBoxPaint.Dispose();
    }
}