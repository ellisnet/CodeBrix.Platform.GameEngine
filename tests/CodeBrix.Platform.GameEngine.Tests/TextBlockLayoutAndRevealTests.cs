using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.Platform.GameEngine.Drawing.Direct;
using CodeBrix.Platform.GameEngine.Rendering;
using CodeBrix.Platform.GameEngine.Rendering.Backbuffers;
using CodeBrix.Platform.GameEngine.Rendering.Views;
using CodeBrix.Platform.GameEngine.Scenes;
using CodeBrix.Platform.GameEngine.Timers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Platform.GameEngine.Tests; //was previously: Gondwana.Tests.Drawing.Direct;

/// <summary>
/// The layout of a text block fits what it is drawn with at any time, and a reveal shows and reports exactly
/// the characters it has counted. A text that is too tall can be scrolled.
/// </summary>
public class TextBlockLayoutAndRevealTests : IDisposable
{
    private readonly List<IDisposable> _created = [];
    private readonly Scene _scene = new();
    private readonly SceneLayer _layer;
    private readonly RenderSurfaceHost<BitmapBackbuffer> _host;

    /// <summary>Creates a scene with one layer on a surface that shows nothing.</summary>
    public TextBlockLayoutAndRevealTests()
    {
        _layer = _scene.AddLayer(8, 8);
        _host = new RenderSurfaceHost<BitmapBackbuffer>(new FakeRenderSurfaceAdapter());
        _host.Bind(_scene, limitCameraToWorldBoundPx: false);
        _created.Add(_host);
    }

    /// <summary>Disposes what the tests have registered in the global registries.</summary>
    public void Dispose()
    {
        for (int i = _created.Count - 1; i >= 0; i--)
            _created[i].Dispose();

        _scene.Dispose();
        Scene.ClearAllScenes();
        GC.SuppressFinalize(this);
    }

    private TextBlock NewText(int width, int height, string text, float fontSize = 16f, float? minSize = null)
    {
        var block = new TextBlock(_host, _layer, null, new Rectangle(0, 0, width, height))
            .SetFont(GfxTypeface.Default, fontSize, minSize)
            .SetColors(GfxColors.White, GfxColors.Transparent)
            .SetText(text);
        _created.Add(block);

        return block;
    }

    private string Render(TextBlock block, float zoom = 1f)
    {
        var view = _host.ViewManager.Views[0];
        view.Viewport.Zoom = zoom;
        using var buffer = new BitmapBackbuffer(256, 256) { ClearColor = GfxColors.Black };
        buffer.BeginFrame();
        RenderContext.Push(view, 0);

        try
        {
            buffer.Canvas.Clear(GfxColors.Black);
            block.Draw(buffer, new RectangleF(0, 0, block.WorldBounds.Width * zoom, block.WorldBounds.Height * zoom));
        }
        finally
        {
            RenderContext.Pop();
        }

        buffer.EndFrame();
        using var image = buffer.Snapshot();
        using var pixels = GfxBitmap.FromImage(image);

        return Convert.ToBase64String(pixels.Bytes);
    }

    // A sixteenth of a second, one step at a rate of 16 per second.
    private static long Tick(int step) => 1_000_000 + step * (HighResTimer.TicksPerSecond / 16) + step;

    [Fact]
    public void Zooming_in_and_back_restores_the_layout()
    {
        //Arrange
        var block = NewText(65, 100, "Alpha beta gamma delta");
        var before = Render(block);
        var lines = block.Lines.ToArray();

        //Act
        var zoomed = Render(block, zoom: 2f);
        var after = Render(block);

        //Assert
        lines.Length.Should().BeGreaterThan(1);
        zoomed.Should().NotBe(before);
        after.Should().Be(before);
        block.Lines.Should().Equal(lines);
    }

    [Theory]
    [InlineData(1f, 10f)]
    [InlineData(2f, 10f)]
    [InlineData(0.75f, 10.5f)]
    public void A_text_that_never_fits_is_drawn_at_the_smallest_size_every_time(float zoom, float minimum)
    {
        //Arrange
        var expected = Render(NewText(100, 8, "W", minimum), zoom);
        var block = NewText(100, 8, "W", 20f, minimum);

        //Act
        var first = Render(block, zoom);
        var second = Render(block, zoom);

        //Assert
        expected.Should().NotBe(Render(NewText(100, 8, string.Empty), zoom), "otherwise the test proves nothing");
        first.Should().Be(expected);
        second.Should().Be(expected);
    }

    [Fact]
    public void A_text_made_smaller_to_fit_looks_the_same_when_it_is_drawn_again()
    {
        //Arrange
        var block = NewText(90, 30, "WWW WWW", 20f, 8f);
        var large = Render(NewText(90, 30, "WWW WWW", 20f));

        //Act
        var first = Render(block);
        var second = Render(block);

        //Assert
        first.Should().NotBe(large);
        second.Should().Be(first);
    }

