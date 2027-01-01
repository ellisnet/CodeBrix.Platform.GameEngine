using System;
using System.Linq;
using CodeBrix.GameEngine.Drawing.Direct.DrawLists;
using CodeBrix.GraphicsCore.Skia;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests;

/// <summary>
/// Covers <see cref="TextBoxLayout"/>: where lines break, alignment, the limits of lines and height, making the text smaller to
/// fit, and that a text box is drawn where its layout says.
/// </summary>
public class TextBoxLayoutTests
{
    private const double FontSize = 16;

    private static readonly GfxTypeface Typeface = GfxTypeface.Default;

    [Fact]
    public void lines_wrap_after_spaces_and_break_at_line_breaks()
    {
        //Arrange
        var width = WidthOf("one two") + 1;

        //Act
        var layout = TextBoxLayout.Create("one two three\r\nfour\n\nfive", width, Typeface, FontSize);

        //Assert
        LinesOf(layout).Should().Equal("one two", "three", "four", "", "five");
        layout.Fits.Should().BeTrue();
        layout.Truncated.Should().BeFalse();
        layout.TextEnd.Should().Be(layout.Text.Length);
    }

    [Fact]
    public void spaces_at_the_end_of_a_line_do_not_count()
    {
        //Arrange
        var width = WidthOf("one");

        //Act
        var layout = TextBoxLayout.Create("one   two  ", width + 1, Typeface, FontSize);

        //Assert
        LinesOf(layout).Should().Equal("one", "two");
        layout.Lines[0].Width.Should().BeApproximately(width, 0.01f);
    }

    [Fact]
    public void a_no_break_space_keeps_words_together()
    {
        //Arrange
        var width = WidthOf("a one") + 1;

        //Act
        var layout = TextBoxLayout.Create("a one\u00A0two", width, Typeface, FontSize);

        //Assert
        LinesOf(layout)[0].Should().Be("a");
    }

    [Fact]
    public void a_word_wider_than_the_box_is_broken_inside_itself()
    {
        //Arrange
        var width = WidthOf("mmm") + 1;

        //Act
        var layout = TextBoxLayout.Create("mmmmmmm", width, Typeface, FontSize);

        //Assert
        LinesOf(layout).Should().Equal("mmm", "mmm", "m");
        layout.Lines[0].BrokenInsideWord.Should().BeTrue();
        layout.Lines[2].BrokenInsideWord.Should().BeFalse();
        layout.Fits.Should().BeFalse();
    }

    [Fact]
    public void every_line_has_at_least_one_whole_character()
    {
        //Arrange - a letter with an accent of its own, and a character of two parts
        var text = "e\u0301\U0001D11Ex";

        //Act
        var layout = TextBoxLayout.Create(text, 0, Typeface, FontSize);

        //Assert
        LinesOf(layout).Should().Equal("e\u0301", "\U0001D11E", "x");
    }

    [Fact]
    public void breakAnywhere_breaks_between_any_two_characters_and_counts_as_fitting()
    {
        //Arrange
        var width = WidthOf("mmm") + 1;

        //Act
        var layout = TextBoxLayout.Create("mmmmm", width, Typeface, FontSize, breakAnywhere: true);

        //Assert
        LinesOf(layout).Should().Equal("mmm", "mm");
        layout.Fits.Should().BeTrue();
    }

    [Fact]
    public void alignment_puts_the_spare_width_before_or_around_a_line()
    {
        //Arrange
        var width = WidthOf("one");

        //Act
        var left = TextBoxLayout.Create("one", 200, Typeface, FontSize);
        var center = TextBoxLayout.Create("one", 200, Typeface, FontSize, GfxTextAlign.Center);
        var right = TextBoxLayout.Create("one", 200, Typeface, FontSize, GfxTextAlign.Right);

        //Assert
        left.Lines[0].X.Should().Be(0f);
        center.Lines[0].X.Should().BeApproximately((200 - width) / 2, 0.01f);
        right.Lines[0].X.Should().BeApproximately(200 - width, 0.01f);
    }

    [Fact]
    public void lines_lie_one_line_height_apart_from_the_top_of_the_box()
    {
        //Arrange + Act
        var single = TextBoxLayout.Create("a\nb\nc", 100, Typeface, FontSize);
        var wide = TextBoxLayout.Create("a\nb\nc", 100, Typeface, FontSize, lineSpacing: 2);

        //Assert
        single.Lines[0].Baseline.Should().Be(single.Ascent);
        single.Lines[2].Baseline.Should().BeApproximately(single.Ascent + (2 * single.LineHeight), 0.01f);
        single.Height.Should().BeApproximately(single.Ascent + single.Descent + (2 * single.LineHeight), 0.01f);
        wide.LineHeight.Should().BeApproximately(2 * single.LineHeight, 0.01f);
        single.Bounds(10, 20).Should().Be(GfxRect.Create(10, 20, 100, single.Height));
        single.LineBounds(1, 10, 20)!.Value.Top.Should().BeApproximately(20 + single.LineHeight, 0.01f);
        single.LineBounds(3, 0, 0).Should().BeNull();
    }

