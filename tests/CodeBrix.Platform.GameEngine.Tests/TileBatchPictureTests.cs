using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.Platform.GameEngine.Drawing;
using CodeBrix.Platform.GameEngine.Drawing.Coordinates;
using CodeBrix.Platform.GameEngine.Drawing.Direct;
using CodeBrix.Platform.GameEngine.Drawing.Sprites;
using CodeBrix.Platform.GameEngine.Drawing.Tilesheets;
using CodeBrix.Platform.GameEngine.Rendering;
using CodeBrix.Platform.GameEngine.Rendering.Backbuffers;
using CodeBrix.Platform.GameEngine.Rendering.Views;
using CodeBrix.Platform.GameEngine.Scenes;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Platform.GameEngine.Tests;

/// <summary>
/// Validates that tiles drawn in batches give the picture of tiles drawn one by one, on a real graphics device
/// and when the recorded frame is played on the CPU.
/// </summary>
public sealed class TileBatchPictureTests : IDisposable
{
    private const int Width = 320;
    private const int Height = 240;
    private const int TileSize = 16;

    private readonly RenderSurfaceHost<GpuBackbuffer> _host = new(new SilentAdapter(Width, Height));
    private readonly Scene _scene = new();
    private readonly List<string> _sheets = [];
    private readonly Random _random = new(7);

    public TileBatchPictureTests()
    {
        _host.Bind(_scene, false);
        _host.ViewManager.ConfigureSingleFullView();
    }

    public void Dispose()
    {
        SpriteManager.Instance.ClearImmediate();
        _host.Dispose();
        _scene.Dispose();

        foreach (var name in _sheets)
            TilesheetRegistry.Instance.Remove(name, dispose: true);
    }

    private static readonly string[] Kinds =
    [
        "Orthogonal", "IsometricRhombic", "IsometricAxial", "HexAxialFlatTop", "HexAxialPointedTop", "ObliqueRight",
        "ObliqueLeft", "sparse", "overhang", "two sheets", "large sheet", "translucent", "tile z-orders", "wrapped",
        "wrapped hex", "sprites", "drawings", "marks", "faded", "views", "parallax",
    ];

    // At these places of the camera every tile edge is between two screen pixels.
    public static IEnumerable<TheoryDataRow<string, float>> WholePlaces()
        => Kinds.Where(kind => kind != "parallax").SelectMany(kind => new TheoryDataRow<string, float>[] { new(kind, 1f), new(kind, 2f) });

    // The smoothed lines of the marks and the effects are not the same on the GPU and the CPU, and overlapping views
    // make the GPU smooth the edges of all triangles.
    public static IEnumerable<TheoryDataRow<string, float, float>> FractionalPlaces()
        => Kinds.Where(kind => kind is not ("marks" or "faded" or "views")).SelectMany(
            kind => new TheoryDataRow<string, float, float>[] { new(kind, 1f, 24.3f), new(kind, 1.37f, 13.7f), new(kind, 0.61f, 13.7f) });

    [Theory]
    [MemberData(nameof(WholePlaces))]
    public void batched_tiles_give_the_same_picture_as_single_ones(string kind, float zoom)
    {
        //Arrange
        using var gpu = new TestGpu();
        Build(kind);
        Look(zoom, 24, 40);
        Backbuffer.EnsureInitialized(gpu.Context);
        _host.RecordGpuFrame(0, always: true);

        //Act
        Record(batches: false);
        using var expected = gpu.ReadBack(Backbuffer);
        using var expectedOnCpu = Capture();
        Record(batches: true);
        using var actual = gpu.ReadBack(Backbuffer);
        using var actualOnCpu = Capture();

        //Assert
        gpu.Error.Should().BeNull();
        CountColors(expected).Should().BeGreaterThan(kind == "sparse" ? 20 : 500);
        CountDifferences(expected, actual).Should().Be(0);

        // An overhang stretches the image, and the CPU rounds the middle between two of its pixels differently.
        if (kind != "overhang")
            CountDifferences(expectedOnCpu, actualOnCpu).Should().Be(0);
    }

