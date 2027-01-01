using System.Drawing;
using CodeBrix.Platform.GameEngine.Rendering;
using CodeBrix.Platform.GameEngine.Rendering.Backbuffers;
using CodeBrix.Platform.GameEngine.Rendering.Views;
using CodeBrix.Platform.GameEngine.Scenes;
using CodeBrix.Platform.GameEngine.Skia;
using CodeBrix.GraphicsCore.Skia;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.Platform.GameEngine.Drawing.Direct; //was previously: Gondwana.Drawing.Direct;
/// <summary>
/// Base class of the geometric direct drawings: an outline of one color and width, an optional fill, and
/// a geometry that is fitted into the bounds of the drawing.
/// </summary>
/// <typeparam name="TShape">The concrete shape, returned by the fluent setters.</typeparam>
/// <remarks>
/// The outline lies inside the bounds: the geometry is made smaller by half the outline width on every
/// side. The width is given in screen pixels and does not grow with the zoom of the view. It is limited
/// to the smaller side of the bounds, so the bounds of a level line must be at least as high as the line
/// is wide.
/// </remarks>
public abstract class DirectShapeBase<TShape> : DirectDrawingMovableBase
    where TShape : DirectShapeBase<TShape>
{
    // Replaced as a whole, so that a frame drawn on another thread sees one consistent style.
    private ShapeStyle _style;

    /// <summary>
    /// Initializes the common part of a shape with an outline of one pixel and no fill.
    /// </summary>
    /// <param name="color">The outline color.</param>
    /// <param name="host">The render surface host that draws the shape.</param>
    /// <param name="mode">Whether the shape belongs to a scene layer or to a view.</param>
    /// <param name="sceneLayer">The scene layer in <see cref="DirectDrawingMode.SceneLayer"/> mode.</param>
    /// <param name="view">The view in <see cref="DirectDrawingMode.View"/> mode.</param>
    /// <param name="bounds">The bounds in world pixels or screen pixels, depending on the mode.</param>
    /// <param name="nickname">An optional name of the drawing.</param>
    protected DirectShapeBase(
        Color color,
        RenderSurfaceHostBase host,
        DirectDrawingMode mode,
        SceneLayer? sceneLayer,
        View? view,
        Rectangle bounds,
        string? nickname)
        : base(host, mode, sceneLayer, view,
            mode == DirectDrawingMode.View ? bounds : null,
            mode == DirectDrawingMode.SceneLayer ? bounds : null,
            nickname)
    {
        _style = new ShapeStyle(color, null, 1f);
        ForceRefresh();
    }

    /// <summary>Gets the outline color.</summary>
    public Color StrokeColor => _style.Color;

    /// <summary>Gets the fill color, or <see langword="null"/> when the shape is not filled.</summary>
    public Color? FillColor => _style.FillColor;

    /// <summary>Gets the outline width in screen pixels.</summary>
    public float StrokeWidth => _style.StrokeWidth;

    /// <summary>
    /// Sets the outline color.
    /// </summary>
    /// <param name="color">The new color; its alpha is used.</param>
    /// <returns>This shape, for method chaining.</returns>
    public TShape SetColor(Color color) => SetStyle(_style with { Color = color });

    /// <summary>
    /// Sets the outline width.
    /// </summary>
    /// <param name="width">The width in screen pixels; zero draws no outline.</param>
    /// <returns>This shape, for method chaining.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when <paramref name="width"/> is negative or not finite.
    /// </exception>
    public TShape SetStrokeWidth(float width)
    {
        if (!float.IsFinite(width) || width < 0f)
            throw new ArgumentOutOfRangeException(nameof(width), width, "The outline width must be finite and not negative.");

        return SetStyle(_style with { StrokeWidth = width });
    }

    /// <summary>
    /// Sets or clears the fill. Shapes with an interior offer this as their own <c>SetFillColor</c>.
    /// </summary>
    /// <param name="color">The fill color, or <see langword="null"/> for no fill.</param>
    /// <returns>This shape, for method chaining.</returns>
    protected TShape SetShapeFill(Color? color) => SetStyle(_style with { FillColor = color });

    private TShape SetStyle(ShapeStyle style)
    {
        _style = style;
        ForceRefresh();

        return (TShape)this;
    }

    /// <inheritdoc/>
    protected sealed override void OnDraw(BackbufferBase backbuffer, RectangleF destRectScreen)
    {
        // The base class registers the drawing before the style is set.
        if (_style is not { } style || destRectScreen.Width <= 0f || destRectScreen.Height <= 0f)
            return;

        // Every painted pixel stays inside the bounds, because only these are refreshed.
        float strokeWidth = Math.Min(style.StrokeWidth, Math.Min(destRectScreen.Width, destRectScreen.Height));
        var bounds = destRectScreen.ToGfxRect();
        var geometryBounds = bounds;
        geometryBounds.Inflate(-strokeWidth / 2f, -strokeWidth / 2f);

        var canvas = backbuffer.Canvas;
        canvas.Save();
        try
        {
            canvas.ClipRect(bounds);

            if (style.FillColor is { } fill)
            {
                using var paint = new GfxPaint { Color = fill.ToGfxColor(), IsAntialias = true, Style = GfxPaintStyle.Fill };
                DrawGeometry(canvas, geometryBounds, paint);
            }

            if (strokeWidth > 0f)
            {
                using var paint = new GfxPaint
                {
                    Color = style.Color.ToGfxColor(),
                    IsAntialias = true,
                    Style = GfxPaintStyle.Stroke,
                    StrokeWidth = strokeWidth,
                    StrokeJoin = GfxStrokeJoin.Round,
                    StrokeCap = GfxStrokeCap.Round
                };
                DrawGeometry(canvas, geometryBounds, paint);
            }
        }
        finally
        {
            canvas.Restore();
        }
    }

    /// <summary>
    /// Draws the geometry with one paint. Called once for the fill and once for the outline.
    /// </summary>
    /// <param name="canvas">The canvas to draw on.</param>
    /// <param name="bounds">The part of the drawing's bounds the geometry must fill, in canvas pixels.</param>
    /// <param name="paint">The paint of the fill or of the outline.</param>
    protected abstract void DrawGeometry(GfxCanvas canvas, GfxRect bounds, GfxPaint paint);

    /// <summary>
    /// Copies the points of a shape and checks them.
    /// </summary>
    /// <param name="points">Points as fractions of the bounds, from 0 to 1 on each axis.</param>
    /// <param name="minimumCount">The number of points the shape needs at least.</param>
    /// <returns>A copy of the points.</returns>
    /// <exception cref="ArgumentException">
    /// Thrown when there are too few points, or when a coordinate is not a number from 0 to 1.
    /// </exception>
    protected static PointF[] CopyPoints(IEnumerable<PointF> points, int minimumCount)
    {
        ArgumentNullException.ThrowIfNull(points);

        PointF[] copy = [.. points];
        if (copy.Length < minimumCount)
            throw new ArgumentException($"At least {minimumCount} points are needed.", nameof(points));

        if (!copy.All(p => p.X is >= 0f and <= 1f && p.Y is >= 0f and <= 1f))
            throw new ArgumentException("Points are fractions of the bounds and must be from 0 to 1.", nameof(points));

        return copy;
    }

    /// <summary>
    /// Converts a point given as fractions of the bounds to canvas pixels.
    /// </summary>
    /// <param name="point">The point, from 0 to 1 on each axis.</param>
    /// <param name="bounds">The bounds given to <see cref="DrawGeometry"/>.</param>
    protected static GfxPoint MapPoint(PointF point, GfxRect bounds) =>
        new(bounds.Left + point.X * bounds.Width, bounds.Top + point.Y * bounds.Height);

    /// <summary>
    /// Draws connected lines through a list of points.
    /// </summary>
    /// <param name="canvas">The canvas to draw on.</param>
    /// <param name="bounds">The bounds given to <see cref="DrawGeometry"/>.</param>
    /// <param name="paint">The paint to use.</param>
    /// <param name="points">Points as fractions of the bounds.</param>
    /// <param name="closed">Whether the last point is joined to the first one.</param>
    protected static void DrawPointSequence(GfxCanvas canvas, GfxRect bounds, GfxPaint paint, PointF[] points, bool closed)
    {
        using var builder = new GfxPathBuilder();
        builder.AddPoly(Array.ConvertAll(points, p => MapPoint(p, bounds)), closed);
        using var path = builder.Detach();
        canvas.DrawPath(path, paint);
    }

    private sealed record ShapeStyle(Color Color, Color? FillColor, float StrokeWidth);
}
