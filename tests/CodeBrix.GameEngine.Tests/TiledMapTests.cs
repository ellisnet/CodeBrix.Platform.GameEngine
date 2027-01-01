using System;
using System.Buffers.Binary;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using CodeBrix.GameEngine.Assets.Providers;
using CodeBrix.GameEngine.Assets.Tiled;
using CodeBrix.GameEngine.Files;
using CodeBrix.GraphicsCore.Skia;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests;

/// <summary>
/// Covers <see cref="TiledMap"/> and <see cref="TiledTileset"/> as readers: what the Tiled editor writes arrives
/// complete, and what is damaged or too large says what is wrong instead of taking memory.
/// </summary>
public class TiledMapTests : IDisposable
{
    /// <summary>A map with something of everything.</summary>
    internal const string Everything = """
        <?xml version="1.0" encoding="UTF-8"?>
        <map version="1.10" tiledversion="1.11.0" orientation="orthogonal" renderorder="right-down" width="4" height="3" tilewidth="16" tileheight="16" infinite="0" backgroundcolor="#203040" nextlayerid="5" nextobjectid="9">
         <properties><property name="music" value="sector1.ogg"/><property name="gravity" type="float" value="9.8"/></properties>
         <tileset firstgid="1" name="terrain" tilewidth="16" tileheight="16" spacing="1" margin="1" tilecount="8" columns="4">
          <image source="terrain.png" width="69" height="35"/>
          <properties><property name="kind" value="ground"/></properties>
          <tile id="1"><properties><property name="collision" value="Blocking "/></properties>
           <objectgroup draworder="index"><object id="1" x="2" y="4" width="12" height="12"/></objectgroup></tile>
          <tile id="2" type="water"><properties><property name="collision" value="trigger"/></properties>
           <animation><frame tileid="2" duration="200"/><frame tileid="3" duration="300"/></animation></tile>
          <tile id="3"><properties><property name="collision" value="nope"/></properties></tile>
         </tileset>
         <layer id="1" name="ground" width="4" height="3" offsetx="8" offsety="-4">
          <data encoding="csv">
        1,2,3,4,
        0,2147483650,3221225475,0,
        5,1610612737,2684354561,8
        </data>
         </layer>
         <objectgroup id="2" name="spawns" offsetx="3" offsety="5" color="#00ff00" draworder="index">
          <object id="1" name="player" type="spawn" x="20" y="30"><point/><properties><property name="facing" value="right"/></properties></object>
          <object id="2" name="zone" x="0" y="0" width="32" height="16" rotation="45"/>
          <object id="3" x="1" y="2" width="10" height="5"><ellipse/></object>
          <object id="4" x="5" y="5"><polygon points="0,0 10,0 5,8"/></object>
          <object id="5" x="5" y="5"><polyline points="0,0 4,4"/></object>
          <object id="6" x="0" y="40" width="64" height="20"><text fontfamily="Space" pixelsize="12" wrap="1" color="#ff0000" halign="center">Hello &amp; welcome</text></object>
          <object id="7" gid="2147483651" x="16" y="48" width="16" height="16" visible="0"/>
          <object id="8" template="door.tx" x="0" y="0"/>
         </objectgroup>
         <imagelayer id="3" name="sky" repeatx="1"><image source="sky.png" width="320" height="200"/></imagelayer>
         <layer id="4" name="deco" width="4" height="3" opacity="0.5" tintcolor="#80ff0000" visible="1" parallaxx="0.5" parallaxy="0.25">
          <data><tile gid="4"/><tile/><tile gid="1"/></data>
         </layer>
        </map>
        """;

    private readonly IGameFileSource _before = GameFiles.Source;

