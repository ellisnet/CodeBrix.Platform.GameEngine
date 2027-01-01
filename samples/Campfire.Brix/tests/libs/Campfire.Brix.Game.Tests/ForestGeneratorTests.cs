using System.Linq;
using System.Numerics;
using Campfire.Brix.Game.Forest;
using CodeBrix.GameEngine.Graphics3D;
using SilverAssertions;
using Xunit;

namespace Campfire.Brix.Game.Tests;

/// <summary>Tests for the forests: everything the game needs is there and can be reached.</summary>
public class ForestGeneratorTests
{
    private static readonly GameBalance Balance = GameBalance.Default;

    [Fact]
    public void Every_friend_and_every_piece_of_wood_can_be_reached_in_many_forests()
    {
        for (int seed = 0; seed < 300; seed++)
        {
            //Arrange + Act
            ForestLayout forest = ForestGenerator.Create(seed, Balance);
            bool IsReachable(Vector2 place) => forest.Ground.FindPath(ForestLayout.FoxStart, place, Balance.AnimalRadius).Count > 0;

            //Assert
            forest.Friends.Count.Should().Be(5);
            forest.Wood.Count.Should().Be(Balance.WoodPieces);
            forest.Friends.All(IsReachable).Should().BeTrue($"friends of forest {seed}");
            forest.Wood.All(IsReachable).Should().BeTrue($"wood of forest {seed}");
        }
    }

    [Fact]
    public void Obstacles_leave_room_for_an_animal_between_them()
    {
        for (int seed = 0; seed < 50; seed++)
        {
            //Arrange + Act
            ForestLayout forest = ForestGenerator.Create(seed, Balance);
            float narrowest = float.MaxValue;
            for (int first = 0; first < forest.Obstacles.Count; first++)
            {
                for (int second = first + 1; second < forest.Obstacles.Count; second++)
                {
                    Obstacle a = forest.Obstacles[first];
                    Obstacle b = forest.Obstacles[second];
                    narrowest = System.MathF.Min(narrowest, Vector2.Distance(a.Position, b.Position) - a.Radius - b.Radius);
                }
            }

            //Assert
            narrowest.Should().BeGreaterThan(Balance.AnimalRadius * 2f);
        }
    }

    [Fact]
    public void The_same_seed_gives_the_same_forest()
    {
        //Arrange + Act
        ForestLayout first = ForestGenerator.Create(7, Balance);
        ForestLayout second = ForestGenerator.Create(7, Balance);
        ForestLayout other = ForestGenerator.Create(8, Balance);

        //Assert
        second.Obstacles.SequenceEqual(first.Obstacles).Should().BeTrue();
        second.Friends.SequenceEqual(first.Friends).Should().BeTrue();
        other.Friends.SequenceEqual(first.Friends).Should().BeFalse();
    }

    [Fact]
    public void Enough_trees_find_a_place()
    {
        for (int seed = 0; seed < 50; seed++)
        {
            //Arrange + Act
            ForestLayout forest = ForestGenerator.Create(seed, Balance);

            //Assert
            forest.Obstacles.Count.Should().BeGreaterThan((int)(Balance.Trees * 0.9f));
        }
    }

    [Fact]
    public void Friends_are_far_from_the_camp_and_some_wood_is_near()
    {
        //Arrange + Act
        ForestLayout forest = ForestGenerator.Create(3, Balance);

        //Assert
        forest.Friends.All(friend => friend.Length() >= Balance.NearestFriend - 0.01f).Should().BeTrue();
        forest.Wood.Count(wood => wood.Length() < 18f).Should().BeGreaterThanOrEqualTo(Balance.WoodPiecesNearCamp);
    }

    [Fact]
    public void Nothing_stands_between_the_first_camera_and_the_camp()
    {
        for (int seed = 0; seed < 50; seed++)
        {
            //Arrange + Act
            ForestLayout forest = ForestGenerator.Create(seed, Balance);

            //Assert
            forest.Obstacles
                .Where(obstacle => obstacle.Kind != ObstacleKind.Torch)
                .Any(obstacle => obstacle.Position.Y is < -1f and > -12f && System.MathF.Abs(obstacle.Position.X) < 4f)
                .Should().BeFalse($"forest {seed}");
        }
    }

    [Fact]
    public void A_walled_in_friend_makes_a_forest_incomplete()
    {
        //Arrange
        ForestLayout forest = ForestGenerator.Create(3, Balance);
        Vector2 friend = forest.Friends[0];
        var wall = Enumerable.Range(0, 24)
            .Select(index => new Obstacle(ObstacleKind.Rock, friend + (Headings.Direction(index * System.MathF.Tau / 24f) * 2f), 0.4f, 1f, 0f));
        var walledIn = new ForestLayout(3, forest.Radius, [.. forest.Obstacles, .. wall], forest.Friends, forest.Wood, forest.Torches, forest.Paths);

        //Act
        bool isComplete = ForestGenerator.IsComplete(walledIn, Balance);

        //Assert
        ForestGenerator.IsComplete(forest, Balance).Should().BeTrue();
        isComplete.Should().BeFalse();
    }
}
