using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.Platform.GameEngine.Drawing;
using CodeBrix.Platform.GameEngine.Drawing.Tilesheets;
using CodeBrix.Platform.GameEngine.Rendering;
using CodeBrix.Platform.GameEngine.Rendering.Backbuffers;
using CodeBrix.Platform.GameEngine.Scenes;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Platform.GameEngine.Tests;

/// <summary>
/// Validates the image that holds all frames of a tilesheet region: when it is made, when it is made again, and how
/// long it lives.
/// </summary>
public sealed class TileAtlasTests : IDisposable
{
    private const int TileSize = 8;
    private const int Size = 64;

    private readonly string _name = $"atlas-{Guid.NewGuid():N}";
    private readonly RenderSurfaceHost<GpuBackbuffer> _host = new(new SilentAdapter(Size, Size));
    private readonly Scene _scene = new();

    public TileAtlasTests()
    {
        _host.Bind(_scene, false);
        _host.ViewManager.ConfigureSingleFullView();
        Backbuffer.DrawsTilesInBatches = true;
    }

    public void Dispose()
    {
        _host.Dispose();
        _scene.Dispose();
        TilesheetRegistry.Instance.Remove(_name, dispose: true);
    }

    private GpuBackbuffer Backbuffer => (GpuBackbuffer)_host.Backbuffer;

    [Fact]
    public void every_frame_is_in_the_atlas_with_a_border_of_its_own_edge()
    {
        //Arrange
        var region = Load(GfxColors.Red, GfxColors.Lime, GfxColors.Blue).DefaultRegion;

        //Act
        var atlas = FillAtlas(region);
        bool found = atlas.TryFind(1, 0, out int x, out int y);
        bool foundOutside = atlas.TryFind(3, 0, out _, out _);
        using var pixels = GfxBitmap.FromImage(atlas.Image);

        //Assert
        atlas.IsWhole.Should().BeTrue();
        found.Should().BeTrue();
        foundOutside.Should().BeFalse();

        for (int dy = -1; dy <= TileSize; dy++)
            for (int dx = -1; dx <= TileSize; dx++)
                pixels.GetPixel(x + dx, y + dy).Should().Be(GfxColors.Lime);
    }

    [Fact]
    public void a_region_that_shows_few_tiles_gets_no_atlas_of_its_own()
    {
        //Arrange
        var region = Load(GfxColors.Red, GfxColors.Lime).DefaultRegion;
        bool isWhole = false;

        //Act - many passes with a few tiles each
        for (int pass = 1; pass <= 10; pass++)
            for (int i = 1; i < TilesheetRegion.TilesForAtlas; i++)
                isWhole |= region.GetAtlas(pass, i % 2, 0)!.IsWhole;

        //Assert
        isWhole.Should().BeFalse();
        region.GetAtlas(1, 0, 0).Should().BeSameAs(region.GetAtlas(1, 0, 0));
        region.GetAtlas(1, 2, 0).Should().BeNull();
    }

    [Fact]
    public void a_region_that_is_too_large_for_one_image_is_drawn_from_its_frames()
    {
        //Arrange - 5 frames of 1000 x 4000 pixels
        var sheet = TilesheetRegistry.Instance.LoadFromBitmap(
            _name, new GfxBitmap(new GfxImageInfo(5000, 4000, GfxColorType.Alpha8, GfxAlphaType.Premul)));
        sheet.DefaultRegion.TileSize = new Size(1000, 4000);

        //Act
        var atlas = FillAtlas(sheet.DefaultRegion);

        //Assert
        atlas.IsWhole.Should().BeFalse();
        atlas.Image.Width.Should().Be(1000);
    }

    [Fact]
    public void a_changed_sheet_is_seen_in_the_next_frame()
    {
        //Arrange
        var sheet = Load(GfxColors.Red, GfxColors.Lime);
        Fill(sheet, 0);
        var before = Draw();
        var atlas = FillAtlas(sheet.DefaultRegion);

        //Act - the first frame moves one tile to the right
        sheet.DefaultRegion.RegionMargin = new Spacing(TileSize, 0, 0, 0);
        var after = Draw();

        //Assert
        before.Should().Be(GfxColors.Red);
        after.Should().Be(GfxColors.Lime);
        FillAtlas(sheet.DefaultRegion).Should().NotBeSameAs(atlas);
        atlas.IsDisposed.Should().BeTrue();
    }

    [Fact]
    public void a_replaced_sheet_is_seen_in_the_next_frame()
    {
        //Arrange
        var first = Load(GfxColors.Red);
        Fill(first, 0);
        var before = Draw();
        var atlas = FillAtlas(first.DefaultRegion);
        TilesheetRegistry.Instance.Remove(_name, dispose: true);

        //Act
        Fill(Load(GfxColors.Blue), 0);
        var after = Draw();

        //Assert
        before.Should().Be(GfxColors.Red);
        after.Should().Be(GfxColors.Blue);
        atlas.IsDisposed.Should().BeTrue();
    }

