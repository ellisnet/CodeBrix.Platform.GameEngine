using System;
using System.Drawing;
using System.Threading.Tasks;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.GameEngine.Drawing.Direct;
using CodeBrix.GameEngine.Drawing.Direct.DrawLists;
using CodeBrix.GameEngine.Rendering.Backbuffers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests;

/// <summary>
/// Validates <see cref="GpuBackbuffer"/> on a real graphics device. Skipped on a machine without one.
/// </summary>
public class GpuBackbufferOnGpuTests
{
    private const int Size = 32;

    [Fact]
    public void a_frame_is_drawn_on_the_gpu_with_its_shapes_and_raster_images()
    {
        //Arrange
        using var gpu = new TestGpu();
        using var backbuffer = new GpuBackbuffer(Size, Size);
        backbuffer.EnsureInitialized(gpu.Context).Should().BeTrue();
        using var image = SolidImage(GfxColors.Blue);

        //Act
        DrawFrame(backbuffer, GfxColors.Red, image);
        var pixels = gpu.ReadBack(backbuffer);

        //Assert - red all over, with the blue image on the right half.
        backbuffer.IsOnGpu.Should().BeTrue();
        pixels.GetPixel(4, 16).Should().Be(GfxColors.Red);
        pixels.GetPixel(24, 16).Should().Be(GfxColors.Blue);
        gpu.Error.Should().BeNull();
    }

    [Fact]
    public void a_frame_does_not_depend_on_the_one_that_was_drawn_before_it()
    {
        //Arrange
        using var gpu = new TestGpu();
        using var backbuffer = new GpuBackbuffer(Size, Size);
        backbuffer.EnsureInitialized(gpu.Context);
        DrawFrame(backbuffer, GfxColors.Red, null);
        gpu.ReadBack(backbuffer).Dispose();

        //Act - the frame before it may have been dropped, so nothing of it may show.
        backbuffer.BeginFrame();
        using (var paint = new GfxPaint { Color = GfxColors.Lime })
            backbuffer.Canvas.DrawRect(new GfxRect(0, 0, 8, Size), paint);
        backbuffer.EndFrame();
        var pixels = gpu.ReadBack(backbuffer);

        //Assert
        pixels.GetPixel(2, 16).Should().Be(GfxColors.Lime);
        pixels.GetPixel(20, 16).Should().Be(backbuffer.ClearColor);
    }

    [Fact]
    public async Task the_last_frame_can_be_captured_on_another_thread()
    {
        //Arrange
        using var gpu = new TestGpu();
        using var backbuffer = new GpuBackbuffer(Size, Size);
        backbuffer.EnsureInitialized(gpu.Context);
        using var image = SolidImage(GfxColors.Blue);
        DrawFrame(backbuffer, GfxColors.Red, image);

        //Act
        using var captured = await Task.Run(backbuffer.CaptureLastFrame, TestContext.Current.CancellationToken);

        //Assert
        using var pixels = GfxBitmap.FromImage(captured!);
        pixels.GetPixel(4, 16).Should().Be(GfxColors.Red);
        pixels.GetPixel(24, 16).Should().Be(GfxColors.Blue);
        backbuffer.ToByteArray().Length.Should().BeGreaterThan(0);
    }

    [Fact]
    public void a_released_backbuffer_starts_again_on_the_same_context()
    {
        //Arrange
        using var gpu = new TestGpu();
        using var backbuffer = new GpuBackbuffer(Size, Size);
        backbuffer.EnsureInitialized(gpu.Context);
        DrawFrame(backbuffer, GfxColors.Red, null);

        //Act
        backbuffer.ReleaseGpuSurface();
        bool onGpuAfterRelease = backbuffer.IsOnGpu;
        bool initialized = backbuffer.EnsureInitialized(gpu.Context);
        DrawFrame(backbuffer, GfxColors.Blue, null);

        //Assert
        onGpuAfterRelease.Should().BeFalse();
        initialized.Should().BeTrue();
        gpu.ReadBack(backbuffer).GetPixel(16, 16).Should().Be(GfxColors.Blue);
    }

