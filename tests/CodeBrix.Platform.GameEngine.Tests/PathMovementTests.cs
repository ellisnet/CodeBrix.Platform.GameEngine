using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;
using CodeBrix.Platform.GameEngine.Drawing.Coordinates;
using CodeBrix.Platform.GameEngine.Drawing.Sprites;
using CodeBrix.Platform.GameEngine.Navigation;
using CodeBrix.Platform.GameEngine.Physics.Movement;
using CodeBrix.Platform.GameEngine.Physics.Movement.Scripted;
using CodeBrix.Platform.GameEngine.Scenes;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Platform.GameEngine.Tests; //was previously: Gondwana.Tests;

/// <summary>Sprites that follow a way: speed, events, new ways, blocked ways, wrapping and cancelling.</summary>
public class PathMovementTests : IDisposable
{
    private readonly Scene _scene = new();
    private readonly SceneLayer _layer;
    private readonly NavigationGrid _grid;
    private readonly Sprite _sprite;
    private readonly MovementController _movement;
    private readonly List<Point> _waypoints = new();
    private readonly List<Point> _completed = new();
    private readonly List<Point> _blocked = new();

    /// <summary>Makes a map of 4 x 4 cells with a sprite in the first cell.</summary>
    public PathMovementTests()
    {
        _layer = _scene.AddLayer(4, 4);
        _grid = new NavigationGrid(_layer);
        _sprite = SpriteManager.Instance.CreateSprite(_layer, default);
        _movement = _sprite.Movement;
        Watch(_movement);
    }

    /// <summary>Clears the global sprite and scene registries this fixture populated.</summary>
    public void Dispose()
    {
        SpriteManager.Instance.ClearImmediate();
        Scene.ClearAllScenes();
        GC.SuppressFinalize(this);
    }

