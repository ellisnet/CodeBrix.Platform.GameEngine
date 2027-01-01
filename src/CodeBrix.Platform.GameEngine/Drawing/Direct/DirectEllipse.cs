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
/// An ellipse that fills the bounds of the drawing; bounds with equal sides give a circle.
/// </summary>
public sealed class DirectEllipse : DirectShapeBase<DirectEllipse>
{
    /// <summary>
    /// Creates an ellipse on a scene layer.
    /// </summary>
    /// <param name="color">The outline color.</param>
    /// <param name="host">The render surface host that draws the shape.</param>
    /// <param name="sceneLayer">The scene layer the drawing belongs to and scrolls with.</param>
    /// <param name="worldBounds">The bounds in world pixels.</param>
    /// <param name="nickname">An optional name of the drawing.</param>
    public DirectEllipse(Color color, RenderSurfaceHostBase host, SceneLayer sceneLayer, Rectangle worldBounds, string? nickname = null)
        : base(color, host, DirectDrawingMode.SceneLayer, sceneLayer, null, worldBounds, nickname)
    {
    }

    /// <summary>
    /// Creates an ellipse on a view.
    /// </summary>
    /// <param name="color">The outline color.</param>
    /// <param name="host">The render surface host that draws the shape.</param>
    /// <param name="view">The view the drawing is fixed to.</param>
    /// <param name="screenBounds">The bounds in screen pixels.</param>
    /// <param name="nickname">An optional name of the drawing.</param>
    public DirectEllipse(Color color, RenderSurfaceHostBase host, View view, Rectangle screenBounds, string? nickname = null)
        : base(color, host, DirectDrawingMode.View, null, view, screenBounds, nickname)
    {
    }

    /// <summary>
    /// Sets the color of the interior.
    /// </summary>
    /// <param name="color">The fill color, or <see langword="null"/> for no fill.</param>
    /// <returns>This ellipse, for method chaining.</returns>
    public DirectEllipse SetFillColor(Color? color) => SetShapeFill(color);

    /// <inheritdoc/>
    protected override void DrawGeometry(GfxCanvas canvas, GfxRect bounds, GfxPaint paint) =>
        canvas.DrawOval(bounds, paint);
}