    [Fact]
    public void another_context_gets_the_shown_frame_again_without_a_new_one()
    {
        //Arrange - a lost device: the game may be paused, so no new frame comes.
        using var lost = new TestGpu();
        using var gpu = new TestGpu();
        using var backbuffer = new GpuBackbuffer(Size, Size);
        backbuffer.EnsureInitialized(lost.Context);
        DrawFrame(backbuffer, GfxColors.Red, null);
        lost.ReadBack(backbuffer).Dispose();

        //Act
        backbuffer.ReleaseGpuSurface();
        backbuffer.EnsureInitialized(gpu.Context);
        bool isNew = backbuffer.PlayNewestFrame();

        //Assert
        isNew.Should().BeFalse();
        gpu.ReadBack(backbuffer).GetPixel(16, 16).Should().Be(GfxColors.Red);
        gpu.Error.Should().BeNull();
    }

    [Fact]
    public void a_render_target_is_shown_on_the_gpu_and_survives_a_lost_device()
    {
        //Arrange
        using var lost = new TestGpu();
        using var gpu = new TestGpu();
        using var backbuffer = new GpuBackbuffer(Size, Size);
        using var target = new RenderTarget(Size, Size);
        var list = new DrawList();
        list.Rectangle(Size / 4.0, Size / 2.0, Size / 2.0, Size, GfxColors.Lime);
        target.Draw(list.Publish(), GfxColors.Red);
        backbuffer.EnsureInitialized(lost.Context);
        DrawTarget();
        using var before = lost.ReadBack(backbuffer);

        //Act - the picture is not drawn again, only the frame
        backbuffer.ReleaseGpuSurface();
        backbuffer.EnsureInitialized(gpu.Context);
        DrawTarget();
        using var after = gpu.ReadBack(backbuffer);

        //Assert
        foreach (var pixels in new[] { before, after })
        {
            pixels.GetPixel(4, 16).Should().Be(GfxColors.Lime);
            pixels.GetPixel(24, 16).Should().Be(GfxColors.Red);
        }

        gpu.Error.Should().BeNull();

        void DrawTarget()
        {
            backbuffer.BeginFrame();
            target.DrawTo(backbuffer.Canvas, new GfxRect(0, 0, Size, Size));
            backbuffer.EndFrame();
        }
    }

    [Fact]
    public void the_surface_follows_the_size_of_the_frame_that_is_drawn()
    {
        //Arrange
        using var gpu = new TestGpu();
        using var backbuffer = new GpuBackbuffer(Size, Size);
        backbuffer.EnsureInitialized(gpu.Context);
        DrawFrame(backbuffer, GfxColors.Red, null);
        backbuffer.PlayNewestFrame();

        //Act
        backbuffer.RequestResize(Size * 2, Size);
        var requested = backbuffer.DrawnSize;
        DrawFrame(backbuffer, GfxColors.Lime, null);
        var recorded = backbuffer.DrawnSize;
        backbuffer.PlayNewestFrame();
        var drawn = backbuffer.DrawnSize;

        //Assert - what is on the surface keeps its size until the first frame of the new size is drawn.
        requested.Should().Be(new Size(Size, Size));
        recorded.Should().Be(new Size(Size, Size));
        drawn.Should().Be(new Size(Size * 2, Size));
        gpu.ReadBack(backbuffer).GetPixel(Size + 8, 8).Should().Be(GfxColors.Lime);
    }

