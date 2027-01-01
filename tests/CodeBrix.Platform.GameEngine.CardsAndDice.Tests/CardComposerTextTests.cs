using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using CodeBrix.GameEngine.CardsAndDice.Assets;
using CodeBrix.GameEngine.CardsAndDice.Cards;
using CodeBrix.GameEngine.Drawing;
using CodeBrix.GraphicsCore.Skia;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.CardsAndDice.Tests;

public sealed class CardComposerTextTests : IDisposable
{
    private readonly GfxTypeface _typeface = GfxTypeface.FromFile(Path.Combine(AppContext.BaseDirectory, "ArchitectsDaughter-Regular.ttf"));

    public void Dispose() => _typeface.Dispose();

    private static CardTextBox Box(float width, CardTextAlign align = CardTextAlign.Left) =>
        new(10, 20, width, 10) { Align = align, Fill = "#fff" };

    private static string[] Lines(TextSvg text, string source) =>
        text.Layout.Lines.Select(l => source[l.TextStart..l.TextEnd]).ToArray();

    private static GfxRect Ink(TextSvg text)
    {
        using var path = GfxPath.ParseSvgPathData(text.PathData);
        return path.TightBounds;
    }

    [Fact]
    public void A_text_is_written_as_outlines_where_the_layout_put_the_glyphs()
    {
        //Arrange
        using var font = new GfxFont(_typeface, 10) { Hinting = GfxFontHinting.None, Subpixel = true, LinearMetrics = true };
        using var expected = font.GetTextPath("HE", new GfxPoint(0, 0));

        //Act
        var text = CardComposer.ComposeTextSvg(_typeface, "HE", Box(100));

        //Assert
        text.Element.Should().Be($"<path d=\"{text.PathData}\" fill=\"#fff\"/>");
        text.Layout.Glyphs.Select(g => g.GlyphId).Should().Equal(font.GetGlyphs("HE"));
        text.Layout.Glyphs[0].X.Should().Be(0);
        text.Layout.Glyphs[0].Y.Should().Be(text.Layout.Ascent);
        text.Layout.Lines[0].Baseline.Should().Be(text.Layout.Ascent);
        var ink = Ink(text);
        ink.Left.Should().BeApproximately(10 + expected.TightBounds.Left, .02f);
        ink.Right.Should().BeApproximately(10 + expected.TightBounds.Right, .1f);
        ink.Bottom.Should().BeApproximately(20 + text.Layout.Ascent + expected.TightBounds.Bottom, .02f);
        ink.Height.Should().BeApproximately(expected.TightBounds.Height, .02f);
        (text.IsCut || text.Missing.Count > 0).Should().BeFalse();
        text.Size.Should().Be(10);
    }

    [Theory]
    [InlineData(CardTextAlign.Left)]
    [InlineData(CardTextAlign.Center)]
    [InlineData(CardTextAlign.Right)]
    public void A_long_text_wraps_and_is_aligned_inside_its_box(CardTextAlign align)
    {
        //Arrange
        const string source = "a long description that wraps onto several lines";

        //Act
        var text = CardComposer.ComposeTextSvg(_typeface, source, Box(80, align));

        //Assert
        text.Layout.Lines.Count.Should().BeGreaterThan(1);
        string.Join(' ', Lines(text, source)).Should().Be(source);
        text.Layout.Fits.Should().BeTrue();
        foreach (var line in text.Layout.Lines)
        {
            line.Width.Should().BeLessThan(80.01f);
            float expected = align switch { CardTextAlign.Left => 0, CardTextAlign.Center => (80 - line.Width) / 2, _ => 80 - line.Width };
            line.X.Should().BeApproximately(expected, .001f);
        }
        var ink = Ink(text);
        ink.Left.Should().BeGreaterThan(9);
        ink.Right.Should().BeLessThan(91);
        ink.Top.Should().BeGreaterThan(19);
        ink.Bottom.Should().BeLessThan(21 + text.Layout.Height);
    }

