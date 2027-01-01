using System;
using System.Drawing;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.Platform.GameEngine.Drawing.Direct;
using CodeBrix.Platform.GameEngine.Rendering;
using CodeBrix.Platform.GameEngine.Rendering.Backbuffers;
using CodeBrix.Platform.GameEngine.Scenes;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Platform.GameEngine.Tests; //CodeBrix (not from Gondwana)

/// <summary>
/// A drawing fixed on the screen keeps the bounds it is given, also when it is made before the view has its
/// real size, and is clipped only when it is drawn.
/// </summary>
public class ViewDrawingBoundsTests : IDisposable
{
    private readonly Scene _scene = new();

    /// <summary>Makes this thread the engine thread.</summary>
    public ViewDrawingBoundsTests()
    {
        Engine.Instance.EngineDispatcher.BindToCurrentThread();
        Engine.Instance.EngineDispatcher.Drain();
    }

    /// <summary>Clears the global scene registry.</summary>
    public void Dispose()
    {
        _scene.Dispose();
        Scene.ClearAllScenes();
        GC.SuppressFinalize(this);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_drawing_made_before_the_first_layout_appears_when_the_view_grows(bool gpu)
    {
        if (gpu)
            AssertAppears<GpuBackbuffer>();
        else
            AssertAppears<BitmapBackbuffer>();
    }

    private void AssertAppears<TBackbuffer>() where TBackbuffer : BackbufferBase
    {
        //Arrange - a view of one pixel, as before the first layout.
        _scene.AddLayer(1, 1);
        var adapter = new FakeRenderSurfaceAdapter();
        using var host = new RenderSurfaceHost<TBackbuffer>(adapter);
        host.Bind(_scene, limitCameraToWorldBoundPx: false);
        var view = host.ViewManager.Views[0];
        view.Viewport.TargetRectPx = new Rectangle(0, 0, 1, 1);
        var bounds = new Rectangle(16, 16, 32, 32);
        using var drawing = new DirectRectangle(Color.Red, host, view, bounds).SetFilled(true).SetStrokeWidth(0f);

        //Act
        view.Viewport.TargetRectPx = new Rectangle(0, 0, 32, 32);
        var (insidePart, outsidePart) = Render(host);
        view.Viewport.TargetRectPx = new Rectangle(0, 0, 64, 64);
        var (inside, outside) = Render(host);

        //Assert
        drawing.ScreenBounds.Should().Be(bounds);
        insidePart.Should().Be(GfxColors.Red);
        outsidePart.Should().NotBe(GfxColors.Red, "it lies outside the view");
        inside.Should().Be(GfxColors.Red);
        outside.Should().Be(GfxColors.Red);
    }

    private (GfxColor At20, GfxColor At40) Render<TBackbuffer>(RenderSurfaceHost<TBackbuffer> host)
        where TBackbuffer : BackbufferBase
    {
        _scene.FullRefreshNeeded = true;
        host.RenderToBackbuffer(0);
        host.Backbuffer.EndFrame();
        using var image = host.Backbuffer.Snapshot();
        using var pixels = GfxBitmap.FromImage(image);

        return (pixels.GetPixel(20, 20), pixels.GetPixel(40, 40));
    }

    [Fact]
    public void Constructor_and_setter_keep_bounds_that_reach_outside_the_view()
    {
        //Arrange
        var adapter = new FakeRenderSurfaceAdapter();
        using var host = new RenderSurfaceHost<BitmapBackbuffer>(adapter);
        host.Bind(_scene, limitCameraToWorldBoundPx: false);
        var given = new Rectangle(-10, 20, 30, 80);
        var moved = new Rectangle(50, 50, 40, 40);

        //Act
        using var text = new TextBlock(host, host.ViewManager.Views[0], given);
        var first = text.ScreenBounds;
        text.ScreenBounds = moved;

        //Assert
        first.Should().Be(given);
        text.ScreenBounds.Should().Be(moved);
    }

    private sealed class FakeRenderSurfaceAdapter() : RenderSurfaceAdapterBase(64, 64)
    {
        public override void Present(GfxImage bufferImage, GfxRectI bufferRect, GfxRect destRect)
        {
        }
    }
}