    [Fact]
    public void more_images_than_one_page_takes_are_all_drawn()
    {
        //Arrange
        using var gpu = new TestGpu();
        using var backbuffer = new GpuBackbuffer(Size, Size);
        backbuffer.EnsureInitialized(gpu.Context);
        var images = new GfxImage[300];

        for (int i = 0; i < images.Length; i++)
            images[i] = SolidImage(new GfxColor((byte)i, (byte)(i >> 8), 200), 1);

        //Act
        backbuffer.BeginFrame();

        for (int i = 0; i < images.Length; i++)
            backbuffer.Canvas.DrawImage(images[i], i % Size, i / Size, GfxSamplingOptions.Default);

        backbuffer.EndFrame();
        var pixels = gpu.ReadBack(backbuffer);

        //Assert
        for (int i = 0; i < images.Length; i++)
        {
            pixels.GetPixel(i % Size, i / Size).Should().Be(new GfxColor((byte)i, (byte)(i >> 8), 200));
            images[i].Dispose();
        }
    }

    [Fact]
    public void light_between_walls_is_the_same_picture_on_the_gpu_as_on_the_cpu()
    {
        //Arrange - a wall with a gap and a pillar, seen at twice the size
        const int size = 192;
        using var gpu = new TestGpu();
        using var host = new TestRenderSurfaceHost();
        var layer = host.Scene.AddLayer(6, 6, 16, 16);
        string[] map = ["......", "..#...", "......", "##.###", "......", "......"];
        using var light = new DirectRadialLight(System.Drawing.Color.White, host, layer, new PointF(30, 22), 90)
        {
            Blockers = new DirectLightBlockers(layer, tile => map[tile.GridCoordinatesAbs.Y][tile.GridCoordinatesAbs.X] == '#')
        };
        using var darkness = new DirectSceneLayerDarknessOverlay(host, layer, new Rectangle(0, 0, 96, 96));
        darkness.TrackLight(light);

        void DrawScene(BackbufferBase target)
        {
            target.Canvas.Clear(GfxColors.Gray);
            var bounds = light.WorldBounds;
            light.Draw(target, new RectangleF(bounds.X * 2, bounds.Y * 2, bounds.Width * 2, bounds.Height * 2));
            darkness.Draw(target, new RectangleF(0, 0, size, size));
        }

        using var cpu = new BitmapBackbuffer(size, size);
        DrawScene(cpu);
        using var snapshot = cpu.Snapshot();
        using var expected = GfxBitmap.FromImage(snapshot);
        using var backbuffer = new GpuBackbuffer(size, size);
        backbuffer.EnsureInitialized(gpu.Context);

        //Act
        backbuffer.BeginFrame();
        DrawScene(backbuffer);
        backbuffer.EndFrame();
        using var actual = gpu.ReadBack(backbuffer);

        //Assert - only the antialiased edges may differ
        int different = 0;

        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                if (Math.Abs(actual.GetPixel(x, y).Red - expected.GetPixel(x, y).Red) > 6)
                    different++;

        gpu.Error.Should().BeNull();
        different.Should().BeLessThan(size * size / 100);
        actual.GetPixel(60, 80).Red.Should().BeGreaterThan((byte)100);
        actual.GetPixel(150, 150).Red.Should().BeLessThan((byte)60);
    }

    private static void DrawFrame(GpuBackbuffer backbuffer, GfxColor color, GfxImage? rightHalf)
    {
        backbuffer.BeginFrame();
        backbuffer.ClearRect(new Rectangle(0, 0, backbuffer.Width, backbuffer.Height));

        using (var paint = new GfxPaint { Color = color })
            backbuffer.Canvas.DrawRect(new GfxRect(0, 0, backbuffer.Width, backbuffer.Height), paint);

        if (rightHalf is not null)
            backbuffer.Canvas.DrawImage(rightHalf, Size / 2, 0, GfxSamplingOptions.Default);

        backbuffer.EndFrame();
    }

    private static GfxImage SolidImage(GfxColor color, int size = Size)
    {
        using var surface = GfxSurface.Create(new GfxImageInfo(size, size, GfxColorType.Rgba8888, GfxAlphaType.Premul));
        surface.Canvas.Clear(color);
        return surface.Snapshot();
    }
}