    [Theory]
    [MemberData(nameof(FractionalPlaces))]
    public void between_whole_pixels_batched_tiles_look_as_the_cpu_draws_single_ones(string kind, float zoom, float camera)
    {
        //Arrange
        using var gpu = new TestGpu();
        Build(kind);
        Look(zoom, camera, camera * 1.6f);
        Backbuffer.EnsureInitialized(gpu.Context);
        _host.RecordGpuFrame(0, always: true);

        //Act
        Record(batches: false);
        using var expected = Capture();
        Record(batches: true);
        using var actual = gpu.ReadBack(Backbuffer);

        //Assert - left are the smoothed edges of sprites, and pixels in the middle between two of a tile
        gpu.Error.Should().BeNull();
        CountDifferences(expected, actual).Should().BeLessThan(Width * Height / 100);
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(0.61f)]
    [InlineData(1.37f)]
    [InlineData(3.3f)]
    public void nothing_shines_through_between_tiles(float zoom)
    {
        //Arrange - all tiles are white, so everything else is the background
        using var gpu = new TestGpu();
        var layer = _scene.AddLayer(40, 40, TileSize, TileSize);
        var bitmap = new GfxBitmap(TileSize * 2, TileSize);
        bitmap.Erase(GfxColors.White);
        var sheet = Load(bitmap);

        foreach (SceneLayerTile tile in layer)
            tile.CurrentFrame = sheet[tile.GridCoordinatesAbs.X % 2, 0];

        Backbuffer.ClearColor = GfxColors.Black;
        Backbuffer.EnsureInitialized(gpu.Context);
        int single = 0;
        int batched = 0;

        //Act
        for (int i = 0; i < 5; i++)
        {
            Look(zoom, 24 + i * 0.17f, 40 + i * 0.23f);
            Record(batches: false);
            using var before = gpu.ReadBack(Backbuffer);
            single += CountOthers(before, GfxColors.White);
            Record(batches: true);
            using var now = gpu.ReadBack(Backbuffer);
            batched += CountOthers(now, GfxColors.White);
        }

        //Assert
        single.Should().BeGreaterThan(0);
        batched.Should().Be(0);
    }