    [Fact]
    public void Lines_end_at_line_breaks_and_after_spaces_but_not_at_a_no_break_space()
    {
        //Arrange
        const string source = "one  \r\n\ntwo\u00A0three four ";
        float together = CardComposer.ComposeTextSvg(_typeface, "two\u00A0three", Box(500)).Layout.ContentWidth;

        //Act
        var text = CardComposer.ComposeTextSvg(_typeface, source, Box(together + 1));

        //Assert
        Lines(text, source).Should().Equal("one", "", "two\u00A0three", "four");
        text.Layout.TextEnd.Should().Be(source.Length);
        text.Layout.Lines[2].Width.Should().BeApproximately(together, .001f);
        text.IsCut.Should().BeFalse();
    }

    [Fact]
    public void A_word_wider_than_the_box_is_broken_and_reported_as_cut()
    {
        //Arrange
        const string source = "incomprehensibilities";

        //Act
        var text = CardComposer.ComposeTextSvg(_typeface, source, Box(30));
        var anywhere = CardComposer.ComposeTextSvg(_typeface, source, Box(30) with { BreakAnywhere = true });

        //Assert
        text.IsCut.Should().BeTrue();
        text.Layout.Fits.Should().BeFalse();
        string.Concat(Lines(text, source)).Should().Be(source);
        anywhere.IsCut.Should().BeFalse();
        anywhere.Layout.Fits.Should().BeTrue();
        Lines(anywhere, source).Should().Equal(Lines(text, source));
    }

    [Fact]
    public void A_text_that_does_not_fit_shrinks_or_is_cut_and_tells_it()
    {
        //Arrange
        const string source = "a description far too long for one small box of two lines";
        float line = CardComposer.ComposeTextSvg(_typeface, "a", Box(60)).Layout.LineHeight;
        var box = Box(60, CardTextAlign.Center) with { Height = 2.1f * line };

        //Act
        var cut = CardComposer.ComposeTextSvg(_typeface, source, box);
        var shrunk = CardComposer.ComposeTextSvg(_typeface, source, box with { Overflow = TextOverflow.ShrinkTo(2) });
        var smallest = CardComposer.ComposeTextSvg(_typeface, source, box with { Overflow = TextOverflow.ShrinkTo(9.5f) });
        var noShrinking = CardComposer.ComposeTextSvg(_typeface, source, box with { Overflow = TextOverflow.ShrinkTo(12) });

        //Assert
        (cut.IsCut && cut.Layout.IsTruncated).Should().BeTrue();
        cut.Size.Should().Be(10);
        cut.Layout.Lines.Count.Should().Be(2);
        cut.Layout.TextEnd.Should().Be(cut.Layout.Lines[1].TextEnd);
        shrunk.IsCut.Should().BeFalse();
        shrunk.Layout.Fits.Should().BeTrue();
        (shrunk.Size < 10 && shrunk.Size >= 2).Should().BeTrue();
        (shrunk.Size * 64 % 1).Should().Be(0);
        shrunk.Layout.Height.Should().BeLessThan(box.Height!.Value + .01f);
        CardComposer.ComposeTextSvg(_typeface, source, box with { Size = shrunk.Size + 1 / 64f }).IsCut.Should().BeTrue();
        smallest.IsCut.Should().BeTrue();
        smallest.Size.Should().Be(9.5f);
        noShrinking.PathData.Should().Be(cut.PathData);
    }

    [Fact]
    public void Limits_of_lines_and_height_that_allow_no_line_show_nothing()
    {
        //Act
        var noHeight = CardComposer.ComposeTextSvg(_typeface, "text", Box(60) with { Height = 1 });
        var noLines = CardComposer.ComposeTextSvg(_typeface, "text", Box(60) with { MaxLines = 0 });
        var empty = CardComposer.ComposeTextSvg(_typeface, "", Box(60));

        //Assert
        foreach (var text in new[] { noHeight, noLines })
        {
            text.IsCut.Should().BeTrue();
            text.Element.Should().Be("");
            text.Layout.Height.Should().Be(0);
            text.Layout.TextEnd.Should().Be(0);
        }
        empty.IsCut.Should().BeFalse();
        empty.Element.Should().Be("");
        empty.Layout.Lines.Count.Should().Be(1);
    }

