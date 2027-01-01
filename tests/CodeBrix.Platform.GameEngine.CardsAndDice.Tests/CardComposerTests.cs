using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.Platform.GameEngine.CardsAndDice.Cards;
using CodeBrix.Platform.GameEngine.Drawing;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Platform.GameEngine.CardsAndDice.Tests;

public class CardComposerTests
{
    [Fact]
    public void Composer_escapes_content_and_loads_as_an_svg()
    {
        var text = CardComposer.Compose("Fire & <Ice>", "symbols/original/fire.svg", 8, "A custom card");
        text.Should().Contain("&amp;");
        text.Should().NotContain("<image");
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text));
        using var svg = SvgResource.Load(stream);
        svg.IntrinsicSize.Width.Should().Be(250);
        svg.IntrinsicSize.Height.Should().Be(400);
    }

    private static GfxTypeface LoadTypeface() =>
        GfxTypeface.FromFile(Path.Combine(AppContext.BaseDirectory, "ArchitectsDaughter-Regular.ttf"));

    private static XElement[] Elements(string svg, string name) =>
        XElement.Parse(svg).Elements().Where(e => e.Name.LocalName == name).ToArray();

    [Fact]
    public void Composer_with_a_typeface_writes_outlines_and_names_no_font()
    {
        // Arrange
        using var typeface = LoadTypeface();

        // Act
        var svg = CardComposer.Compose(typeface, "Fire & <Ice>", "symbols/original/fire.svg", 8, "A custom card", accent: "#80c6dd");

        // Assert
        svg.Should().NotContain("<text");
        svg.Should().NotContain("font-family");
        var paths = Elements(svg, "path");
        paths.Length.Should().Be(3);
        paths.All(p => p.Attribute("fill")!.Value == "#80c6dd").Should().BeTrue();
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(svg));
        using var resource = SvgResource.Load(stream);
        resource.IntrinsicSize.Width.Should().Be(250);
        resource.IntrinsicSize.Height.Should().Be(400);
    }

    [Fact]
    public void Composer_with_a_typeface_centers_every_text_on_its_baseline()
    {
        // Arrange
        using var typeface = LoadTypeface();

        // Act
        var svg = CardComposer.Compose(typeface, "HEH", "symbols/original/fire.svg", 8, "HEH");

        // Assert
        var bounds = Elements(svg, "path").Select(p => { using var path = GfxPath.ParseSvgPathData(p.Attribute("d")!.Value); return path.TightBounds; }).ToArray();
        bounds.Length.Should().Be(3);
        foreach (var box in bounds) Math.Abs(box.MidX - 125).Should().BeLessThan(3f);
        Math.Abs(bounds[0].Bottom - 57).Should().BeLessThan(3f);
        Math.Abs(bounds[1].Bottom - 310).Should().BeLessThan(3f);
        Math.Abs(bounds[2].Bottom - 339).Should().BeLessThan(3f);
        (bounds[0].Height > bounds[2].Height).Should().BeTrue();
    }

    [Fact]
    public void Composer_with_a_typeface_leaves_out_texts_without_a_visible_glyph()
    {
        // Arrange
        using var typeface = LoadTypeface();

        // Act
        var svg = CardComposer.Compose(typeface, " ", "symbols/original/fire.svg", 8);

        // Assert
        Elements(svg, "path").Length.Should().Be(1);
    }

    [Fact]
    public void Composer_with_a_typeface_rejects_null_and_invalid_colors()
    {
        // Arrange
        using var typeface = LoadTypeface();

        // Act
        Action withoutTypeface = () => CardComposer.Compose(null!, "Fire", "symbols/original/fire.svg", 8);
        Action withWrongColor = () => CardComposer.Compose(typeface, "Fire", "symbols/original/fire.svg", 8, accent: "gold-ish");

        // Assert
        withoutTypeface.Should().Throw<ArgumentNullException>();
        withWrongColor.Should().Throw<ArgumentException>();
    }
}
