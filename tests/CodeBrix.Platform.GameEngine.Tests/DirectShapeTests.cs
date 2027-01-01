using System;
using System.Drawing;
using System.Linq;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.Platform.GameEngine.Drawing.Direct;
using CodeBrix.Platform.GameEngine.Rendering;
using CodeBrix.Platform.GameEngine.Rendering.Backbuffers;
using CodeBrix.Platform.GameEngine.Rendering.Views;
using CodeBrix.Platform.GameEngine.Scenes;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Platform.GameEngine.Tests;

/// <summary>
/// Covers the geometric direct drawings (line, polyline, polygon, ellipse, path): what they paint, that
/// they stay inside their bounds, that changes are painted, and that wrong input changes nothing.
/// </summary>
public class DirectShapeTests : IDisposable
{
    private const string SquarePath = "M 0 0 L 10 0 L 10 10 L 0 10 Z";

    private readonly TestRenderSurfaceHost _host = new();
    private readonly BitmapBackbuffer _backbuffer = new(40, 40);
    private readonly Rectangle _bounds = new(0, 0, 40, 40);
    private readonly View _view;

    /// <summary>Creates a host with one view of the size of the test image.</summary>
    public DirectShapeTests()
    {
        _host.ViewManager.AddView(_bounds);
        _view = _host.ViewManager.Views[^1];
    }

    /// <summary>Disposes everything that registered itself globally, and the test image.</summary>
    public void Dispose()
    {
        foreach (var drawing in DirectDrawingManager.Instance.GetDrawingsForView(_view).ToArray())
            drawing.Dispose();

        _host.Dispose();
        _backbuffer.Dispose();
        Scene.ClearAllScenes();
        GC.SuppressFinalize(this);
    }

    private static readonly PointF[] Corners = [new(0f, 0f), new(1f, 0f), new(1f, 1f), new(0f, 1f)];

    private GfxColor PixelOf(DirectDrawingBase drawing, int x, int y, Rectangle? destination = null)
    {
        _backbuffer.Canvas.Clear(GfxColors.Black);
        drawing.Draw(_backbuffer, destination ?? _bounds);
        using var image = _backbuffer.Snapshot();
        using var pixels = GfxBitmap.FromImage(image);

        return pixels.GetPixel(x, y);
    }

    private DirectDrawingMovableBase Create(string shape) => shape switch
    {
        "line" => new DirectLine(Color.Red, _host, _view, _bounds).SetStrokeWidth(4f),
        "polyline" => new DirectPolyline(Color.Red, _host, _view, _bounds, [new(0f, 0f), new(1f, 1f)]).SetStrokeWidth(4f),
        "polygon" => new DirectPolygon(Color.Red, _host, _view, _bounds, Corners).SetFillColor(Color.Red),
        "ellipse" => new DirectEllipse(Color.Red, _host, _view, _bounds).SetFillColor(Color.Red),
        "path" => new DirectPath(Color.Red, _host, _view, _bounds, SquarePath).SetFillColor(Color.Red),
        _ => throw new ArgumentOutOfRangeException(nameof(shape))
    };

    [Theory]
    [InlineData("line")]
    [InlineData("polyline")]
    [InlineData("polygon")]
    [InlineData("ellipse")]
    [InlineData("path")]
    public void Draw_paints_the_shape_every_time_and_nothing_while_it_is_hidden(string shape)
    {
        //Arrange
        using var drawing = Create(shape);

        //Act
        var first = PixelOf(drawing, 20, 20);
        var second = PixelOf(drawing, 20, 20);
        drawing.Visible = false;
        var hidden = PixelOf(drawing, 20, 20);

        //Assert
        first.Should().Be(GfxColors.Red);
        second.Should().Be(GfxColors.Red);
        hidden.Should().Be(GfxColors.Black);
    }

