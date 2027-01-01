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
/// Any outline given as SVG path data. The path is stretched so that its own bounds fill the bounds of the
/// drawing; give both the same proportions to keep its shape.
/// </summary>
public sealed class DirectPath : DirectShapeBase<DirectPath>
{
    // The path may be replaced or disposed by one thread while another one draws it.
    private readonly object _pathLock = new();
    private GfxPath? _sourcePath;
    private GfxPath? _fittedPath;
    private GfxRect? _fittedBounds;
    private bool _pathDisposed;

    /// <summary>
    /// Creates a path on a scene layer.
    /// </summary>
    /// <param name="color">The outline color.</param>
    /// <param name="host">The render surface host that draws the shape.</param>
    /// <param name="sceneLayer">The scene layer the drawing belongs to and scrolls with.</param>
    /// <param name="worldBounds">The bounds in world pixels.</param>
    /// <param name="pathData">The path in the syntax of the <c>d</c> attribute of an SVG path, in any units.</param>
    /// <param name="nickname">An optional name of the drawing.</param>
    /// <exception cref="ArgumentException">
    /// Thrown when <paramref name="pathData"/> is empty, cannot be read, or has no finite bounds.
    /// </exception>
    public DirectPath(Color color, RenderSurfaceHostBase host, SceneLayer sceneLayer, Rectangle worldBounds, string pathData, string? nickname = null)
        : this(color, host, DirectDrawingMode.SceneLayer, sceneLayer, null, worldBounds, ParsePath(pathData), nickname)
    {
    }

    /// <summary>
    /// Creates a path on a view.
    /// </summary>
    /// <param name="color">The outline color.</param>
    /// <param name="host">The render surface host that draws the shape.</param>
    /// <param name="view">The view the drawing is fixed to.</param>
    /// <param name="screenBounds">The bounds in screen pixels.</param>
    /// <param name="pathData">The path in the syntax of the <c>d</c> attribute of an SVG path, in any units.</param>
    /// <param name="nickname">An optional name of the drawing.</param>
    /// <exception cref="ArgumentException">
    /// Thrown when <paramref name="pathData"/> is empty, cannot be read, or has no finite bounds.
    /// </exception>
    public DirectPath(Color color, RenderSurfaceHostBase host, View view, Rectangle screenBounds, string pathData, string? nickname = null)
        : this(color, host, DirectDrawingMode.View, null, view, screenBounds, ParsePath(pathData), nickname)
    {
    }

    private DirectPath(Color color, RenderSurfaceHostBase host, DirectDrawingMode mode,
        SceneLayer? sceneLayer, View? view, Rectangle bounds, GfxPath path, string? nickname)
        : base(color, host, mode, sceneLayer, view, bounds, nickname)
    {
        lock (_pathLock)
            _sourcePath = path;

        ForceRefresh();
    }

    /// <summary>
    /// Replaces the path. Data that is not accepted leaves the drawing as it was.
    /// </summary>
    /// <param name="pathData">The path in the syntax of the <c>d</c> attribute of an SVG path, in any units.</param>
    /// <returns>This path, for method chaining.</returns>
    /// <exception cref="ArgumentException">
    /// Thrown when <paramref name="pathData"/> is empty, cannot be read, or has no finite bounds.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the drawing has been disposed.</exception>
    public DirectPath SetPathData(string pathData)
    {
        var replacement = ParsePath(pathData);

        lock (_pathLock)
        {
            if (_pathDisposed)
            {
                replacement.Dispose();
                throw new ObjectDisposedException(nameof(DirectPath));
            }

            _sourcePath?.Dispose();
            _sourcePath = replacement;
            _fittedBounds = null;
        }

        ForceRefresh();
        return this;
    }

    /// <summary>
    /// Sets the color of the interior.
    /// </summary>
    /// <param name="color">The fill color, or <see langword="null"/> for no fill.</param>
    /// <returns>This path, for method chaining.</returns>
    public DirectPath SetFillColor(Color? color) => SetShapeFill(color);

    /// <inheritdoc/>
    protected override void DrawGeometry(GfxCanvas canvas, GfxRect bounds, GfxPaint paint)
    {
        lock (_pathLock)
        {
            if (_sourcePath is null)
                return;

            // Fill and outline use the same fitted path, and it is kept until the bounds or the path change.
            if (_fittedPath is null || _fittedBounds != bounds)
            {
                _fittedPath ??= new GfxPath();
                _sourcePath.Transform(FitInto(_sourcePath.Bounds, bounds), _fittedPath);
                _fittedBounds = bounds;
            }

            canvas.DrawPath(_fittedPath, paint);
        }
    }

    // A path without width or height is centered on that axis instead of stretched.
    private static GfxMatrix FitInto(GfxRect source, GfxRect target)
    {
        float scaleX = source.Width > 0f ? target.Width / source.Width : 1f;
        float scaleY = source.Height > 0f ? target.Height / source.Height : 1f;
        float x = (source.Width > 0f ? target.Left : target.MidX) - source.Left * scaleX;
        float y = (source.Height > 0f ? target.Top : target.MidY) - source.Top * scaleY;

        return GfxMatrix.CreateScaleTranslation(scaleX, scaleY, x, y);
    }

    private static GfxPath ParsePath(string pathData)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pathData);

        var path = GfxPath.ParseSvgPathData(pathData);
        if (path is null || path.IsEmpty)
        {
            path?.Dispose();
            throw new ArgumentException("This is not SVG path data, or it draws nothing.", nameof(pathData));
        }

        var bounds = path.Bounds;
        if (!float.IsFinite(bounds.Left) || !float.IsFinite(bounds.Top) ||
            !float.IsFinite(bounds.Width) || !float.IsFinite(bounds.Height))
        {
            path.Dispose();
            throw new ArgumentException("The bounds of the path must be finite.", nameof(pathData));
        }

        return path;
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        // The finalizer leaves the paths to their own finalizers.
        if (!disposing)
            return;

        lock (_pathLock)
        {
            _pathDisposed = true;
            _sourcePath?.Dispose();
            _sourcePath = null;
            _fittedPath?.Dispose();
            _fittedPath = null;
            _fittedBounds = null;
        }
    }
}