    [Fact]
    public void Characters_the_typeface_does_not_have_are_drawn_as_its_sign_and_reported_once()
    {
        //Act
        var text = CardComposer.ComposeTextSvg(_typeface, "a\u2603b\U0001F600\u2603", Box(200));
        var without = CardComposer.ComposeTextSvg(_typeface, "ab", Box(200));

        //Assert
        text.Missing.Should().Equal(new Rune(0x2603), new Rune(0x1F600));
        text.Layout.Glyphs.Count(g => g.IsMissing && g.GlyphId == 0).Should().Be(3);
        text.Layout.ContentWidth.Should().BeGreaterThan(without.Layout.ContentWidth + 1);
        without.Missing.Should().BeEmpty();
    }

    [Fact]
    public void Unusable_boxes_and_colors_are_refused()
    {
        //Arrange
        CardTextBox[] bad =
        [
            new(0, 0, 0, 10), new(float.NaN, 0, 10, 10), new(0, 0, 10, 0), new(0, 0, 10, float.PositiveInfinity),
            Box(10) with { Height = -1 }, Box(10) with { Height = float.NaN }, Box(10) with { MaxLines = -1 },
            Box(10) with { Fill = "red" }, Box(10) with { Fill = "#12345" }, Box(10) with { Fill = "#ggg" },
            Box(10) with { Align = (CardTextAlign)9 },
        ];

        //Assert
        foreach (var box in bad)
        {
            Action compose = () => CardComposer.ComposeTextSvg(_typeface, "x", box);
            compose.Should().Throw<ArgumentException>();
        }
        Action wrongColor = () => CardComposer.Compose(_typeface, new CardFace("T") { Accent = "#xyzxyz" });
        wrongColor.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void A_card_face_is_composed_with_every_text_in_its_box()
    {
        //Arrange
        var face = new CardFace("Fire", 6)
        {
            SymbolSvg = AssetCatalog.ReadSvg("symbols/original/fire.svg"),
            Description = "An elemental token that burns brightly across several wrapped lines",
            DescriptionAlign = CardTextAlign.Left, Accent = "#e69a70",
        };

        //Act
        var card = CardComposer.Compose(_typeface, face);

        //Assert
        card.Svg.Should().NotContain("<text");
        card.Svg.Should().NotContain("#dfbb70");
        var root = XElement.Parse(card.Svg);
        root.Attribute("viewBox")!.Value.Should().Be("0 0 250 400");
        root.Elements().Select(e => e.Name.LocalName).Should().Equal("rect", "rect", "path", "svg", "path", "path");
        root.Elements().ElementAt(3).Attribute("y")!.Value.Should().Be("108");
        foreach (var (text, box) in new[] { (card.Title, CardComposer.TitleBox), (card.Value!, CardComposer.ValueBox), (card.Description, CardComposer.DescriptionBox) })
        {
            var ink = Ink(text);
            (ink.Left >= box.Left - 1 && ink.Right <= box.Right + 1 && ink.Top >= box.Top - 1 && ink.Bottom <= box.Bottom + 1).Should().BeTrue();
        }
        card.Title.Size.Should().Be(CardComposer.TitleSize);
        card.Value!.Layout.Lines.Count.Should().Be(1);
        card.Description.Layout.Lines.Count.Should().BeGreaterThan(1);
        card.Description.Layout.Lines.All(l => l.X == 0).Should().BeTrue();
        (card.IsDescriptionCut || card.Missing.Count > 0).Should().BeFalse();
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(card.Svg));
        using var resource = SvgResource.Load(stream);
        resource.IntrinsicSize.Height.Should().Be(400);
    }

