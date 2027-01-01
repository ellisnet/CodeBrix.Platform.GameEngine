using System;
using System.Collections.Generic;
using System.Drawing;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.Platform.GameEngine.Drawing.Direct;
using CodeBrix.Platform.GameEngine.Rendering.Backbuffers;
using CodeBrix.Platform.GameEngine.Skia;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Platform.GameEngine.Tests;

/// <summary>
/// Covers how much of a darkness overlay each reveal source fills: only what its circle covers, with the same picture,
/// byte for byte, as when every source fills the whole overlay.
/// </summary>
public class RevealBoundsTests
{
    private const int Width = 240;
    private const int Height = 160;

    // Inside and overlapping, partly outside on each side, larger than everything, and wholly outside.
    private static readonly (float X, float Y, float Radius, float Intensity)[] Sources =
    [
        (60.3f, 50.7f, 40, 1f), (85, 62.25f, 33.5f, 0.6f), (71, 80, 25, 0.35f), (120, 80, 7.4f, 0.9f),
        (-10, 40, 30, 1f), (238.6f, 90, 45, 0.8f), (150, -6, 22, 1f), (100, 163, 50, 0.7f),
        (120, 80, 400, 0.2f), (-90, -90, 50, 1f), (400, 80, 60, 1f), (120, 500, 80, 1f)
    ];

    [Theory]
    [InlineData(1f, 0.2f, 0.62f)]
    [InlineData(0.5f, 0.2f, 0.62f)]
    [InlineData(1.7f, 0f, 0f)]
    [InlineData(3f, 0.2f, 0.62f)]
    [InlineData(1f, 0.5f, 1f)]      // still strong at the edge of the circle
    [InlineData(1.7f, 1f, 1f)]      // full strength up to the edge
    public void Both_overlays_make_the_same_bytes_as_sources_that_fill_everything(float zoom, float inner, float midpoint)
    {
        //Arrange
        using var host = new TestRenderSurfaceHost();
        var layer = host.Scene.AddLayer(10, 7, 32, 32);
        host.ViewManager.AddView(new Rectangle(0, 0, Width, Height), zOrder: 0);
        var view = host.ViewManager.Views[0];
        view.Viewport.SnapZoom(zoom);
        view.Camera.SnapTo(new PointF(7.3f, 4.6f));
        using var viewOverlay = new DirectDarknessOverlay(host, view, layer)
            .SetInnerClearRadiusRatio(inner)
            .SetMidpointRadiusRatio(midpoint);
        using var layerOverlay = new DirectSceneLayerDarknessOverlay(host, layer, new Rectangle(5, 3, 200, 130))
            .SetInnerClearRadiusRatio(inner)
            .SetMidpointRadiusRatio(midpoint);

        foreach (var (x, y, radius, intensity) in Sources)
        {
            viewOverlay.AddRevealSource(new PointF(x, y), radius).Intensity = intensity;
            layerOverlay.AddRevealSource(new PointF(x, y), radius).Intensity = intensity;
        }

        // the whole picture, and a part of it as when only a dirty rectangle is drawn
        foreach (var clip in new[] { new GfxRect(0, 0, Width, Height), new GfxRect(41, 30, 133, 97) })
        {
            foreach (DirectDrawingBase overlay in new DirectDrawingBase[] { viewOverlay, layerOverlay })
            {
                var bounds = overlay.GetDrawLocationScreen(view);
                var projected = new List<(PointF Center, float Radius, float Intensity)>();

                foreach (var (x, y, radius, intensity) in Sources)
                {
                    if (overlay == viewOverlay)
                    {
                        var center = view.WorldPxToScreenPx(layer, new PointF(x, y));
                        projected.Add((center, view.WorldPxToScreenPx(layer, new PointF(x + radius, y)).X - center.X, intensity));
                    }
                    else
                    {
                        float scaleX = bounds.Width / 200, scaleY = bounds.Height / 130;
                        projected.Add((
                            new PointF(bounds.Left + (x - 5) * scaleX, bounds.Top + (y - 3) * scaleY),
                            Math.Max(radius * scaleX, radius * scaleY),
                            intensity));
                    }
                }

                //Act
                using var actual = Draw(clip, target => overlay.Draw(target, bounds));
                using var expected = Draw(clip, target => DrawWithFullSources(target.Canvas, bounds.ToGfxRect(), projected, inner, midpoint));

                //Assert
                actual.GetPixelSpan().SequenceEqual(expected.GetPixelSpan()).Should().BeTrue();
            }
        }
    }

    [Fact]
    public void TryGet_rounds_outwards_and_stays_inside_the_overlay()
    {
        //Arrange
        var overlay = new GfxRect(0.5f, 0, 100, 80);

        //Act
        bool inside = RevealBounds.TryGet(new PointF(50.4f, 40), 10, overlay, out var circle);
        bool partly = RevealBounds.TryGet(new PointF(2, 78), 10, overlay, out var corner);
        bool outside = RevealBounds.TryGet(new PointF(-20, 40), 10, overlay, out _);

        //Assert
        inside.Should().BeTrue();
        circle.Should().Be(new GfxRect(39, 29, 62, 51));
        partly.Should().BeTrue();
        corner.Should().Be(new GfxRect(0.5f, 67, 13, 80));
        outside.Should().BeFalse();
    }

    // The way the overlays drew before: every source fills all of the darkness.
    private static void DrawWithFullSources(
        GfxCanvas canvas,
        GfxRect bounds,
        List<(PointF Center, float Radius, float Intensity)> sources,
        float inner,
        float midpoint)
    {
        canvas.SaveLayer(bounds, null);

        using (var darkness = new GfxPaint { IsAntialias = true, Color = new GfxColor(0, 0, 0, 190) })
            canvas.DrawRect(bounds, darkness);

        foreach (var (center, radius, intensity) in sources)
        {
            byte strong = (byte)Math.Round(255f * intensity), middle = (byte)Math.Round(255f * intensity * 0.45f);
            using var shader = GfxShader.CreateRadialGradient(
                new GfxPoint(center.X, center.Y),
                radius,
                [
                    new GfxColor(255, 255, 255, strong), new GfxColor(255, 255, 255, strong),
                    new GfxColor(255, 255, 255, middle), new GfxColor(255, 255, 255, 0)
                ],
                [0f, inner, midpoint, 1f],
                GfxShaderTileMode.Clamp);
            using var paint = new GfxPaint { IsAntialias = true, BlendMode = GfxBlendMode.DstOut, Shader = shader };
            canvas.DrawRect(bounds, paint);
        }

        canvas.Restore();
    }

    private static GfxBitmap Draw(GfxRect clip, Action<BackbufferBase> draw)
    {
        using var backbuffer = new BitmapBackbuffer(Width, Height);

        // a background with many values, so that a small difference is seen
        for (int x = 0; x < Width; x++)
        {
            using var paint = new GfxPaint { Color = new GfxColor((byte)(x + 15), (byte)(255 - x), (byte)(x * 7)) };
            backbuffer.Canvas.DrawRect(new GfxRect(x, 0, x + 1, Height), paint);
        }

        backbuffer.Canvas.Save();
        backbuffer.Canvas.ClipRect(clip);
        draw(backbuffer);
        backbuffer.Canvas.Restore();
        using var snapshot = backbuffer.Snapshot();
        return GfxBitmap.FromImage(snapshot);
    }
}