    [Fact]
    public void at_half_size_every_pixel_shows_the_later_one_of_two()
    {
        //Arrange - the middle of each screen pixel falls exactly between two pixels of a tile
        using var gpu = new TestGpu();
        var layer = _scene.AddLayer(40, 40, TileSize, TileSize);
        var sheet = Sheet(columns: 200);

        foreach (SceneLayerTile tile in layer)
            tile.CurrentFrame = sheet[_random.Next(200), _random.Next(4)];

        Look(0.5f, 0, 0);
        Backbuffer.EnsureInitialized(gpu.Context);

        //Act
        Record(batches: true);
        using var pixels = gpu.ReadBack(Backbuffer);

        //Assert
        int wrong = 0;

        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                var frame = layer[(2 * x + 1) / TileSize, (2 * y + 1) / TileSize]!.CurrentFrame;

                if (pixels.GetPixel(x, y) != frame.GfxBitmap!.GetPixel((2 * x + 1) % TileSize, (2 * y + 1) % TileSize))
                    wrong++;
            }
        }

        wrong.Should().Be(0);
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(4f)]
    public void at_the_edge_of_a_tile_its_neighbour_on_the_sheet_is_never_seen(float zoom)
    {
        //Arrange - the edges of the tiles go through the middle of the screen pixels, or just beside it
        using var gpu = new TestGpu();
        var layer = _scene.AddLayer(40, 40, TileSize, TileSize);
        var sheet = Sheet(columns: 200);

        foreach (SceneLayerTile tile in layer)
            tile.CurrentFrame = sheet[_random.Next(200), _random.Next(4)];

        Backbuffer.EnsureInitialized(gpu.Context);
        int wrong = 0;

        for (int step = -4; step <= 4; step++)
        {
            float camera = 16 + (0.5f + step / 512f) / zoom;

            //Act
            Look(zoom, camera, camera);
            Record(batches: true);
            using var pixels = gpu.ReadBack(Backbuffer);

            //Assert - which of two pixels is shown that meet in the middle of a screen pixel is up to the GPU
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    float worldX = camera + (x + 0.5f) / zoom;
                    float worldY = camera + (y + 0.5f) / zoom;
                    var actual = pixels.GetPixel(x, y);

                    if (actual != World(worldX - 0.01f, worldY - 0.01f) && actual != World(worldX + 0.01f, worldY - 0.01f)
                        && actual != World(worldX - 0.01f, worldY + 0.01f) && actual != World(worldX + 0.01f, worldY + 0.01f))
                        wrong++;
                }
            }
        }

        wrong.Should().Be(0);

        GfxColor World(float x, float y)
            => layer[(int)x / TileSize, (int)y / TileSize]!.CurrentFrame.GfxBitmap!.GetPixel((int)x % TileSize, (int)y % TileSize);
    }

    [Fact]
    public void a_frame_with_many_tiles_consists_of_few_commands()
    {
        //Arrange
        Build("Orthogonal");
        Look(0.5f, 0, 0);

        //Act
        int single = CountCommands(batches: false);
        int batched = CountCommands(batches: true);

        //Assert - 1200 images against a handful of commands
        single.Should().BeGreaterThan(1000);
        batched.Should().BeLessThan(100);
    }

    private int CountCommands(bool batches)
    {
        Record(batches);
        return Backbuffer.NewestFrameOperations;
    }

    private GpuBackbuffer Backbuffer => (GpuBackbuffer)_host.Backbuffer;

    private void Look(float zoom, float cameraX, float cameraY)
    {
        foreach (var view in _host.ViewManager.Views)
        {
            view.Viewport.SnapZoom(zoom);
            view.Camera.SnapTo(new PointF(cameraX, cameraY));
        }
    }

    private void Record(bool batches)
    {
        Backbuffer.DrawsTilesInBatches = batches;
        _host.RecordGpuFrame(1, always: true).Should().BeTrue();
    }

    private GfxBitmap Capture()
    {
        using var image = Backbuffer.CaptureLastFrame();
        return GfxBitmap.FromImage(image!);
    }

    private static int CountDifferences(GfxBitmap a, GfxBitmap b)
    {
        int count = 0;

        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
                if (a.GetPixel(x, y) != b.GetPixel(x, y))
                    count++;

        return count;
    }

    private static int CountOthers(GfxBitmap bitmap, GfxColor color)
    {
        int count = 0;

        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
                if (bitmap.GetPixel(x, y) != color)
                    count++;

        return count;
    }

    private static int CountColors(GfxBitmap bitmap)
    {
        var colors = new HashSet<GfxColor>();

        for (int y = 0; y < Height; y += 3)
            for (int x = 0; x < Width; x += 3)
                colors.Add(bitmap.GetPixel(x, y));

        return colors.Count;
    }

    private void Build(string kind)
    {
        var type = Enum.TryParse<CoordinateSystemTypes>(kind, out var parsed) ? parsed
            : kind == "wrapped hex" ? CoordinateSystemTypes.HexAxialFlatTop : CoordinateSystemTypes.Orthogonal;
        var layer = _scene.AddLayer(40, 40, TileSize, TileSize, coordinateSystem: type);
        var sheet = Sheet(kind == "large sheet" ? 300 : 24, translucent: kind == "translucent");
        if (kind == "overhang") sheet.DefaultRegion.Overhang = new Spacing(2, 20, 3, 1);
        var second = kind == "two sheets" ? Sheet(24) : sheet;

        foreach (SceneLayerTile tile in layer)
            tile.CurrentFrame = (_random.Next(3) == 0 ? second : sheet)[_random.Next(sheet.DefaultRegion.Columns), _random.Next(sheet.DefaultRegion.Rows)];

        for (int i = 0; i < 60; i++)
            layer[_random.Next(40), _random.Next(40)]!.Visible = false;

        switch (kind)
        {
            case "sparse":
                foreach (SceneLayerTile tile in layer) tile.Visible = tile.GridCoordinatesAbs.X % 7 == 3 && tile.GridCoordinatesAbs.Y % 5 == 4;
                break;
            case "tile z-orders":
                foreach (SceneLayerTile tile in layer) if (_random.Next(10) == 0) ((Tile)tile).ZOrder = _random.Next(-2, 3);
                Drawing(layer, -1); Drawing(layer, 1);
                break;
            case "wrapped": case "wrapped hex":
                layer.WrapHorizontally = true; layer.WrapVertically = true;
                Drawing(layer, 3);
                break;
            case "sprites":
                for (int i = 0; i < 30; i++)
                {
                    var sprite = SpriteManager.Instance.CreateSprite(layer, sheet[i % 5, 0]);
                    sprite.SetPosition(new System.Numerics.Vector2(_random.Next(20), _random.Next(15)));
                    sprite.Visible = true;
                    sprite.ZOrder = _random.Next(-1, 2);
                }
                break;
            case "drawings":
                for (int i = 0; i < 6; i++) Drawing(layer, i % 3 - 1);
                break;
            case "marks":
                layer.ShowGridLines = true; layer.ShowCollisionBoxes = true;
                foreach (SceneLayerTile tile in layer) { tile.EnableFog = _random.Next(4) == 0; tile.CollisionsEnabled = _random.Next(4) == 0; }
                break;
            case "faded":
                layer.EffectOpacity = 0.6f; layer.EffectOffsetPx = new PointF(5, -3); layer.EffectReveal = .8f;
                break;
            case "views":
                _host.ViewManager.AddView(new Rectangle(200, 20, 90, 90), 1f, 1);
                _host.ViewManager.AddView(new Rectangle(20, 120, 90, 90), 1f, 2);
                break;
            case "parallax":
                layer.Parallax = 0.35f; layer.OriginPx = new Point(3, 5);
                break;
        }
    }

    private void Drawing(SceneLayer layer, int z)
        => _ = new DirectRectangle(Color.FromArgb(120, 250, 40, 90), _host, layer, new Rectangle(_random.Next(150), _random.Next(100), 90, 70), "d" + _sheets.Count + _random.Next()) { ZOrder = z };

    private Tilesheet Sheet(int columns, bool translucent = false)
    {
        var bitmap = new GfxBitmap(columns * TileSize, 4 * TileSize);

        for (int y = 0; y < bitmap.Height; y++)
            for (int x = 0; x < bitmap.Width; x++)
                bitmap.SetPixel(x, y, new GfxColor((byte)_random.Next(256), (byte)_random.Next(256), (byte)_random.Next(256),
                    translucent ? (byte)_random.Next(256) : (byte)255));

        return Load(bitmap);
    }

    private Tilesheet Load(GfxBitmap bitmap)
    {
        string name = $"batch-{Guid.NewGuid():N}";
        _sheets.Add(name);
        var sheet = TilesheetRegistry.Instance.LoadFromBitmap(name, bitmap);
        sheet.DefaultRegion.TileSize = new Size(TileSize, TileSize);
        return sheet;
    }

    private sealed class SilentAdapter(int width, int height) : RenderSurfaceAdapterBase(width, height)
    {
        public override void Present(GfxImage bufferImage, GfxRectI bufferRect, GfxRect destRect)
        {
        }
    }
}
