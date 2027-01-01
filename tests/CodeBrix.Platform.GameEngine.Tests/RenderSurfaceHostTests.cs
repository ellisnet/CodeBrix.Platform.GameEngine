using System;
using CodeBrix.Platform.GameEngine.Rendering;
using CodeBrix.Platform.GameEngine.Rendering.Backbuffers;
using CodeBrix.Platform.GameEngine.Scenes;
using SilverAssertions;
using CodeBrix.GraphicsCore.Skia;
using Xunit;


namespace CodeBrix.Platform.GameEngine.Tests;

/// <summary>
/// Covers the one-render-surface-host-per-scene binding rule: a scene is claimed by the host it is
/// bound to, a failed <see cref="RenderSurfaceHost{TBackbuffer}.Bind"/> leaves both hosts on the
/// scenes they already had, and both host disposal and scene disposal release the claim.
/// </summary>
public class RenderSurfaceHostTests
{
    [Fact]
    public void Bind_throws_when_the_scene_belongs_to_another_host_and_changes_neither_host()
    {
        //Arrange
        using var scene = new Scene();
        using var firstAdapter = new FakeRenderSurfaceAdapter();
        using var secondAdapter = new FakeRenderSurfaceAdapter();
        using var firstHost = new RenderSurfaceHost<BitmapBackbuffer>(firstAdapter);
        using var secondHost = new RenderSurfaceHost<BitmapBackbuffer>(secondAdapter);
        firstHost.Bind(scene);

        //Act
        Action bindAgain = () => secondHost.Bind(scene);

        //Assert
        bindAgain.Should().Throw<InvalidOperationException>()
            .WithMessage($"*{scene.ID}*");
        scene.BoundRenderSurfaceHost.Should().BeSameAs(firstHost);
        firstHost.Scene.Should().BeSameAs(scene);
        secondHost.Scene.Should().BeSameAs(Scene.Empty);
    }

    [Fact]
    public void Bind_releases_the_previous_scene_so_another_host_can_claim_it()
    {
        //Arrange
        using var firstScene = new Scene();
        using var secondScene = new Scene();
        using var firstAdapter = new FakeRenderSurfaceAdapter();
        using var secondAdapter = new FakeRenderSurfaceAdapter();
        using var firstHost = new RenderSurfaceHost<BitmapBackbuffer>(firstAdapter);
        using var secondHost = new RenderSurfaceHost<BitmapBackbuffer>(secondAdapter);

        //Act
        firstHost.Bind(firstScene);
        firstHost.Bind(secondScene);
        secondHost.Bind(firstScene);

        //Assert
        firstScene.BoundRenderSurfaceHost.Should().BeSameAs(secondHost);
        secondScene.BoundRenderSurfaceHost.Should().BeSameAs(firstHost);
    }

    [Fact]
    public void Dispose_releases_the_scene_binding()
    {
        //Arrange
        using var scene = new Scene();
        using var adapter = new FakeRenderSurfaceAdapter();
        var host = new RenderSurfaceHost<BitmapBackbuffer>(adapter);
        host.Bind(scene);

        //Act
        host.Dispose();

        //Assert - the scene is free for another host, and the disposed one holds it no longer.
        scene.BoundRenderSurfaceHost.Should().BeNull();
        host.Scene.Should().BeSameAs(Scene.Empty);
    }

    [Fact]
    public void Bind_binding_is_released_when_the_bound_scene_is_disposed()
    {
        //Arrange
        var scene = new Scene();
        using var adapter = new FakeRenderSurfaceAdapter();
        using var host = new RenderSurfaceHost<BitmapBackbuffer>(adapter);
        host.Bind(scene);

        //Act
        scene.Dispose();

        //Assert - this port clears the host's scene to null (rather than Scene.Empty) so the
        //  render path can skip the frame outright; see RenderToBackbuffer's null-scene guard.
        scene.BoundRenderSurfaceHost.Should().BeNull();
        host.Scene.Should().BeNull();
    }

    [Fact]
    public void GpuRenderToCanvas_returns_false_for_a_surface_that_is_not_gpu_rendered()
    {
        //Arrange
        using var adapter = new FakeRenderSurfaceAdapter();
        using var host = new RenderSurfaceHost<BitmapBackbuffer>(adapter);
        using var destination = GfxSurface.Create(new GfxImageInfo(320, 200));

        //Act
        bool rendered = host.GpuRenderToCanvas(destination.Canvas);
        bool drawn = host.GpuDrawCurrentFrameToCanvas(destination.Canvas);
        GfxImage? snapshot = host.GpuSnapshotCurrentFrame();

        //Assert - the CPU path is driven by the engine loop, not by a GPU paint callback.
        rendered.Should().BeFalse();
        drawn.Should().BeFalse();
        snapshot.Should().BeNull();
    }

