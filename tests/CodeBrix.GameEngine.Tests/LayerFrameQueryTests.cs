using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.GameEngine.Drawing;
using CodeBrix.GameEngine.Drawing.Coordinates;
using CodeBrix.GameEngine.Drawing.Direct;
using CodeBrix.GameEngine.Drawing.Sprites;
using CodeBrix.GameEngine.Drawing.Tilesheets;
using CodeBrix.GameEngine.Rendering;
using CodeBrix.GameEngine.Rendering.Backbuffers;
using CodeBrix.GameEngine.Scenes;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests;

/// <summary>
/// Validates that the tiles of a layer are not listed again while nothing has changed, and that every change that
/// can be seen is in the very next frame. The recorded frames are played on the CPU.
/// </summary>
public sealed class LayerFrameQueryTests : IDisposable
{
    private const int Width = 140;
    private const int Height = 110;
    private const int TileSize = 16;
    private const int GridSize = 12;

    private readonly RenderSurfaceHost<GpuBackbuffer> _host = new(new SilentAdapter(Width, Height));
    private readonly Scene _scene = new();
    private readonly List<IDisposable> _created = [];
    private readonly List<string> _sheets = [];
    private readonly Random _random = new(3);
    private Tilesheet _sheet = null!;
    private Tilesheet _tallSheet = null!;
    private SceneLayer _layer = null!;
    private Sprite _sprite = null!;
    private DirectRectangle _drawing = null!;

    public LayerFrameQueryTests()
    {
        _host.Bind(_scene, false);
        _host.ViewManager.ConfigureSingleFullView();
    }

    public void Dispose()
    {
        // Sprites of an earlier scene would be saved with the engine state by the tests that run later.
        SpriteManager.Instance.ClearImmediate();
        _created.ForEach(item => item.Dispose());
        _host.Dispose();
        _scene.Dispose();
        _sheets.ForEach(name => TilesheetRegistry.Instance.Remove(name, dispose: true));
    }

    /// <summary>The kinds of layers: one that is read from its grid, and three that keep a list.</summary>
    private static readonly string[] Kinds = ["grid", "isometric", "wrapped", "tile z-orders"];

    private static readonly Dictionary<string, Action<LayerFrameQueryTests>> Changes = new()
    {
        ["the camera moves"] = t => t._host.ViewManager.Views[0].Camera.SnapTo(new PointF(12, 5)),
        ["the zoom changes"] = t => t._host.ViewManager.Views[0].Viewport.SnapZoom(1.5f),
        ["the view moves"] = t => t._host.ViewManager.Views[0].Viewport.TargetRectPx = new Rectangle(20, 10, 100, 80),
        ["the view gets an offset"] = t => t._host.ViewManager.Views[0].Viewport.ScreenOffsetPx = new PointF(7, 5),
        ["the parallax changes"] = t => t._layer.Parallax = 0.5f,
        ["the origin moves"] = t => t._layer.OriginPx = new Point(9, 6),
        ["the layer slides"] = t => t._layer.EffectOffsetPx = new PointF(11, 4),
        ["the layer fades"] = t => t._layer.EffectOpacity = 0.5f,
        ["the layer is hidden"] = t => t._layer.Visible = false,
        ["the tile size changes"] = t => t._layer.SetTileSize(20, 12),
        ["the tile width changes"] = t => t._layer.TileWidth = 20,
        ["the tile height changes"] = t => t._layer.TileHeight = 12,
        ["the layout changes"] = t => t._layer.CoordinateSystemType = CoordinateSystemTypes.ObliqueRight,
        ["the wrapping changes"] = t => t._layer.WrapHorizontally = !t._layer.WrapHorizontally,
        ["the vertical wrapping changes"] = t => t._layer.WrapVertically = !t._layer.WrapVertically,
        ["a tile is hidden"] = t => t.Tile.Visible = false,
        ["a tile shows another frame"] = t => t.Tile.CurrentFrame = t._sheet[7, 0],
        ["a tile shows another sheet"] = t => t.Tile.CurrentFrame = t._tallSheet[1, 0],
        ["a tile shows nothing"] = t => t.Tile.CurrentFrame = default,
        ["a tile gets fog"] = t => t.Tile.EnableFog = true,
        ["a tile gets a Z-order"] = t => ((Tile)t.TallTile).ZOrder = -3,
        ["the grid lines are shown"] = t => t._layer.ShowGridLines = true,
        ["the overhang of a sheet changes"] = t => t._tallSheet.DefaultRegion.Overhang = new Spacing(6, 3, 0, 9),
        ["the tiles of a sheet are cut again"] = t => t._sheet.DefaultRegion.RegionMargin = new Spacing(TileSize, 0, 0, 0),
        ["a colour of a sheet is masked"] = t => t._sheet.ApplyMask(t._sheet.GfxBitmap.GetPixel(20, 5), 90),
        ["a region of a sheet is replaced"] = t => t.ReplaceRegion(),
        ["a region is replaced in the list itself"] = t => t.ReplaceRegionDirectly(),
        ["a sprite moves"] = t => t._sprite.SetPosition(new Vector2(7, 8)),
        ["a sprite is hidden"] = t => t._sprite.Visible = false,
        ["a sprite goes before a drawing"] = t => t._sprite.ZOrder = 9,
        ["a sprite goes"] = t => SpriteManager.Instance.ClearImmediate(),
        ["a drawing moves"] = t => t._drawing.WorldBounds = t.Near(-30, 12),
        ["a drawing goes behind the tiles"] = t => t._drawing.ZOrder = -9,
        ["a drawing goes to the Z-order of the tiles"] = t => t._drawing.ZOrder = 0,
        ["a drawing goes"] = t => t._drawing.Dispose(),
        ["another drawing comes"] = t => t.AddDrawing(t.Near(20, 20), 2),
        ["another sprite comes to the same place"] = t => t.AddSprite(new Vector2(10, 8), 6).RenderSize = new Size(30, 30),
    };