    [Fact]
    public void A_long_title_shrinks_and_a_description_too_long_is_cut_and_told()
    {
        //Arrange
        var face = new CardFace("A title much too long for the top of \u2603 one card")
        {
            Description = string.Concat(Enumerable.Repeat("word \u2603 \u2604 ", 100)), DescriptionOverflow = TextOverflow.Cut,
        };

        //Act
        var cut = CardComposer.Compose(_typeface, face);
        var shrunk = CardComposer.Compose(_typeface, face with { DescriptionOverflow = TextOverflow.ShrinkTo(CardComposer.DescriptionMinSize) });

        //Assert
        (cut.Title.Size < CardComposer.TitleSize && cut.Title.Layout.Lines.Count <= 2 && !cut.Title.IsCut).Should().BeTrue();
        cut.Value.Should().BeNull();
        cut.IsDescriptionCut.Should().BeTrue();
        cut.Description.Size.Should().Be(CardComposer.DescriptionSize);
        cut.Missing.Should().Equal(new Rune(0x2603), new Rune(0x2604));
        shrunk.IsDescriptionCut.Should().BeTrue();
        shrunk.Description.Size.Should().Be(CardComposer.DescriptionMinSize);
    }

    [Fact]
    public void A_symbol_takes_the_accent_color_and_loses_its_editor_data()
    {
        //Arrange
        const string symbol = """
            <?xml version="1.0"?><!DOCTYPE svg><svg xmlns="http://www.w3.org/2000/svg" xmlns:inkscape="http://www.inkscape.org/namespaces/inkscape"
            xmlns:xlink="http://www.w3.org/1999/xlink" viewBox="0 0 8 8" width="8" inkscape:version="1"><title>a &amp; b</title><use xlink:href="#r"/><rect id="r" width="8" height="8" fill="red" stroke="none"/></svg>
            """;

        //Act
        var card = CardComposer.Compose(_typeface, new CardFace("X") { SymbolSvg = symbol });

        //Assert
        card.Svg.Should().NotContain("inkscape");
        card.Svg.Should().Contain("<title>a &amp; b</title><use xlink:href=\"#r\" />");
        card.Svg.Should().Contain("<svg viewBox=\"0 0 8 8\" x=\"55\" y=\"108\" width=\"140\" height=\"140\">");
        card.Svg.Should().Contain("height=\"8\" fill=\"#dfbb70\" stroke=\"none\"");
        foreach (string bad in new[] { "<html/>", "not xml" })
        {
            Action compose = () => CardComposer.Compose(_typeface, new CardFace("X") { SymbolSvg = bad });
            compose.Should().Throw<ArgumentException>();
        }
    }

    [Theory]
    [InlineData(12f, "12")]
    [InlineData(12.346f, "12.35")]
    [InlineData(-.001f, "0")]
    [InlineData(.5f, "0.5")]
    [InlineData(-3.1f, "-3.1")]
    [InlineData(float.NaN, "0")]
    public void Numbers_are_rounded_to_a_hundredth(float value, string expected) => CardTextLayout.Number(value).Should().Be(expected);

    [Fact]
    public void The_calls_without_a_card_face_keep_their_own_places_and_wrapping()
    {
        //Act
        var svg = XElement.Parse(CardComposer.Compose("Fire", "symbols/original/fire.svg", 8, "A custom card with a description that is wrapped after twenty-five characters and ends after three lines"));

        //Assert
        svg.Elements().Select(e => e.Name.LocalName).Should().Equal("rect", "rect", "text", "svg", "text", "text", "text", "text");
        svg.Elements().ElementAt(3).Attribute("y")!.Value.Should().Be("115");
        svg.Elements().Where(e => e.Name.LocalName == "text").Select(e => $"{e.Attribute("x")!.Value} {e.Attribute("y")!.Value} {e.Attribute("font-size")!.Value} {e.Value}")
            .Should().Equal("125 57 28 Fire", "125 310 48 8", "125 339 12 A custom card with a", "125 356 12 description that is", "125 373 12 wrapped after twenty-five");
    }
}
