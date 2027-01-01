using System;
using System.Drawing;
using SilverAssertions;
using Xunit;

namespace Slider.Game.Tests; //was previously: Gondwana.Games.Slider.Tests;

/// <summary>
/// Tests for the size of the cells and the place of the picture on them.
/// </summary>
public class PuzzleImageLayoutTests
{
    [Theory]
    [InlineData(20000, 20, 900, 20)]
    [InlineData(20, 20000, 20, 650)]
    [InlineData(1200, 800, 900, 650)]
    [InlineData(30, 20, 900, 650)]
    public void FitImage_neither_cuts_nor_distorts_the_picture(int width, int height, int areaWidth, int areaHeight)
    {
        //Arrange + Act
        var place = PuzzleImageLayout.FitImage(new Size(width, height), new Size(areaWidth, areaHeight));

        //Assert
        place.Left.Should().BeGreaterThanOrEqualTo(0f);
        place.Top.Should().BeGreaterThanOrEqualTo(0f);
        place.Right.Should().BeLessThanOrEqualTo(areaWidth + 0.01f);
        place.Bottom.Should().BeLessThanOrEqualTo(areaHeight + 0.01f);
        (place.Width / place.Height / (width / (double)height)).Should().BeInRange(0.999, 1.001);
    }

    [Theory]
    [InlineData(1200, 800, 4, 4)]
    [InlineData(800, 1200, 3, 20)]
    [InlineData(100, 100, 20, 3)]
    [InlineData(20000, 20, 4, 4)]
    [InlineData(20, 20000, 20, 20)]
    public void CellSize_gives_a_board_that_fits_and_cells_that_can_be_hit(int width, int height, int columns, int rows)
    {
        //Arrange
        var available = new Size(900, 650);

        //Act
        var cell = PuzzleImageLayout.CellSize(new Size(width, height), columns, rows, available);

        //Assert
        (cell.Width * columns).Should().BeLessThanOrEqualTo(available.Width);
        (cell.Height * rows).Should().BeLessThanOrEqualTo(available.Height);
        cell.Width.Should().BeGreaterThanOrEqualTo(PuzzleImageLayout.SmallestCell);
        cell.Height.Should().BeGreaterThanOrEqualTo(PuzzleImageLayout.SmallestCell);
    }

    [Fact]
    public void CellSize_stays_positive_when_there_is_almost_no_room()
    {
        //Arrange + Act
        var cell = PuzzleImageLayout.CellSize(new Size(1200, 800), 20, 20, new Size(1, 1));

        //Assert
        cell.Should().Be(new Size(1, 1));
    }

    [Fact]
    public void CellSize_of_an_empty_picture_throws()
    {
        //Arrange + Act
        Action act = () => PuzzleImageLayout.CellSize(Size.Empty, 4, 4, new Size(900, 650));

        //Assert
        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