    private void Watch(MovementController movement)
    {
        movement.WaypointReached += _waypoints.Add;
        movement.PathCompleted += _completed.Add;
        movement.PathBlocked += _blocked.Add;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NavigateTo_uses_its_own_speed_until_another_command_takes_over(bool setVelocity)
    {
        //Arrange
        _movement.SetMaxSpeed(0.25f);
        _movement.SetLinearDamping(10f);
        _movement.SetVelocity(Vector2.UnitY);
        _movement.SetAcceleration(Vector2.UnitY);

        //Act
        _movement.NavigateTo(_grid, new Point(3, 0), speed: 2f);
        _movement.AdvanceMovement(0.25f);
        var underWay = _sprite.GetPosition();
        var velocity = _movement.MovementState.Velocity;

        if (setVelocity)
            _movement.SetVelocity(Vector2.Zero);
        else
            _movement.SetAcceleration(Vector2.Zero);

        _movement.AdvanceMovement(2f);

        //Assert
        underWay.Should().Be(new Vector2(0.5f, 0));
        velocity.Should().Be(Vector2.Zero);
        _movement.IsScripted.Should().BeFalse();
        _sprite.GetPosition().Should().Be(underWay);
        _completed.Should().BeEmpty();
        _blocked.Should().BeEmpty();
    }

    [Fact]
    public void FollowPath_walks_all_cells_and_spends_the_rest_of_an_update_after_a_turn()
    {
        //Arrange
        var goal = new Point(2, 0);
        _grid.SetWalkable(1, 0, false);
        var path = _grid.FindPath(Point.Empty, goal);
        var started = new List<MovementScriptType>();
        var stopped = new List<MovementScriptType>();
        int callbacks = 0;
        _movement.ScriptedMovementStarted += script => started.Add(script.Type);
        _movement.ScriptedMovementStopped += script => stopped.Add(script.Type);

        //Act
        _movement.FollowPath(path, speed: 2f).OnComplete(() => callbacks++);
        _movement.AdvanceMovement(0.75f);
        var turned = _sprite.GetPosition();
        var first = _waypoints.ToArray();
        _movement.AdvanceMovement(1.25f);
        _movement.AdvanceMovement(1f);

        //Assert
        turned.Should().Be(new Vector2(0.5f, 1));
        first.Should().Equal(new Point(0, 1));
        _sprite.GetPosition().Should().Be(new Vector2(2, 0));
        _waypoints.Should().Equal(path.Waypoints.Skip(1));
        _completed.Should().Equal(goal);
        started.Should().Equal(MovementScriptType.FollowPath);
        stopped.Should().Equal(MovementScriptType.FollowPath);
        callbacks.Should().Be(1);
        _movement.IsScripted.Should().BeFalse();
    }

    [Fact]
    public void NavigateTo_goes_back_to_the_last_cell_before_it_takes_a_new_way()
    {
        //Arrange
        int callbacks = 0;
        _movement.NavigateTo(_grid, new Point(2, 0), speed: 1f).OnComplete(() => callbacks++);

        //Act
        _movement.AdvanceMovement(0.75f);
        var before = _sprite.GetPosition();
        _grid.SetWalkable(1, 0, false);
        _movement.AdvanceMovement(1f);
        var after = _sprite.GetPosition();
        _movement.AdvanceMovement(3.75f);

        //Assert
        before.Should().Be(new Vector2(0.75f, 0));
        after.Should().Be(new Vector2(0, 0.25f));
        _sprite.GetPosition().Should().Be(new Vector2(2, 0));
        _waypoints.Should().NotContain(new Point(1, 0));
        callbacks.Should().Be(1);
    }

    [Fact]
    public void NavigateTo_keeps_the_profile_of_the_unit_when_it_looks_for_a_new_way()
    {
        //Arrange
        var goal = new Point(2, 0);
        _grid.SetTerrain(new Point(0, 1), "Water");
        _movement.NavigateTo(_grid, goal, speed: 1f, new NavigationProfile().Block("Water"));

        //Act
        _grid.SetWalkable(1, 0, false);
        _movement.AdvanceMovement(4f);

        //Assert
        _blocked.Should().Equal(goal);
        _sprite.GetPosition().Should().Be(Vector2.Zero);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_blocked_way_stops_the_sprite_and_does_not_complete(bool search)
    {
        //Arrange
        var goal = new Point(2, 0);
        var path = _grid.FindPath(Point.Empty, goal);
        bool callback = false;
        _grid.SetWalkable(1, 0, false);

        if (search)
            _grid.SetWalkable(0, 1, false);

        //Act
        var movement = search
            ? _movement.NavigateTo(_grid, goal, speed: 1f)
            : _movement.FollowPath(path, speed: 1f);
        movement.OnComplete(() => callback = true);
        _movement.AdvanceMovement(1f);

        //Assert
        _blocked.Should().Equal(goal);
        _completed.Should().BeEmpty();
        callback.Should().BeFalse();
        _movement.IsScripted.Should().BeFalse();
        _sprite.GetPosition().Should().Be(Vector2.Zero);
    }

    [Fact]
    public void FollowPath_to_the_own_cell_reports_a_cell_that_was_closed()
    {
        //Arrange
        var path = _grid.FindPath(Point.Empty, Point.Empty);
        _movement.FollowPath(path, speed: 1f);

        //Act
        _grid.SetWalkable(Point.Empty, false);
        _movement.AdvanceMovement(1f);

        //Assert
        _blocked.Should().Equal(Point.Empty);
        _movement.IsScripted.Should().BeFalse();
    }

    [Fact]
    public void A_WaypointReached_handler_may_start_another_movement()
    {
        //Arrange
        bool callback = false;
        _movement.WaypointReached += _ => _movement.MoveTo(Vector2.One, durationSec: 1f);
        _movement.NavigateTo(_grid, new Point(3, 0), speed: 3f).OnComplete(() => callback = true);

        //Act
        _movement.AdvanceMovement(1f);
        var atWaypoint = _sprite.GetPosition();
        _movement.AdvanceMovement(1f);

        //Assert
        atWaypoint.Should().Be(Vector2.UnitX);
        _sprite.GetPosition().Should().Be(Vector2.One);
        callback.Should().BeFalse();
    }

    [Fact]
    public void A_way_cancelled_by_a_SpriteMoved_handler_raises_no_more_events()
    {
        //Arrange
        _sprite.SpriteMoved += _ => _movement.CancelScript();
        _movement.NavigateTo(_grid, new Point(1, 0), speed: 1f);

        //Act
        _movement.AdvanceMovement(1f);

        //Assert
        _waypoints.Should().BeEmpty();
        _completed.Should().BeEmpty();
        _movement.IsScripted.Should().BeFalse();
    }

    [Theory]
    [InlineData(0)] // removed at once
    [InlineData(1)] // removed at the end of the cycle
    [InlineData(2)] // disposed
    public void A_sprite_removed_at_a_waypoint_stops_there(int way)
    {
        //Arrange
        _movement.WaypointReached += _ =>
        {
            if (way == 0)
                _sprite.DisposeImmediate();
            else if (way == 1)
                SpriteManager.Instance.Remove(_sprite);
            else
                _sprite.Dispose();
        };
        _movement.NavigateTo(_grid, new Point(3, 0), speed: 3f);

        //Act
        _movement.AdvanceMovement(1f);

        //Assert
        _waypoints.Should().Equal(new Point(1, 0));
        _completed.Should().BeEmpty();
        _movement.IsScripted.Should().BeFalse();
    }

    [Fact]
    public void A_sprite_pushed_off_its_way_stops_instead_of_jumping_back()
    {
        //Arrange
        _movement.NavigateTo(_grid, new Point(2, 0), speed: 1f);
        _movement.AdvanceMovement(0.5f);

        //Act
        _sprite.SetPosition(Vector2.Zero);
        _movement.AdvanceMovement(1f);

        //Assert
        _blocked.Should().Equal(new Point(2, 0));
        _sprite.GetPosition().Should().Be(Vector2.Zero);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_sprite_moved_away_while_it_arrives_is_blocked_and_not_completed(bool onSpriteMoved)
    {
        //Arrange
        var goal = new Point(1, 0);

        if (onSpriteMoved)
        {
            _sprite.SpriteMoved += _ =>
            {
                if (_sprite.GetPosition() == Vector2.UnitX)
                    _sprite.SetPosition(Vector2.Zero);
            };
        }
        else
        {
            _movement.WaypointReached += _ => _sprite.SetPosition(Vector2.Zero);
        }

        _movement.NavigateTo(_grid, goal, speed: 1f);

        //Act
        _movement.AdvanceMovement(1f);

        //Assert
        _blocked.Should().Equal(goal);
        _waypoints.Count.Should().Be(onSpriteMoved ? 0 : 1);
        _completed.Should().BeEmpty();
        _movement.IsScripted.Should().BeFalse();
    }

    [Fact]
    public void A_sprite_between_two_cells_starts_by_going_to_its_cell()
    {
        //Arrange
        _sprite.SetPosition(new Vector2(0.75f, 0));
        _movement.NavigateTo(_grid, new Point(1, 0), speed: 1f);

        //Act
        _movement.AdvanceMovement(0.25f);

        //Assert
        _waypoints.Should().BeEmpty();
        _completed.Should().Equal(new Point(1, 0));
        _sprite.GetPosition().Should().Be(Vector2.UnitX);
    }

    [Fact]
    public void A_way_crosses_the_seam_of_a_wrapped_layer()
    {
        //Arrange
        _layer.WrapHorizontally = true;
        _movement.NavigateTo(_grid, new Point(3, 0), speed: 1f);

        //Act
        _movement.AdvanceMovement(0.25f);
        var onSeam = _sprite.GetPosition();
        _movement.AdvanceMovement(0.75f);

        //Assert
        onSeam.Should().Be(new Vector2(3.75f, 0));
        _sprite.GetPosition().Should().Be(new Vector2(3, 0));
        _movement.WrapX.Should().BeFalse();
    }

    [Theory]
    [InlineData(CoordinateSystemTypes.HexAxialPointedTop, true)]
    [InlineData(CoordinateSystemTypes.HexAxialPointedTop, false)]
    [InlineData(CoordinateSystemTypes.HexAxialFlatTop, true)]
    [InlineData(CoordinateSystemTypes.HexAxialFlatTop, false)]
    public void A_way_over_the_seam_of_two_hexagonal_cells_keeps_its_edge(CoordinateSystemTypes type, bool reverse)
    {
        //Arrange
        bool horizontal = type == CoordinateSystemTypes.HexAxialPointedTop;
        var layer = _scene.AddLayer(2, 2, coordinateSystem: type);
        layer.WrapHorizontally = horizontal;
        layer.WrapVertically = !horizontal;
        var sprite = SpriteManager.Instance.CreateSprite(layer, default);
        sprite.SetPosition(reverse ? Vector2.Zero : Vector2.One);
        var goal = reverse ? new Point(1, 1) : Point.Empty;
        sprite.Movement.NavigateTo(new NavigationGrid(layer), goal, speed: 1f);

        //Act
        sprite.Movement.AdvanceMovement(0.25f);
        sprite.Movement.AdvanceMovement(0.25f);
        var middle = sprite.GetPosition();
        sprite.Movement.AdvanceMovement(0.5f);

        //Assert
        middle.Should().Be(horizontal ? new Vector2(1.5f, 0.5f) : new Vector2(0.5f, 1.5f));
        sprite.GetPosition().Should().Be(new Vector2(goal.X, goal.Y));
        sprite.Movement.IsScripted.Should().BeFalse();
    }

    [Fact]
    public void A_step_over_a_hexagonal_edge_takes_the_time_of_one_cell()
    {
        //Arrange
        _layer.CoordinateSystemType = CoordinateSystemTypes.HexAxialPointedTop;
        _sprite.SetPosition(new Vector2(0, 1));
        _movement.NavigateTo(_grid, new Point(1, 2), speed: 1f);

        //Act
        _movement.AdvanceMovement(0.5f);
        var middle = _sprite.GetPosition();
        _movement.AdvanceMovement(0.5f);

        //Assert
        middle.Should().Be(new Vector2(0.5f, 1.5f));
        _sprite.GetPosition().Should().Be(new Vector2(1, 2));
    }

    [Theory]
    [InlineData(NavigationDirections.W, NavigationDirections.E, -1, 0)]
    [InlineData(NavigationDirections.N, NavigationDirections.S, 0, -1)]
    [InlineData(NavigationDirections.NW, NavigationDirections.SE, -1, -1)]
    [InlineData(NavigationDirections.NE, NavigationDirections.SW, 1, -1)]
    [InlineData(NavigationDirections.SW, NavigationDirections.NE, -1, 1)]
    public void A_one_way_edge_of_a_small_wrapped_map_is_taken_on_its_own_side(
        NavigationDirections exit, NavigationDirections entry, int dx, int dy)
    {
        //Arrange - on a map of two cells, two sides lead to the same neighbor.
        var layer = _scene.AddLayer(2, 2);
        layer.WrapHorizontally = layer.WrapVertically = true;
        var grid = new NavigationGrid(layer) { AllowDiagonals = true };
        var goal = new Point(Math.Abs(dx), Math.Abs(dy));
        grid.SetSettings(Point.Empty, new NavigationSettings { Exit = exit });
        grid.SetSettings(goal, new NavigationSettings { Entry = entry });
        var sprite = SpriteManager.Instance.CreateSprite(layer, default);

        //Act
        var path = grid.FindPath(Point.Empty, goal);
        sprite.Movement.FollowPath(path, speed: new Vector2(dx, dy).Length());
        sprite.Movement.AdvanceMovement(0.5f);
        var middle = sprite.GetPosition();
        sprite.Movement.AdvanceMovement(0.5f);
        Action start = () => path.GetStepOffset(0);

        //Assert
        var expected = layer.WrapGrid(new PointF(dx * 0.5f, dy * 0.5f));
        path.GetStepOffset(1).Should().Be(new Point(dx, dy));
        start.Should().Throw<ArgumentOutOfRangeException>();
        middle.Should().Be(new Vector2(expected.X, expected.Y));
        sprite.GetPosition().Should().Be(new Vector2(goal.X, goal.Y));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_one_way_edge_that_turns_round_makes_the_way_under_way_invalid(bool replan)
    {
        //Arrange
        var layer = _scene.AddLayer(2, 2);
        layer.WrapHorizontally = true;
        var grid = new NavigationGrid(layer);
        var goal = new Point(1, 0);
        grid.SetSettings(Point.Empty, new NavigationSettings { Exit = NavigationDirections.W });
        var sprite = SpriteManager.Instance.CreateSprite(layer, default);
        var movement = sprite.Movement;
        Watch(movement);

        if (replan)
            movement.NavigateTo(grid, goal, speed: 1f);
        else
            movement.FollowPath(grid.FindPath(Point.Empty, goal), speed: 1f);

        //Act
        movement.AdvanceMovement(0.75f);
        var westward = sprite.GetPosition();
        grid.SetSettings(Point.Empty, new NavigationSettings { Exit = NavigationDirections.E });
        movement.AdvanceMovement(0.75f);
        var after = sprite.GetPosition();
        movement.AdvanceMovement(1f);

        //Assert
        westward.Should().Be(new Vector2(1.25f, 0));
        after.Should().Be(replan ? Vector2.Zero : westward);
        sprite.GetPosition().Should().Be(replan ? Vector2.UnitX : westward);
        _blocked.Count.Should().Be(replan ? 0 : 1);
        movement.IsScripted.Should().BeFalse();
    }

    [Fact]
    public void A_command_that_is_not_valid_leaves_the_movement_under_way()
    {
        //Arrange
        var other = new NavigationGrid(_scene.AddLayer(4, 4));
        var goal = new Point(2, 0);
        var elsewhere = _grid.FindPath(new Point(1, 0), goal);
        _movement.NavigateTo(_grid, goal, speed: 1f);

        //Act
        Action wrongStart = () => _movement.FollowPath(elsewhere, speed: 1f);
        Action wrongLayer = () => _movement.NavigateTo(other, goal, speed: 1f);
        Action noNumber = () => _movement.NavigateTo(_grid, goal, speed: float.NaN);
        Action noSpeed = () => _movement.NavigateTo(_grid, goal, speed: 0f);

        //Assert
        wrongStart.Should().Throw<ArgumentException>();
        wrongLayer.Should().Throw<ArgumentException>();
        noNumber.Should().Throw<ArgumentOutOfRangeException>();
        noSpeed.Should().Throw<ArgumentOutOfRangeException>();
        _movement.AdvanceMovement(2f);
        _sprite.GetPosition().Should().Be(new Vector2(2, 0));
    }

    [Fact]
    public void NavigateTo_uses_the_profile_of_the_sprite_unless_the_call_names_one()
    {
        //Arrange
        _scene.NavigationProfiles.Define("Infantry", new NavigationProfile().Block("Water"));
        var swimmer = _scene.NavigationProfiles.Define("Swimmer", new NavigationProfile().Allow("Water"));
        foreach (int row in Enumerable.Range(0, 4))
            _grid.SetTerrain(new Point(1, row), "Water");
        var goal = new Point(2, 0);
        _sprite.SetNavigationProfile("infantry");

        //Act
        _movement.NavigateTo(_grid, goal, speed: 1f);
        _movement.AdvanceMovement(2f);
        var refused = _blocked.Count;
        _movement.NavigateTo(_grid, goal, speed: 1f, swimmer);
        _movement.AdvanceMovement(2f);
        var swum = _sprite.GetPosition();
        _movement.NavigateTo(_grid, Point.Empty, speed: 1f, profile: null);
        _movement.AdvanceMovement(2f);

        //Assert
        refused.Should().Be(1);
        swum.Should().Be(new Vector2(2, 0));
        _sprite.GetPosition().Should().Be(Vector2.Zero);
        _sprite.NavigationProfileName.Should().Be("infantry");
    }
}
