using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.Platform.GameEngine.Drawing.Direct;
using CodeBrix.Platform.GameEngine.Drawing.Direct.ImageLayer;
using CodeBrix.Platform.GameEngine.Rendering;
using CodeBrix.Platform.GameEngine.Rendering.Backbuffers;
using CodeBrix.Platform.GameEngine.Scenes;
using CodeBrix.Platform.GameEngine.Timers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Platform.GameEngine.Tests;

/// <summary>
/// Validates that the engine thread records the frames of a GPU surface and another thread draws them. The
/// frames are played onto a CPU surface here; the graphics device adds nothing to what is tested.
/// </summary>
public sealed class GpuFrameRecordingTests : IDisposable
{
    private static readonly long Second = HighResTimer.TicksPerSecond;

    private readonly TestAdapter _adapter = new(16, 16);
    private readonly RenderSurfaceHost<GpuBackbuffer> _host;
    private readonly Scene _scene = new();
    private readonly int _targetFps = Engine.Instance.Configuration.TargetFPS;

    public GpuFrameRecordingTests()
    {
        _host = new RenderSurfaceHost<GpuBackbuffer>(_adapter);
        _adapter.Host = _host;
        _host.Bind(_scene, false);
        _host.ViewManager.ConfigureSingleFullView();
    }

    public void Dispose()
    {
        if (Engine.Instance.IsPaused)
            Engine.Instance.Resume();

        if (Engine.Instance.IsRunning)
            Engine.Instance.StopAndWait();

        Engine.Instance.Configuration.TargetFPS = _targetFps;
        _host.Dispose();
        _scene.Dispose();
    }

    [Fact]
    public void without_a_target_frame_rate_a_frame_is_recorded_when_the_last_one_was_taken()
    {
        //Arrange
        var backbuffer = _host.Backbuffer;
        ((GpuBackbuffer)backbuffer).TargetFps = 0;

        //Act
        bool first = _host.RecordGpuFrame(1);
        bool untaken = _host.RecordGpuFrame(2);
        backbuffer.PlayNewestFrame();
        bool taken = _host.RecordGpuFrame(3);

        //Assert
        first.Should().BeTrue();
        untaken.Should().BeFalse();
        taken.Should().BeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(60)]
    public void a_window_that_is_not_painted_never_stops_the_recording(int targetFps)
    {
        //Arrange - minimized, hidden, detached, or without a device: no paint comes
        var backbuffer = (GpuBackbuffer)_host.Backbuffer;
        backbuffer.TargetFps = targetFps;
        backbuffer.PlayNewestFrame();
        _host.RecordGpuFrame(1);
        long now = HighResTimer.GetCurrentTick();

        //Act - and it does not record at full speed either
        bool atOnce = backbuffer.WantsFrame(now);
        bool whenTheFrameIsOld = backbuffer.WantsFrame(now + Second);
        bool always = _host.RecordGpuFrame(2, always: true);
        backbuffer.PlayNewestFrame();
        bool afterThePaint = backbuffer.WantsFrame(HighResTimer.GetCurrentTick());

        //Assert
        atOnce.Should().BeFalse();
        whenTheFrameIsOld.Should().BeTrue();
        always.Should().BeTrue();
        afterThePaint.Should().BeTrue();
    }

    [Fact]
    public void with_a_target_frame_rate_every_frame_is_recorded_while_the_window_is_painted()
    {
        //Arrange
        var backbuffer = (GpuBackbuffer)_host.Backbuffer;
        backbuffer.TargetFps = 60;
        _host.RecordGpuFrame(1);
        backbuffer.PlayNewestFrame();

        //Act
        bool second = _host.RecordGpuFrame(2);
        bool third = _host.RecordGpuFrame(3);

        //Assert - the newest one wins.
        second.Should().BeTrue();
        third.Should().BeTrue();
        backbuffer.FrameCounters.Should().Be((3L, 1L, 2));
    }