    public static IEnumerable<TheoryDataRow<string, string>> Cases()
        => Kinds.SelectMany(kind => Changes.Keys.Select(change => new TheoryDataRow<string, string>(kind, change)));

    [Theory]
    [MemberData(nameof(Cases))]
    public void every_change_is_in_the_next_frame(string kind, string change)
    {
        //Arrange
        Build(kind);
        Record(batches: true).Dispose();
        using var before = Record(batches: true);

        //Act
        Changes[change](this);
        using var after = Record(batches: true);
        using var expected = Record(batches: false);

        //Assert - a drawing at the Z-order of the tiles is before or behind them by its random id, and the very first
        // frame of a rectangle has one pixel more
        if (change != "a drawing goes to the Z-order of the tiles")
            CountDifferences(before, after).Should().BeGreaterThan(1);

        CountDifferences(expected, after).Should().BeLessThanOrEqualTo(1);
    }

    [Theory]
    [InlineData("grid", 0)]
    [InlineData("isometric", 1)]
    [InlineData("wrapped", 1)]
    [InlineData("tile z-orders", 1)]
    public void tiles_are_not_listed_again_while_the_list_would_be_the_same(string kind, int expected)
    {
        //Arrange
        Build(kind);

        //Act - none of this changes which tiles are drawn, or where in the world
        Record(batches: true).Dispose();
        Record(batches: true).Dispose();
        Tile.Visible = false;
        Tile.CurrentFrame = _sheet[4, 0];
        Tile.EnableFog = true;
        _sprite.SetPosition(new Vector2(7, 8));
        _drawing.WorldBounds = Near(-30, 12);
        AddDrawing(Near(20, 20), 3);
        _layer.EffectOpacity = 0.7f;
        Record(batches: true).Dispose();

        //Assert
        _layer.FrameQuery.ListCount.Should().Be(expected);
    }

    [Fact]
    public void each_view_keeps_a_list_of_its_own()
    {
        //Arrange
        Build("isometric");
        _host.ViewManager.AddView(new Rectangle(70, 0, 70, 110), 0.5f, 1);

        //Act
        for (int i = 0; i < 5; i++)
            Record(batches: true).Dispose();

        //Assert
        _layer.FrameQuery.ListCount.Should().Be(2);
    }

