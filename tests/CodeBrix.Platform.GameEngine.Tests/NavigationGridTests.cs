using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using CodeBrix.Platform.GameEngine.Drawing.Coordinates;
using CodeBrix.Platform.GameEngine.Navigation;
using CodeBrix.Platform.GameEngine.Physics.Movement;
using CodeBrix.Platform.GameEngine.Scenes;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Platform.GameEngine.Tests; //was previously: Gondwana.Tests;

/// <summary>Finding ways over a map: costs, walls, diagonals, wrapping, one-way cells and profiles.</summary>
public class NavigationGridTests : IDisposable
{
    private readonly Scene _scene = new();

    /// <summary>All kinds of map.</summary>
    public static TheoryData<CoordinateSystemTypes> MapTypes =>
        new(Enum.GetValues<CoordinateSystemTypes>());

    /// <summary>Clears the global scene registry.</summary>
    public void Dispose()
    {
        Scene.ClearAllScenes();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void FindPath_takes_a_longer_way_that_costs_less()
    {
        //Arrange
        var grid = new NavigationGrid(5, 3);
        var start = new Point(0, 1);
        var goal = new Point(4, 1);
        var swamp = new Point(2, 1);
        grid.SetTraversalCost(swamp, 8);

        //Act
        var path = grid.FindPath(start, goal);
        var again = grid.FindPath(start, goal);

        //Assert
        path.Found.Should().BeTrue();
        path.Waypoints[0].Should().Be(start);
        path.Waypoints[^1].Should().Be(goal);
        path.Waypoints.Should().NotContain(swamp);
        path.TotalCost.Should().Be(6);
        path.Waypoints.Count.Should().Be(7);
        again.Waypoints.Should().Equal(path.Waypoints);
    }

    [Fact]
    public void A_change_of_the_grid_affects_later_searches_and_not_a_way_found_before()
    {
        //Arrange
        bool[,] open = { { true }, { false }, { true } };
        var grid = new NavigationGrid(open);
        var goal = new Point(2, 0);
        open[1, 0] = true; // the grid keeps its own copy

        //Act
        var missing = grid.FindPath(Point.Empty, goal);
        grid.SetWalkable(1, 0, true);
        grid.SetTraversalCost(1, 0, 2.5);
        var found = grid.FindPath(Point.Empty, goal);
        grid.SetWalkable(1, 0, false);
        var closed = grid.FindPath(Point.Empty, goal);

        //Assert
        missing.Found.Should().BeFalse();
        missing.Waypoints.Should().BeEmpty();
        missing.TotalCost.Should().Be(double.PositiveInfinity);
        found.TotalCost.Should().Be(3.5);
        found.Waypoints.Count.Should().Be(3);
        closed.Found.Should().BeFalse();
    }

    [Fact]
    public void FindPath_to_the_own_cell_is_free_and_needs_an_open_cell()
    {
        //Arrange
        var grid = new NavigationGrid(2, 2);

        //Act
        var stay = grid.FindPath(Point.Empty, Point.Empty);
        grid.SetWalkable(Point.Empty, false);
        var blocked = grid.FindPath(Point.Empty, Point.Empty);
        var outside = grid.FindPath(new Point(2, 1), new Point(1, 1));

        //Assert
        stay.Waypoints.Should().Equal(Point.Empty);
        stay.TotalCost.Should().Be(0);
        blocked.Found.Should().BeFalse();
        outside.Found.Should().BeFalse();
    }

    [Fact]
    public void Costs_and_cells_that_are_not_valid_are_refused()
    {
        //Arrange
        var grid = new NavigationGrid(2, 2);
        var free = new NavigationProfile { AdjustCost = (_, _, _) => 0 };

        //Act
        Action[] refused =
        [
            () => grid.SetWalkable(-1, 0, true),
            () => grid.SetTraversalCost(0, 0, 0.5),
            () => grid.SetTraversalCost(0, 0, double.NaN),
            () => grid.SetTraversalCost(0, 0, double.PositiveInfinity),
            () => grid.SetTraversalCost(0, 0, 1e308),
            () => new NavigationProfile().Allow("Road", 0.5),
            () => grid.FindPath(Point.Empty, new Point(1, 0), free),
            () => grid.GetReachableTiles(Point.Empty, -1),
            () => grid.GetReachableTiles(Point.Empty, double.NaN)
        ];

        //Assert
        foreach (var act in refused)
            act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void The_largest_cost_still_gives_a_finite_total()
    {
        //Arrange
        var grid = new NavigationGrid(3, 2) { AllowDiagonals = true };
        foreach (var cell in Cells(grid))
            grid.SetTraversalCost(cell, NavigationGrid.MaximumTraversalCost);

        //Act
        var path = grid.FindPath(Point.Empty, new Point(2, 1));

        //Assert
        path.Found.Should().BeTrue();
        double.IsFinite(path.TotalCost).Should().BeTrue();
    }

    [Fact]
    public void A_diagonal_step_needs_both_cells_beside_it_open()
    {
        //Arrange
        var grid = new NavigationGrid(2, 2);
        var goal = new Point(1, 1);

        //Act
        var straight = grid.FindPath(Point.Empty, goal).TotalCost;
        grid.AllowDiagonals = true;
        var diagonal = grid.FindPath(Point.Empty, goal).TotalCost;
        grid.SetWalkable(1, 0, false);
        var canStep = grid.CanStep(Point.Empty, goal);
        var around = grid.FindPath(Point.Empty, goal).TotalCost;
        grid.SetWalkable(0, 1, false);
        var closed = grid.FindPath(Point.Empty, goal).Found;

        //Assert
        straight.Should().Be(2);
        diagonal.Should().Be(Math.Sqrt(2));
        canStep.Should().BeFalse();
        around.Should().Be(2);
        closed.Should().BeFalse();
    }

    [Fact]
    public void Two_units_take_different_ways_over_one_grid()
    {
        //Arrange
        var grid = new NavigationGrid(5, 3);
        var start = new Point(0, 1);
        var goal = new Point(4, 1);
        var water = new Point(2, 1);
        grid.SetTerrain(water, "Water");
        var infantry = new NavigationProfile().Block("water");
        var boat = new NavigationProfile().Allow("Water", cost: 1.5);

        //Act
        var onFoot = grid.FindPath(start, goal, infantry).TotalCost;
        var byBoat = grid.FindPath(start, goal, boat).TotalCost;
        var intoWater = grid.FindPath(start, water, infantry).Found;
        grid.SetWalkable(water, false);
        var wall = grid.FindPath(start, goal, boat).TotalCost;

        //Assert
        onFoot.Should().Be(6);
        byBoat.Should().Be(4.5);
        intoWater.Should().BeFalse();
        wall.Should().Be(6, "a profile cannot open a cell that is not walkable");
    }

    [Fact]
    public void GetReachableTiles_includes_the_last_cell_the_budget_pays_for()
    {
        //Arrange
        var grid = new NavigationGrid(3, 2);
        grid.SetTraversalCost(1, 0, 8);

        //Act
        var range = grid.GetReachableTiles(Point.Empty, budget: 4);
        var nothing = grid.GetReachableTiles(Point.Empty, budget: 0);
        grid.SetWalkable(Point.Empty, false);
        var blocked = grid.GetReachableTiles(Point.Empty);

        //Assert
        range[Point.Empty].Should().Be(0);
        range[new Point(2, 0)].Should().Be(4);
        range.ContainsKey(new Point(1, 0)).Should().BeFalse();
        nothing.Count.Should().Be(1);
        blocked.Should().BeEmpty();
    }

    [Fact]
    public void A_distance_field_counts_costs_and_a_step_field_counts_steps()
    {
        //Arrange
        var grid = new NavigationGrid(3, 2);
        var goal = new Point(2, 0);
        grid.SetTraversalCost(1, 0, 8);

        //Act
        var cheapest = grid.CreateDistanceField(goal);
        var fewest = grid.CreateStepField(goal);
        grid.SetWalkable(goal, false);
        var closed = grid.CreateDistanceField(goal);

        //Assert
        cheapest.GetDistance(Point.Empty).Should().Be(4);
        cheapest.GetNextStep(Point.Empty).Should().Be(new Point(0, 1));
        cheapest.GetDistance(goal).Should().Be(0);
        fewest.GetDistance(Point.Empty).Should().Be(2);
        fewest.GetNextStep(Point.Empty).Should().Be(new Point(1, 0));
        fewest.GetNextStep(goal).Should().BeNull();
        closed.GetDistance(Point.Empty).Should().Be(double.PositiveInfinity);
    }

    [Theory]
    [InlineData(CoordinateSystemTypes.HexAxialFlatTop)]
    [InlineData(CoordinateSystemTypes.HexAxialPointedTop)]
    public void A_hexagonal_cell_has_the_six_neighbors_of_the_layer(CoordinateSystemTypes type)
    {
        //Arrange
        var layer = _scene.AddLayer(6, 6, coordinateSystem: type);
        layer.WrapHorizontally = layer.WrapVertically = true;
        var grid = new NavigationGrid(layer);

        foreach (var cell in Cells(grid))
        {
            //Act
            var steps = grid.StepsFrom(cell).Select(step => step.Tile).ToHashSet();
            var neighbors = Enum.GetValues<CardinalDirections>()
                .Select(direction => layer.GetAdjacentTile(layer[cell]!, direction))
                .Where(tile => tile is not null)
                .Select(tile => tile!.GridCoordinatesAbs)
                .ToHashSet();

            //Assert
            steps.Count.Should().Be(6);
            steps.SetEquals(neighbors).Should().BeTrue();
        }
    }

    [Fact]
    public void A_wrapped_layer_that_changes_its_type_or_tile_size_is_searched_as_it_is_now()
    {
        //Arrange
        var layer = _scene.AddLayer(6, 4);
        layer.WrapHorizontally = true;
        var grid = new NavigationGrid(layer);
        var goal = new Point(5, 0);

        //Act
        var square = grid.FindPath(Point.Empty, goal).TotalCost;
        layer.CoordinateSystemType = CoordinateSystemTypes.HexAxialFlatTop;
        layer.SetTileSize(31, 32);
        Action odd = () => grid.FindPath(Point.Empty, goal);

        //Assert
        square.Should().Be(1);
        odd.Should().Throw<InvalidOperationException>();
        layer.SetTileSize(32, 32);
        grid.FindPath(Point.Empty, goal).TotalCost.Should().Be(1);
    }

    [Fact]
    public void Entry_and_exit_close_a_cell_on_one_side_also_for_a_search_from_the_destination()
    {
        //Arrange
        var layer = _scene.AddLayer(3, 1);
        var grid = new NavigationGrid(layer);
        var goal = new Point(2, 0);
        layer[1, 0]!.Navigation = new NavigationSettings
        {
            Entry = NavigationDirections.W,
            Exit = NavigationDirections.E,
            TraversalCost = 3
        };

        //Act
        var there = grid.FindPath(Point.Empty, goal).TotalCost;
        var thereByField = grid.CreateDistanceField(goal).GetDistance(Point.Empty);
        var back = grid.FindPath(goal, Point.Empty).Found;
        var backByField = grid.CreateStepField(Point.Empty).GetNextStep(goal);

        //Assert
        there.Should().Be(4);
        thereByField.Should().Be(4);
        back.Should().BeFalse();
        backByField.Should().BeNull();
    }

    [Fact]
    public void Settings_of_the_grid_leave_those_of_the_map_as_they_are()
    {
        //Arrange
        var layer = _scene.AddLayer(2, 1);
        var tile = layer[0, 0]!;
        tile.Navigation = new NavigationSettings { Walkable = false, TraversalCost = 4 };
        var grid = new NavigationGrid(layer);

        //Act
        grid.SetWalkable(Point.Empty, true);
        var opened = grid.IsWalkable(Point.Empty);
        tile.Navigation = tile.Navigation with { TraversalCost = 9 };
        var cost = grid.GetTraversalCost(Point.Empty);
        grid.SetSettings(Point.Empty, null);

        //Assert
        opened.Should().BeTrue();
        cost.Should().Be(9);
        tile.Navigation.Walkable.Should().BeFalse();
        grid.IsWalkable(Point.Empty).Should().BeFalse();
    }

    [Theory]
    [MemberData(nameof(MapTypes))]
    public void FindPath_agrees_with_the_distance_field_from_every_cell_of_random_maps(CoordinateSystemTypes type)
    {
        //Arrange - walls, costs, terrain, one-way cells and all ways of wrapping, from fixed seeds.
        var profile = new NavigationProfile
        {
            AdjustCost = (from, to, cost) => (from.X * 7 + to.Y) % 11 == 0 ? double.PositiveInfinity : cost + (to.X % 2)
        }.Allow("Road", 1).Block("Lava");

        for (int seed = 0; seed < 24; seed++)
        {
            var random = new Random(seed);
            var grid = RandomGrid(type, random);
            var rules = seed % 3 == 0 ? profile : null;
            var goal = new Point(random.Next(grid.Width), random.Next(grid.Height));

            //Act
            var field = grid.CreateDistanceField(goal, rules);
            var steps = grid.CreateStepField(goal, rules);

            //Assert
            foreach (var start in Cells(grid))
                AssertWay(grid, start, goal, rules, field, steps, $"{type}, seed {seed}, from {start} to {goal}");
        }
    }

    [Theory]
    [MemberData(nameof(MapTypes))]
    public void GetReachableTiles_agrees_with_FindPath_on_random_maps(CoordinateSystemTypes type)
    {
        //Arrange
        var random = new Random(4711);
        var grid = RandomGrid(type, random);
        var start = Cells(grid).First(cell => grid.IsWalkable(cell));

        //Act
        var range = grid.GetReachableTiles(start, budget: 9);

        //Assert
        foreach (var cell in Cells(grid))
        {
            var cost = grid.FindPath(start, cell).TotalCost;

            // Costs of whole numbers and halves; diagonal steps may differ in the last digits.
            if (Math.Abs(cost - 9) > 1e-6)
                range.ContainsKey(cell).Should().Be(cost < 9, $"{type}, {cell} costs {cost}");

            if (range.TryGetValue(cell, out double reached))
                reached.Should().BeApproximately(cost, 1e-9);
        }
    }

    private NavigationGrid RandomGrid(CoordinateSystemTypes type, Random random)
    {
        // Even counts, which a layer needs to wrap in the staggered map types.
        var layer = _scene.AddLayer(6 + random.Next(2) * 2, 4 + random.Next(3) * 2, coordinateSystem: type);
        layer.WrapHorizontally = random.Next(2) == 0;
        layer.WrapVertically = random.Next(2) == 0;
        var grid = new NavigationGrid(layer) { AllowDiagonals = random.Next(2) == 0 };
        string[] terrains = ["Road", "Lava", "Mud"];

        foreach (var cell in Cells(grid))
        {
            var settings = new NavigationSettings
            {
                Walkable = random.Next(5) != 0,
                TraversalCost = 1 + random.Next(9) / 2d,
                Terrain = random.Next(3) == 0 ? terrains[random.Next(3)] : null,
                Entry = random.Next(6) == 0 ? (NavigationDirections)random.Next(1, 256) : null,
                Exit = random.Next(6) == 0 ? (NavigationDirections)random.Next(1, 256) : null
            };

            // Half of them on the map itself, half of them only in the grid.
            if (random.Next(2) == 0)
                layer[cell]!.Navigation = settings;
            else
                grid.SetSettings(cell, settings);
        }

        return grid;
    }

    private static void AssertWay(NavigationGrid grid, Point start, Point goal, NavigationProfile? rules,
        DistanceField field, DistanceField steps, string because)
    {
        var path = grid.FindPath(start, goal, rules);
        double distance = field.GetDistance(start);

        path.Found.Should().Be(double.IsFinite(distance), because);
        path.Found.Should().Be(double.IsFinite(steps.GetDistance(start)), because);

        if (!path.Found)
            return;

        path.TotalCost.Should().BeApproximately(distance, 1e-9, because);
        path.Waypoints[0].Should().Be(start, because);
        path.Waypoints[^1].Should().Be(goal, because);
        steps.GetDistance(start).Should().BeLessThanOrEqualTo(path.Waypoints.Count - 1, because);

        // The way itself: only allowed steps, and their costs give the total.
        double sum = 0;

        for (int i = 1; i < path.Waypoints.Count; i++)
        {
            var from = path.Waypoints[i - 1];
            var to = path.Waypoints[i];
            var step = grid.StepsFrom(from, rules).Where(candidate => candidate.Tile == to).ToArray();
            step.Should().NotBeEmpty(because);
            sum += step.Min(candidate => candidate.Cost);

            // The offset of the step, before the layer wraps it, leads to the same cell.
            var offset = path.GetStepOffset(i);
            var reached = new Point((from.X + offset.X + grid.Width) % grid.Width,
                (from.Y + offset.Y + grid.Height) % grid.Height);
            reached.Should().Be(to, because);
        }

        sum.Should().BeApproximately(path.TotalCost, 1e-9, because);

        // Following the field step by step leads to the destination at the same cost.
        var at = start;
        double walked = 0;

        while (field.GetNextStep(at) is { } next)
        {
            walked += grid.StepsFrom(at, rules).Where(step => step.Tile == next).Min(step => step.Cost);
            field.GetDistance(next).Should().BeLessThan(field.GetDistance(at), because);
            at = next;
        }

        at.Should().Be(goal, because);
        walked.Should().BeApproximately(distance, 1e-9, because);
    }

    private static IEnumerable<Point> Cells(NavigationGrid grid) =>
        from y in Enumerable.Range(0, grid.Height)
        from x in Enumerable.Range(0, grid.Width)
        select new Point(x, y);
}
