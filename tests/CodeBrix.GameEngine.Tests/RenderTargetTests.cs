using System;
using System.Collections.Generic;
using System.Drawing;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.GameEngine.Drawing.Direct.DrawLists;
using CodeBrix.GameEngine.Drawing.Tilesheets;
using CodeBrix.GameEngine.Rendering;
using CodeBrix.GameEngine.Rendering.Backbuffers;
using CodeBrix.GameEngine.Scenes;
using CodeBrix.GameEngine.Timers;
using CodeBrix.GraphicsCore.Skia;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests;

/// <summary>
/// Covers <see cref="RenderTarget"/>: drawing into one from a list and directly, what each image of it shows, nesting, sizes,
/// copies, disposal at every moment, and reading it on one thread while another draws into it.
/// </summary>
public class RenderTargetTests : IDisposable
{
    private const int Size = 64;

    private readonly FakeRenderSurfaceAdapter _adapter = new();
    private readonly RenderSurfaceHost<BitmapBackbuffer> _host;
    private readonly Scene _scene = new();
    private readonly List<IDisposable> _created = new();
    private long _tick = HighResTimer.GetCurrentTick();

    /// <summary>Builds a host with one full view, and makes this thread the engine thread.</summary>
    public RenderTargetTests()
    {
        Engine.Instance.EngineDispatcher.BindToCurrentThread();
        Engine.Instance.EngineDispatcher.Drain();
        _host = new RenderSurfaceHost<BitmapBackbuffer>(_adapter);
        _host.ViewManager.ConfigureSingleFullView();
    }