    [Fact]
    public void a_layer_from_a_saved_scene_knows_the_z_orders_of_its_tiles()
    {
        //Arrange
        Build("grid");
        Tile.zOrder = 2;
        bool before = _layer.HasTileZOrders;

        //Act - this is what loading does after it has filled the fields
        _layer.RehydrateAfterDeserialization();

        //Assert
        before.Should().BeFalse();
        _layer.HasTileZOrders.Should().BeTrue();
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

    private SceneLayerTile Tile => _layer[8, 9]!;

    private Rectangle Near(int x, int y) => new(Tile.DrawLocationWorld.X + x, Tile.DrawLocationWorld.Y + y, 30, 30);

    private SceneLayerTile TallTile => _layer[9, 8]!;

    private void Build(string kind)
    {
        _layer = _scene.AddLayer(
            GridSize, GridSize, TileSize, TileSize,
            coordinateSystem: kind == "isometric" ? CoordinateSystemTypes.IsometricRhombic : CoordinateSystemTypes.Orthogonal);
        _sheet = AddSheet();
        _tallSheet = AddSheet();
        _tallSheet.DefaultRegion.Overhang = new Spacing(0, 14, 0, 0);

        foreach (SceneLayerTile tile in _layer)
            tile.CurrentFrame = _sheet[_random.Next(8), 0];

        for (int i = 0; i < 12; i++)
            _layer[_random.Next(GridSize), _random.Next(GridSize)]!.CurrentFrame = _tallSheet[_random.Next(8), 0];

        Tile.CurrentFrame = _sheet[2, 0];
        TallTile.CurrentFrame = _tallSheet[3, 0];

        if (kind == "wrapped")
        {
            _layer.WrapHorizontally = true;
            _layer.WrapVertically = true;
        }
        else if (kind == "tile z-orders")
        {
            for (int i = 0; i < 20; i++)
                ((Tile)_layer[_random.Next(GridSize), _random.Next(GridSize)]!).ZOrder = _random.Next(-1, 2);

            ((Tile)TallTile).ZOrder = 0;
            ((Tile)_layer[9, 7]!).ZOrder = 0;
        }

        _sprite = AddSprite(new Vector2(10, 8), 5);
        _drawing = AddDrawing(Near(22, -10), 2);

        // Beyond the edge of the grid, so that wrapping can be seen, and away from the first cells.
        _host.ViewManager.Views[0].Camera.SnapTo(Near(-50, -40).Location);
    }

    private Sprite AddSprite(Vector2 position, int frame)
    {
        var sprite = SpriteManager.Instance.CreateSprite(_layer, _sheet[frame, 0]);
        sprite.SetPosition(position);
        sprite.Visible = true;
        _created.Add(sprite);
        return sprite;
    }

    private DirectRectangle AddDrawing(Rectangle bounds, int zOrder)
    {
        var drawing = new DirectRectangle(Color.FromArgb(200, 250, 40, 90), _host, _layer, bounds) { ZOrder = zOrder };
        _created.Add(drawing);
        return drawing;
    }

    private void ReplaceRegion()
    {
        _tallSheet.RemoveRegion(TilesheetRegion.DefaultRegionName);
        _tallSheet.AddRegion(
            TilesheetRegion.DefaultRegionName, new Rectangle(TileSize, 0, 7 * TileSize, TileSize), new Size(TileSize, TileSize), overhangPixels: new Spacing(5, 0, 0, 0));
    }

    private void ReplaceRegionDirectly()
    {
        var other = AddSheet();
        other.DefaultRegion.Overhang = new Spacing(0, 0, 9, 5);
        _tallSheet.Regions[0] = other.DefaultRegion;
    }

    private Tilesheet AddSheet()
    {
        var bitmap = new GfxBitmap(8 * TileSize, TileSize);

        // One colour for each frame: the CPU rounds between two pixels of a stretched image differently.
        for (int i = 0; i < 8; i++)
            bitmap.Erase(
                new GfxColor((byte)_random.Next(256), (byte)_random.Next(256), (byte)_random.Next(256)),
                new GfxRectI(i * TileSize, 0, (i + 1) * TileSize, TileSize));

        string name = $"query-{Guid.NewGuid():N}";
        _sheets.Add(name);
        var sheet = TilesheetRegistry.Instance.LoadFromBitmap(name, bitmap);
        sheet.DefaultRegion.TileSize = new Size(TileSize, TileSize);
        return sheet;
    }

    private GfxBitmap Record(bool batches)
    {
        var backbuffer = (GpuBackbuffer)_host.Backbuffer;
        backbuffer.DrawsTilesInBatches = batches;
        _host.RecordGpuFrame(1, always: true).Should().BeTrue();
        using var image = backbuffer.CaptureLastFrame();
        return GfxBitmap.FromImage(image!);
    }

    private sealed class SilentAdapter(int width, int height) : RenderSurfaceAdapterBase(width, height)
    {
        public override void Present(GfxImage bufferImage, GfxRectI bufferRect, GfxRect destRect)
        {
        }
    }
}
