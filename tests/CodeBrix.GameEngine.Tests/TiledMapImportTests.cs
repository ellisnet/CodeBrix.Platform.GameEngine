using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using CodeBrix.GameEngine.Assets.Providers;
using CodeBrix.GameEngine.Assets.Tiled;
using CodeBrix.GameEngine.Drawing.Animation;
using CodeBrix.GameEngine.Drawing.Coordinates;
using CodeBrix.GameEngine.Drawing.Tilesheets;
using CodeBrix.GameEngine.Physics.Collisions;
using CodeBrix.GameEngine.Rendering;
using CodeBrix.GameEngine.Rendering.Backbuffers;
using CodeBrix.GameEngine.Scenes;
using CodeBrix.GraphicsCore.Skia;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests;

/// <summary>
/// Covers <see cref="TiledMap.ImportInto(string, Scene, TiledMapImportOptions)"/>: every tile is where Tiled draws
/// it and looks as Tiled shows it, and a map that the engine cannot show changes nothing.
/// </summary>
public class TiledMapImportTests : IDisposable
{
    private static readonly GfxColor Mark = new(255, 255, 0);

    private readonly Scene _scene = new();

    /// <summary>Clears what registered itself globally.</summary>
    public void Dispose()
    {
        _scene.Dispose();
        Scene.ClearAllScenes();
        TilesheetRegistry.Instance.Clear();
        Cycle.ClearAllAnimationCycles();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void A_map_becomes_layers_and_a_tilesheet()
    {
        //Act
        var import = ReadEverything().ImportInto("level", _scene);

        //Assert
        import.LayerNames.Should().Equal("ground", "deco");
        import.Layers.Select(layer => layer.ZOrder).Should().Equal(0, 3);
        import.Layers[0].OriginPx.Should().Be(new Point(-8, 4));
        import.Layers[1].Parallax.Should().Be(0.5f);
        import.CoordinateSystem.Should().Be(CoordinateSystemTypes.Orthogonal);
        import.MapSizePx.Should().Be(new Size(64, 48));
        import.ImageLayers.Single().Name.Should().Be("sky");
        import.ObjectGroups.Single().Objects.Count.Should().Be(8);
        import.Warnings.Should().Contain(warning => warning.Contains("0.5 horizontally and 0.25 vertically"));

        var sheet = import.Tilesheets.Single();
        sheet.Should().BeSameAs(TilesheetRegistry.Instance["level#terrain"]);
        sheet.Regions.Select(region => region.Name).Should().Equal(
            "default", "tiles", "tiles-fvd", "tiles-fh", "tiles-fhd", "tiles-fhv", "tiles-c40FF0000");

        var ground = import.Layers[0];
        ground[0, 0]!.DrawLocationWorld.Should().Be(new Rectangle(8, -4, 16, 16));
        ground[3, 2]!.CurrentFrame.XTile.Should().Be(3);
        ground[3, 2]!.CurrentFrame.YTile.Should().Be(1);
        ground[0, 1]!.CurrentFrame.GfxBitmap.Should().BeNull("the cell is empty");
    }

    [Fact]
    public void Flipped_and_turned_cells_show_their_tile_the_way_tiled_does()
    {
        //Act - the mark of the picture is in the top left corner of each tile.
        var ground = ReadEverything().ImportInto("level", _scene).Layers[0];

        //Assert
        CornerOf(ground[1, 0]!).Should().Be("top left");
        CornerOf(ground[1, 1]!).Should().Be("top right", "it is mirrored");
        CornerOf(ground[2, 1]!).Should().Be("bottom right", "it is turned round");
        CornerOf(ground[1, 2]!).Should().Be("bottom left", "it is turned to the left");
        CornerOf(ground[2, 2]!).Should().Be("top right", "it is turned to the right");
        CenterOf(ground[1, 1]!).Should().Be(TileColor(1));
        CenterOf(ground[2, 2]!).Should().Be(TileColor(0));
    }

    [Fact]
    public void The_opacity_and_the_tint_of_a_layer_are_in_its_tiles()
    {
        //Act
        var deco = ReadEverything(white: true).ImportInto("level", _scene).Layers[1];

        //Assert - half of the tint's alpha of 128
        CenterOf(deco[0, 0]!).Should().Be(new GfxColor(255, 0, 0, 64));
    }

    [Fact]
    public void Tiles_collide_by_their_properties_and_shapes()
    {
        //Act
        var ground = ReadEverything().ImportInto("level", _scene).Layers[0];

        //Assert
        ground[1, 0]!.CollisionType.Should().Be(TileCollisionType.Blocking);
        ground[2, 0]!.CollisionType.Should().Be(TileCollisionType.Trigger);
        ground[0, 0]!.CollisionType.Should().Be(TileCollisionType.None);
        ground[3, 0]!.CollisionType.Should().Be(TileCollisionType.None, "it says 'nope'");

        // The shape is 12 x 12 at 2,4 in the tile; the layer is moved by 8,-4.
        ground[1, 0]!.CollisionArea.Should().Be(new Rectangle(8 + 16 + 2, -4 + 4, 12, 12));
        ground[0, 0]!.CollisionArea.Should().Be(new Rectangle(8, -4, 16, 16));
    }

    [Fact]
    public void A_collision_shape_is_flipped_with_its_tile()
    {
        //Arrange
        string set = Set(16, 16, extra: "<tile id=\"0\"><objectgroup><object x=\"1\" y=\"2\" width=\"5\" height=\"6\"/></objectgroup></tile>");

        //Act
        var layer = Import(Orthogonal(set, $"1,{1u | TiledGid.FlipHorizontallyFlag},{1u | TiledGid.FlipVerticallyFlag},{1u | TiledGid.FlipDiagonallyFlag}")).Layers[0];

        //Assert
        layer[0, 0]!.CollisionArea.Should().Be(new Rectangle(1, 2, 5, 6));
        layer[1, 0]!.CollisionArea.Should().Be(new Rectangle(16 + 10, 2, 5, 6));
        layer[2, 0]!.CollisionArea.Should().Be(new Rectangle(32 + 1, 8, 5, 6));
        layer[3, 0]!.CollisionArea.Should().Be(new Rectangle(48 + 2, 1, 6, 5));
    }

    [Fact]
    public void Collision_shapes_that_are_not_one_rectangle_are_a_warning()
    {
        //Arrange
        string set = Set(16, 16, extra: "<tile id=\"0\"><objectgroup><object x=\"1\" y=\"2\" width=\"5\" height=\"6\"><ellipse/></object></objectgroup></tile>");

        //Act
        var import = Import(Orthogonal(set, "1,1,1,1"));

        //Assert
        import.Layers[0][0, 0]!.CollisionArea.Should().Be(new Rectangle(0, 0, 16, 16));
        import.Warnings.Should().ContainSingle().Which.Should().Contain("collision shapes other than one plain rectangle");
    }

    [Fact]
    public void The_game_can_choose_the_layers_the_collisions_and_the_place_in_the_scene()
    {
        //Arrange
        _scene.CollisionProfiles.Define("walls", "Actors");
        var asked = new List<TiledTileInfo>();

        //Act
        var import = ReadEverything().ImportInto("level", _scene, new TiledMapImportOptions
        {
            ZOrderBase = 10,
            Parallax = 0.75f,
            LayerFilter = name => name == "ground",
            ImportObjectLayers = false,
            CollisionProfileName = "walls",
            CollisionSelector = tile =>
            {
                asked.Add(tile);
                return tile.Row == 0 ? TileCollisionType.Blocking : TileCollisionType.None;
            },
        });

        //Assert
        var ground = import.Layers.Single();
        ground.ZOrder.Should().Be(10);
        ground.Parallax.Should().Be(0.75f);
        ground.DefaultTileCollisionProfile.Should().Be("walls");
        import.ObjectGroups.Should().BeEmpty();
        asked.Count.Should().Be(10);
        asked[2].TileType.Should().Be("water");
        asked[2].TilesetProperties["kind"].Should().Be("ground");
        ground[0, 0]!.CollisionType.Should().Be(TileCollisionType.Blocking);
        ground[1, 1]!.CollisionType.Should().Be(TileCollisionType.None);
    }

    [Fact]
    public void A_profile_that_is_not_there_is_refused_before_anything_changes()
    {
        //Arrange
        _scene.CollisionProfiles.Define("lost", "a group that is not there");

        //Act
        Action unknown = () => ReadEverything().ImportInto("level", _scene, new TiledMapImportOptions { CollisionProfileName = "nope" });
        Action group = () => ReadEverything().ImportInto("level", _scene, new TiledMapImportOptions { CollisionProfileName = "lost" });
        Action empty = () => ReadEverything().ImportInto("level", _scene, new TiledMapImportOptions { CollisionProfileName = " " });

        //Assert
        unknown.Should().Throw<KeyNotFoundException>();
        group.Should().Throw<KeyNotFoundException>();
        empty.Should().Throw<ArgumentException>();
        NothingChanged();
    }

    [Fact]
    public void Animated_tiles_are_listed_and_can_be_started()
    {
        //Arrange
        var import = ReadEverything().ImportInto("level", _scene);

        //Act - once as it is, and once turned round
        var plain = import.AnimatedTiles[0];
        var cycle = plain.Start("water");

        //Assert
        import.AnimatedTiles.Count.Should().Be(2);
        plain.LocalTileId.Should().Be(2);
        plain.Frames.Select(frame => (frame.Frame.XTile, frame.DurationSeconds)).Should().Equal((2, 0.2), (3, 0.3));
        plain.Tiles.Should().ContainSingle().Which.Should().BeSameAs(import.Layers[0][2, 0]);
        import.AnimatedTiles[1].Frames[0].Frame.RegionName.Should().Be("tiles-fhv");
        cycle.TotalCycleTime.Should().BeApproximately(0.5, 1e-9);
        plain.Tiles[0].TileAnimator.IsCycling.Should().BeTrue();
        plain.Tiles[0].TileAnimator.CurrentCycle.CycleKey.Should().Be("water");
    }

    [Theory]
    [InlineData("isometric", "", 64, 32, CoordinateSystemTypes.IsometricRhombic)]
    [InlineData("staggered", "staggeraxis=\"y\" staggerindex=\"odd\"", 64, 32, CoordinateSystemTypes.IsometricAxial)]
    [InlineData("staggered", "staggeraxis=\"y\" staggerindex=\"even\"", 64, 32, CoordinateSystemTypes.IsometricAxial)]
    [InlineData("hexagonal", "staggeraxis=\"x\" staggerindex=\"odd\" hexsidelength=\"16\"", 32, 28, CoordinateSystemTypes.HexAxialFlatTop)]
    [InlineData("hexagonal", "staggeraxis=\"x\" staggerindex=\"even\" hexsidelength=\"16\"", 32, 28, CoordinateSystemTypes.HexAxialFlatTop)]
    [InlineData("hexagonal", "staggeraxis=\"y\" staggerindex=\"odd\" hexsidelength=\"16\"", 28, 32, CoordinateSystemTypes.HexAxialPointedTop)]
    [InlineData("hexagonal", "staggeraxis=\"y\" staggerindex=\"even\" hexsidelength=\"16\"", 28, 32, CoordinateSystemTypes.HexAxialPointedTop)]
    public void Every_tile_of_a_map_that_is_not_orthogonal_is_where_tiled_draws_it(
        string orientation, string stagger, int width, int height, CoordinateSystemTypes system)
    {
        //Arrange
        const int columns = 5;
        const int rows = 4;
        string cells = string.Join(',', Enumerable.Range(0, columns * rows).Select(cell => cell % 4 + 1));
        string text = $"<map orientation=\"{orientation}\" {stagger} width=\"{columns}\" height=\"{rows}\" tilewidth=\"{width}\" tileheight=\"{height}\">"
            + Set(width, height)
            + $"<layer name=\"l\" width=\"{columns}\" height=\"{rows}\" offsetx=\"10\" offsety=\"20\"><data encoding=\"csv\">{cells}</data></layer></map>";
        var map = TiledMap.Parse(text);

        //Act
        var import = map.ImportInto("m", _scene, PictureOf);

        //Assert
        import.CoordinateSystem.Should().Be(system);
        import.Warnings.Should().BeEmpty();
        var layer = import.Layers[0];
        var wrong = new List<string>();
        var bounds = Rectangle.Empty;
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                var cell = map.EngineCell(map.TileLayers[0], column, row);
                var tile = layer[cell.X, cell.Y]!;
                var corner = TiledCorner(orientation, stagger, column, row, rows, width, height);
                var expected = new Rectangle(corner.X + 10, corner.Y + 20, width, height);
                bounds = bounds.IsEmpty ? expected : Rectangle.Union(bounds, expected);
                if (tile.DrawLocationWorld != expected || tile.CurrentFrame.XTile + (2 * tile.CurrentFrame.YTile) != ((row * columns) + column) % 4)
                    wrong.Add($"{column},{row}: {tile.DrawLocationWorld} instead of {expected}");
            }
        }

