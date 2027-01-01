using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using CodeBrix.GameEngine.Graphics3D;
using CodeBrix.GameEngine.Host.Graphics3D;
using CodeBrix.GraphicsCore.Graphics3D;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.GraphicsCore.WebGpu.Native;
using CodeBrix.Platform.UI.Graphics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Host.Tests;

/// <summary>
/// Validates <see cref="Game3DView"/>: what it passes on, and that its scene gets the device, a new device and no device at the
/// right time. Frames of a page need a live head; what a scene draws is tested with the engine.
/// </summary>
[Collection(HeadlessPlatform.CollectionName)]
public class Game3DViewTests
{
    public Game3DViewTests()
    {
        HeadlessPlatform.EnsureInitialized();

        //The class Application registers the visual that a WebGpuRenderView paints with; no application is made.
        RuntimeHelpers.RunClassConstructor(typeof(Application).TypeHandle);
    }

    /// <summary>The device of a view that is on a page.</summary>
    private sealed class TestDevice : IWebGpuDeviceSource, IWebGpuTextureTarget, IDisposable
    {
        private readonly GraphicsContext _context;

        public TestDevice()
        {
            bool created = GraphicsContext.TryCreate(null, out GraphicsContext context, out string reason);
            Assert.SkipUnless(created, "This machine has no usable graphics adapter: " + reason);
            _context = context;
        }

        public Instance Instance => _context.Instance;

        public Adapter Adapter => _context.Adapter;

        public Device Device => _context.Device;

        public Queue Queue => _context.Queue;

        public BackendType Backend => default;

        public bool HasUncapturedErrorHandler => true;

        public Texture Texture => default;

        public TextureView TextureView => default;

        public TextureFormat Format => TextureFormat.BGRA8Unorm;

        public int Width => 16;

        public int Height => 16;

        public int SampleCount => 1;

        public TextureUsage Usage => TextureUsage.RenderAttachment;

        public bool IsInWebGpuPass => false;

        public CommandEncoder BeginWebGpuPass() => throw new NotSupportedException();

        public void EndWebGpuPass() => throw new NotSupportedException();

        public void Dispose() => _context.Dispose();
    }

    private sealed class TestScene : GameScene3D
    {
        public List<string> Calls { get; } = [];

        protected override void OnLoad(GraphicsContext graphics) => Calls.Add("load");

        protected override void OnUnload() => Calls.Add("unload");

        protected override void OnUpdate(float seconds) => Calls.Add("update");
    }

    private sealed class TestOverlay : ISceneOverlay
    {
        public GfxSize Size { get; private set; }

        public void Draw(GfxCanvas canvas, GfxSize size) => Size = size;
    }

    private static IWebGpuRenderer Renderer(Game3DView view) => view.RenderView.Renderer!;

    [Fact]
    public void A_new_view_draws_one_picture_with_each_frame_of_the_page()
    {
        //Act
        var view = new Game3DView();

        //Assert
        view.RenderView.FrameDriver.Should().Be(WebGpuFrameDriver.PagePaced);
        view.RenderView.TargetFrameRate.Should().Be(0d);
        view.RenderView.Renderer.Should().NotBeNull();
        view.Children.Should().ContainSingle().Which.Should().BeSameAs(view.RenderView);
        view.Scene.Should().BeNull();
        view.IsPaused.Should().BeFalse();
    }

    [Fact]
    public void Settings_of_the_view_reach_what_draws()
    {
        //Arrange
        var view = new Game3DView();
        var label = new TextBlock();

        //Act
        view.IsPaused = true;
        view.TargetFrameRate = 30d;
        view.Children.Add(label);

        //Assert
        view.RenderView.IsPaused.Should().BeTrue();
        view.RenderView.TargetFrameRate.Should().Be(30d);
        view.Children[1].Should().BeSameAs(label);
    }

    [Fact]
    public void A_scene_waits_for_the_device()
    {
        //Arrange
        var scene = new TestScene();
        var view = new Game3DView();

        //Act
        view.Scene = scene;
        view.Scene = null;
        view.Scene = scene;
        Renderer(view).OnDeviceLost("There is no device.");

        //Assert
        view.Scene.Should().BeSameAs(scene);
        scene.IsLoaded.Should().BeFalse();
        scene.Calls.Should().BeEmpty();
    }

    [Fact]
    public void A_scene_is_loaded_with_each_new_device_and_unloaded_when_it_is_lost()
    {
        //Arrange
        using var first = new TestDevice();
        using var second = new TestDevice();
        var scene = new TestScene();
        var view = new Game3DView { Scene = scene };
        IWebGpuRenderer renderer = Renderer(view);

        //Act
        renderer.OnDeviceReady(first);
        bool isLoaded = scene.IsLoaded;
        renderer.OnDeviceLost("The driver was restarted.");
        bool isLoadedAfter = scene.IsLoaded;
        renderer.OnDeviceReady(second);

        //Assert
        isLoaded.Should().BeTrue();
        isLoadedAfter.Should().BeFalse();
        scene.IsLoaded.Should().BeTrue();
        scene.Calls.Should().Equal("load", "unload", "load");
        renderer.OnDeviceLost("The end.");
    }

    [Fact]
    public void Another_scene_takes_over_the_device_at_once()
    {
        //Arrange
        using var device = new TestDevice();
        var first = new TestScene();
        var second = new TestScene();
        var view = new Game3DView { Scene = first };
        Renderer(view).OnDeviceReady(device);

        //Act
        view.Scene = second;
        bool isLoaded = second.IsLoaded;
        view.Scene = null;

        //Assert
        isLoaded.Should().BeTrue();
        first.Calls.Should().Equal("load", "unload");
        second.Calls.Should().Equal("load", "unload");
        Renderer(view).OnDeviceLost("The end.");
    }

    [Fact]
    public void A_scene_goes_on_in_another_view()
    {
        //Arrange
        using var firstDevice = new TestDevice();
        using var secondDevice = new TestDevice();
        var scene = new TestScene();
        var first = new Game3DView { Scene = scene };
        var second = new Game3DView { Scene = scene };
        Renderer(first).OnDeviceReady(firstDevice);

        //Act - the new page comes before the old one goes.
        Renderer(second).OnDeviceReady(secondDevice);
        Renderer(first).OnDeviceLost("The view left the page.");

        //Assert
        scene.IsLoaded.Should().BeTrue();
        scene.Calls.Should().Equal("load", "unload", "load");
        Renderer(second).OnDeviceLost("The end.");
    }

    [Fact]
    public void The_overlays_of_the_scene_are_drawn_over_it()
    {
        //Arrange
        var overlay = new TestOverlay();
        var scene = new TestScene();
        scene.AddOverlay(overlay);
        var view = new Game3DView { Scene = scene };
        using var bitmap = new GfxBitmap(new GfxImageInfo(4, 4, GfxColorType.Rgba8888, GfxAlphaType.Premul));
        using var canvas = new GfxCanvas(bitmap);

        //Act
        Renderer(view).OnOverlay(canvas, new GfxSize(3f, 2f));

        //Assert
        overlay.Size.Should().Be(new GfxSize(3f, 2f));
    }
}
