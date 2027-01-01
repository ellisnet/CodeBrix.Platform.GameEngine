using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.Platform.GameEngine.Drawing.Direct;
using CodeBrix.Platform.GameEngine.Rendering;
using CodeBrix.Platform.GameEngine.Rendering.Backbuffers;
using CodeBrix.Platform.GameEngine.Rendering.Views;
using CodeBrix.Platform.GameEngine.Scenes;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Platform.GameEngine.Tests;

/// <summary>
/// Covers a change of <see cref="View.ZOrder"/> after the view was added: the views are sorted again, the
/// next frame shows the new order, and the change may come from another thread, also during a frame.
/// </summary>
public class ViewOrderTests : IDisposable
{
    private readonly Scene _scene = new();

    /// <summary>Binds the engine dispatcher to the test thread so posted work runs inline.</summary>
    public ViewOrderTests()
    {
        Engine.Instance.EngineDispatcher.BindToCurrentThread();
        Engine.Instance.EngineDispatcher.Drain();
        _scene.AddLayer(2, 2, 16, 16);
    }

    /// <summary>Clears the global scene registry this fixture populated.</summary>
    public void Dispose()
    {
        _scene.Dispose();
        Scene.ClearAllScenes();
        GC.SuppressFinalize(this);
    }

    private static void SetFromAnotherThread(View view, int zOrder)
    {
        var thread = new Thread(() => view.ZOrder = zOrder);
        thread.Start();
        thread.Join();
    }

    private static GfxColor RenderAndReadMiddle<TBackbuffer>(RenderSurfaceHost<TBackbuffer> host, long tick)
        where TBackbuffer : BackbufferBase
    {
        host.RenderToBackbuffer(tick);
        host.Backbuffer.EndFrame();
        using GfxImage image = host.Backbuffer.Snapshot();
        using GfxBitmap bitmap = GfxBitmap.FromImage(image);
        return bitmap.GetPixel(32, 32);
    }

    private static (View Red, View Blue) AddRedAndBlueView(RenderSurfaceHostBase host, List<IDisposable> created)
    {
        host.ViewManager.ClearViews();
        var bounds = new Rectangle(0, 0, 64, 64);
        host.ViewManager.AddView(bounds, zOrder: 1);
        host.ViewManager.AddView(bounds, zOrder: 2);
        View red = host.ViewManager.Views[0];
        View blue = host.ViewManager.Views[1];
        created.Add(new DirectRectangle(Color.Red, host, red, bounds).SetFilled(true));
        created.Add(new DirectRectangle(Color.Blue, host, blue, bounds).SetFilled(true));
        return (red, blue);
    }

    [Fact]
    public void changing_the_z_order_of_a_view_sorts_the_views_and_asks_for_a_full_refresh()
    {
        //Arrange
        using var host = new TestRenderSurfaceHost();
        for (int i = 0; i < 4; i++)
            host.ViewManager.AddView(new Rectangle(0, 0, 64, 64), zOrder: i);

        View[] before = [.. host.ViewManager.Views];
        host.Scene.FullRefreshNeeded = false;

        //Act
        before[0].ZOrder = 10;
        before[2].ZOrder = 1; // equal to the one before it, which was added earlier

        //Assert
        host.ViewManager.Views.SequenceEqual([before[1], before[2], before[3], before[0]]).Should().BeTrue();
        host.ViewManager.GetViewsAbove(before[3]).SequenceEqual([before[0]]).Should().BeTrue();
        host.Scene.FullRefreshNeeded.Should().BeTrue();
    }

    [Fact]
    public void the_next_frame_of_a_bitmap_surface_shows_the_new_order() =>
        AssertNextFrameShowsTheNewOrder<BitmapBackbuffer>();

    [Fact]
    public void the_next_frame_of_a_gpu_surface_shows_the_new_order() =>
        // GpuBackbuffer uses its CPU fallback surface until a graphics context is attached,
        // while still exercising the GPU full-frame host path.
        AssertNextFrameShowsTheNewOrder<GpuBackbuffer>();

    private void AssertNextFrameShowsTheNewOrder<TBackbuffer>()
        where TBackbuffer : BackbufferBase
    {
        //Arrange
        var adapter = new SilentAdapter(64, 64);
        using var host = new RenderSurfaceHost<TBackbuffer>(adapter);
        host.Bind(_scene, limitCameraToWorldBoundPx: false);
        var created = new List<IDisposable>();

        try
        {
            (View red, View _) = AddRedAndBlueView(host, created);
            RenderAndReadMiddle(host, 0).Should().Be(GfxColors.Blue);

            //Act
            SetFromAnotherThread(red, 3);

            //Assert
            RenderAndReadMiddle(host, 1).Should().Be(GfxColors.Red);
        }
        finally
        {
            created.ForEach(drawing => drawing.Dispose());
        }
    }

    [Fact]
    public void a_change_during_a_frame_is_shown_by_the_next_frame()
    {
        //Arrange
        var adapter = new SilentAdapter(64, 64);
        using var host = new RenderSurfaceHost<BitmapBackbuffer>(adapter);
        host.Bind(_scene, limitCameraToWorldBoundPx: false);
        var created = new List<IDisposable>();

        try
        {
            (View red, View _) = AddRedAndBlueView(host, created);
            created.Add(new ActionDrawing(host, red, () => SetFromAnotherThread(red, 3)));

            //Act
            GfxColor during = RenderAndReadMiddle(host, 0);
            GfxColor next = RenderAndReadMiddle(host, 1);

            //Assert - the frame in which it changes keeps the order it began with
            during.Should().Be(GfxColors.Blue);
            next.Should().Be(GfxColors.Red);
        }
        finally
        {
            created.ForEach(drawing => drawing.Dispose());
        }
    }

    [Fact]
    public void the_views_can_be_read_while_another_thread_changes_the_order()
    {
        //Arrange
        using var host = new TestRenderSurfaceHost();
        for (int i = 0; i < 8; i++)
            host.ViewManager.AddView(new Rectangle(0, 0, 64, 64), zOrder: i);

        View[] views = [.. host.ViewManager.Views];
        var writer = new Thread(() =>
        {
            for (int i = 0; i < 20_000; i++)
                views[i % 8].ZOrder = (i * 7) % 11;
        });

        //Act
        writer.Start();
        int incomplete = 0;
        while (writer.IsAlive)
        {
            int count = 0;
            foreach (View _ in host.ViewManager.Views)
                count++;

            if (count != 8)
                incomplete++;
        }

        writer.Join();

        //Assert
        incomplete.Should().Be(0);
        host.ViewManager.Views.Select(view => view.ZOrder).SequenceEqual(views.Select(view => view.ZOrder).Order()).Should().BeTrue();
    }

    /// <summary>A drawing that runs an action while its view is drawn.</summary>
    private sealed class ActionDrawing(RenderSurfaceHostBase host, View view, Action action)
        : DirectDrawingBase(host, DirectDrawingMode.View, null, view, new Rectangle(0, 0, 4, 4), null)
    {
        /// <inheritdoc/>
        protected override void OnDraw(BackbufferBase backbuffer, RectangleF destRect) => action();
    }

    private sealed class SilentAdapter(int width, int height) : RenderSurfaceAdapterBase(width, height)
    {
        /// <inheritdoc/>
        public override void Present(GfxImage bufferImage, GfxRectI bufferRect, GfxRect destRect)
        {
        }
    }
}
