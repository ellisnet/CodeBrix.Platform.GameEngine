using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using CodeBrix.GameEngine.Drawing.Direct.DrawLists;
using CodeBrix.GameEngine.Drawing.Tilesheets;
using CodeBrix.GraphicsCore.Skia;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests;

/// <summary>Covers <see cref="TextureAtlas"/>.</summary>
public class TextureAtlasTests : IDisposable
{
    private const string Ships = """
        <?xml version="1.0" encoding="utf-8"?>
        <TextureAtlas imagePath="sheet.png">
          <SubTexture name="beam0.png" x="2" y="1" width="3" height="4"/>
          <SubTexture name="ship.png" x="8" y="0" width="8" height="8" frameX="-2" frameY="-1" frameWidth="12" frameHeight="10"/>
        </TextureAtlas>
        """;

    /// <summary>Clears what registered itself globally.</summary>
    public void Dispose()
    {
        TilesheetRegistry.Instance.Clear();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void The_pictures_of_an_atlas_are_read_with_what_was_cut_off()
    {
        //Act
        var atlas = TextureAtlas.Parse(Ships, "images/ships/a.xml");

        //Assert
        atlas.ImagePath.Should().Be("sheet.png");
        atlas.ImageFileName.Should().Be("images/ships/sheet.png");
        atlas.SubTextures.Should().Equal(
            new SubTexture("beam0.png", new Rectangle(2, 1, 3, 4)),
            new SubTexture("ship.png", new Rectangle(8, 0, 8, 8), new Rectangle(-2, -1, 12, 10)));
        atlas.Find("ship.png")!.Area.X.Should().Be(8);
        atlas.Find("gone").Should().BeNull();
        atlas.Warnings.Should().BeEmpty();
    }

    [Fact]
    public void What_is_wrong_with_one_picture_does_not_stop_the_others()
    {
        //Arrange
        const string text = """
            <TextureAtlas>
              <SubTexture x="0" y="0" width="1" height="1"/>
              <SubTexture name="word" x="a" y="0" width="1" height="1"/>
              <SubTexture name="empty" x="0" y="0" width="0" height="1"/>
              <SubTexture name="good" x="1" y="2" width="3" height="4"/>
              <SubTexture name="good" x="5" y="6" width="7" height="8"/>
              <SubTexture name="turned" x="0" y="0" width="1" height="1" rotated="true"/>
            </TextureAtlas>
            """;

        //Act
        var atlas = TextureAtlas.Parse(text);

        //Assert
        atlas.SubTextures.Select(picture => picture.Name).Should().Equal("good", "turned");
        atlas.Find("good")!.Area.Should().Be(new Rectangle(1, 2, 3, 4));
        atlas.Repeated.Should().ContainSingle().Which.Area.X.Should().Be(5);
        foreach (string named in new[] { "names no image", "no name", "'word'", "'empty'", "'good'", "'turned'" })
            atlas.Warnings.Should().Contain(warning => warning.Contains(named));
        atlas.Warnings.Count.Should().Be(6);
    }

    [Theory]
    [InlineData("<map/>", "'map'")]
    [InlineData("<TextureAtlas", "not valid XML")]
    [InlineData("", "not valid XML")]
    public void A_document_that_is_no_atlas_is_refused(string text, string named)
    {
        //Act
        Action act = () => TextureAtlas.Parse(text, "a.xml");

        //Assert
        act.Should().Throw<InvalidDataException>().Which.Message.Should().Contain(named).And.Contain("a.xml");
    }

    [Fact]
    public void A_document_that_is_nested_without_end_is_refused()
    {
        //Arrange
        string text = "<TextureAtlas>" + string.Concat(Enumerable.Repeat("<a>", 20_000)) + string.Concat(Enumerable.Repeat("</a>", 20_000)) + "</TextureAtlas>";

        //Act
        Action act = () => TextureAtlas.Parse(text);

        //Assert
        act.Should().Throw<InvalidDataException>().WithMessage("*too deep*");
    }

    [Fact]
    public void An_atlas_becomes_a_tilesheet_with_one_region_per_picture()
    {
        //Arrange
        var files = new TiledTestFiles()
            .Text("images/ships.xml", Ships)
            .Picture("images/sheet.png", 16, 8, (x, y) => new GfxColor((byte)(x * 10), (byte)(y * 10), 0));

        //Act
        var sheet = TextureAtlas.Read("images/ships.xml", files.OpenFile).RegisterTilesheet("ships");

        //Assert
        files.Opened.Should().Equal("images/ships.xml", "images/sheet.png");
        files.Open.Should().Be(0);
        sheet.Should().BeSameAs(TilesheetRegistry.Instance["ships"]);
        sheet.Regions.Select(region => region.Name).Should().Equal("default", "beam0.png", "ship.png");
        var picture = sheet.GetRegion("beam0.png")!.GetBitmap(0, 0)!;
        (picture.Width, picture.Height).Should().Be((3, 4));
        picture.GetPixel(0, 0).Should().Be(new GfxColor(20, 10, 0));
        var library = new DrawImageLibrary();
        library.Preload("ships", ["beam0.png", "ship.png"]).Should().Be(2, "draw lists know the pictures by the same names");
    }

    [Fact]
    public void A_picture_beyond_the_image_gets_no_region()
    {
        //Arrange
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(Ships));
        var atlas = TextureAtlas.Read(stream);

        //Act
        var sheet = atlas.RegisterTilesheet("ships", TiledTestFiles.Bitmap(10, 8));

        //Assert
        sheet.GetRegion("ship.png").Should().BeNull();
        sheet.GetRegion("beam0.png").Should().NotBeNull();
        atlas.OutsideOf(new Size(10, 8)).Should().ContainSingle().Which.Name.Should().Be("ship.png");
        atlas.OutsideOf(new Size(16, 8)).Should().BeEmpty();
    }

    [Fact]
    public void An_atlas_that_names_no_image_needs_one_from_the_game()
    {
        //Arrange
        var atlas = TextureAtlas.Parse("<TextureAtlas><SubTexture name=\"a\" x=\"0\" y=\"0\" width=\"1\" height=\"1\"/></TextureAtlas>");

        //Act
        Action act = () => atlas.RegisterTilesheet("a");

        //Assert
        act.Should().Throw<InvalidOperationException>().WithMessage("*names no image*");
        atlas.RegisterTilesheet("a", TiledTestFiles.Bitmap(2, 2)).GetRegion("a").Should().NotBeNull();
    }
}