    /// <summary>Gives the game its own files back.</summary>
    public void Dispose()
    {
        GameFiles.Source = _before;
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void A_map_is_read_completely()
    {
        //Act
        var map = TiledMap.Parse(Everything, "maps/level.tmx");

        //Assert
        map.DocumentPath.Should().Be("maps/level.tmx");
        map.Orientation.Should().Be(TiledOrientation.Orthogonal);
        map.RenderOrder.Should().Be(TiledRenderOrder.RightDown);
        (map.Width, map.Height, map.TileWidth, map.TileHeight).Should().Be((4, 3, 16, 16));
        map.Version.Should().Be("1.10");
        map.TiledVersion.Should().Be("1.11.0");
        map.BackgroundColor.Should().Be(new GfxColor(0xFF203040));
        map.Infinite.Should().BeFalse();
        map.HexSideLength.Should().BeNull();
        map.Properties.GetString("music").Should().Be("sector1.ogg");
        map.Properties.GetDouble("gravity").Should().Be(9.8);
        map.Properties["MUSIC"].Should().Be("sector1.ogg");

        var ground = map.FindTileLayer("ground")!;
        ground.Gids.Length.Should().Be(12);
        (ground.OffsetX, ground.OffsetY).Should().Be((8f, -4f));
        ground.Encoding.Should().Be("csv");
        TiledGid.GetTileId(ground.GidAt(1, 1)).Should().Be(2u);
        TiledGid.IsFlippedHorizontally(ground.GidAt(1, 1)).Should().BeTrue();
        ground.GidAt(0, 1).Should().Be(0u);
        ground.GidAt(9, 9).Should().Be(0u);

        var deco = map.FindTileLayer("deco")!;
        deco.Gids.Should().Equal(4u, 0u, 1u, 0u, 0u, 0u, 0u, 0u, 0u, 0u, 0u, 0u);
        map.Warnings.Should().Contain(warning => warning.Contains("holds 3 of its 12 cells"));
        deco.DocumentIndex.Should().Be(3);
        deco.TintColor.Should().Be(new GfxColor(0x80FF0000));
        deco.Opacity.Should().Be(0.5f);

        map.Warnings.Should().Contain(warning => warning.Contains("door.tx"));
        map.Warnings.Should().Contain(warning => warning.Contains("Image layer 'sky'"));
        var sky = map.ImageLayers.Single();
        (sky.RepeatX, sky.RepeatY, sky.DocumentIndex).Should().Be((true, false, 2));
        sky.Image!.Source.Should().Be("sky.png");
        sky.Image.FileName.Should().Be("maps/sky.png");
        map.FindObjectGroup("spawns").Should().NotBeNull();
        map.FindTileLayer("spawns").Should().BeNull();
        map.FindObjectGroup("nope").Should().BeNull();
    }

    [Fact]
    public void Objects_come_with_their_shapes_texts_and_tiles()
    {
        //Act
        var group = TiledMap.Parse(Everything).ObjectGroups.Single();
        TiledObject Item(int id) => group.Objects.Single(item => item.Id == id);

        //Assert
        group.Offset.Should().Be(new PointF(3f, 5f));
        group.Id.Should().Be(2);
        group.DocumentIndex.Should().Be(1);
        group.Color.Should().Be(new GfxColor(0xFF00FF00));
        group.DrawOrder.Should().Be("index");

        Item(1).Shape.Should().Be(TiledShape.Point);
        Item(1).Type.Should().Be("spawn");
        Item(1).Properties["facing"].Should().Be("right");
        Item(1).Bounds.Should().Be(new RectangleF(20f, 30f, 0f, 0f), "the offset of the group is not worked in");
        Item(2).Rotation.Should().Be(45f);
        Item(2).Shape.Should().Be(TiledShape.Rectangle);
        Item(3).Shape.Should().Be(TiledShape.Ellipse);
        Item(4).Shape.Should().Be(TiledShape.Polygon);
        Item(4).Points.Should().Equal(new PointF(0f, 0f), new PointF(10f, 0f), new PointF(5f, 8f));
        Item(5).Shape.Should().Be(TiledShape.Polyline);
        Item(5).Points.Should().Equal(new PointF(0f, 0f), new PointF(4f, 4f));

        var text = Item(6).Text!;
        Item(6).Shape.Should().Be(TiledShape.Text);
        (text.Text, text.FontFamily, text.PixelSize, text.Wrap).Should().Be(("Hello & welcome", "Space", 12f, true));
        (text.HorizontalAlignment, text.VerticalAlignment, text.Bold).Should().Be(("center", "top", false));
        text.Color.Should().Be(new GfxColor(0xFFFF0000));

        var tile = Item(7).Tile!;
        Item(7).Shape.Should().Be(TiledShape.Tile);
        Item(7).Gid.Should().Be(2147483651u);
        Item(7).Visible.Should().BeFalse();
        (tile.LayerName, tile.TilesetName, tile.GlobalTileId, tile.LocalTileId).Should().Be(("spawns", "terrain", 3, 2));
        (tile.FlippedHorizontally, tile.FlippedVertically).Should().Be((true, false));
        tile.TileType.Should().Be("water");
        tile.TilesetProperties["kind"].Should().Be("ground");
        Item(8).Template.Should().Be("door.tx");
        Item(1).Tile.Should().BeNull();
    }

    [Fact]
    public void The_files_of_a_map_are_asked_for_by_their_names_relative_to_the_file_that_names_them()
    {
        //Arrange
        var files = new TiledTestFiles()
            .Text("maps/town/a.tmx", MapOf("<tileset firstgid=\"1\" source=\"../../sets/ground.tsx\"/>", "1"))
            .Text("sets/ground.tsx", """<tileset tilewidth="8" tileheight="8" tilecount="4" columns="2"><image source=".\pictures\ground.png" width="16" height="16"/></tileset>""");

        //Act
        var map = TiledMap.Read("maps/town/a.tmx", files.OpenFile);

        //Assert
        files.Opened.Should().Equal("maps/town/a.tmx", "sets/ground.tsx");
        files.Open.Should().Be(0, "the engine disposes the streams");
        var set = map.Tilesets.Single();
        (set.Name, set.IsRead, set.Source, set.DocumentPath).Should().Be(("ground", true, "../../sets/ground.tsx", "sets/ground.tsx"));
        set.Image!.FileName.Should().Be("sets/pictures/ground.png");
    }

    [Fact]
    public void Without_a_function_the_files_of_the_game_are_read()
    {
        //Arrange
        var files = new TiledTestFiles()
            .Text("a.tmx", MapOf("<tileset firstgid=\"1\" source=\"ground.tsx\"/>", "1"))
            .Text("ground.tsx", """<tileset tilewidth="8" tileheight="8" tilecount="4" columns="2"><image source="g.png"/></tileset>""");
        GameFiles.Source = new FilesOfTheGame(files);

        //Act
        var map = TiledMap.Read("a.tmx");
        using var stream = files.OpenFile("a.tmx");
        var again = TiledMap.Read(stream);

        //Assert
        map.Tilesets.Single().Columns.Should().Be(2);
        again.Tilesets.Single().Columns.Should().Be(2);
        stream.CanRead.Should().BeTrue("a stream of the game stays open");
    }

    [Fact]
    public void A_name_that_leaves_the_files_of_the_game_is_refused()
    {
        //Arrange
        string text = MapOf("<tileset firstgid=\"1\" source=\"../../secret.tsx\"/>", "1");

        //Act
        Action act = () => TiledMap.Parse(text, "maps/a.tmx").ReadTilesets();

        //Assert
        act.Should().Throw<TiledMapException>().WithMessage("*../../secret.tsx*").Which.DocumentPath.Should().Be("maps/a.tmx");
    }

    [Fact]
    public void A_missing_tile_set_is_an_error_that_names_it()
    {
        //Arrange
        var files = new TiledTestFiles().Text("a.tmx", MapOf("<tileset firstgid=\"1\" source=\"gone.tsx\"/>", "1"));

        //Act
        Action act = () => TiledMap.Read("a.tmx", files.OpenFile);

        //Assert
        act.Should().Throw<FileNotFoundException>().Which.FileName.Should().Be("gone.tsx");
    }

    [Fact]
    public void Parsing_alone_lists_the_tile_sets_and_reading_them_comes_later()
    {
        //Arrange
        string text = MapOf("<tileset firstgid=\"1\" source=\"t.tsx\"/>", "1",
            "<objectgroup name=\"o\"><object id=\"3\" gid=\"2\"/><object id=\"4\" gid=\"9\"/></objectgroup>");
        var files = new TiledTestFiles().Text("t.tsx", SetOf("t", 4, 2));

        //Act
        var map = TiledMap.Parse(text);
        var complete = map.ReadTilesets(files.OpenFile);

        //Assert
        map.Tilesets.Single().IsRead.Should().BeFalse();
        map.Warnings.Should().BeEmpty();
        map.ObjectGroups[0].Objects[0].Tile.Should().BeNull();
        complete.Tilesets.Single().TileCount.Should().Be(4);
        complete.ObjectGroups[0].Objects[0].Tile!.LocalTileId.Should().Be(1);
        complete.ObjectGroups[0].Objects[1].Tile.Should().BeNull();
        complete.Warnings.Should().ContainSingle().Which.Should().Contain("Object 4").And.Contain("global tile id 9");
    }

    [Fact]
    public void The_tile_set_of_a_cell_is_found_whatever_order_the_map_lists_them_in()
    {
        //Arrange
        var map = TiledMap.Parse(MapOf(
            SetOf("late", 4, 2).Replace("<tileset", "<tileset firstgid=\"5\"", StringComparison.Ordinal)
            + SetOf("early", 4, 2).Replace("<tileset", "<tileset firstgid=\"1\"", StringComparison.Ordinal), "0"));

        //Assert
        map.Tilesets.Select(set => set.Name).Should().Equal("late", "early");
        map.TilesetFor(0u).Should().BeNull();
        map.TilesetFor(4u)!.Name.Should().Be("early");
        map.TilesetFor(5u | TiledGid.FlipVerticallyFlag)!.Name.Should().Be("late");
        map.TilesetFor(9u).Should().BeNull();
        map.TileInfo(6u | TiledGid.FlipVerticallyFlag)!.LocalTileId.Should().Be(1);
        map.TileInfo(6u | TiledGid.FlipVerticallyFlag)!.FlippedVertically.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("zlib")]
    [InlineData("gzip")]
    public void Base64_data_is_read_as_it_is_and_unpacked(string compression)
    {
        //Arrange
        uint[] cells = [1u, 2u, 0u, 1u | TiledGid.FlipVerticallyFlag];
        string text = Base64(cells, compression);

        //Act
        var layer = ReadCells($"<data encoding=\"base64\" compression=\"{compression}\">\n  {text[..5]}\n {text[5..]}\n</data>");
        var withoutPadding = ReadCells($"<data encoding=\"base64\" compression=\"{compression}\">{text.TrimEnd('=')}</data>");

        //Assert
        layer.Gids.Should().Equal(cells);
        layer.Encoding.Should().Be("base64");
        withoutPadding.Gids.Should().Equal(cells);
    }

    [Fact]
    public void Zlib_data_of_another_program_is_read()
    {
        //Act
        var layer = ReadCells("<data encoding=\"base64\" compression=\"zlib\">eNpjZGBgYGKAAEYgBgAAPAAF</data>");

        //Assert
        layer.Gids.Should().Equal(1u, 2u, 0u, 1u);
    }

    [Theory]
    [InlineData("<data encoding=\"base64\" compression=\"zstd\">KLUv/SAA</data>", "'zstd'")]
    [InlineData("<data encoding=\"base64\" compression=\"lz4\">eJw=</data>", "'lz4'")]
    [InlineData("<data encoding=\"hex\">00</data>", "'hex'")]
    [InlineData("<data compression=\"zlib\"><tile gid=\"1\"/></data>", "names no encoding")]
    public void A_way_of_writing_that_is_not_known_is_named_with_those_that_are(string data, string named)
    {
        //Act
        Action act = () => ReadCells(data);

        //Assert
        act.Should().Throw<TiledMapException>().WithMessage("*layer 'l'*").Which.Message.Should()
            .Contain(named).And.Contain("CSV and base64").And.Contain("zlib or gzip");
    }

    [Theory]
    [InlineData("<data encoding=\"csv\">1,2,0</data>", "3 tile values but its size calls for 4")]
    [InlineData("<data encoding=\"csv\">1,2,0,1,1</data>", "5 tile values")]
    [InlineData("<data encoding=\"csv\"></data>", "0 tile values")]
    [InlineData("<data encoding=\"csv\">1,,0,1</data>", "the tile value ''")]
    [InlineData("<data encoding=\"csv\">1,x,0,1</data>", "the tile value 'x'")]
    [InlineData("<data encoding=\"csv\">1,-2,0,1</data>", "the tile value '-2'")]
    [InlineData("<data encoding=\"csv\">1,4294967296,0,1</data>", "the tile value '4294967296'")]
    [InlineData("<data><tile gid=\"1\"/><tile/><tile/><tile/><tile/></data>", "more tiles than its 4 cells")]
    [InlineData("<data><tile gid=\"x\"/></data>", "gid=\"x\"")]
    [InlineData("<data encoding=\"base64\">AQAAAA==</data>", "4 bytes of tile data but its size calls for 16")]
    [InlineData("<data encoding=\"base64\">T*==</data>", "not valid base64")]
    [InlineData("<data encoding=\"base64\" compression=\"zlib\">eJw=</data>", "tile data")]
    [InlineData("<data encoding=\"base64\" compression=\"gzip\">eJw=</data>", "tile data")]
    [InlineData("<data encoding=\"base64\" compression=\"zlib\">AQAAAAIAAAAAAAAAAQAAAA==</data>", "could not be decompressed")]
    [InlineData("", "no tile data")]
    public void Damaged_layer_data_is_refused(string data, string named)
    {
        //Act
        Action act = () => ReadCells(data);

        //Assert
        act.Should().Throw<TiledMapException>().Which.Message.Should().Contain(named);
    }

    [Theory]
    [InlineData("zlib")]
    [InlineData("gzip")]
    public void Packed_data_is_unpacked_only_as_far_as_the_layer_has_cells(string compression)
    {
        //Arrange
        string text = Base64(new uint[4_000_000], compression); // a few kilobytes that hold sixteen million bytes

        //Act
        long before = GC.GetAllocatedBytesForCurrentThread();
        Action act = () => ReadCells($"<data encoding=\"base64\" compression=\"{compression}\">{text}</data>");

        //Assert
        act.Should().Throw<TiledMapException>().Which.Message.Should().Contain("more tile data than the 16 bytes");
        (GC.GetAllocatedBytesForCurrentThread() - before).Should().BeLessThan(2_000_000);
    }

    [Fact]
    public void Layer_groups_are_opened_up()
    {
        //Arrange
        string text = """
            <map width="1" height="1" tilewidth="8" tileheight="8">
            <group id="9" name="outer" offsetx="5" offsety="6" opacity="0.5" parallaxx="0.5" parallaxy="0.5">
             <group id="10" name="inner" offsetx="1" visible="0">
              <layer id="1" name="deep" width="1" height="1" opacity="0.5" parallaxx="0.5" parallaxy="0.5"><data encoding="csv">1</data></layer>
             </group>
             <objectgroup id="2" name="things" offsety="1"/>
             <imagelayer id="4" name="sky" opacity="0.5"/>
            </group>
            <layer id="3" name="top" width="1" height="1"><data encoding="csv">1</data></layer>
            </map>
            """;

        //Act
        var map = TiledMap.Parse(text);

        //Assert
        var deep = map.TileLayers[0];
        (deep.OffsetX, deep.OffsetY, deep.Opacity, deep.Visible).Should().Be((6f, 6f, 0.25f, false));
        (deep.ParallaxX, deep.ParallaxY).Should().Be((0.25f, 0.25f));
        deep.GroupPath.Should().Equal("outer", "inner");
        map.ObjectGroups[0].Offset.Should().Be(new PointF(5f, 7f));
        map.ObjectGroups[0].DocumentIndex.Should().Be(1);
        map.ObjectGroups[0].GroupPath.Should().Equal("outer");
        map.ImageLayers[0].Opacity.Should().Be(0.25f);
        map.TileLayers[1].DocumentIndex.Should().Be(3);
        map.TileLayers[1].GroupPath.Should().BeEmpty();
    }

    [Fact]
    public void The_chunks_of_an_infinite_map_become_one_layer()
    {
        //Arrange
        string text = """
            <map width="10" height="10" tilewidth="8" tileheight="8" infinite="1">
            <layer id="1" name="l" width="4" height="4"><data encoding="csv">
            <chunk x="-2" y="-2" width="2" height="2">1,0,0,2</chunk>
            <chunk x="0" y="0" width="2" height="2">3,0,0,4</chunk>
            </data></layer>
            <layer id="2" name="empty" width="4" height="4"><data encoding="csv"/></layer></map>
            """;

        //Act
        var map = TiledMap.Parse(text);

        //Assert
        map.Infinite.Should().BeTrue();
        var layer = map.TileLayers[0];
        (layer.StartColumn, layer.StartRow, layer.Width, layer.Height, layer.IsChunked).Should().Be((-2, -2, 4, 4, true));
        layer.Gids.Should().Equal(1u, 0u, 0u, 0u, 0u, 2u, 0u, 0u, 0u, 0u, 3u, 0u, 0u, 0u, 0u, 4u);
        (map.TileLayers[1].Width, map.TileLayers[1].Height).Should().Be((0, 0));
    }

    [Fact]
    public void A_tile_set_works_out_what_its_document_leaves_out()
    {
        //Arrange
        string text = """
            <?xml version="1.0" encoding="UTF-8"?>
            <!DOCTYPE tileset SYSTEM "http://mapeditor.org/dtd/1.0/map.dtd">
            <tileset version="1.10" name="" tilewidth="16" tileheight="16" spacing="1" margin="2" objectalignment="center">
             <tileoffset x="0" y="-4"/>
             <image source="tiles.png" width="71" height="37" trans="ff00ff"/>
             <tile id="1" type="water" probability="0.5">
              <properties><property name="collision" value="trigger"/></properties>
              <animation><frame tileid="1" duration="100"/><frame tileid="2" duration="250"/></animation>
              <objectgroup draworder="index"><object id="1" x="2" y="3" width="10" height="11"/></objectgroup>
             </tile>
            </tileset>
            """;

        //Act
        var set = TiledTileset.Parse(text, "sets/terrain.tsx");

        //Assert
        set.Name.Should().Be("terrain", "a set without a name has that of its file");
        (set.Columns, set.TileCount).Should().Be((4, 8));
        set.DeclaredColumns.Should().Be(0, "the document does not state it");
        set.TileOffset.Should().Be(new Point(0, -4));
        set.ObjectAlignment.Should().Be("center");
        set.Image!.TransparentColor.Should().Be(new GfxColor(0xFFFF00FF));
        set.IsImageCollection.Should().BeFalse();
        var tile = set.FindTile(1)!;
        (tile.Type, tile.Probability, tile.HasCollisionShapes).Should().Be(("water", 0.5, true));
        tile.Animation.Should().Equal(new TiledFrame(1, 0.1), new TiledFrame(2, 0.25));
        tile.Collision!.Objects.Single().Bounds.Should().Be(new RectangleF(2f, 3f, 10f, 11f));
        set.FindTile(2).Should().BeNull();
    }

    [Fact]
    public void A_tile_set_with_one_picture_per_tile_is_known_as_such()
    {
        //Act
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(
            """<tileset name="props" tilewidth="32" tileheight="48" tilecount="0" columns="0"><tile id="0"><image source="a.png" width="32" height="48"/></tile><tile id="3"><image source="b.png"/></tile></tileset>"""));
        var set = TiledTileset.Read(stream, "sets/props.tsx");

        //Assert
        set.IsImageCollection.Should().BeTrue();
        set.TileCount.Should().Be(4);
        set.FindTile(3)!.Image!.FileName.Should().Be("sets/b.png");
    }