    [Fact]
    public void a_disposed_sheet_frees_its_atlas_and_draws_nothing()
    {
        //Arrange
        var sheet = Load(GfxColors.Red);
        Fill(sheet, 0);
        Draw();
        var atlas = FillAtlas(sheet.DefaultRegion);

        //Act
        sheet.Dispose();
        var after = Draw();

        //Assert
        atlas.IsDisposed.Should().BeTrue();
        after.Should().Be(Backbuffer.ClearColor);
    }

    [Fact]
    public void a_recorded_frame_can_be_drawn_after_its_sheet_was_disposed()
    {
        //Arrange
        using var gpu = new TestGpu();
        var sheet = Load(GfxColors.Red);
        Fill(sheet, 0);
        Backbuffer.EnsureInitialized(gpu.Context);
        _host.RecordGpuFrame(1, always: true);
        var atlas = FillAtlas(sheet.DefaultRegion);

        //Act - nothing was uploaded yet
        sheet.Dispose();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        using var pixels = gpu.ReadBack(Backbuffer);

        //Assert
        atlas.IsDisposed.Should().BeTrue();
        pixels.GetPixel(20, 20).Should().Be(GfxColors.Red);
        gpu.Error.Should().BeNull();
    }

    [Fact]
    public void another_graphics_device_gets_the_atlas_again()
    {
        //Arrange
        using var lost = new TestGpu();
        using var gpu = new TestGpu();
        Fill(Load(GfxColors.Red), 0);
        Backbuffer.EnsureInitialized(lost.Context);
        _host.RecordGpuFrame(1, always: true);
        lost.ReadBack(Backbuffer).Dispose();

        //Act
        Backbuffer.ReleaseGpuSurface();
        Backbuffer.EnsureInitialized(gpu.Context);
        using var shownAgain = gpu.ReadBack(Backbuffer);
        _host.RecordGpuFrame(2, always: true);
        using var next = gpu.ReadBack(Backbuffer);

        //Assert
        shownAgain.GetPixel(20, 20).Should().Be(GfxColors.Red);
        next.GetPixel(20, 20).Should().Be(GfxColors.Red);
        gpu.Error.Should().BeNull();
    }

    [Fact]
    public void a_surface_of_another_size_shows_the_atlas_again()
    {
        //Arrange
        using var gpu = new TestGpu();
        Fill(Load(GfxColors.Red), 0);
        Backbuffer.EnsureInitialized(gpu.Context);
        _host.RecordGpuFrame(1, always: true);
        gpu.ReadBack(Backbuffer).Dispose();

        //Act
        int width = Backbuffer.Width;
        _host.RequestRenderResolution(width / 2, Backbuffer.Height / 2);
        _host.RecordGpuFrame(2, always: true);
        using var pixels = gpu.ReadBack(Backbuffer);

        //Assert
        pixels.Width.Should().Be(width / 2);
        pixels.GetPixel(20, 20).Should().Be(GfxColors.Red);
        gpu.Error.Should().BeNull();
    }

    [Fact]
    public async Task a_sheet_can_change_while_frames_are_recorded()
    {
        //Arrange
        var sheet = Load(GfxColors.Red, GfxColors.Red, GfxColors.Red);
        Fill(sheet, 0);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var changes = Task.Run(() =>
        {
            for (int i = 0; !stop.IsCancellationRequested; i++)
                sheet.DefaultRegion.RegionMargin = new Spacing(i % 2 * TileSize, 0, 0, 0);
        }, TestContext.Current.CancellationToken);

        //Act
        for (int i = 0; i < 300; i++)
        {
            _host.RecordGpuFrame(i, always: true);
            Backbuffer.PlayNewestFrame();
        }

        await stop.CancelAsync();
        await changes;

        //Assert
        Draw().Should().Be(GfxColors.Red);
    }

    private Tilesheet Load(params GfxColor[] frames)
    {
        var bitmap = new GfxBitmap(frames.Length * TileSize, TileSize);

        for (int i = 0; i < frames.Length; i++)
            bitmap.Erase(frames[i], new GfxRectI(i * TileSize, 0, (i + 1) * TileSize, TileSize));

        var sheet = TilesheetRegistry.Instance.LoadFromBitmap(_name, bitmap);
        sheet.DefaultRegion.TileSize = new Size(TileSize, TileSize);
        return sheet;
    }

    private void Fill(Tilesheet sheet, int frame)
    {
        var layer = _scene.SceneLayers.Count > 0 ? _scene.SceneLayers[0] : _scene.AddLayer(8, 8, TileSize, TileSize);

        foreach (SceneLayerTile tile in layer)
            tile.CurrentFrame = sheet[frame, 0];
    }

    private static TileAtlas FillAtlas(TilesheetRegion region)
    {
        for (int i = 1; i < TilesheetRegion.TilesForAtlas; i++)
            region.GetAtlas(-1, 0, 0);

        return region.GetAtlas(-1, 0, 0)!;
    }

    private GfxColor Draw()
    {
        _host.RecordGpuFrame(1, always: true);
        using var image = Backbuffer.CaptureLastFrame();
        using var pixels = GfxBitmap.FromImage(image!);
        return pixels.GetPixel(20, 20);
    }

    private sealed class SilentAdapter(int width, int height) : RenderSurfaceAdapterBase(width, height)
    {
        public override void Present(GfxImage bufferImage, GfxRectI bufferRect, GfxRect destRect)
        {
        }
    }
}