        wrong.Should().BeEmpty();
        import.MapSizePx.Should().Be(bounds.Size);
    }

    [Theory]
    [InlineData("orientation=\"staggered\" staggeraxis=\"x\"", "COLUMN")]
    [InlineData("orientation=\"hexagonal\" staggeraxis=\"x\" hexsidelength=\"10\"", "side of 10 pixels")]
    [InlineData("orientation=\"isometric\" infinite=\"1\"", "infinite")]
    public void A_grid_the_engine_does_not_have_is_refused_before_anything_changes(string attributes, string named)
    {
        //Arrange
        string data = attributes.Contains("infinite", StringComparison.Ordinal)
            ? "<chunk x=\"0\" y=\"0\" width=\"1\" height=\"1\">1</chunk>"
            : "1";
        var map = TiledMap.Parse($"<map {attributes} width=\"1\" height=\"1\" tilewidth=\"32\" tileheight=\"32\">{Set(32, 32)}"
            + $"<layer name=\"l\" width=\"1\" height=\"1\"><data encoding=\"csv\">{data}</data></layer></map>", "maps/a.tmx");

        //Act
        Action act = () => map.ImportInto("m", _scene, PictureOf);

        //Assert
        act.Should().Throw<UnsupportedGameAssetException>().Which.Message.Should().Contain(named).And.Contain("maps/a.tmx");
        NothingChanged();
    }

    [Fact]
    public void A_hexagonal_map_without_a_side_length_is_damaged()
    {
        //Arrange
        var map = TiledMap.Parse($"<map orientation=\"hexagonal\" width=\"1\" height=\"1\" tilewidth=\"32\" tileheight=\"32\">{Set(32, 32)}"
            + "<layer name=\"l\" width=\"1\" height=\"1\"><data encoding=\"csv\">1</data></layer></map>");

        //Act
        Action act = () => map.ImportInto("m", _scene, PictureOf);

        //Assert
        act.Should().Throw<TiledMapException>().WithMessage("*hexsidelength*");
        NothingChanged();
    }

    [Fact]
    public void Tiles_of_a_hexagonal_map_can_be_turned_by_sixties()
    {
        //Arrange - a mark at the top of the tile, in the middle
        string cells = string.Join(',', 1u, 1u | TiledGid.FlipDiagonallyFlag, 1u | TiledGid.RotateHexagonal120Flag,
            1u | TiledGid.FlipDiagonallyFlag | TiledGid.RotateHexagonal120Flag);
        var map = TiledMap.Parse("<map orientation=\"hexagonal\" staggeraxis=\"y\" hexsidelength=\"32\" width=\"4\" height=\"1\" tilewidth=\"64\" tileheight=\"64\">"
            + Set(64, 64) + $"<layer name=\"l\" width=\"4\" height=\"1\"><data encoding=\"csv\">{cells}</data></layer></map>");

        //Act
        var layer = map.ImportInto("m", _scene, _ => TiledTestFiles.Bitmap(128, 128, (x, y) =>
            Math.Abs((x % 64) - 32) < 6 && Math.Abs((y % 64) - 12) < 6 ? Mark : GfxColors.Black)).Layers[0];

        //Assert - 20 pixels from the middle, turned clockwise
        for (int column = 0; column < 4; column++)
        {
            double angle = column * Math.PI / 3;
            var tile = layer[column, 0]!.CurrentFrame.GfxBitmap!;
            tile.GetPixel(32 + (int)Math.Round(20 * Math.Sin(angle)), 32 - (int)Math.Round(20 * Math.Cos(angle)))
                .Should().Be(Mark, $"cell {column} is turned by {column * 60} degrees");
        }
    }

    [Fact]
    public void Tiles_larger_or_smaller_than_a_cell_stand_on_its_bottom_left_corner()
    {
        //Arrange
        string large = Set(24, 40, extra: "<tile id=\"0\"><objectgroup><object x=\"2\" y=\"30\" width=\"20\" height=\"10\"/></objectgroup></tile>");
        string small = Set(8, 8, firstGid: 5, name: "small");
        string moved = Set(16, 16, firstGid: 9, name: "moved", extra: "<tileoffset x=\"3\" y=\"-5\"/>");

        //Act
        var layer = Import(Orthogonal(large + small + moved, "1,5,9,0")).Layers[0];

        //Assert
        layer[0, 0]!.DrawLocationWorld.Should().Be(new Rectangle(0, -24, 24, 40));
        layer[0, 0]!.CollisionArea.Should().Be(new Rectangle(2, 6, 20, 10));
        layer[1, 0]!.DrawLocationWorld.Should().Be(new Rectangle(16, 8, 8, 8));
        layer[2, 0]!.DrawLocationWorld.Should().Be(new Rectangle(32 + 3, -5, 16, 16));
    }

    [Fact]
    public void A_map_is_drawn_with_its_sizes_offsets_and_opacity()
    {
        //Arrange - a tile of 8 x 8 in a cell of 16 x 16, moved by 3,-5, half transparent over a white tile
        string sets = Set(16, 16) + Set(8, 8, firstGid: 5, name: "small", extra: "<tileoffset x=\"3\" y=\"-5\"/>");
        string text = Orthogonal(sets, "1,1,1,1").Replace(
            "</map>",
            "<layer name=\"top\" width=\"4\" height=\"1\" opacity=\"0.5\"><data encoding=\"csv\">0,5,0,0</data></layer></map>",
            StringComparison.Ordinal);
        Engine.Instance.EngineDispatcher.BindToCurrentThread();
        Engine.Instance.EngineDispatcher.Drain();
        using var host = new RenderSurfaceHost<BitmapBackbuffer>(new SilentAdapter(64, 16));
        TiledMap.Parse(text).ImportInto("m", _scene, set => TiledTestFiles.Bitmap(
            set.TileWidth * 2, set.TileHeight * 2, (_, _) => set.Name == "small" ? GfxColors.Black : GfxColors.White));
        host.Bind(_scene, limitCameraToWorldBoundPx: false);

        //Act
        host.RenderToBackbuffer(tick: 0);
        host.Backbuffer.EndFrame();
        using var image = host.Backbuffer.Snapshot();
        using var bitmap = GfxBitmap.FromImage(image);

        //Assert
        var dark = new List<Point>();
        for (int y = 0; y < 16; y++)
        {
            for (int x = 0; x < 64; x++)
            {
                if (bitmap.GetPixel(x, y) != GfxColors.White)
                    dark.Add(new Point(x, y));
            }
        }

        (dark.Min(point => point.X), dark.Min(point => point.Y), dark.Max(point => point.X), dark.Max(point => point.Y))
            .Should().Be((19, 3, 26, 10));
        dark.Count.Should().Be(64);
        ((int)bitmap.GetPixel(20, 5).Red).Should().BeInRange(126, 129);
    }

    [Fact]
    public void The_chunks_of_an_infinite_map_keep_their_places()
    {
        //Arrange
        var map = TiledMap.Parse("<map width=\"2\" height=\"2\" tilewidth=\"16\" tileheight=\"16\" infinite=\"1\">" + Set(16, 16)
            + "<layer name=\"l\"><data encoding=\"csv\"><chunk x=\"-2\" y=\"-1\" width=\"1\" height=\"1\">1</chunk><chunk x=\"1\" y=\"1\" width=\"1\" height=\"1\">2</chunk></data></layer>"
            + "<layer name=\"empty\"><data encoding=\"csv\"/></layer></map>");

        //Act
        var layers = map.ImportInto("m", _scene, PictureOf).Layers;

        //Assert
        layers[0][0, 0]!.DrawLocationWorld.Should().Be(new Rectangle(-32, -16, 16, 16));
        layers[0][3, 2]!.DrawLocationWorld.Should().Be(new Rectangle(16, 16, 16, 16));
        layers[0][3, 2]!.CurrentFrame.XTile.Should().Be(1);
        layers.Count.Should().Be(2);
    }

    [Fact]
    public void A_tile_set_with_one_picture_per_tile_stops_only_a_layer_that_uses_it()
    {
        //Arrange
        string props = "<tileset firstgid=\"5\" name=\"props\" tilewidth=\"16\" tileheight=\"16\"><tile id=\"0\"><image source=\"a.png\"/></tile></tileset>";
        string text = Orthogonal(Set(16, 16) + props, "1,0,0,0")
            .Replace("</map>", "<layer name=\"props\" width=\"1\" height=\"1\"><data encoding=\"csv\">5</data></layer></map>", StringComparison.Ordinal);

        //Act
        Action act = () => Import(text);

        //Assert
        act.Should().Throw<UnsupportedGameAssetException>().WithMessage("*'props'*");
        NothingChanged();
        var import = TiledMap.Parse(text).ImportInto("m", _scene, PictureOf, new TiledMapImportOptions { LayerFilter = name => name != "props" });
        import.Tilesheets.Should().ContainSingle();
        import.Warnings.Should().ContainSingle().Which.Should().Contain("one image per tile");
    }

    [Fact]
    public void Cells_that_belong_to_no_tile_stay_empty()
    {
        //Act
        var import = Import(Orthogonal(Set(16, 16), "1,99,0,4"));

        //Assert
        import.Layers[0][1, 0]!.CurrentFrame.GfxBitmap.Should().BeNull();
        import.Layers[0][3, 0]!.CurrentFrame.GfxBitmap.Should().NotBeNull();
        import.Warnings.Should().ContainSingle().Which.Should().Contain("Global tile id 99");
    }

    [Fact]
    public void A_tilesheet_that_is_registered_already_is_used_again()
    {
        //Arrange
        string text = Orthogonal(Set(16, 16), "1,2,3,4");
        var first = Import(text);
        int asked = 0;

        //Act
        var second = TiledMap.Parse(text).ImportInto("m", _scene, set =>
        {
            asked++;
            return PictureOf(set);
        });

        //Assert
        second.Tilesheets[0].Should().BeSameAs(first.Tilesheets[0]);
        asked.Should().Be(0);
        second.Warnings.Should().BeEmpty();
        _scene.Count.Should().Be(2);
    }

    [Fact]
    public void The_transparent_colour_of_a_picture_is_taken_out()
    {
        //Arrange
        string set = Set(16, 16).Replace("source=\"t.png\"", "source=\"t.png\" trans=\"#ffff00\"", StringComparison.Ordinal);

        //Act
        var tile = Import(Orthogonal(set, "1,0,0,0")).Layers[0][0, 0]!;

        //Assert
        tile.CurrentFrame.GfxBitmap!.GetPixel(1, 1).Alpha.Should().Be(0);
        CenterOf(tile).Should().Be(TileColor(0));
    }

    [Fact]
    public void A_picture_that_is_too_small_or_missing_changes_nothing()
    {
        //Arrange
        string text = Orthogonal(Set(16, 16), "1,0,0,0");
        var files = new TiledTestFiles().Text("m.tmx", text);

        //Act
        Action small = () => TiledMap.Parse(text).ImportInto("m", _scene, _ => TiledTestFiles.Bitmap(20, 20));
        Action missing = () => TiledMap.Read("m.tmx", files.OpenFile).ImportInto("m", _scene);
        Action broken = () => TiledMap.Read("m.tmx", files.Text("t.png", "not a picture").OpenFile).ImportInto("m", _scene);

        //Assert
        small.Should().Throw<TiledMapException>().WithMessage("*at least 32 by 32 pixels*20 by 20*");
        missing.Should().Throw<FileNotFoundException>().Which.FileName.Should().Be("t.png");
        broken.Should().Throw<InvalidDataException>().WithMessage("*could not be decoded*");
        files.Open.Should().Be(0);
        NothingChanged();
    }

    [Fact]
    public void Numbers_that_no_tilesheet_can_have_are_refused()
    {
        //Arrange
        string text = Orthogonal(Set(16, 16).Replace("columns=\"2\"", "columns=\"2\" spacing=\"2147483647\" margin=\"2147483647\"", StringComparison.Ordinal), "1,0,0,0");
        var map = TiledMap.Parse(Orthogonal(Set(16, 16), "1,0,0,0"));
        var impossible = map with { TileLayers = [map.TileLayers[0] with { Width = 70_000, Height = 70_000 }] };

        //Act
        Action spacing = () => Import(text);
        Action size = () => impossible.ImportInto("m", _scene, PictureOf);

        //Assert
        spacing.Should().Throw<TiledMapException>().WithMessage("*spacing*");
        size.Should().Throw<TiledMapException>().WithMessage("*70000 x 70000*");
        NothingChanged();
    }

    [Fact]
    public void A_map_whose_tile_sets_were_not_read_says_what_to_call()
    {
        //Arrange
        var map = TiledMap.Parse(Orthogonal("<tileset firstgid=\"1\" source=\"t.tsx\"/>", "1,0,0,0"));

        //Act
        Action act = () => map.ImportInto("m", _scene, PictureOf);

        //Assert
        act.Should().Throw<InvalidOperationException>().WithMessage("*ReadTilesets*");
        NothingChanged();
    }

    private static TiledMap ReadEverything(bool white = false)
    {
        var files = new TiledTestFiles()
            .Text("maps/level.tmx", TiledMapTests.Everything)
            .Picture("maps/terrain.png", 69, 35, (x, y) => white ? GfxColors.White : Paint(x - 1, y - 1, 17, 17, 4));
        return TiledMap.Read("maps/level.tmx", files.OpenFile);
    }

    private static string Orthogonal(string sets, string cells) =>
        $"<map width=\"4\" height=\"1\" tilewidth=\"16\" tileheight=\"16\">{sets}<layer name=\"l\" width=\"4\" height=\"1\">"
        + $"<data encoding=\"csv\">{cells}</data></layer></map>";

    private static string Set(int width, int height, int firstGid = 1, string name = "t", string extra = "") =>
        $"<tileset firstgid=\"{firstGid}\" name=\"{name}\" tilewidth=\"{width}\" tileheight=\"{height}\" tilecount=\"4\" columns=\"2\">"
        + $"<image source=\"{name}.png\"/>{extra}</tileset>";

    private static GfxBitmap PictureOf(TiledTileset set) => TiledTestFiles.Bitmap(
        set.TileWidth * 2, set.TileHeight * 2, (x, y) => Paint(x, y, set.TileWidth, set.TileHeight, 2));

    // A tile has a colour of its own, and a mark in its top left corner.
    private static GfxColor Paint(int x, int y, int pitchX, int pitchY, int columns)
    {
        if (x < 0 || y < 0)
            return GfxColors.Magenta;
        return x % pitchX < 4 && y % pitchY < 4 ? Mark : TileColor((y / pitchY * columns) + (x / pitchX));
    }

    private static GfxColor TileColor(int tile) => new((byte)(20 + (tile * 20)), 40, 90);

    private static GfxColor CenterOf(SceneLayerTile tile)
    {
        var bitmap = tile.CurrentFrame.GfxBitmap!;
        return bitmap.GetPixel(bitmap.Width / 2, bitmap.Height / 2);
    }

    private static string CornerOf(SceneLayerTile tile)
    {
        var bitmap = tile.CurrentFrame.GfxBitmap!;
        int right = bitmap.Width - 1;
        int bottom = bitmap.Height - 1;
        return string.Join(" and ", new[] { (0, 0, "top left"), (right, 0, "top right"), (0, bottom, "bottom left"), (right, bottom, "bottom right") }
            .Where(corner => bitmap.GetPixel(corner.Item1, corner.Item2) == Mark)
            .Select(corner => corner.Item3));
    }

    // Where the Tiled editor puts the box of a cell.
    private static Point TiledCorner(string orientation, string stagger, int column, int row, int rows, int width, int height)
    {
        if (orientation == "isometric")
            return new Point(((column - row) * width / 2) + ((rows - 1) * width / 2), (column + row) * height / 2);

        bool columnsMove = stagger.Contains("\"x\"", StringComparison.Ordinal);
        int moved = (columnsMove ? column : row) % 2 == (stagger.Contains("odd", StringComparison.Ordinal) ? 1 : 0) ? 1 : 0;
        if (columnsMove)
            return new Point(column * width * 3 / 4, (row * height) + (moved * height / 2));
        return new Point((column * width) + (moved * width / 2), orientation == "staggered" ? row * height / 2 : row * height * 3 / 4);
    }

    private TiledMapImport Import(string text) => TiledMap.Parse(text).ImportInto("m", _scene, PictureOf);

    private void NothingChanged()
    {
        _scene.Count.Should().Be(0);
        TilesheetRegistry.Instance.Count.Should().Be(0);
    }

    private sealed class SilentAdapter(int width, int height) : RenderSurfaceAdapterBase(width, height)
    {
        public override void Present(GfxImage bufferImage, GfxRectI bufferRect, GfxRect destRect)
        {
        }
    }
}