    [Theory]
    [InlineData("line")]
    [InlineData("polyline")]
    [InlineData("polygon")]
    [InlineData("ellipse")]
    [InlineData("path")]
    public void Draw_paints_nothing_outside_the_bounds(string shape)
    {
        //Arrange
        using var drawing = Create(shape);
        var inner = new Rectangle(10, 12, 18, 14);

        //Act
        _backbuffer.Canvas.Clear(GfxColors.Black);
        drawing.Draw(_backbuffer, inner);
        using var image = _backbuffer.Snapshot();
        using var pixels = GfxBitmap.FromImage(image);

        //Assert
        int painted = 0;
        for (int y = 0; y < 40; y++)
        {
            for (int x = 0; x < 40; x++)
            {
                bool black = pixels.GetPixel(x, y) == GfxColors.Black;
                if (inner.Contains(x, y))
                    painted += black ? 0 : 1;
                else
                    black.Should().BeTrue("pixel {0},{1} is outside the bounds", x, y);
            }
        }

        painted.Should().BeGreaterThan(10);
    }

    [Fact]
    public void Polyline_is_open_and_polygon_is_closed()
    {
        //Arrange - three sides of a square; the fourth one is at the left.
        using var polyline = new DirectPolyline(Color.Red, _host, _view, _bounds, Corners).SetStrokeWidth(4f);
        using var polygon = new DirectPolygon(Color.Red, _host, _view, _bounds, Corners).SetStrokeWidth(4f);

        //Act
        var openSide = PixelOf(polyline, 2, 20);
        var closedSide = PixelOf(polygon, 2, 20);
        var insidePolygon = PixelOf(polygon, 20, 20);

        //Assert
        openSide.Should().Be(GfxColors.Black);
        closedSide.Should().Be(GfxColors.Red);
        insidePolygon.Should().Be(GfxColors.Black);
    }

    [Fact]
    public void SetEndpoints_takes_fractions_of_the_bounds()
    {
        //Arrange
        using var line = new DirectLine(Color.Red, _host, _view, _bounds).SetStrokeWidth(4f);

        //Act
        line.SetEndpoints(new PointF(0f, 0.75f), new PointF(1f, 0.75f));

        //Assert - three quarters of the height, less the half outline at the edges.
        PixelOf(line, 20, 29).Should().Be(GfxColors.Red);
        PixelOf(line, 20, 20).Should().Be(GfxColors.Black);
    }

    [Fact]
    public void SetPoints_copies_the_points_and_keeps_the_old_ones_when_the_new_are_wrong()
    {
        //Arrange
        PointF[] points = [.. Corners];
        using var polygon = new DirectPolygon(Color.Red, _host, _view, _bounds, points).SetFillColor(Color.Red);

        //Act
        Array.Clear(points);
        Action tooFew = () => polygon.SetPoints([new(0f, 0f), new(1f, 1f)]);
        Action outside = () => polygon.SetPoints([new(0f, 0f), new(1f, 1f), new(0f, 1.5f)]);
        Action notANumber = () => polygon.SetPoints([new(0f, 0f), new(1f, 1f), new(0f, float.NaN)]);

        //Assert
        tooFew.Should().Throw<ArgumentException>();
        outside.Should().Throw<ArgumentException>();
        notANumber.Should().Throw<ArgumentException>();
        PixelOf(polygon, 20, 20).Should().Be(GfxColors.Red);
    }

    [Theory]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void SetStrokeWidth_rejects_widths_that_cannot_be_drawn(float width)
    {
        //Arrange
        using var ellipse = new DirectEllipse(Color.Red, _host, _view, _bounds).SetStrokeWidth(3f);

        //Act
        Action act = () => ellipse.SetStrokeWidth(width);

        //Assert
        act.Should().Throw<ArgumentOutOfRangeException>();
        ellipse.StrokeWidth.Should().Be(3f);
    }

    [Fact]
    public void DirectPath_follows_changes_of_style_path_and_bounds()
    {
        //Arrange
        using var path = new DirectPath(Color.Red, _host, _view, _bounds, SquarePath)
            .SetFillColor(Color.Blue).SetStrokeWidth(2f);

        //Act + Assert
        PixelOf(path, 5, 20).Should().Be(GfxColors.Blue);

        path.SetStrokeWidth(16f);
        PixelOf(path, 5, 20).Should().Be(GfxColors.Red);
        PixelOf(path, 20, 20).Should().Be(GfxColors.Blue);

        path.SetStrokeWidth(0f).SetPathData("M 0 0 L 10 0 L 0 10 Z");
        PixelOf(path, 5, 5).Should().Be(GfxColors.Blue);
        PixelOf(path, 32, 32).Should().Be(GfxColors.Black);

        var moved = new Rectangle(10, 10, 20, 20);
        PixelOf(path, 13, 13, moved).Should().Be(GfxColors.Blue);
        PixelOf(path, 5, 5, moved).Should().Be(GfxColors.Black);
    }

