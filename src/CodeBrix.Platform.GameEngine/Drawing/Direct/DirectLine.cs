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
/// A straight line between two points inside the bounds of the drawing, by default from the upper-left
/// corner to the lower-right one.
/// </summary>
public sealed class DirectLine : DirectShapeBase<DirectLine>
{
    private PointF[] _points = [new(0f, 0f), new(1f, 1f)];

    /// <summary>
    /// Creates a line on a scene layer.
    /// </summary>
    /// <param name="color">The outline color.</param>
    /// <param name="host">The render surface host that draws the shape.</param>
    /// <param name="sceneLayer">The scene layer the drawing belongs to and scrolls with.</param>
    /// <param name="worldBounds">The bounds in world pixels.</param>
    /// <param name="nickname">An optional name of the drawing.</param>
    public DirectLine(Color color, RenderSurfaceHostBase host, SceneLayer sceneLayer, Rectangle worldBounds, string? nickname = null)
        : base(color, host, DirectDrawingMode.SceneLayer, sceneLayer, null, worldBounds, nickname)
    {
    }

    /// <summary>
    /// Creates a line on a view.
    /// </summary>
    /// <param name="color">The outline color.</param>
    /// <param name="host">The render surface host that draws the shape.</param>
    /// <param name="view">The view the drawing is fixed to.</param>
    /// <param name="screenBounds">The bounds in screen pixels.</param>
    /// <param name="nickname">An optional name of the drawing.</param>
    public DirectLine(Color color, RenderSurfaceHostBase host, View view, Rectangle screenBounds, string? nickname = null)
        : base(color, host, DirectDrawingMode.View, null, view, screenBounds, nickname)
    {
    }

    /// <summary>
    /// Sets both ends of the line.
    /// </summary>
    /// <param name="start">The start as fractions of the bounds, from 0 to 1 on each axis.</param>
    /// <param name="end">The end as fractions of the bounds, from 0 to 1 on each axis.</param>
    /// <returns>This line, for method chaining.</returns>
    /// <exception cref="ArgumentException">Thrown when a coordinate is not a number from 0 to 1.</exception>
    public DirectLine SetEndpoints(PointF start, PointF end)
    {
        _points = CopyPoints([start, end], 2);
        ForceRefresh();

        return this;
    }

    /// <inheritdoc/>
    protected override void DrawGeometry(GfxCanvas canvas, GfxRect bounds, GfxPaint paint)
    {
        var points = _points;
        canvas.DrawLine(MapPoint(points[0], bounds), MapPoint(points[1], bounds), paint);
    }
}