    [Fact]
    public void Properties_keep_the_types_they_were_written_with()
    {
        //Arrange
        string text = """
            <map width="1" height="1" tilewidth="1" tileheight="1"><properties>
              <property name="s" value="hi"/>
              <property name="multi">line one
            line two</property>
              <property name="i" type="int" value="-3"/>
              <property name="f" type="float" value="2.5"/>
              <property name="b" type="bool" value="true"/>
              <property name="c" type="color" value="#ff0000ff"/>
              <property name="none" type="color" value=""/>
              <property name="file" type="file" value="a.png"/>
              <property name="o" type="object" value="12"/>
              <property name="cls" type="class" propertytype="Door"><properties><property name="locked" type="bool" value="false"/></properties></property>
            </properties></map>
            """;

        //Act
        var properties = TiledMap.Parse(text).Properties;

        //Assert
        properties.GetString("s").Should().Be("hi");
        properties.GetString("multi").Should().Be("line one\nline two");
        properties.GetInt("i").Should().Be(-3);
        properties.GetDouble("i").Should().Be(-3.0);
        properties.GetDouble("f").Should().Be(2.5);
        properties.GetBool("b").Should().BeTrue();
        properties.GetColor("c").Should().Be(new GfxColor(0xFF0000FF));
        properties.GetColor("none").Should().BeNull();
        properties.GetString("c").Should().Be("#ff0000ff");
        properties.Find("file")!.Type.Should().Be(TiledPropertyType.File);
        properties.GetInt("o").Should().Be(12);
        properties.Find("cls")!.CustomType.Should().Be("Door");
        properties.Find("cls")!.Members.GetBool("locked").Should().BeFalse();
        properties.GetString("cls").Should().BeNull();
        properties.GetBool("s").Should().BeNull();
        properties.GetInt("gone").Should().BeNull();
        properties.Count.Should().Be(10);
        properties.Keys.Should().Contain("multi");
        properties.Select(pair => pair.Value).Should().BeEquivalentTo(properties.Values);
        TiledProperties.From(properties).Should().BeSameAs(properties);
        TiledProperties.From(new System.Collections.Generic.Dictionary<string, string> { ["a"] = "1" }).GetString("A").Should().Be("1");
    }