    [Theory]
    [InlineData("")]
    [InlineData("hello")]
    public void SetPathData_keeps_the_old_path_when_the_data_is_wrong(string pathData)
    {
        //Arrange
        using var path = new DirectPath(Color.Red, _host, _view, _bounds, SquarePath).SetFillColor(Color.Red);

        //Act
        Action act = () => path.SetPathData(pathData);

        //Assert
        act.Should().Throw<ArgumentException>();
        PixelOf(path, 20, 20).Should().Be(GfxColors.Red);
    }

    [Fact]
    public void DirectPath_without_height_is_drawn_in_the_middle_of_the_bounds()
    {
        //Arrange
        using var path = new DirectPath(Color.Red, _host, _view, _bounds, "M 3 7 L 9 7").SetStrokeWidth(4f);

        //Act
        var middle = PixelOf(path, 20, 20);
        var above = PixelOf(path, 20, 10);

        //Assert
        middle.Should().Be(GfxColors.Red);
        above.Should().Be(GfxColors.Black);
    }

    [Fact]
    public void Dispose_of_a_path_may_be_repeated_and_ends_its_use()
    {
        //Arrange
        var path = new DirectPath(Color.Red, _host, _view, _bounds, SquarePath).SetFillColor(Color.Red);
        PixelOf(path, 20, 20).Should().Be(GfxColors.Red);

        //Act
        path.Dispose();
        path.Dispose();
        Action act = () => path.SetPathData(SquarePath);

        //Assert
        act.Should().Throw<ObjectDisposedException>();
        PixelOf(path, 20, 20).Should().Be(GfxColors.Black);
    }

    [Fact]
    public void RenderToBackbuffer_paints_a_changed_shape_and_clears_its_old_place()
    {
        //Arrange
        Engine.Instance.EngineDispatcher.BindToCurrentThread();
        Engine.Instance.EngineDispatcher.Drain();
        using var scene = new Scene();
        using var adapter = new FakeRenderSurfaceAdapter();
        using var host = new RenderSurfaceHost<BitmapBackbuffer>(adapter);
        host.Bind(scene, limitCameraToWorldBoundPx: false);
        scene.AddLayer(4, 4, 16, 16);
        host.Backbuffer.ClearColor = GfxColors.Black;
        using var ellipse = new DirectEllipse(Color.Red, host, host.ViewManager.Views[0], new Rectangle(4, 4, 20, 20))
            .SetFillColor(Color.Red).SetStrokeWidth(0f);

        //Act
        var atStart = RenderAndGetPixel(host, 1, 14, 14);
        ellipse.SetFillColor(Color.Blue);
        var afterColor = RenderAndGetPixel(host, 2, 14, 14);
        ellipse.ScreenBounds = new Rectangle(32, 32, 20, 20);
        var oldPlace = RenderAndGetPixel(host, 3, 14, 14);
        var newPlace = RenderAndGetPixel(host, 4, 42, 42);

        //Assert
        atStart.Should().Be(GfxColors.Red);
        afterColor.Should().Be(GfxColors.Blue);
        oldPlace.Should().Be(GfxColors.Black);
        newPlace.Should().Be(GfxColors.Blue);
    }

    private static GfxColor RenderAndGetPixel(RenderSurfaceHost<BitmapBackbuffer> host, long tick, int x, int y)
    {
        host.RenderToBackbuffer(tick);
        host.Backbuffer.EndFrame();
        using var image = host.Backbuffer.Snapshot();
        using var pixels = GfxBitmap.FromImage(image);

        return pixels.GetPixel(x, y);
    }

    private sealed class FakeRenderSurfaceAdapter() : RenderSurfaceAdapterBase(64, 64), IDisposable
    {
        public override void Present(GfxImage bufferImage, GfxRectI bufferRect, GfxRect destRect)
        {
        }

        public void Dispose()
        {
        }
    }
}