    [Fact]
    public void GpuRenderToCanvas_rejects_a_null_destination_canvas()
    {
        //Arrange
        using var adapter = new FakeRenderSurfaceAdapter();
        using var host = new RenderSurfaceHost<GpuBackbuffer>(adapter);

        //Act
        Action renderToNothing = () => host.GpuRenderToCanvas(null!);
        Action drawToNothing = () => host.GpuDrawCurrentFrameToCanvas(null!);

        //Assert
        renderToNothing.Should().Throw<ArgumentNullException>();
        drawToNothing.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void GpuRenderToCanvas_draws_the_newest_recorded_frame_and_GpuDrawCurrentFrameToCanvas_the_same_one_again()
    {
        //Arrange - without a graphics context the frames are played onto a CPU surface; the path is the same.
        using var adapter = new FakeRenderSurfaceAdapter();
        using var host = new RenderSurfaceHost<GpuBackbuffer>(adapter);
        using var destination = GfxSurface.Create(new GfxImageInfo(320, 200));
        RecordFrame(host, GfxColors.Lime);
        RecordFrame(host, GfxColors.Red);

        //Act
        bool rendered = host.GpuRenderToCanvas(destination.Canvas);
        var first = ReadPixel(destination, 10, 10);
        RecordFrame(host, GfxColors.Blue);
        bool drawn = host.GpuDrawCurrentFrameToCanvas(destination.Canvas);
        var again = ReadPixel(destination, 10, 10);
        host.GpuRenderToCanvas(destination.Canvas);
        var newest = ReadPixel(destination, 10, 10);

        //Assert
        rendered.Should().BeTrue();
        first.Should().Be(GfxColors.Red);
        drawn.Should().BeTrue();
        again.Should().Be(GfxColors.Red);
        newest.Should().Be(GfxColors.Blue);
    }

    [Fact]
    public void drawing_a_gpu_surface_runs_no_game_code_and_reports_a_missing_frame()
    {
        //Arrange
        using var adapter = new FakeRenderSurfaceAdapter();
        using var host = new RenderSurfaceHost<GpuBackbuffer>(adapter);
        using var destination = GfxSurface.Create(new GfxImageInfo(320, 200));
        int renderCount = 0;
        host.RenderBackbufferBegin += () => renderCount++;

        //Act
        bool rendered = host.GpuRenderToCanvas(destination.Canvas);
        bool drawn = host.GpuDrawCurrentFrameToCanvas(destination.Canvas);
        using var current = host.GpuSnapshotCurrentFrame();
        using var empty = host.GpuRenderAndSnapshot();

        //Assert
        renderCount.Should().Be(0);
        rendered.Should().BeFalse();
        drawn.Should().BeFalse();
        current.Should().BeNull();
        empty!.Width.Should().Be(320);
        empty.Height.Should().Be(200);
    }

    [Fact]
    public void GpuSnapshotCurrentFrame_returns_the_drawn_frame_and_not_a_newer_one()
    {
        //Arrange
        using var adapter = new FakeRenderSurfaceAdapter();
        using var host = new RenderSurfaceHost<GpuBackbuffer>(adapter);
        using var destination = GfxSurface.Create(new GfxImageInfo(320, 200));
        RecordFrame(host, GfxColors.Lime);
        host.GpuRenderToCanvas(destination.Canvas);
        RecordFrame(host, GfxColors.Red);

        //Act
        using GfxImage? snapshot = host.GpuSnapshotCurrentFrame();

        //Assert
        using var pixels = GfxBitmap.FromImage(snapshot!);
        pixels.GetPixel(10, 10).Should().Be(GfxColors.Lime);
    }

    private static void RecordFrame(RenderSurfaceHostBase host, GfxColor color)
    {
        host.Backbuffer.BeginFrame();
        host.Backbuffer.Canvas.Clear(color);
        host.Backbuffer.EndFrame();
    }

    private static GfxColor ReadPixel(GfxSurface surface, int x, int y)
    {
        using var image = surface.Snapshot();
        using var bitmap = GfxBitmap.FromImage(image);
        return bitmap.GetPixel(x, y);
    }

    /// <summary>A render-surface adapter that presents nowhere.</summary>
    private sealed class FakeRenderSurfaceAdapter : RenderSurfaceAdapterBase, IDisposable
    {
        public FakeRenderSurfaceAdapter() : base(320, 200) { }

        public override void Present(GfxImage bufferImage, GfxRectI bufferRect, GfxRect destRect)
        {
        }

        public void Dispose()
        {
        }
    }
}
