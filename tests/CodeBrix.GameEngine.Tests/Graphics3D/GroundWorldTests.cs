using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using CodeBrix.GameEngine.Graphics3D;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests.Graphics3D;

/// <summary>Validates <see cref="GroundWorld"/>, <see cref="GroundObstacle"/> and <see cref="GroundPlaceRules"/>.</summary>
public class GroundWorldTests
{
    private const float Radius = 0.35f;

    private static GroundWorld Forest(int seed, bool isRound = true)
    {
        var random = new Random(seed);
        GroundWorld world = isRound ? GroundWorld.Round(20f, new Vector2(3f, -2f)) : GroundWorld.Rectangle(new Vector2(40f, 24f), new Vector2(-5f, 1f));
        for (int index = 0; index < 60; index++)
        {
            var rules = new GroundPlaceRules { Radius = 1.6f };
            if (!world.TryFindPlace(random, rules, out Vector2 place))
                continue;
            world.Add(index % 3 == 0
                ? GroundObstacle.Box(place, new Vector2(0.5f + random.NextSingle(), 0.5f + random.NextSingle()), random.NextSingle() * 6f)
                : GroundObstacle.Circle(place, 0.2f + (random.NextSingle() * 0.6f)));
        }

        return world;
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    [InlineData(4, false)]
    public void whoever_is_pushed_out_is_free_and_inside(int seed, bool isRound)
    {
        //Arrange
        GroundWorld world = Forest(seed, isRound);
        var random = new Random(seed * 31);

        //Act
        int wrong = 0;
        for (int index = 0; index < 20_000; index++)
        {
            Vector2 wanted = world.Middle + new Vector2((random.NextSingle() - 0.5f) * 60f, (random.NextSingle() - 0.5f) * 60f);
            Vector2 place = world.PushOut(wanted, Radius);
            if (!world.IsFree(place, Radius) || (world.IsFree(wanted, Radius) && Vector2.Distance(wanted, place) > 0.01f))
                wrong++;
        }

        //Assert
        world.Obstacles.Count.Should().BeGreaterThan(30);
        wrong.Should().Be(0);
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(6, false)]
    public void whoever_walks_is_always_free_and_gets_about(int seed, bool isRound)
    {
        //Arrange
        GroundWorld world = Forest(seed, isRound);
        var random = new Random(seed);
        world.TryFindPlace(random, new GroundPlaceRules { Radius = Radius }, out Vector2 place).Should().BeTrue();

        //Act
        int notFree = 0;
        int stuck = 0;
        for (int walk = 0; walk < 300; walk++)
        {
            Vector2 before = place;
            float heading = random.NextSingle() * MathF.Tau;
            Vector2 way = Headings.Direction(heading) * 0.08f;
            for (int step = 0; step < 60; step++)
            {
                place = world.Walk(place, way, Radius);
                if (!world.IsFree(place, Radius))
                    notFree++;
            }

            // Straight against a wall one stands still; whoever turns round must get away again.
            if (Vector2.Distance(before, place) < 0.05f && Vector2.Distance(world.Walk(place, -way, Radius), place) < 0.01f)
                stuck++;
        }

        //Assert
        notFree.Should().Be(0);
        stuck.Should().Be(0);
    }

    [Fact]
    public void whoever_walks_against_a_tree_slides_along_it()
    {
        //Arrange
        GroundWorld world = GroundWorld.Round(20f);
        world.Add(GroundObstacle.Circle(new Vector2(0.2f, 3f), 1f));
        Vector2 place = Vector2.Zero;

        //Act
        for (int step = 0; step < 200; step++)
            place = world.Walk(place, new Vector2(0f, 0.05f), 0.5f);

        //Assert
        place.Y.Should().BeGreaterThan(5f);
        place.X.Should().BeLessThan(0f);
    }

    [Fact]
    public void whoever_is_fast_does_not_jump_over_a_wall()
    {
        //Arrange
        GroundWorld world = GroundWorld.Rectangle(new Vector2(40f, 40f));
        world.Add(GroundObstacle.Box(new Vector2(0f, 5f), new Vector2(40f, 0.2f)));

        //Act
        Vector2 place = world.Walk(Vector2.Zero, new Vector2(0f, 15f), 0.3f);

        //Assert
        place.Y.Should().BeApproximately(4.6f, 0.01f);
    }

    [Fact]
    public void whoever_stands_exactly_in_the_middle_of_a_thing_gets_out()
    {
        //Arrange
        GroundWorld world = GroundWorld.Round(20f);
        world.Add(GroundObstacle.Circle(Vector2.Zero, 1f));
        world.Add(GroundObstacle.Box(new Vector2(6f, 0f), new Vector2(1f, 3f), 0.4f));

        //Act
        Vector2 first = world.PushOut(Vector2.Zero, 0.5f);
        Vector2 second = world.PushOut(new Vector2(6f, 0f), 0.5f);

        //Assert
        first.Length().Should().BeApproximately(1.5f, 1e-4f);
        world.IsFree(second, 0.5f).Should().BeTrue();
        Vector2.Distance(second, new Vector2(6f, 0f)).Should().BeApproximately(1f, 1e-3f);
    }

    [Fact]
    public void a_thing_at_the_edge_does_not_push_anybody_out_of_the_world()
    {
        //Arrange
        GroundWorld world = GroundWorld.Round(10f);
        world.Add(GroundObstacle.Circle(new Vector2(9f, 0f), 0.8f));

        //Act
        Vector2 place = world.PushOut(new Vector2(9.3f, 0.1f), 0.4f);

        //Assert
        place.Length().Should().BeLessThanOrEqualTo(9.601f);
        world.IsFree(place, 0.4f).Should().BeTrue();
    }

    [Fact]
    public void a_number_that_got_lost_moves_nobody()
    {
        //Arrange
        GroundWorld world = GroundWorld.Round(10f, Vector2.One);

        //Act
        Vector2 walked = world.Walk(new Vector2(2f, 3f), new Vector2(float.NaN, 1f), 0.5f);
        Vector2 pushed = world.PushOut(new Vector2(float.NaN, 0f), 0.5f);

        //Assert
        walked.Should().Be(new Vector2(2f, 3f));
        pushed.Should().Be(Vector2.One);
        world.IsFree(new Vector2(float.NaN, 0f), 0.5f).Should().BeFalse();
    }

    [Fact]
    public void a_way_is_free_when_nothing_is_nearer_than_the_radius()
    {
        //Arrange
        GroundWorld world = GroundWorld.Round(20f);
        world.Add(GroundObstacle.Circle(new Vector2(0f, 5f), 1f));
        world.Add(GroundObstacle.Box(new Vector2(10f, 0f), new Vector2(2f, 2f), MathF.PI / 4f));

        //Act
        bool through = world.IsWayFree(Vector2.Zero, new Vector2(0f, 10f), 0f);
        bool near = world.IsWayFree(new Vector2(1.4f, 0f), new Vector2(1.4f, 10f), 0.5f);
        bool beside = world.IsWayFree(new Vector2(1.6f, 0f), new Vector2(1.6f, 10f), 0.5f);
        bool overTheCorner = world.IsWayFree(new Vector2(8.7f, -5f), new Vector2(8.7f, 5f), 0f);
        bool besideTheCorner = world.IsWayFree(new Vector2(8.5f, -5f), new Vector2(8.5f, 5f), 0f);
        bool outside = world.IsWayFree(Vector2.Zero, new Vector2(0f, -30f), 0f);

        //Assert
        through.Should().BeFalse();
        near.Should().BeFalse();
        beside.Should().BeTrue();
        overTheCorner.Should().BeFalse();
        besideTheCorner.Should().BeTrue();
        outside.Should().BeFalse();
    }

    [Fact]
    public void random_places_keep_their_rules_and_come_again_with_the_same_seed()
    {
        //Arrange
        GroundWorld world = Forest(7);
        List<Vector2> Places(int seed)
        {
            var random = new Random(seed);
            var places = new List<Vector2>();
            while (places.Count < 12
                && world.TryFindPlace(random, new GroundPlaceRules { Radius = 0.5f, Nearest = 5f, Farthest = 16f, Others = places, DistanceToOthers = 4f }, out Vector2 place))
                places.Add(place);
            return places;
        }

        //Act
        List<Vector2> first = Places(3);
        List<Vector2> again = Places(3);

        //Assert
        first.Should().HaveCount(12);
        again.Should().Equal(first);
        Places(4).Should().NotEqual(first);
        first.Should().OnlyContain(place => world.IsFree(place, 0.5f));
        first.Should().OnlyContain(place => Vector2.Distance(place, world.Middle) >= 4.99f && Vector2.Distance(place, world.Middle) <= 16.01f);
        first.SelectMany((one, index) => first.Skip(index + 1).Select(other => Vector2.Distance(one, other))).Min().Should().BeGreaterThanOrEqualTo(4f);
    }

    [Fact]
    public void there_is_no_place_when_the_rules_cannot_be_kept()
    {
        //Arrange
        GroundWorld world = GroundWorld.Rectangle(new Vector2(10f, 10f));

        //Act
        bool isFound = world.TryFindPlace(new Random(1), new GroundPlaceRules { Radius = 6f }, out _);
        bool isFoundFar = world.TryFindPlace(new Random(1), new GroundPlaceRules { Nearest = 50f }, out _);

        //Assert
        isFound.Should().BeFalse();
        isFoundFar.Should().BeFalse();
    }

    [Fact]
    public void a_way_round_a_wall_is_found_and_can_be_walked()
    {
        //Arrange
        GroundWorld world = GroundWorld.Rectangle(new Vector2(30f, 30f));
        world.Add(GroundObstacle.Box(new Vector2(-3f, 0f), new Vector2(24f, 1f)));
        Vector2 from = new(-5f, -8f);
        Vector2 to = new(-5f, 8f);

        //Act
        IReadOnlyList<Vector2> path = world.FindPath(from, to, Radius);

        //Assert
        path[0].Should().Be(from);
        path[^1].Should().Be(to);
        path.Count.Should().BeInRange(3, 6);
        for (int corner = 1; corner < path.Count; corner++)
            world.IsWayFree(path[corner - 1], path[corner], Radius).Should().BeTrue();
    }

    [Theory]
    [InlineData(11, true)]
    [InlineData(12, false)]
    public void every_way_through_a_forest_is_free_from_corner_to_corner(int seed, bool isRound)
    {
        //Arrange
        GroundWorld world = Forest(seed, isRound);
        var random = new Random(seed);
        var rules = new GroundPlaceRules { Radius = Radius };

        //Act
        int found = 0;
        int blocked = 0;
        for (int index = 0; index < 60; index++)
        {
            world.TryFindPlace(random, rules, out Vector2 from);
            world.TryFindPlace(random, rules, out Vector2 to);
            IReadOnlyList<Vector2> path = world.FindPath(from, to, Radius);
            if (path.Count > 0)
                found++;
            for (int corner = 1; corner < path.Count; corner++)
            {
                if (!world.IsWayFree(path[corner - 1], path[corner], Radius))
                    blocked++;
            }
        }

        //Assert
        found.Should().Be(60);
        blocked.Should().Be(0);
    }

    [Fact]
    public void a_closed_room_cannot_be_reached_until_its_door_opens()
    {
        //Arrange
        GroundWorld world = GroundWorld.Round(20f);
        GroundObstacle door = GroundObstacle.Box(new Vector2(0f, -3f), new Vector2(6f, 0.5f));
        world.Add(GroundObstacle.Box(new Vector2(0f, 3f), new Vector2(6f, 0.5f)));
        world.Add(GroundObstacle.Box(new Vector2(-3f, 0f), new Vector2(0.5f, 6.5f)));
        world.Add(GroundObstacle.Box(new Vector2(3f, 0f), new Vector2(0.5f, 6.5f)));
        world.Add(door);

        //Act
        bool closed = world.CanReach(new Vector2(0f, -10f), Vector2.Zero, Radius);
        world.Remove(door).Should().BeTrue();
        bool open = world.CanReach(new Vector2(0f, -10f), Vector2.Zero, Radius);

        //Assert
        closed.Should().BeFalse();
        open.Should().BeTrue();
    }

    [Fact]
    public void sizes_that_are_none_are_refused()
    {
        //Arrange
        Action[] attempts =
        [
            () => GroundWorld.Round(0f),
            () => GroundWorld.Round(float.NaN),
            () => GroundWorld.Rectangle(new Vector2(3f, -1f)),
            () => GroundObstacle.Circle(Vector2.Zero, -1f),
            () => GroundObstacle.Box(new Vector2(float.NaN, 0f), Vector2.One),
            () => GroundWorld.Round(1f).PathCellSize = 0f,
        ];

        //Act //Assert
        foreach (Action attempt in attempts)
            attempt.Should().Throw<ArgumentOutOfRangeException>();
        Action empty = () => GroundWorld.Round(1f).Add(default);
        empty.Should().Throw<ArgumentException>();
    }
}
