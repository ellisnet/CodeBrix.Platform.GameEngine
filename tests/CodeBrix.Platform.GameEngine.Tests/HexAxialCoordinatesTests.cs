using System;
using System.Drawing;
using System.Linq;
using CodeBrix.Platform.GameEngine.Drawing.Coordinates;
using CodeBrix.Platform.GameEngine.Scenes;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Platform.GameEngine.Tests;

/// <summary>
/// Tests for the two hexagonal coordinate systems (<see cref="CoordinateSystemTypes.HexAxialFlatTop"/> and
/// <see cref="CoordinateSystemTypes.HexAxialPointedTop"/>): integer grid positions keep their historical
/// anchors, and fractional grid positions interpolate the staggered offset instead of snapping to a cell.
/// </summary>
public class HexAxialCoordinatesTests
{
    private static SceneLayer CreateLayer(CoordinateSystemTypes coordinateSystem) =>
        new(columnCount: 4, rowCount: 4, width: 64, height: 32, coordinateSystem: coordinateSystem);

    [Fact]
    public void GridToWorldPx_flat_top_keeps_the_original_anchors_for_integer_coordinates()
    {
        //Arrange
        using var layer = CreateLayer(CoordinateSystemTypes.HexAxialFlatTop);

        //Act + Assert (column 1 is odd, so it is staggered down by half the tile height)
        layer.GridToWorldPx(new PointF(0f, 0f)).Should().Be(new PointF(0f, 0f));
        layer.GridToWorldPx(new PointF(1f, 0f)).Should().Be(new PointF(48f, 16f));
        layer.GridToWorldPx(new PointF(2f, 1f)).Should().Be(new PointF(96f, 32f));
        layer.GridToWorldPx(new PointF(3f, 2f)).Should().Be(new PointF(144f, 80f));
    }

    [Fact]
    public void GridToWorldPx_flat_top_places_a_half_column_midway_including_half_the_stagger()
    {
        //Arrange
        using var layer = CreateLayer(CoordinateSystemTypes.HexAxialFlatTop);

        //Act
        var halfway = layer.GridToWorldPx(new PointF(0.5f, 0f));

        //Assert (x is halfway between 0 and 48; y carries half of the 16 px column stagger)
        halfway.Should().Be(new PointF(24f, 8f));
    }

    [Fact]
    public void GridToWorldPx_flat_top_interpolates_a_fractional_row()
    {
        //Arrange
        using var layer = CreateLayer(CoordinateSystemTypes.HexAxialFlatTop);

        //Act
        var quarterRow = layer.GridToWorldPx(new PointF(0f, 0.25f));

        //Assert
        quarterRow.Should().Be(new PointF(0f, 8f));
    }

    [Fact]
    public void GridToWorldPx_pointed_top_keeps_the_original_anchors_for_integer_coordinates()
    {
        //Arrange
        using var layer = CreateLayer(CoordinateSystemTypes.HexAxialPointedTop);

        //Act + Assert (row 1 is odd, so it is staggered right by half the tile width)
        layer.GridToWorldPx(new PointF(0f, 0f)).Should().Be(new PointF(0f, 0f));
        layer.GridToWorldPx(new PointF(0f, 1f)).Should().Be(new PointF(32f, 24f));
        layer.GridToWorldPx(new PointF(1f, 2f)).Should().Be(new PointF(64f, 48f));
        layer.GridToWorldPx(new PointF(2f, 3f)).Should().Be(new PointF(160f, 72f));
    }

    [Fact]
    public void GridToWorldPx_pointed_top_places_a_half_row_midway_including_half_the_stagger()
    {
        //Arrange
        using var layer = CreateLayer(CoordinateSystemTypes.HexAxialPointedTop);

        //Act
        var halfway = layer.GridToWorldPx(new PointF(0f, 0.5f));

        //Assert (y is halfway between 0 and 24; x carries half of the 32 px row stagger)
        halfway.Should().Be(new PointF(16f, 12f));
    }

    [Fact]
    public void GridToWorldPx_pointed_top_interpolates_a_fractional_column()
    {
        //Arrange
        using var layer = CreateLayer(CoordinateSystemTypes.HexAxialPointedTop);

        //Act
        var quarterColumn = layer.GridToWorldPx(new PointF(0.25f, 0f));

        //Assert
        quarterColumn.Should().Be(new PointF(16f, 0f));
    }

    [Theory]
    [InlineData(CoordinateSystemTypes.HexAxialFlatTop, 1, 1)]
    [InlineData(CoordinateSystemTypes.HexAxialFlatTop, 2, 1)]
    [InlineData(CoordinateSystemTypes.HexAxialFlatTop, 2, 2)]
    [InlineData(CoordinateSystemTypes.HexAxialPointedTop, 1, 1)]
    [InlineData(CoordinateSystemTypes.HexAxialPointedTop, 1, 2)]
    [InlineData(CoordinateSystemTypes.HexAxialPointedTop, 2, 2)]
    public void GetAdjacentTile_gives_the_six_tiles_that_share_an_edge(
        CoordinateSystemTypes coordinateSystem, int column, int row)
    {
        //Arrange - two hexagons are neighbours when their outlines have two points in common.
        using var layer = CreateLayer(coordinateSystem);
        var tile = layer[column, row]!;
        var outline = tile.OutlinePointsWorld.Distinct().ToArray();
        var touching = layer.OfType<SceneLayerTile>()
            .Where(other => !ReferenceEquals(other, tile) && SharedPoints(outline, other.OutlinePointsWorld) == 2)
            .Select(other => other.GridCoordinatesAbs);

        //Act
        var neighbors = Enum.GetValues<CardinalDirections>()
            .Select(direction => layer.GetAdjacentTile(tile, direction))
            .Where(neighbor => neighbor is not null)
            .Select(neighbor => neighbor!.GridCoordinatesAbs)
            .ToArray();

        //Assert
        neighbors.Should().HaveCount(6);
        neighbors.Should().BeEquivalentTo(touching);
    }

    [Theory]
    [InlineData(CoordinateSystemTypes.HexAxialFlatTop, CardinalDirections.N, CardinalDirections.S)]
    [InlineData(CoordinateSystemTypes.HexAxialPointedTop, CardinalDirections.W, CardinalDirections.E)]
    public void GetAdjacentTile_of_a_neighbor_leads_back(
        CoordinateSystemTypes coordinateSystem, CardinalDirections there, CardinalDirections back)
    {
        //Arrange
        using var layer = CreateLayer(coordinateSystem);
        var tile = layer[1, 1]!;

        //Act
        var neighbor = layer.GetAdjacentTile(tile, there);

        //Assert
        neighbor.Should().NotBeNull();
        layer.GetAdjacentTile(neighbor!, back).Should().BeSameAs(tile);
    }

    // The outlines are rounded to whole pixels, so a shared corner may be one pixel off.
    private static int SharedPoints(Point[] outline, Point[] other) =>
        outline.Count(point => other.Any(o => Math.Abs(o.X - point.X) <= 1 && Math.Abs(o.Y - point.Y) <= 1));
}
