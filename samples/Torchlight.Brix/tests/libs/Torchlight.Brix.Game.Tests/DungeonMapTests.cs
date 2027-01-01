using System.Collections.Generic;
using System.Drawing;
using System.Numerics;
using SilverAssertions;
using Torchlight.Brix.Art;
using Xunit;

namespace Torchlight.Brix.Game.Tests;

/// <summary>
/// Tests for <see cref="DungeonMap"/>.
/// </summary>
public class DungeonMapTests
{
    private readonly DungeonMap _map = new();

    [Fact]
    public void The_dungeon_is_closed_all_around()
    {
        for (int column = 0; column < DungeonMap.Columns; column++)
        {
            _map.IsWall(column, 0).Should().BeTrue();
            _map.IsWall(column, DungeonMap.Rows - 1).Should().BeTrue();
        }

        for (int row = 0; row < DungeonMap.Rows; row++)
        {
            _map.IsWall(0, row).Should().BeTrue();
            _map.IsWall(DungeonMap.Columns - 1, row).Should().BeTrue();
        }
    }

    [Theory]
    [InlineData(-1, 5)]
    [InlineData(5, -1)]
    [InlineData(DungeonMap.Columns, 5)]
    [InlineData(5, DungeonMap.Rows)]
    public void Everything_outside_the_dungeon_is_a_wall(int column, int row) =>
        _map.IsWall(column, row).Should().BeTrue();

    [Fact]
    public void A_pillar_is_a_wall_and_the_other_objects_are_not()
    {
        for (int column = 0; column < DungeonMap.Columns; column++)
        {
            for (int row = 0; row < DungeonMap.Rows; row++)
            {
                bool blocks = _map.GetObject(column, row)
                    is DungeonArt.Wall or DungeonArt.Pillar or DungeonArt.WallSconce;

                _map.IsWall(column, row).Should().Be(blocks);
            }
        }

        _map.GetObject(5, 9).Should().Be(DungeonArt.Pillar);
        _map.GetObject(9, 6).Should().Be(DungeonArt.Rune);
        _map.GetObject(4, 16).Should().Be(DungeonArt.Stones);
    }

    [Fact]
    public void Every_torch_stands_in_a_room_or_hangs_on_a_wall_with_a_room_below()
    {
        foreach (Point place in DungeonMap.Sconces)
        {
            bool isOnWall = _map.IsWall(place.X, place.Y);

            _map.GetObject(place.X, place.Y).Should().Be(isOnWall ? DungeonArt.WallSconce : DungeonArt.Sconce);
            _map.IsWall(place.X, place.Y + 1).Should().BeFalse();
        }
    }

    [Fact]
    public void The_explorer_can_reach_every_tile_that_is_not_a_wall()
    {
        //Arrange
        var start = new Point((int)DungeonMap.Spawn.X, (int)DungeonMap.Spawn.Y);
        var reached = new HashSet<Point> { start };
        var open = new Queue<Point>([start]);

        //Act
        while (open.TryDequeue(out Point tile))
        {
            foreach (var next in new[]
                     {
                         new Point(tile.X + 1, tile.Y), new Point(tile.X - 1, tile.Y),
                         new Point(tile.X, tile.Y + 1), new Point(tile.X, tile.Y - 1)
                     })
            {
                if (!_map.IsWall(next.X, next.Y) && reached.Add(next))
                    open.Enqueue(next);
            }
        }

        //Assert
        int free = 0;

        for (int column = 0; column < DungeonMap.Columns; column++)
        {
            for (int row = 0; row < DungeonMap.Rows; row++)
                free += _map.IsWall(column, row) ? 0 : 1;
        }

        reached.Count.Should().Be(free);
    }

    [Fact]
    public void The_explorer_walks_freely_in_a_room()
    {
        //Act
        Vector2 position = _map.Walk(DungeonMap.Spawn, new Vector2(0.03f, -0.02f));

        //Assert
        position.Should().Be(DungeonMap.Spawn + new Vector2(0.03f, -0.02f));
    }

    [Fact]
    public void A_wall_stops_the_explorer_before_it()
    {
        //Arrange
        Vector2 position = new(2, 5);

        //Act - to the left, for much longer than it takes to reach the outer wall
        for (int i = 0; i < 500; i++)
            position = _map.Walk(position, new Vector2(-0.035f, 0));

        //Assert - the wall is column 0, and the explorer is less wide than a tile
        position.X.Should().BeInRange(0.79f, 0.83f);
        position.Y.Should().Be(5);
    }

    [Fact]
    public void The_explorer_slides_along_a_wall_that_is_met_at_an_angle()
    {
        //Arrange
        Vector2 position = new(1, 4);

        //Act
        for (int i = 0; i < 60; i++)
            position = _map.Walk(position, new Vector2(-0.025f, 0.025f));

        //Assert
        position.X.Should().BeGreaterThan(0.78f);
        position.Y.Should().BeApproximately(5.5f, 0.01f);
    }
}
