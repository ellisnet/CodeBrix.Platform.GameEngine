using System;
using System.Drawing;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.Platform.GameEngine.Drawing;
using CodeBrix.Platform.GameEngine.Drawing.Sprites;
using CodeBrix.Platform.GameEngine.Drawing.Tilesheets;
using CodeBrix.Platform.GameEngine.Rendering;
using CodeBrix.Platform.GameEngine.Rendering.Backbuffers;
using CodeBrix.Platform.GameEngine.Scenes;
using SilverAssertions;
using Xunit;

namespace Spot.Brix.Game.Tests;

/// <summary>
/// Tests for <see cref="SpotBoardLayout"/>: with the numbers alone, and with a board of the game on a surface
/// that nobody sees.
/// </summary>
[Collection("Engine")] //There is one engine for all tests, so these do not run side by side.
public sealed class SpotBoardLayoutTests : IDisposable
{
    //The scores in the corners of the picture: their width and their distance from the edge.
    private const int ScoreWidth = 200;
    private const int ScoreMargin = 10;

    private readonly Tilesheet _spots = TilesheetRegistry.Instance.LoadFromBitmap("layout-test-spots", new GfxBitmap(64, 64));

    /// <summary>Removes what the board has left.</summary>
    public void Dispose()
    {
        SpriteManager.Instance.Clear();
        TilesheetRegistry.Instance.Clear();
    }

    /// <summary>Every board size that the New Game dialog offers.</summary>
    public static TheoryData<int, int> BoardSizes()
    {
        var sizes = new TheoryData<int, int>();

        for (int columns = 3; columns <= 12; columns++)
            for (int rows = 3; rows <= 12; rows++)
                sizes.Add(columns, rows);

        return sizes;
    }

    [Theory]
    [MemberData(nameof(BoardSizes))]
    public void The_board_lies_in_the_middle_of_the_picture_beside_the_scores(int columns, int rows)
    {
        //Arrange
        var picture = SpotBoardLayout.PictureSize;

        //Act
        var board = SpotBoardLayout.GetBoardBounds(columns, rows);

        //Assert - an odd remainder may put it one pixel to the side
        (picture.Width - board.Right - board.Left).Should().BeInRange(0, 1);
        (picture.Height - board.Bottom - board.Top).Should().BeInRange(0, 1);
        board.Top.Should().BeGreaterThan(0);
        board.Left.Should().BeGreaterThan(ScoreMargin + ScoreWidth);
        board.Right.Should().BeLessThan(picture.Width - ScoreMargin - ScoreWidth);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(8)]
    [InlineData(12)]
    public void A_square_board_fills_the_height_of_the_picture(int size)
    {
        //Act
        var board = SpotBoardLayout.GetBoardBounds(size, size);

        //Assert
        board.Height.Should().BeGreaterThan(SpotBoardLayout.PictureSize.Height * 9 / 10);
    }

    [Theory]
    [MemberData(nameof(BoardSizes))]
    public void A_click_on_the_picture_hits_the_square_that_is_drawn_there(int columns, int rows)
    {
        //Arrange - the board of a real game, shown as the game host shows it
        var picture = SpotBoardLayout.PictureSize;
        using var host = new RenderSurfaceHost<BackbufferBase>(
            new UnseenSurface(picture.Width, picture.Height), (width, height) => new BitmapBackbuffer(width, height));
        using var game = new SpotGame();
        using var scene = new Scene();
        var (field, background) = game.NewGame(columns, rows, [CreatePlayer("Red"), CreatePlayer("Blue")]);
        scene.AddLayer(field);
        scene.AddLayer(background);
        host.Bind(scene, false);
        var view = host.ViewManager.Views[0];
        var board = SpotBoardLayout.GetBoardBounds(columns, rows);
        int cell = SpotBoardLayout.GetCellSize(columns, rows);

        for (int column = 0; column < columns; column++)
        {
            for (int row = 0; row < rows; row++)
            {
                int left = board.Left + column * cell;
                int top = board.Top + row * cell;

                //Act - just inside two opposite corners of the square
                var first = view.ScreenPxToGrid(field, new PointF(left + 1, top + 1));
                var last = view.ScreenPxToGrid(field, new PointF(left + cell - 1, top + cell - 1));

                //Assert
                Square(first).Should().Be(new Point(column, row));
                Square(last).Should().Be(new Point(column, row));
            }
        }

        //and beside the board there is no square
        view.ScreenPxToGrid(field, new PointF(board.Left - 1, board.Top + 1)).X.Should().BeLessThan(0);
        view.ScreenPxToGrid(field, new PointF(board.Right + 1, board.Top + 1)).X.Should().BeGreaterThanOrEqualTo(columns);
    }

    private static Point Square(PointF grid) => new((int)MathF.Floor(grid.X), (int)MathF.Floor(grid.Y));

    private Player CreatePlayer(string name) => new()
    {
        Name = name,
        Type = PlayerType.Human,
        ColorItem = new ColorItem(name, GfxColors.Red, GfxColors.White),
        DefaultFrame = new Frame(_spots, 0, 0),
        ActiveFrame = new Frame(_spots, 0, 0)
    };

    private sealed class UnseenSurface(int width, int height) : RenderSurfaceAdapterBase(width, height)
    {
        public override void Present(GfxImage bufferImage, GfxRectI bufferRect, GfxRect destRect)
        {
        }
    }
}