    [Theory]
    [InlineData("<property name=\"i\" type=\"int\" value=\"x\"/>", "'i'")]
    [InlineData("<property name=\"i\" type=\"int\" value=\"1.5\"/>", "'i'")]
    [InlineData("<property name=\"f\" type=\"float\" value=\"\"/>", "'f'")]
    [InlineData("<property name=\"b\" type=\"bool\" value=\"maybe\"/>", "'b'")]
    [InlineData("<property name=\"c\" type=\"color\" value=\"#12345\"/>", "'c'")]
    [InlineData("<property name=\"c\" type=\"color\" value=\"#gggggg\"/>", "'c'")]
    [InlineData("<property value=\"x\"/>", "without a name")]
    public void A_property_that_does_not_fit_its_type_is_refused(string property, string named)
    {
        //Act
        Action act = () => TiledMap.Parse(
            $"<map width=\"1\" height=\"1\" tilewidth=\"1\" tileheight=\"1\"><properties>{property}</properties></map>");

        //Assert
        act.Should().Throw<TiledMapException>().Which.Message.Should().Contain(named);
    }

    [Theory]
    [InlineData("<tileset/>", "'map'")]
    [InlineData("<map", "not valid XML")]
    [InlineData("", "is empty")]
    [InlineData("<map orientation=\"spiral\" width=\"1\" height=\"1\" tilewidth=\"1\" tileheight=\"1\"/>", "'spiral'")]
    [InlineData("<map height=\"1\" tilewidth=\"1\" tileheight=\"1\"/>", "no width")]
    [InlineData("<map width=\"1\" height=\"1\" tilewidth=\"0\" tileheight=\"1\"/>", "tilewidth=\"0\"")]
    [InlineData("<map width=\"x\" height=\"1\" tilewidth=\"1\" tileheight=\"1\"/>", "not a whole number")]
    [InlineData("<map width=\"-1\" height=\"1\" tilewidth=\"1\" tileheight=\"1\"/>", "whole number of 0 or more")]
    [InlineData("<map width=\"1\" height=\"1\" tilewidth=\"1\" tileheight=\"1\"><tileset firstgid=\"0\" name=\"t\" tilewidth=\"1\" tileheight=\"1\"/></map>", "firstgid")]
    [InlineData("<map width=\"1\" height=\"1\" tilewidth=\"1\" tileheight=\"1\"><objectgroup opacity=\"NaN\"/></map>", "opacity=\"NaN\"")]
    [InlineData("<map width=\"1\" height=\"1\" tilewidth=\"1\" tileheight=\"1\"><objectgroup><object><polygon points=\"1 2\"/></object></objectgroup></map>", "not a point")]
    [InlineData("<!DOCTYPE map [<!ENTITY a \"1\">]><map width=\"&a;\" height=\"1\" tilewidth=\"1\" tileheight=\"1\"/>", "not valid XML")]
    public void A_damaged_document_says_what_is_wrong_and_which_document_it_is(string text, string named)
    {
        //Act
        Action act = () => TiledMap.Parse(text, "maps/a.tmx");

        //Assert
        var error = act.Should().Throw<TiledMapException>().Which;
        error.Message.Should().Contain(named).And.Contain("maps/a.tmx");
        error.DocumentPath.Should().Be("maps/a.tmx");
    }