    [Fact]
    public void a_hidden_surface_does_not_hold_up_a_visible_one()
    {
        //Arrange
        var hiddenAdapter = new TestAdapter(16, 16);
        using var hidden = new RenderSurfaceHost<GpuBackbuffer>(hiddenAdapter);
        ((GpuBackbuffer)hidden.Backbuffer).TargetFps = 0;
        ((GpuBackbuffer)_host.Backbuffer).TargetFps = 0;
        int shown = 0;

        //Act
        for (int i = 1; i <= 50; i++)
        {
            hidden.RecordGpuFrame(i);
            _host.RecordGpuFrame(i);

            if (_host.Backbuffer.PlayNewestFrame())
                shown++;
        }

        //Assert
        shown.Should().Be(50);
        ((GpuBackbuffer)hidden.Backbuffer).FrameCounters.InUse.Should().Be(1);
    }

    [Fact]
    public void a_frame_during_which_the_resolution_changed_is_not_shown()
    {
        //Arrange - the UI thread asks for another resolution while the engine thread records
        var sizes = new Queue<int>([32]);
        _host.RenderBackbufferPostScene += _ =>
        {
            if (sizes.TryDequeue(out int size))
                _host.RequestRenderResolution(size, size);
        };

        //Act
        bool interrupted = _host.RecordGpuFrame(1);
        bool next = _host.RecordGpuFrame(2);
        _host.Backbuffer.PlayNewestFrame();
        var sizeAfterwards = _host.Backbuffer.DrawnSize;

        sizes.Enqueue(48);
        bool always = _host.RecordGpuFrame(3, always: true);
        _host.Backbuffer.PlayNewestFrame();

        //Assert - a frame that must come, as at a pause, is recorded once more at once.
        interrupted.Should().BeFalse();
        next.Should().BeTrue();
        sizeAfterwards.Should().Be(new Size(32, 32));
        always.Should().BeTrue();
        _host.Backbuffer.DrawnSize.Should().Be(new Size(48, 48));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void a_resolution_that_was_requested_last_wins_over_one_the_engine_thread_is_still_applying(bool gpuTier)
    {
        //Arrange - the UI thread asks for 48 x 48 while the engine thread applies 32 x 32
        using var scene = new Scene();
        using var host = new RenderSurfaceHost<BackbufferBase>(
            new TestAdapter(16, 16),
            (width, height) => gpuTier ? new GpuBackbuffer(width, height) : new BitmapBackbuffer(width, height));
        host.Bind(scene, false);
        host.ViewManager.ConfigureSingleFullView();
        var view = host.ViewManager.Views[0];
        bool asked = false;

        //  a handler ahead of the host's own one, so that the second request comes in between
        host.Backbuffer.SizeChanged -= HostHandler(host);
        host.Backbuffer.SizeChanged += (_, _) =>
        {
            if (!asked)
            {
                asked = true;
                host.RequestRenderResolution(48, 48);
            }
        };
        host.Backbuffer.SizeChanged += HostHandler(host);
        host.RequestRenderResolution(32, 32);

        //Act
        host.Backbuffer.BeginFrame();
        int logicalWidth = host.LogicalWidth;
        var viewport = view.Viewport.TargetRectPx;
        host.Backbuffer.BeginFrame();

        //Assert
        logicalWidth.Should().Be(48);
        viewport.Should().Be(new Rectangle(0, 0, 48, 48));
        host.Backbuffer.Width.Should().Be(48);
        view.Viewport.TargetRectPx.Should().Be(new Rectangle(0, 0, 48, 48));
    }

    private static Action<int, int> HostHandler(RenderSurfaceHostBase host)
        => host.GetType()
            .GetMethod("OnBackbufferSizeChanged", BindingFlags.Instance | BindingFlags.NonPublic)!
            .CreateDelegate<Action<int, int>>(host);

    [Fact]
    public void the_shown_frame_keeps_its_place_until_a_frame_of_the_new_resolution_is_drawn()
    {
        //Arrange - a wide frame, letterboxed in the square window
        _host.RequestRenderResolution(16, 8);
        RecordColor(GfxColors.Red);
        using var window = NewWindow(16);
        _host.GpuRenderToCanvas(window.Canvas);

        //Act - a tall resolution is asked for, but nothing is recorded in it yet
        _host.RequestRenderResolution(8, 16);
        _host.GpuRenderToCanvas(window.Canvas);
        using var before = Pixels(window);
        RecordColor(GfxColors.Lime);
        _host.GpuRenderToCanvas(window.Canvas);
        using var after = Pixels(window);

        //Assert
        before.GetPixel(8, 1).Should().Be(GfxColors.Black);
        before.GetPixel(1, 8).Should().Be(GfxColors.Red);
        after.GetPixel(8, 1).Should().Be(GfxColors.Lime);
        after.GetPixel(1, 8).Should().Be(GfxColors.Black);
    }

    [Fact]
    public void an_exception_in_a_handler_loses_only_its_own_frame()
    {
        //Arrange
        bool fail = true;
        _host.RenderBackbufferPostScene += canvas =>
        {
            canvas.Clear(fail ? GfxColors.Red : GfxColors.Lime);

            if (fail)
                throw new InvalidOperationException("a game's own mistake");
        };
        Action record = () => _host.RecordGpuFrame(1);

        //Act
        record.Should().Throw<InvalidOperationException>();
        bool shownAfterTheFailure = _host.Backbuffer.PlayNewestFrame();
        fail = false;
        bool next = _host.RecordGpuFrame(2);

        //Assert
        shownAfterTheFailure.Should().BeFalse();
        next.Should().BeTrue();
        ShownPixels().GetPixel(8, 8).Should().Be(GfxColors.Lime);
    }

    [Fact]
    public async Task disposing_the_host_waits_for_the_frame_that_is_being_recorded()
    {
        //Arrange
        using var recording = new ManualResetEventSlim();
        using var goOn = new ManualResetEventSlim();
        _host.RenderBackbufferPostScene += canvas =>
        {
            recording.Set();
            goOn.Wait(TestContext.Current.CancellationToken);
            canvas.Clear(GfxColors.Red);
        };
        var engineThread = Task.Run(() => _host.RecordGpuFrame(1), TestContext.Current.CancellationToken);
        recording.Wait(TestContext.Current.CancellationToken);

        //Act
        var disposing = Task.Run(_host.Dispose, TestContext.Current.CancellationToken);
        await Task.Delay(100, TestContext.Current.CancellationToken);
        bool disposedTooEarly = disposing.IsCompleted;
        goOn.Set();
        bool recorded = await engineThread;
        await disposing;

        //Assert
        disposedTooEarly.Should().BeFalse();
        recorded.Should().BeTrue();
        _host.RecordGpuFrame(2).Should().BeFalse();
    }

    [Fact]
    public async Task drawings_changed_and_disposed_on_the_engine_thread_never_harm_a_frame_that_is_being_drawn()
    {
        //Arrange - every frame shows one colour, painted by an image, a rectangle and a clipped path that are
        //  all changed or disposed right after the frame was recorded; the resolution changes as well
        var view = _host.ViewManager.Views[0];
        using var layer = new ImageInstanceLayer(_host, view, new Rectangle(0, 0, 4096, 4096), "layer");
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        long mixed = 0;
        long wrongSize = 0;
        long shown = 0;
        _host.RenderBackbufferPostScene += canvas =>
        {
            // Drawn into the lower right half, up to the last pixel of the view.
            var area = view.Viewport.TargetRectPx;
            using var builder = new GfxPathBuilder();
            builder.AddRect(new GfxRect(area.Width / 2, area.Height / 2, area.Right, area.Bottom));
            using var path = builder.Detach();
            using var paint = new GfxPaint { Color = _frameColor };
            canvas.DrawPath(path, paint);
            paint.Color = GfxColors.White;
        };

        // One of the resizer's sizes from the first frame on, however late its thread starts.
        _host.RequestRenderResolution(16, 40);
        _host.RecordGpuFrame(0, always: true);
        _host.Backbuffer.PlayNewestFrame().Should().BeTrue();
        _host.Backbuffer.DrawnSize.Should().Be(new Size(16, 40));

        //Act
        var engineThread = Task.Run(() =>
        {
            for (int i = 1; !stop.IsCancellationRequested; i++)
            {
                _frameColor = new GfxColor((byte)i, (byte)(i >> 8), 128);
                var bitmap = new GfxBitmap(64, 64);
                bitmap.Erase(_frameColor);
                layer.Instances.Clear();
                layer.Instances.Add(new ImageInstance { Bitmap = bitmap, Bounds = new RectangleF(0, 0, 64, 64) });
                _host.RecordGpuFrame(i, always: true);
                bitmap.Erase(GfxColors.White);
                bitmap.Dispose();
            }
        }, TestContext.Current.CancellationToken);

        var resizer = Task.Run(() =>
        {
            for (int i = 0; !stop.IsCancellationRequested; i++)
            {
                _host.RequestRenderResolution(16 + (i % 3 * 8), 40 - (i % 3 * 8));
                Thread.Sleep(1);
            }
        }, TestContext.Current.CancellationToken);

        while (!stop.IsCancellationRequested)
        {
            if (!_host.Backbuffer.PlayNewestFrame())
                continue;

            shown++;
            using var image = _host.GpuSnapshotCurrentFrame();
            using var pixels = GfxBitmap.FromImage(image!);
            var size = _host.Backbuffer.DrawnSize;

            if (size.Width + size.Height != 56)
                wrongSize++;

            var corner = pixels.GetPixel(0, 0);

            if (corner.Blue != 128 || pixels.GetPixel(size.Width - 1, size.Height - 1) != corner)
                mixed++;
        }

        await Task.WhenAll(engineThread, resizer);

        //Assert
        shown.Should().BeGreaterThan(10);
        wrongSize.Should().Be(0);
        mixed.Should().Be(0);
        ((GpuBackbuffer)_host.Backbuffer).FrameCounters.InUse.Should().BeLessThanOrEqualTo(2);
    }

    private GfxColor _frameColor;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void a_surface_that_is_created_while_the_engine_runs_is_passed_over_until_it_is_finished(bool gpu)
    {
        //Arrange - the backbuffer factory holds the constructor until the engine has run some more cycles
        var engine = Engine.Instance;
        engine.Configuration.TargetFPS = 0;
        long frames = 0;
        long drawn = 0;
        Action onFrame = () => Interlocked.Increment(ref frames);
        engine.AfterFrameRender += onFrame;
        engine.Start(new SynchronizationContext());

        // A cycle that fails does not get as far as AfterFrameRender.
        bool RunsOn()
        {
            long start = Interlocked.Read(ref frames);
            return SpinWait.SpinUntil(() => Interlocked.Read(ref frames) > start + 20, TimeSpan.FromSeconds(10));
        }

        try
        {
            //Act
            bool runsBefore = RunsOn();
            bool runsMeanwhile = false;
            var adapter = new TestAdapter(16, 16);
            using var late = new RenderSurfaceHost<BackbufferBase>(adapter, (width, height) =>
            {
                runsMeanwhile = RunsOn();
                return gpu ? new GpuBackbuffer(width, height) : new BitmapBackbuffer(width, height);
            });
            late.RenderBackbufferBegin += () => Interlocked.Increment(ref drawn);
            bool isDrawn = SpinWait.SpinUntil(() => Interlocked.Read(ref drawn) > 0, TimeSpan.FromSeconds(10));

            //Assert
            runsBefore.Should().BeTrue();
            runsMeanwhile.Should().BeTrue("the unfinished surface is passed over");
            isDrawn.Should().BeTrue("a finished surface gets its frames");
        }
        finally
        {
            engine.AfterFrameRender -= onFrame;
        }
    }

    [Fact]
    public void a_running_engine_records_and_a_pause_shows_the_frame_after_its_handlers()
    {
        //Arrange
        var engine = Engine.Instance;
        engine.Configuration.TargetFPS = 0;
        var color = GfxColors.Red;
        int recordingThread = 0;
        GfxColor? captured = null;
        _host.RenderBackbufferPostScene += canvas =>
        {
            recordingThread = Environment.CurrentManagedThreadId;
            canvas.Clear(color);
        };
        Action onPaused = () =>
        {
            using var pixels = GfxBitmap.FromImage(_host.LastFrameBeforePause!);
            captured = pixels.GetPixel(8, 8);
            color = GfxColors.Lime;
        };
        engine.Paused += onPaused;

        try
        {
            //Act
            engine.Start(new SynchronizationContext());
            WaitUntil(() => _host.Backbuffer.PlayNewestFrame());
            engine.Pause();
            WaitUntil(() => _adapter.PausedFrames == 1);
            using var paused = ShownPixels();
            bool morePausedFrames = SpinWait.SpinUntil(() => _host.Backbuffer.PlayNewestFrame(), 200);
            color = GfxColors.Blue;
            engine.Resume();
            WaitUntil(() => _host.Backbuffer.PlayNewestFrame() && Center() == GfxColors.Blue);

            //Assert
            recordingThread.Should().NotBe(Environment.CurrentManagedThreadId);
            captured.Should().Be(GfxColors.Red);
            paused.GetPixel(8, 8).Should().Be(GfxColors.Lime);
            morePausedFrames.Should().BeFalse();
        }
        finally
        {
            engine.Paused -= onPaused;
        }
    }

    [Fact]
    public void a_restarted_engine_records_again_although_the_last_frame_was_never_taken()
    {
        //Arrange
        var engine = Engine.Instance;
        engine.Configuration.TargetFPS = 0;
        var backbuffer = (GpuBackbuffer)_host.Backbuffer;
        engine.Start(new SynchronizationContext());
        WaitUntil(() => backbuffer.HasNewFrame);
        engine.StopAndWait();
        long before = backbuffer.FrameCounters.Published;

        //Act
        engine.Start(new SynchronizationContext());

        //Assert
        WaitUntil(() => backbuffer.FrameCounters.Published > before + 1);
        backbuffer.PlayNewestFrame().Should().BeTrue();
    }

    private void RecordColor(GfxColor color)
    {
        _host.Backbuffer.BeginFrame();
        _host.Backbuffer.Canvas.Clear(color);
        _host.Backbuffer.EndFrame();
    }

    private GfxColor Center()
    {
        using var pixels = ShownPixels();
        return pixels.GetPixel(8, 8);
    }

    private GfxBitmap ShownPixels()
    {
        _host.Backbuffer.PlayNewestFrame();
        using var image = _host.GpuSnapshotCurrentFrame();
        return GfxBitmap.FromImage(image!);
    }

    private static GfxSurface NewWindow(int size)
        => GfxSurface.Create(new GfxImageInfo(size, size, GfxColorType.Bgra8888, GfxAlphaType.Premul));

    private static GfxBitmap Pixels(GfxSurface surface)
    {
        using var image = surface.Snapshot();
        return GfxBitmap.FromImage(image);
    }

    private static void WaitUntil(Func<bool> condition)
    {
        var watch = Stopwatch.StartNew();

        while (!condition())
        {
            if (watch.Elapsed.TotalSeconds > 10)
                throw new TimeoutException("The expected condition was not reached in time.");

            Thread.Sleep(1);
        }
    }

    /// <summary>An adapter of a window nobody sees.</summary>
    private sealed class TestAdapter(int width, int height) : RenderSurfaceAdapterBase(width, height)
    {
        private int _pausedFrames;

        public int PausedFrames => Volatile.Read(ref _pausedFrames);

        public override void Present(GfxImage bufferImage, GfxRectI bufferRect, GfxRect destRect)
        {
        }

        public override GfxImage? CaptureLatestPresentedFrame()
            => (Host?.Backbuffer as GpuBackbuffer)?.CaptureLastFrame();

        public RenderSurfaceHostBase? Host { get; set; }

        public override void PresentPausedFrame(RenderSurfaceHostBase host) => Interlocked.Increment(ref _pausedFrames);
    }
}
