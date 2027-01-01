using System.Drawing;
using CodeBrix.Platform.GameEngine.Rendering;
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

namespace CodeBrix.Platform.GameEngine.Drawing.Direct; //was previously: Gondwana.Drawing.Direct;
/// <summary>
/// A closed shape with straight sides, given by its corners inside the bounds of the drawing.
/// </summary>
public sealed class DirectPolygon : DirectShapeBase<DirectPolygon>
{
    private PointF[] _points;

    /// <summary>
    /// Creates a polygon on a scene layer.
    /// </summary>
    /// <param name="color">The outline color.</param>
    /// <param name="host">The render surface host that draws the shape.</param>
    /// <param name="sceneLayer">The scene layer the drawing belongs to and scrolls with.</param>
    /// <param name="worldBounds">The bounds in world pixels.</param>
    /// <param name="points">At least three points as fractions of the bounds, from 0 to 1 on each axis. They are copied.</param>
    /// <param name="nickname">An optional name of the drawing.</param>
    /// <exception cref="ArgumentException">
    /// Thrown when there are fewer than three points, or when a coordinate is not a number from 0 to 1.
    /// </exception>
    public DirectPolygon(Color color, RenderSurfaceHostBase host, SceneLayer sceneLayer, Rectangle worldBounds, IEnumerable<PointF> points, string? nickname = null)
        : this(color, host, DirectDrawingMode.SceneLayer, sceneLayer, null, worldBounds, CopyPoints(points, 3), nickname)
    {
    }

    /// <summary>
    /// Creates a polygon on a view.
    /// </summary>
    /// <param name="color">The outline color.</param>
    /// <param name="host">The render surface host that draws the shape.</param>
    /// <param name="view">The view the drawing is fixed to.</param>
    /// <param name="screenBounds">The bounds in screen pixels.</param>
    /// <param name="points">At least three points as fractions of the bounds, from 0 to 1 on each axis. They are copied.</param>
    /// <param name="nickname">An optional name of the drawing.</param>
    /// <exception cref="ArgumentException">
    /// Thrown when there are fewer than three points, or when a coordinate is not a number from 0 to 1.
    /// </exception>
    public DirectPolygon(Color color, RenderSurfaceHostBase host, View view, Rectangle screenBounds, IEnumerable<PointF> points, string? nickname = null)
        : this(color, host, DirectDrawingMode.View, null, view, screenBounds, CopyPoints(points, 3), nickname)
    {
    }

    private DirectPolygon(Color color, RenderSurfaceHostBase host, DirectDrawingMode mode,
        SceneLayer? sceneLayer, View? view, Rectangle bounds, PointF[] points, string? nickname)
        : base(color, host, mode, sceneLayer, view, bounds, nickname)
    {
        _points = points;
        ForceRefresh();
    }

    /// <summary>
    /// Replaces all points. Points that are not accepted leave the polygon as it was.
    /// </summary>
    /// <param name="points">At least three points as fractions of the bounds, from 0 to 1 on each axis. They are copied.</param>
    /// <returns>This polygon, for method chaining.</returns>
    /// <exception cref="ArgumentException">
    /// Thrown when there are fewer than three points, or when a coordinate is not a number from 0 to 1.
    /// </exception>
    public DirectPolygon SetPoints(IEnumerable<PointF> points)
    {
        _points = CopyPoints(points, 3);
        ForceRefresh();

        return this;
    }

    /// <summary>
    /// Sets the color of the interior.
    /// </summary>
    /// <param name="color">The fill color, or <see langword="null"/> for no fill.</param>
    /// <returns>This polygon, for method chaining.</returns>
    public DirectPolygon SetFillColor(Color? color) => SetShapeFill(color);

    /// <inheritdoc/>
    protected override void DrawGeometry(GfxCanvas canvas, GfxRect bounds, GfxPaint paint)
    {
        // null only while the constructors run
        if (_points is { } points)
            DrawPointSequence(canvas, bounds, paint, points, closed: true);
    }
}