    /// <summary>Disposes what the tests made and releases the engine-thread identity.</summary>
    public void Dispose()
    {
        for (var i = _created.Count - 1; i >= 0; i--)
            _created[i].Dispose();

        _scene.Dispose();
        Scene.ClearAllScenes();
        _host.Dispose();
        _adapter.Dispose();

        var releaser = new Thread(() => Engine.Instance.EngineDispatcher.BindToCurrentThread());
        releaser.Start();
        releaser.Join();

        GC.SuppressFinalize(this);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void a_list_shows_what_it_drew_into_a_target_on_both_tiers(bool gpuTier)
    {
        //Arrange - 16 x 16, its right half red, shown four times as large
        var target = Track(new RenderTarget(16, 16));
        var list = new DrawList();
        var drawing = NewDrawing(list);
        list.BeginTarget(target, GfxColors.Blue);
        list.Rectangle(12, 8, 8, 16, GfxColors.Red);
        list.EndTarget();
        list.ImageTarget(target, 32, 32, 64, 64);
        list.Publish();

        //Act
        Update(drawing);
        using BackbufferBase backbuffer = gpuTier ? new GpuBackbuffer(Size, Size) : new BitmapBackbuffer(Size, Size);
        using var pixels = Render(drawing, backbuffer);

        //Assert
        pixels.GetPixel(10, 32).Should().Be(GfxColors.Blue);
        pixels.GetPixel(50, 32).Should().Be(GfxColors.Red);
    }

    [Fact]
    public void each_image_shows_what_was_drawn_before_it_in_the_list()
    {
        //Arrange - one target used twice, as a scratch picture
        var target = Track(new RenderTarget(8, 8));
        var list = new DrawList();
        var drawing = NewDrawing(list);
        Update(drawing);

        //Act
        for (var frame = 0; frame < 3; frame++)
        {
            list.Clear();
            list.ImageTarget(target, 8, 8, 8, 8);
            Fill(list, target, GfxColors.Red);
            list.ImageTarget(target, 24, 8, 8, 8);
            Fill(list, target, GfxColors.Lime);
            list.ImageTarget(target, 40, 8, 8, 8);
            list.Publish();
            Update(drawing);
            if (frame == 0)
            {
                using var first = Render(drawing);
                first.GetPixel(8, 8).Should().Be(GfxColors.Black);
            }
        }

        using var pixels = Render(drawing);

        //Assert - the first image shows what the list before left there
        pixels.GetPixel(8, 8).Should().Be(GfxColors.Lime);
        pixels.GetPixel(24, 8).Should().Be(GfxColors.Red);
        pixels.GetPixel(40, 8).Should().Be(GfxColors.Lime);
    }

    [Fact]
    public void three_lists_can_use_one_target_as_a_scratch_picture()
    {
        //Arrange
        var target = Track(new RenderTarget(8, 8));
        GfxColor[] colors = [GfxColors.Red, GfxColors.Lime, GfxColors.Blue];
        var lists = new[] { new DrawList(), new DrawList(), new DrawList() };
        var drawings = Array.ConvertAll(lists, NewDrawing);

        //Act
        for (var frame = 0; frame < 4; frame++)
        {
            for (var i = 0; i < lists.Length; i++)
            {
                lists[i].Clear();
                Fill(lists[i], target, colors[i]);
                lists[i].ImageTarget(target, 32, 32, 8, 8);
                lists[i].Publish();
            }

            foreach (var drawing in drawings)
                Update(drawing);
        }

        //Assert
        for (var i = 0; i < drawings.Length; i++)
        {
            using var pixels = Render(drawings[i]);
            pixels.GetPixel(32, 32).Should().Be(colors[i]);
        }
    }

    [Fact]
    public void a_target_is_drawn_into_once_per_published_list_and_keeps_its_picture()
    {
        //Arrange - every list adds 10 to what is there
        var target = Track(new RenderTarget(8, 8));
        target.Draw(DrawListSnapshot.Empty, GfxColors.Black);
        var list = new DrawList();
        var first = NewDrawing(list);
        var second = NewDrawing(list);
        list.BeginTarget(target, clear: null);
        list.SetBlend(DrawBlendMode.Additive);
        list.Rectangle(4, 4, 8, 8, new GfxColor(10, 10, 10));
        list.EndTarget();

        //Act
        for (var i = 0; i < 3; i++)
        {
            list.Publish();
            for (var frame = 0; frame < 4; frame++)
            {
                Update(first);
                Update(second);
                Render(first).Dispose();
                Render(second).Dispose();
            }
        }

        //Assert
        using var pixels = target.ToBitmap();
        pixels.GetPixel(4, 4).Should().Be(new GfxColor(30, 30, 30));
    }

    [Fact]
    public void targets_nest_and_give_back_the_transform_clip_and_blend_mode()
    {
        //Arrange
        var outer = Track(new RenderTarget(Size, Size));
        var inner = Track(new RenderTarget(8, 8));
        var list = new DrawList();
        list.BeginTarget(outer, GfxColors.Black);
        list.PushTransform(Matrix3x2.CreateTranslation(20, 0));
        list.PushClip(new GfxRect(0, 0, 10, 64));
        list.SetBlend(DrawBlendMode.Additive);
        list.BeginTarget(inner, GfxColors.Blue);
        list.Rectangle(2, 4, 4, 8, GfxColors.Red);
        list.EndTarget();
        list.Rectangle(0, 10, 64, 10, GfxColors.Red);
        list.ImageTarget(inner, 5, 40, 8, 8);
        list.Rectangle(0, 10, 64, 10, GfxColors.Lime);
        list.EndTarget();
        var drawing = NewDrawing(list);
        list.Publish();

        //Act
        Update(drawing);

        //Assert
        using var pixels = outer.ToBitmap();
        pixels.GetPixel(25, 10).Should().Be(GfxColors.Yellow);
        pixels.GetPixel(15, 10).Should().Be(GfxColors.Black);
        pixels.GetPixel(35, 10).Should().Be(GfxColors.Black);
        pixels.GetPixel(22, 40).Should().Be(GfxColors.Red);
        pixels.GetPixel(27, 40).Should().Be(GfxColors.Blue);
    }

    [Fact]
    public void an_inner_target_can_show_what_the_outer_one_holds_so_far()
    {
        //Arrange
        var outer = Track(new RenderTarget(8, 8));
        var inner = Track(new RenderTarget(8, 8));
        var list = new DrawList();
        list.BeginTarget(outer, GfxColors.Red);
        list.BeginTarget(inner, GfxColors.Black);
        list.ImageTarget(outer, 4, 4, 8, 8);
        list.EndTarget();
        list.Rectangle(4, 4, 8, 8, GfxColors.Lime);
        list.EndTarget();

        //Act
        DrawTargetsOf(list);

        //Assert
        using var innerPixels = inner.ToBitmap();
        using var outerPixels = outer.ToBitmap();
        innerPixels.GetPixel(4, 4).Should().Be(GfxColors.Red);
        outerPixels.GetPixel(4, 4).Should().Be(GfxColors.Lime);
    }

    [Fact]
    public void a_target_is_never_drawn_into_itself()
    {
        //Arrange
        var target = Track(new RenderTarget(8, 8));
        target.Draw(DrawListSnapshot.Empty, GfxColors.Red);
        var list = new DrawList();
        list.BeginTarget(target, GfxColors.Blue);
        list.ImageTarget(target, 4, 4, 8, 8);
        list.BeginTarget(target, GfxColors.White);
        list.Rectangle(4, 4, 8, 8, GfxColors.White);
        list.EndTarget();
        list.Rectangle(1, 1, 2, 2, GfxColors.Lime);

        //Act
        DrawTargetsOf(list);

        //Assert - and the list may end inside a target
        using var pixels = target.ToBitmap();
        pixels.GetPixel(4, 4).Should().Be(GfxColors.Blue);
        pixels.GetPixel(0, 0).Should().Be(GfxColors.Lime);
    }

    [Fact]
    public void a_target_that_is_half_transparent_is_added_and_multiplied_by_what_it_covers()
    {
        //Arrange - its left half is transparent
        var target = Track(new RenderTarget(16, 16));
        var half = new DrawList();
        half.Rectangle(12, 8, 8, 16, new GfxColor(128, 128, 128));
        target.Draw(half.Publish(), GfxColors.Transparent);
        var list = new DrawList();
        list.Rectangle(32, 32, 64, 64, new GfxColor(100, 100, 100));
        list.SetBlend(DrawBlendMode.Multiply);
        list.ImageTarget(target, 8, 8, 16, 16, alpha: 0.5);
        list.SetBlend(DrawBlendMode.Additive);
        list.ImageTarget(target, 8, 40, 16, 16);

        //Act
        using var pixels = RenderOnce(list);

        //Assert
        pixels.GetPixel(4, 8).Should().Be(new GfxColor(100, 100, 100));
        ((int)pixels.GetPixel(12, 8).Red).Should().BeInRange(49, 51);
        pixels.GetPixel(4, 40).Should().Be(new GfxColor(100, 100, 100));
        pixels.GetPixel(12, 40).Should().Be(new GfxColor(228, 228, 228));
    }

    [Fact]
    public void a_list_that_only_shows_a_target_is_painted_again_when_its_picture_changes()
    {
        //Arrange
        var target = Track(new RenderTarget(8, 8));
        var layer = _scene.AddPixelLayer(Size, Size);
        var list = new DrawList();
        var drawing = Track(new DrawListDrawing(_host, layer, new Rectangle(0, 0, Size, Size), list));
        list.ImageTarget(target, 32, 32, 8, 8);
        list.Publish();
        Update(drawing);
        layer.RefreshQueue.ClearRefreshQueue();

        //Act
        Update(drawing);
        var dirtyBefore = layer.RefreshQueue.IsDirty;
        target.Draw(DrawListSnapshot.Empty, GfxColors.Red);
        Update(drawing);
        var dirtyAfter = layer.RefreshQueue.IsDirty;

        //Assert
        dirtyBefore.Should().BeFalse();
        dirtyAfter.Should().BeTrue();
        using var pixels = Render(drawing);
        pixels.GetPixel(32, 32).Should().Be(GfxColors.Red);
    }

    [Fact]
    public void a_disposed_target_draws_nothing_and_takes_nothing()
    {
        //Arrange
        var target = new RenderTarget(8, 8);
        var list = new DrawList();
        var drawing = NewDrawing(list);
        Fill(list, target, GfxColors.Red);
        list.ImageTarget(target, 32, 32, 8, 8);
        list.Rectangle(8, 8, 8, 8, GfxColors.Lime);
        list.Publish();
        Update(drawing);

        //Act
        target.Dispose();
        target.Dispose();
        using var afterwards = Render(drawing);
        list.Publish();
        Update(drawing);
        using var published = Render(drawing);

        //Assert
        foreach (var pixels in new[] { afterwards, published })
        {
            pixels.GetPixel(32, 32).Should().Be(GfxColors.Black);
            pixels.GetPixel(8, 8).Should().Be(GfxColors.Lime);
        }

        target.PictureCount.Should().Be(0);
        target.Invoking(t => t.ToBitmap()).Should().Throw<ObjectDisposedException>();
        target.Invoking(t => t.Draw(DrawListSnapshot.Empty, null)).Should().Throw<ObjectDisposedException>();
    }

    [Fact]
    public void a_disposed_drawing_that_is_still_updated_leaves_the_list_to_others()
    {
        //Arrange
        var target = Track(new RenderTarget(8, 8));
        var list = new DrawList();
        var disposed = NewDrawing(list);
        var other = NewDrawing(list);
        Fill(list, target, GfxColors.Red);
        list.Publish();

        //Act
        disposed.Dispose();
        Update(disposed);
        Render(disposed).Dispose();
        Update(other);

        //Assert
        using var pixels = target.ToBitmap();
        pixels.GetPixel(4, 4).Should().Be(GfxColors.Red);
    }

    [Fact]
    public void a_recorded_gpu_frame_outlives_its_target()
    {
        //Arrange
        var target = new RenderTarget(8, 8);
        target.Draw(DrawListSnapshot.Empty, GfxColors.Red);
        var list = new DrawList();
        list.ImageTarget(target, 32, 32, 8, 8);
        list.Publish();
        var drawing = NewDrawing(list);
        Update(drawing);
        using var gpu = new GpuBackbuffer(Size, Size);
        drawing.Draw(gpu, new RectangleF(0, 0, Size, Size));
        gpu.EndFrame();

        //Act
        target.Dispose();
        using var snapshot = gpu.Snapshot();

        //Assert
        using var pixels = GfxBitmap.FromImage(snapshot);
        pixels.GetPixel(32, 32).Should().Be(GfxColors.Red);
    }

    [Fact]
    public void a_resized_target_is_transparent_until_it_is_drawn_into()
    {
        //Arrange
        var target = Track(new RenderTarget(8, 8));
        target.Draw(DrawListSnapshot.Empty, GfxColors.Red);

        //Act
        target.Resize(8, 8);
        using var same = target.ToBitmap();
        target.Resize(20, 10);
        using var resized = target.ToBitmap();
        target.Draw(DrawListSnapshot.Empty, GfxColors.Lime);
        using var drawn = target.ToBitmap();

        //Assert
        same.GetPixel(4, 4).Should().Be(GfxColors.Red);
        (resized.Width, resized.Height).Should().Be((20, 10));
        resized.GetPixel(4, 4).Alpha.Should().Be((byte)0);
        drawn.GetPixel(19, 9).Should().Be(GfxColors.Lime);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, -1)]
    [InlineData(RenderTarget.MaxDimension + 1, 1)]
    public void sizes_out_of_range_are_rejected(int width, int height)
    {
        //Arrange
        Action act = () => _ = new RenderTarget(width, height);

        //Act + Assert
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void a_copy_does_not_change_and_can_become_a_tilesheet()
    {
        //Arrange
        var target = Track(new RenderTarget(8, 8));
        target.Draw(DrawListSnapshot.Empty, GfxColors.Red);

        //Act
        using var image = target.ToImage();
        using var sheet = TilesheetRegistry.Instance.LoadFromBitmap("render-target-tests", target.ToBitmap());
        target.Draw(DrawListSnapshot.Empty, GfxColors.Blue);
        target.Dispose();

        //Assert
        using var pixels = GfxBitmap.FromImage(image);
        pixels.GetPixel(4, 4).Should().Be(GfxColors.Red);
        sheet.GfxBitmap.GetPixel(4, 4).Should().Be(GfxColors.Red);
    }

    [Fact]
    public void drawing_into_targets_every_frame_keeps_few_pictures()
    {
        //Arrange
        var target = Track(new RenderTarget(8, 8));
        var list = new DrawList();
        var drawing = NewDrawing(list);

        //Act
        for (var frame = 0; frame < 100; frame++)
        {
            list.Clear();
            Fill(list, target, GfxColors.Red);
            list.ImageTarget(target, 32, 32, 8, 8);
            list.Publish();
            Update(drawing);
            Render(drawing).Dispose();
        }

        //Assert
        target.PictureCount.Should().BeLessThanOrEqualTo(2);
    }

    [Fact]
    public async Task one_thread_shows_whole_pictures_while_another_draws_and_disposes()
    {
        //Arrange - every picture has one color everywhere
        var cancellation = TestContext.Current.CancellationToken;
        var target = new RenderTarget(32, 32);
        var torn = 0;
        var shown = 0;
        using var stop = new CancellationTokenSource();
        var reader = Task.Run(() =>
        {
            using var bitmap = new GfxBitmap(32, 32);
            using var canvas = new GfxCanvas(bitmap);
            while (!stop.IsCancellationRequested)
            {
                canvas.Clear(GfxColors.Transparent);
                target.DrawTo(canvas, new GfxRect(0, 0, 32, 32));
                shown++;
                if (bitmap.GetPixel(0, 0) != bitmap.GetPixel(31, 31))
                    torn++;
            }
        }, cancellation);

        //Act
        var list = new DrawList();
        for (var i = 0; i < 1000; i++)
        {
            list.Clear();
            for (var y = 0; y < 32; y += 4)
                list.Rectangle(16, y + 2, 32, 4, new GfxColor((byte)i, 0, 255));
            target.Draw(list.Publish(), GfxColors.Transparent);
        }

        target.Dispose();
        stop.Cancel();
        await reader;

        //Assert
        shown.Should().BeGreaterThan(0);
        torn.Should().Be(0);
    }

    private static void Fill(DrawList list, RenderTarget target, GfxColor color)
    {
        list.BeginTarget(target, GfxColors.Transparent);
        list.Rectangle(target.Width / 2.0, target.Height / 2.0, target.Width, target.Height, color);
        list.EndTarget();
    }

    private T Track<T>(T disposable) where T : IDisposable
    {
        _created.Add(disposable);
        return disposable;
    }

    private DrawListDrawing NewDrawing(DrawList list) =>
        Track(new DrawListDrawing(_host, _host.ViewManager.Views[0], new Rectangle(0, 0, Size, Size), list));

    private void Update(DrawListDrawing drawing)
    {
        _tick += HighResTimer.TicksPerSecond / 60;
        drawing.Update(_tick);
    }

    private void DrawTargetsOf(DrawList list)
    {
        list.Publish();
        Update(NewDrawing(list));
    }

    private GfxBitmap RenderOnce(DrawList list)
    {
        list.Publish();
        var drawing = NewDrawing(list);
        Update(drawing);
        return Render(drawing);
    }

    private static GfxBitmap Render(DrawListDrawing drawing)
    {
        using var backbuffer = new BitmapBackbuffer(Size, Size);
        return Render(drawing, backbuffer);
    }

    private static GfxBitmap Render(DrawListDrawing drawing, BackbufferBase backbuffer)
    {
        backbuffer.Canvas.Clear(GfxColors.Black);
        drawing.Draw(backbuffer, new RectangleF(0, 0, Size, Size));
        backbuffer.EndFrame();
        using var snapshot = backbuffer.Snapshot();
        return GfxBitmap.FromImage(snapshot);
    }

    /// <summary>A render-surface adapter that presents nowhere.</summary>
    private sealed class FakeRenderSurfaceAdapter : RenderSurfaceAdapterBase, IDisposable
    {
        public FakeRenderSurfaceAdapter() : base(Size, Size) { }

        public override void Present(GfxImage bufferImage, GfxRectI bufferRect, GfxRect destRect)
        {
        }

        public void Dispose()
        {
        }
    }
}