    [Fact]
    public void An_unknown_render_order_is_only_a_warning()
    {
        //Act
        var map = TiledMap.Parse("<map width=\"1\" height=\"1\" tilewidth=\"1\" tileheight=\"1\" renderorder=\"zigzag\"/>");

        //Assert
        map.RenderOrder.Should().Be(TiledRenderOrder.RightDown);
        map.Warnings.Should().ContainSingle().Which.Should().Contain("zigzag");
        TiledMap.Parse("<map width=\"1\" height=\"1\" tilewidth=\"1\" tileheight=\"1\" renderorder=\"left-up\"/>")
            .RenderOrder.Should().Be(TiledRenderOrder.LeftUp);
    }

    [Theory]
    [InlineData("<chunk x=\"-2147483648\" y=\"0\" width=\"16\" height=\"1\">1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1</chunk><chunk x=\"2147483632\" y=\"0\" width=\"16\" height=\"1\">1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1</chunk>", "box round its chunks")]
    [InlineData("<chunk x=\"0\" y=\"0\" width=\"65536\" height=\"65536\">1</chunk>", "into one layer")]
    [InlineData("<chunk x=\"0\" y=\"0\" width=\"65535\" height=\"65535\">1</chunk>", "into one layer")]
    [InlineData("<chunk x=\"0\" y=\"0\" width=\"2147483647\" height=\"2147483647\">1</chunk>", "into one layer")]
    [InlineData("<chunk x=\"0\" y=\"0\" width=\"2147483647\" height=\"1\">1</chunk>", "into one layer")]
    [InlineData("<chunk x=\"0\" y=\"0\" width=\"4294967295\" height=\"1\">1</chunk>", "not a whole number")]
    [InlineData("<chunk x=\"0\" y=\"0\" width=\"2048\" height=\"2048\">1</chunk>", "1 tile values")]
    public void Chunks_that_are_too_large_or_too_far_apart_are_refused_without_taking_memory(string chunks, string named)
    {
        //Arrange
        string text = $"<map width=\"4\" height=\"3\" tilewidth=\"16\" tileheight=\"16\" infinite=\"1\"><layer name=\"g\"><data encoding=\"csv\">{chunks}</data></layer></map>";

        //Act
        long before = GC.GetAllocatedBytesForCurrentThread();
        Action act = () => TiledMap.Parse(text);

        //Assert
        act.Should().Throw<TiledMapException>().Which.Message.Should().Contain(named);
        (GC.GetAllocatedBytesForCurrentThread() - before).Should().BeLessThan(2_000_000);
    }

