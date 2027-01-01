using System;
using System.Drawing;
using CodeBrix.GameEngine.Drawing.Direct;
using CodeBrix.GameEngine.Rendering;
using CodeBrix.GameEngine.Rendering.Backbuffers;
using CodeBrix.GameEngine.Rendering.Views;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.GameEngine.Input.Touch;

/// <summary>
/// Shows <see cref="VirtualControls"/> over the 2D surface of the engine, in a view. It covers the whole view and is
/// painted only when something about the controls changes. Give it a high <see cref="DirectDrawingBase.ZOrder"/> so that
/// it stays above the other drawings.
/// </summary>
/// <remarks>Disposing the drawing does not dispose the controls.</remarks>
public sealed class VirtualControlsDrawing : DirectDrawingBase
{
    private readonly VirtualControls _controls;
    private int _painted;

    /// <summary>Creates the drawing.</summary>
    /// <param name="renderSurfaceHost">The render surface host.</param>
    /// <param name="view">The view.</param>
    /// <param name="controls">The controls.</param>
    /// <param name="nickname">An optional name for diagnostics.</param>
    public VirtualControlsDrawing(RenderSurfaceHostBase renderSurfaceHost, View view, VirtualControls controls, string? nickname = null)
        : base(Checked(renderSurfaceHost, controls), DirectDrawingMode.View, null, view, view?.Viewport.TargetRectPx, null, nickname)
    {
        _controls = controls;
    }

    /// <inheritdoc />
    public override void Update(long tick)
    {
        base.Update(tick);

        GfxRect area = ViewArea;
        int picture = _controls.GetPictureHash(area);
        if (picture == _painted)
            return;

        _painted = picture;
        GfxRect bounds = _controls.GetPaintedBounds(area);
        ScreenBounds = Rectangle.FromLTRB(
            (int)MathF.Floor(bounds.Left), (int)MathF.Floor(bounds.Top), (int)MathF.Ceiling(bounds.Right), (int)MathF.Ceiling(bounds.Bottom));
    }

    /// <inheritdoc />
    protected override void OnDraw(BackbufferBase backbuffer, RectangleF destRectScreen)
    {
        // The base class registers the drawing before the controls are set.
        if (_controls is not null && backbuffer.Canvas is { } canvas)
            _controls.DrawIn(canvas, ViewArea);
    }

    private GfxRect ViewArea
    {
        get
        {
            Rectangle area = View!.Viewport.TargetRectPx;
            return new GfxRect(area.Left, area.Top, area.Right, area.Bottom);
        }
    }

    // Before the base class registers the drawing, so that a rejected call leaves nothing behind.
    private static RenderSurfaceHostBase Checked(RenderSurfaceHostBase renderSurfaceHost, VirtualControls controls)
    {
        ArgumentNullException.ThrowIfNull(controls);
        return renderSurfaceHost;
    }
}