    [Fact]
    public void the_limit_of_lines_or_height_cuts_the_rest()
    {
        //Arrange
        var all = TextBoxLayout.Create("a\nb\nc", 100, Typeface, FontSize);

        //Act
        var byLines = TextBoxLayout.Create("a\nb\nc", 100, Typeface, FontSize, maxLines: 2);
        var byHeight = TextBoxLayout.Create("a\nb\nc", 100, Typeface, FontSize, maxHeight: all.Height - 1);
        var justHighEnough = TextBoxLayout.Create("a\nb\nc", 100, Typeface, FontSize, maxHeight: all.Height);
        var tooLow = TextBoxLayout.Create("a\nb\nc", 100, Typeface, FontSize, maxHeight: 1);

        //Assert
        LinesOf(byLines).Should().Equal("a", "b");
        byLines.Truncated.Should().BeTrue();
        byLines.Fits.Should().BeFalse();
        byLines.TextEnd.Should().Be(3);
        LinesOf(byHeight).Should().Equal("a", "b");
        justHighEnough.Fits.Should().BeTrue();
        tooLow.Lines.Should().BeEmpty();
        tooLow.Height.Should().Be(0f);
    }

    [Fact]
    public void shrinkToFit_finds_the_largest_size_at_which_everything_fits()
    {
        //Arrange
        const string text = "some words that need more than one line at this size";

        //Act
        var layout = TextBoxLayout.Create(text, 120, Typeface, 40, maxHeight: 60, shrinkToFit: 4);
        var larger = TextBoxLayout.Create(text, 120, Typeface, layout.Size + (1 / 64.0), maxHeight: 60);
        var hopeless = TextBoxLayout.Create(text, 120, Typeface, 40, maxHeight: 60, shrinkToFit: 30);

        //Assert
        layout.Fits.Should().BeTrue();
        layout.Size.Should().BeLessThan(40f);
        larger.Fits.Should().BeFalse();
        hopeless.Size.Should().Be(30f);
        hopeless.Truncated.Should().BeTrue();
    }

    [Fact]
    public void an_empty_text_has_one_empty_line()
    {
        //Arrange + Act
        var layout = TextBoxLayout.Create(null, 100, Typeface, FontSize);

        //Assert
        layout.Lines.Should().HaveCount(1);
        layout.ContentWidth.Should().Be(0f);
        layout.InkBounds(0, 0).Should().BeNull();
    }

    [Fact]
    public void characters_the_typeface_lacks_are_listed()
    {
        //Arrange + Act - a noncharacter: no font has it
        var layout = TextBoxLayout.Create("a\uFFFEb\uFFFE", 100, Typeface, FontSize);

        //Assert
        layout.MissingCharacters.Should().Be("\uFFFE");
    }

    [Fact]
    public void the_same_text_is_laid_out_once()
    {
        //Arrange + Act
        var first = TextBoxLayout.Create("the same text", 100, Typeface, FontSize);
        var second = TextBoxLayout.Create(new string("the same text".ToCharArray()), 100, Typeface, FontSize);

        //Assert
        second.Should().BeSameAs(first);
    }

    [Fact]
    public void a_text_box_is_drawn_where_its_layout_says()
    {
        //Arrange
        var list = new DrawList();
        var layout = list.TextBox("MM MM", 20, 30, WidthOf("MM") + 2, Typeface, FontSize, GfxColors.White, GfxTextAlign.Right);
        using var target = new RenderTarget(128, 128);

        //Act
        target.Draw(list.Publish(), GfxColors.Black);
        using var pixels = target.ToBitmap();

        //Assert
        layout.Lines.Should().HaveCount(2);
        var ink = layout.InkBounds(20, 30)!.Value;
        var lit = LitBounds(pixels);
        ((double)lit.Left).Should().BeInRange(ink.Left - 1.5, ink.Left + 1.5);
        ((double)lit.Top).Should().BeInRange(ink.Top - 1.5, ink.Top + 1.5);
        ((double)lit.Right).Should().BeInRange(ink.Right - 1.5, ink.Right + 1.5);
        ((double)lit.Bottom).Should().BeInRange(ink.Bottom - 1.5, ink.Bottom + 1.5);
    }

    [Fact]
    public void a_text_box_turns_about_its_top_left_corner()
    {
        //Arrange
        var list = new DrawList();
        list.TextBox("MMMM", 64, 64, 200, Typeface, FontSize, GfxColors.White, rotation: 180);
        using var target = new RenderTarget(128, 128);

        //Act
        target.Draw(list.Publish(), GfxColors.Black);
        using var pixels = target.ToBitmap();

        //Assert
        var lit = LitBounds(pixels);
        lit.Right.Should().BeLessThanOrEqualTo(65);
        lit.Bottom.Should().BeLessThanOrEqualTo(65);
    }

    private static float WidthOf(string text)
    {
        using var font = new GfxFont(Typeface, (float)FontSize) { Subpixel = true };
        return font.MeasureText(text);
    }

    private static string[] LinesOf(TextBoxLayout layout) =>
        layout.Lines.Select(line => layout.Text[line.TextStart..line.TextEnd]).ToArray();

    private static GfxRectI LitBounds(GfxBitmap bitmap)
    {
        var bounds = new GfxRectI(int.MaxValue, int.MaxValue, int.MinValue, int.MinValue);
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                if (bitmap.GetPixel(x, y).Red > 40)
                {
                    bounds = new GfxRectI(Math.Min(bounds.Left, x), Math.Min(bounds.Top, y), Math.Max(bounds.Right, x + 1),
                        Math.Max(bounds.Bottom, y + 1));
                }
            }
        }

        return bounds;
    }
}