    [Fact]
    public void Layers_that_are_too_large_together_are_refused()
    {
        //Arrange
        string layers = string.Concat(Enumerable.Repeat(
            "<layer name=\"l\" width=\"2048\" height=\"2048\"><data></data></layer>", 3));
        string chunks = string.Concat(Enumerable.Range(0, 3).Select(
            index => $"<chunk x=\"{index * 2048}\" y=\"0\" width=\"2048\" height=\"1000\"/>"));

        //Act
        Action map = () => TiledMap.Parse($"<map width=\"2048\" height=\"2048\" tilewidth=\"16\" tileheight=\"16\">{layers}</map>");
        Action layer = () => TiledMap.Parse($"<map infinite=\"1\" tilewidth=\"16\" tileheight=\"16\"><layer name=\"l\"><data>{chunks}</data></layer></map>");

        //Assert
        map.Should().Throw<TiledMapException>().Which.Message.Should().Contain("from one map");
        layer.Should().Throw<TiledMapException>().Which.Message.Should().Contain("goes over the limit");
    }

    [Fact]
    public void Groups_and_classes_that_are_nested_without_end_are_refused()
    {
        //Arrange
        const int depth = 20_000;
        string groups = string.Concat(Enumerable.Repeat("<group>", depth)) + string.Concat(Enumerable.Repeat("</group>", depth));
        string classes = string.Concat(Enumerable.Repeat("<properties><property name=\"p\" type=\"class\">", depth))
            + string.Concat(Enumerable.Repeat("</property></properties>", depth));

        //Act
        Action act = () => TiledMap.Parse($"<map width=\"1\" height=\"1\" tilewidth=\"1\" tileheight=\"1\">{groups}</map>");
        Action properties = () => TiledMap.Parse($"<map width=\"1\" height=\"1\" tilewidth=\"1\" tileheight=\"1\">{classes}</map>");

        //Assert
        act.Should().Throw<TiledMapException>().Which.Message.Should().Contain("deep");
        properties.Should().Throw<TiledMapException>().Which.Message.Should().Contain("deep");
    }