    [Theory]
    [InlineData("height")]
    [InlineData("width")]
    [InlineData("lines")]
    [InlineData("padding")]
    [InlineData("spacing")]
    public void The_layout_follows_everything_it_depends_on(string change)
    {
        //Arrange
        var block = NewText(100, 30, "W W W W W W W", 20f, 10f);
        var fresh = NewText(100, 30, "W W W W W W W", 20f, 10f);
        var before = Render(block);

        //Act
        foreach (var text in new[] { block, fresh })
        {
            if (change == "height")
                text.WorldBounds = new Rectangle(0, 0, 100, 100);
            else if (change == "width")
                text.WorldBounds = new Rectangle(0, 0, 200, 30);
            else if (change == "lines")
                text.SetMaxLines(1);
            else if (change == "padding")
                text.HorizontalPadding = 25f;
            else
                text.LineSpacingMultiplier = 0.5f;
        }

        //Assert
        var after = Render(block);
        after.Should().NotBe(before);
        after.Should().Be(Render(fresh));
    }

    [Theory]
    [InlineData("WW WW", 3, "WW")]
    [InlineData("WW WW", 4, "WW\nW")]
    [InlineData("WW\nWW", 3, "WW")]
    [InlineData("WW\r\nWW", 3, "WW")]
    [InlineData("WW\r\nWW", 4, "WW")]
    [InlineData("WW\r\nWW", 5, "WW\nW")]
    [InlineData("WW\n\nWW", 5, "WW\n\nW")]
    [InlineData("  WW WW", 2, "")]
    [InlineData("  WW WW", 5, "WW")]
    [InlineData("WW   WW", 5, "WW")]
    [InlineData("WW   WW", 6, "WW\nW")]
    [InlineData("WWWWW", 3, "WW\nW")]
    public void A_reveal_counts_the_characters_that_wrapping_leaves_out(string content, int count, string expected)
    {
        //Arrange - two letters fit on a line.
        using var font = new GfxFont { Typeface = GfxTypeface.Default, Size = 16f };
        int width = (int)MathF.Ceiling(font.MeasureText("WW")) + 1;
        var block = NewText(width, 100, content).RevealSetCount(count);

        //Act
        var picture = Render(block);

        //Assert
        picture.Should().Be(Render(NewText(width, 100, expected).EnableWrapping(false)));
    }

