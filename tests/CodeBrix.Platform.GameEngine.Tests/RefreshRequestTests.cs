using System;
using System.Collections.Generic;
using System.Drawing;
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
/// Covers requests for a redraw that are made while a frame is being rendered: the frame that is running
/// must not reset them, whoever makes them and on whatever thread.
/// </summary>
public class RefreshRequestTests : IDisposable
{
    private readonly Scene _scene = new();
    private readonly SceneLayer _back;
    private readonly SceneLayer _front;
    private readonly RenderSurfaceHost<BitmapBackbuffer> _host = new(new SilentAdapter(64, 64));
    private readonly List<IDisposable> _drawings = [];

    /// <summary>Binds the engine dispatcher to the test thread so posted work runs inline.</summary>
    public RefreshRequestTests()
    {
        Engine.Instance.EngineDispatcher.BindToCurrentThread();
        Engine.Instance.EngineDispatcher.Drain();
        _back = _scene.AddPixelLayer(64, 64, zOrder: 1);
        _front = _scene.AddPixelLayer(64, 64, zOrder: 2);
        _host.Bind(_scene, limitCameraToWorldBoundPx: false);
    }

    /// <summary>Releases the surface and clears the global registries this fixture populated.</summary>
    public void Dispose()
    {
        _drawings.ForEach(drawing => drawing.Dispose());
        _host.Dispose();
        _scene.Dispose();
        Scene.ClearAllScenes();
        GC.SuppressFinalize(this);
    }

    private static void OnAnotherThread(Action action)
    {
        var thread = new Thread(() => action());
        thread.Start();
        thread.Join();
    }

    private void DuringTheNextFrame(Action action)
    {
        bool done = false;
        _drawings.Add(new ActionDrawing(_host, _host.ViewManager.Views[0], () =>
        {
            if (done)
                return;

            done = true;
            action();
        }));
    }

    private GfxColor RenderAndReadMiddle(long tick)
    {
        _host.RenderToBackbuffer(tick);
        using GfxImage image = _host.Backbuffer.Snapshot();
        using GfxBitmap bitmap = GfxBitmap.FromImage(image);
        return bitmap.GetPixel(32, 32);
    }

    [Theory]
    [InlineData("scene")]
    [InlineData("layer")]
    [InlineData("camera")]
    [InlineData("effects")]
    public void a_full_refresh_requested_by_another_thread_during_a_frame_is_left_for_the_next_frame(string source)
    {
        //Arrange
        View view = _host.ViewManager.Views[0];
        Action request = source switch
        {
            "scene" => () => _scene.FullRefreshNeeded = true,
            "layer" => () => _front.Parallax = 0.5f,
            "camera" => () => view.Camera.SnapTo(new PointF(5, 5)),
            _ => () => _host.Effects.Invalidate(view)
        };
        DuringTheNextFrame(() => OnAnotherThread(request));

        //Act
        _host.RenderToBackbuffer(0);
        bool afterTheFrame = _scene.FullRefreshNeeded;
        _host.RenderToBackbuffer(1);
        bool afterTheNextFrame = _scene.FullRefreshNeeded;

        //Assert
        afterTheFrame.Should().BeTrue();
        afterTheNextFrame.Should().BeFalse();
    }

    [Fact]
    public void a_full_refresh_requested_by_a_drawing_during_a_frame_is_left_for_the_next_frame()
    {
        //Arrange
        DuringTheNextFrame(() => _scene.FullRefreshNeeded = true);

        //Act
        _host.RenderToBackbuffer(0);

        //Assert
        _scene.FullRefreshNeeded.Should().BeTrue();
    }

    [Fact]
    public void the_next_frame_shows_a_layer_order_that_another_thread_changed_during_a_frame()
    {
        //Arrange
        var bounds = new Rectangle(0, 0, 64, 64);
        _drawings.Add(new DirectRectangle(Color.Red, _host, _back, bounds).SetFilled(true));
        _drawings.Add(new DirectRectangle(Color.Blue, _host, _front, bounds).SetFilled(true));
        DuringTheNextFrame(() => OnAnotherThread(() => _back.ZOrder = 3));

        //Act
        GfxColor during = RenderAndReadMiddle(0);
        GfxColor next = RenderAndReadMiddle(1);

        //Assert
        during.Should().Be(GfxColors.Blue);
        next.Should().Be(GfxColors.Red);
    }

    [Fact]
    public void a_frame_that_fails_keeps_its_full_refresh_request()
    {
        //Arrange
        DuringTheNextFrame(() => throw new InvalidOperationException("The drawing failed."));
        _scene.FullRefreshNeeded = true;

        //Act
        Action render = () => _host.RenderToBackbuffer(0);

        //Assert
        render.Should().Throw<InvalidOperationException>();
        _scene.FullRefreshNeeded.Should().BeTrue();
    }

    [Fact]
    public void a_dirty_rectangle_added_by_another_thread_during_a_frame_is_left_for_the_next_frame()
    {
        //Arrange
        var changed = new Rectangle(10, 10, 5, 5);
        DuringTheNextFrame(() => OnAnotherThread(() => _back.RefreshQueue.AddWorldRect(changed)));

        //Act
        _host.RenderToBackbuffer(0);
        Engine.Instance.EngineDispatcher.Drain(); // the next engine cycle begins with this

        //Assert
        _back.RefreshQueue.SnapshotWorldRects().Should().Contain(changed);
    }

    [Fact]
    public void the_visible_layers_are_empty_after_all_were_removed_although_a_handler_read_them_meanwhile()
    {
        //Arrange
        int read = 0;
        _scene.SceneLayerRemoved += _ => read += _scene.VisibleSceneLayers.Count;

        //Act
        _scene.RemoveAllLayers();

        //Assert
        (read > 0).Should().BeTrue();
        _scene.VisibleSceneLayers.Count.Should().Be(0);
    }

    [Fact]
    public void a_layer_order_changed_while_the_layers_are_being_sorted_is_not_lost()
    {
        //Arrange - many layers, so that a sort takes long enough to be met by the other thread
        CancellationToken token = TestContext.Current.CancellationToken;
        for (int i = 0; i < 200; i++)
            _scene.AddPixelLayer(8, 8, zOrder: 2);

        const int rounds = 500;
        using var step = new Barrier(2);
        var writer = new Thread(() =>
        {
            for (int i = 0; i < rounds; i++)
            {
                step.SignalAndWait(token);
                for (int z = 10; z < 30; z++)
                {
                    _back.ZOrder = 1;
                    Thread.SpinWait(i % 50);
                    _back.ZOrder = z;
                }

                step.SignalAndWait(token);
            }
        });
        int wrong = 0;

        //Act
        writer.Start();
        for (int i = 0; i < rounds; i++)
        {
            _back.ZOrder = 1;
            step.SignalAndWait(token);
            while (_back.ZOrder != 29)
                _ = _scene.VisibleSceneLayers;

            step.SignalAndWait(token);
            if (!ReferenceEquals(_scene.VisibleSceneLayers[^1], _back))
                wrong++;
        }

        writer.Join();

        //Assert
        wrong.Should().Be(0);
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