    [Fact]
    public void The_largest_numbers_do_not_overflow()
    {
        //Arrange
        const string largest = "2147483647";

        //Act
        var collection = TiledTileset.Parse($"<tileset tilewidth=\"16\" tileheight=\"16\"><tile id=\"{largest}\"/></tileset>");
        var spaced = TiledTileset.Parse(
            $"<tileset tilewidth=\"{largest}\" tileheight=\"1\" spacing=\"{largest}\" margin=\"{largest}\"><image source=\"t.png\" width=\"{largest}\" height=\"{largest}\"/></tileset>");
        var tiny = TiledTileset.Parse(
            $"<tileset tilewidth=\"1\" tileheight=\"1\"><image source=\"t.png\" width=\"{largest}\" height=\"{largest}\"/></tileset>");

        //Assert
        collection.TileCount.Should().Be(int.MaxValue);
        (spaced.Columns, spaced.TileCount).Should().Be((0, 0));
        (tiny.Columns, tiny.TileCount).Should().Be((int.MaxValue, int.MaxValue));
    }

    /// <summary>Writes a map of one cell.</summary>
    /// <param name="sets">The tile sets.</param>
    /// <param name="cell">The cell.</param>
    /// <param name="more">What else is in the map.</param>
    /// <returns>The document.</returns>
    private static string MapOf(string sets, string cell, string more = "") =>
        $"<map width=\"1\" height=\"1\" tilewidth=\"8\" tileheight=\"8\">{sets}<layer name=\"l\" width=\"1\" height=\"1\">" +
        $"<data encoding=\"csv\">{cell}</data></layer>{more}</map>";