    [Theory]
    [InlineData("x", null)]
    [InlineData("", null)]
    [InlineData("   \t\n", null)]
    [InlineData("abcdefgh ij", "abcdefgh ")]
    [InlineData("a b c d", "a b c ")]
    public void A_new_text_during_a_word_reveal_goes_on_at_its_own_words(string replacement, string? next)
    {
        //Arrange - "one " is visible.
        var block = NewText(200, 100, "one two").StartWordReveal(16f, enablePauses: false);
        var events = Record(block);
        block.Update(Tick(0));
        block.Update(Tick(1));
        var before = events.ToArray();
        events.Clear();

        //Act
        block.SetText(replacement);

        for (int step = 2; step < 12; step++)
            block.Update(Tick(step));

        //Assert
        before.Should().Equal("revealed:one ");
        events[0].Should().Be(next is null ? "complete:" + replacement : "revealed:" + next);
        events[^1].Should().Be("complete:" + replacement);
        events.Count(text => text.StartsWith("complete:", StringComparison.Ordinal)).Should().Be(1);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void A_handler_may_end_the_reveal_or_start_another_one(bool words, bool stop)
    {
        //Arrange
        var block = NewText(200, 100, "one two");
        bool handled = false;
        block.TextRevealed += _ =>
        {
            if (handled)
                return;

            handled = true;

            if (stop)
                block.RevealStop();
            else
                block.SetText("AB").StartTypewriter(16f, enablePauses: false);
        };
        var completions = new List<string>();
        block.TextRevealComplete += completions.Add;

        if (words)
            block.StartWordReveal(16f, enablePauses: false);
        else
            block.StartTypewriter(16f, enablePauses: false);

        //Act
        for (int step = 0; step < 8; step++)
            block.Update(Tick(step));

        //Assert
        completions.Should().Equal(stop ? "one two" : "AB");
    }

    [Theory]
    [InlineData(TextBlock.VerticalAlign.Top, 1f)]
    [InlineData(TextBlock.VerticalAlign.Center, 1f)]
    [InlineData(TextBlock.VerticalAlign.Bottom, 1f)]
    [InlineData(TextBlock.VerticalAlign.Bottom, 2f)]
    public void A_scrolled_text_shows_its_first_lines_at_0_and_its_last_lines_at_the_end(
        TextBlock.VerticalAlign align, float zoom)
    {
        //Arrange - bounds of exactly three lines.
        int height = (int)MathF.Ceiling(LineHeight() * 3);
        var block = NewText(100, height, "A\nB\nC\nD\nE").SetAlignment(GfxTextAlign.Left, align);

        //Act
        float end = block.MeasureMaximumVerticalScrollOffsetPx();
        block.VerticalScrollOffsetPx = 0f;
        var first = Render(block, zoom);
        block.VerticalScrollOffsetPx = end;
        var last = Render(block, zoom);
        block.VerticalScrollOffsetPx = float.MaxValue;
        var beyond = Render(block, zoom);

        //Assert
        end.Should().BeApproximately(LineHeight() * 5 - height, 0.01f);
        first.Should().Be(Render(NewText(100, height, "A\nB\nC\nD\nE"), zoom));
        last.Should().Be(Render(NewText(100, height, "A\nB\nC\nD\nE")
            .SetAlignment(GfxTextAlign.Left, TextBlock.VerticalAlign.Bottom), zoom));
        beyond.Should().Be(last);
        first.Should().NotBe(last);
    }

    [Fact]
    public void A_text_that_fits_is_not_scrolled()
    {
        //Arrange
        var block = NewText(100, 100, "A").SetAlignment(GfxTextAlign.Left, TextBlock.VerticalAlign.Bottom);
        var before = Render(block);

        //Act
        block.VerticalScrollOffsetPx = 20f;

        //Assert
        block.MeasureMaximumVerticalScrollOffsetPx().Should().Be(0f);
        Render(block).Should().Be(before);
    }

    [Fact]
    public void The_scroll_range_follows_text_padding_line_limit_and_smallest_size()
    {
        //Arrange
        float line = LineHeight();
        var block = NewText(100, 40, "A\nB\nC\nD\nE");
        var before = Render(block);

        //Act
        float all = block.MeasureMaximumVerticalScrollOffsetPx();
        float padded = block.SetPadding(0f, 5f).MeasureMaximumVerticalScrollOffsetPx();
        float limited = block.SetPadding(0f, 0f).SetMaxLines(4).MeasureMaximumVerticalScrollOffsetPx();
        float shrunk = block.SetMaxLines(null).SetFont(GfxTypeface.Default, 16f, 2f).MeasureMaximumVerticalScrollOffsetPx();
        block.SetFont(GfxTypeface.Default, 16f);
        Action negative = () => block.VerticalScrollOffsetPx = -1f;
        Action notANumber = () => block.VerticalScrollOffsetPx = float.NaN;

        //Assert
        all.Should().BeApproximately(line * 5 - 40, 0.01f);
        padded.Should().BeApproximately(all + 10f, 0.01f);
        limited.Should().BeApproximately(all - line, 0.01f);
        shrunk.Should().Be(0f);
        Render(block).Should().Be(before, "measuring changes nothing");
        negative.Should().Throw<ArgumentOutOfRangeException>();
        notANumber.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public async Task A_text_can_be_set_and_measured_while_it_is_drawn()
    {
        //Arrange
        string[] texts = ["A", "A\nB\nC\nD\nE", "one two three four five six seven\neight nine ten", ""];
        var block = NewText(60, 40, texts[0]).SetFont(GfxTypeface.Default, 16f, 12f);
        block.VerticalScrollOffsetPx = 0f;
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var game = Task.Run(() =>
        {
            for (int i = 0; !stop.IsCancellationRequested; i++)
            {
                block.SetText(texts[i % texts.Length]);
                block.VerticalScrollOffsetPx = block.MeasureMaximumVerticalScrollOffsetPx();
            }
        }, TestContext.Current.CancellationToken);

        //Act
        for (int i = 0; i < 2000; i++)
            Render(block);

        await stop.CancelAsync();
        await game;
        block.SetText(texts[1]).VerticalScrollOffsetPx = 0f;

        //Assert
        Render(block).Should().Be(Render(NewText(60, 40, texts[1]).SetFont(GfxTypeface.Default, 16f, 12f)));
    }

    private static float LineHeight()
    {
        using var font = new GfxFont { Typeface = GfxTypeface.Default, Size = 16f };

        return font.Metrics.Descent - font.Metrics.Ascent + font.Metrics.Leading;
    }

    private static List<string> Record(TextBlock block)
    {
        var events = new List<string>();
        block.TextRevealed += text => events.Add("revealed:" + text);
        block.TextRevealComplete += text => events.Add("complete:" + text);

        return events;
    }

    private sealed class FakeRenderSurfaceAdapter() : RenderSurfaceAdapterBase(64, 64)
    {
        public override void Present(GfxImage bufferImage, GfxRectI bufferRect, GfxRect destRect)
        {
        }
    }
}
