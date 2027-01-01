using System;
using System.Diagnostics;
using System.Threading;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.GraphicsCore.WebGpu.Native;
using CodeBrix.Platform.GameEngine.Rendering.Backbuffers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Platform.GameEngine.Tests;

/// <summary>A graphics device with a window-like surface of its own.</summary>
internal sealed class TestGpu : IDisposable
{
    private readonly WebGpuDevice _device;
    private readonly GfxGpuRecorder _windowRecorder;

    public TestGpu()
    {
        bool created = WebGpuDevice.TryCreate(
            new WebGpuDeviceOptions { UncapturedError = (type, message) => Error = $"{type}: {message}" },
            out _device,
            out string reason);
        Assert.SkipUnless(created, "This machine has no usable graphics adapter: " + reason);

        using var backend = new GfxWebGpuBackendContext
        {
            Instance = _device.Instance.Handle,
            Device = _device.Device.Handle,
            Queue = _device.Queue.Handle,
        };
        Context = GfxGpuContext.CreateWebGpu(backend);
        _windowRecorder = Context.CreateRecorder();
    }

    public GfxGpuContext Context { get; }

    public string? Error { get; private set; }

    /// <summary>Draws a backbuffer the way an adapter does, with another recorder, and reads the result.</summary>
    public GfxBitmap ReadBack(GpuBackbuffer backbuffer)
    {
        backbuffer.PlayNewestFrame();
        var info = new GfxImageInfo(backbuffer.Width, backbuffer.Height, GfxColorType.Rgba8888, GfxAlphaType.Premul);
        using var window = GfxSurface.Create(_windowRecorder, info);
        window.Canvas.Clear(GfxColors.Black);
        backbuffer.DrawTo(window.Canvas, GfxSamplingOptions.Default).Should().BeTrue();

        using (var recording = _windowRecorder.Snap())
            Context.InsertRecording(recording);

        var bitmap = new GfxBitmap(info);
        bool done = false;
        Context.RequestReadPixels(window, info, new GfxRectI(0, 0, info.Width, info.Height), result =>
        {
            for (int y = 0; result is not null && y < info.Height; y++)
            {
                result.GetPlaneData(0).Slice(y * (int)result.GetPlaneRowBytes(0), info.RowBytes)
                    .CopyTo(bitmap.GetPixelSpan().Slice(y * bitmap.RowBytes));
            }

            done = result is not null;
        });
        Context.Submit();

        for (var watch = Stopwatch.StartNew(); !done && watch.Elapsed.TotalSeconds < 10; Thread.Sleep(1))
            Context.CheckAsyncWorkCompletion();

        done.Should().BeTrue();
        return bitmap;
    }

    public void Dispose()
    {
        _windowRecorder?.Dispose();
        Context?.Dispose();
        _device?.Dispose();
    }
}