    private static string SetOf(string name, int tiles, int columns) =>
        $"<tileset name=\"{name}\" tilewidth=\"8\" tileheight=\"8\" tilecount=\"{tiles}\" columns=\"{columns}\">" +
        $"<image source=\"{name}.png\"/></tileset>";

    private static TiledTileLayer ReadCells(string data) => TiledMap.Parse(
        $"<map width=\"2\" height=\"2\" tilewidth=\"8\" tileheight=\"8\"><layer name=\"l\" width=\"2\" height=\"2\">{data}</layer></map>")
        .TileLayers.Single();

    private static string Base64(uint[] cells, string compression)
    {
        byte[] bytes = new byte[cells.Length * 4];
        for (int index = 0; index < cells.Length; index++)
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(index * 4), cells[index]);

        using var target = new MemoryStream();
        using (Stream packed = compression switch
        {
            "zlib" => new ZLibStream(target, CompressionLevel.Optimal, leaveOpen: true),
            "gzip" => new GZipStream(target, CompressionLevel.Optimal, leaveOpen: true),
            _ => new BufferedStream(target),
        })
        {
            packed.Write(bytes);
            packed.Flush();
            return compression.Length == 0 ? Convert.ToBase64String(target.ToArray()) : Finish(packed, target);
        }
    }

    private static string Finish(Stream packed, MemoryStream target)
    {
        packed.Dispose();
        return Convert.ToBase64String(target.ToArray());
    }

    private sealed class FilesOfTheGame(TiledTestFiles files) : IGameFileSource
    {
        public bool Exists(string name) => true;

        public Stream OpenRead(string name) => files.OpenFile(name);

        public System.Collections.Generic.IReadOnlyList<string> ListFiles(string folder) => [];
    }
}
