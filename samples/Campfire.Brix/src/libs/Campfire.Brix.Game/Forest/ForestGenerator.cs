using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Campfire.Brix.Game.Play;
using CodeBrix.GameEngine.Graphics3D;

namespace Campfire.Brix.Game.Forest;

/// <summary>
/// Makes a forest from a number: the same number gives the same forest. The friends, the wood, the torches and the
/// paths are placed first and keep a free space around them; trees and rocks fill the rest and never stand closer
/// together than an animal needs. A forest in which something could not be reached is thrown away.
/// </summary>
public static class ForestGenerator
{
    private const int PathCount = 4;
    private const float PathHalfWidth = 1.5f;
    private const float CampClearing = 9f;

    // The camera of a new game stands behind the fox and looks at the camp: nothing may be in its way.
    private const float FirstViewRadius = 5.5f;
    private static readonly Vector2 FirstViewMiddle = new(0f, -10f);
    private const float FreeSpaceAroundThings = 1.6f;

    /// <summary>Makes a forest.</summary>
    /// <param name="seed">The number to make it from.</param>
    /// <param name="balance">The numbers of the game.</param>
    /// <returns>The forest.</returns>
    public static ForestLayout Create(int seed, GameBalance balance)
    {
        ArgumentNullException.ThrowIfNull(balance);
        for (int attempt = 0; attempt < 50; attempt++)
        {
            ForestLayout forest = Build(seed, new Random(unchecked((seed * 397) + attempt)), balance);
            if (IsComplete(forest, balance))
                return forest;
        }

        throw new InvalidOperationException("No forest with these numbers can be walked through; look at GameBalance.");
    }

    /// <summary>Gets whether a forest has everything the game needs, and all of it can be reached.</summary>
    /// <param name="forest">The forest.</param>
    /// <param name="balance">The numbers of the game.</param>
    /// <returns><see langword="true"/> if the forest can be played.</returns>
    public static bool IsComplete(ForestLayout forest, GameBalance balance)
    {
        ArgumentNullException.ThrowIfNull(forest);
        ArgumentNullException.ThrowIfNull(balance);
        if (forest.Friends.Count != Enum.GetValues<AnimalKind>().Length || forest.Wood.Count != balance.WoodPieces)
            return false;

        return forest.Friends.Concat(forest.Wood).All(place => forest.Ground.CanReach(ForestLayout.FoxStart, place, balance.AnimalRadius));
    }

    private static ForestLayout Build(int seed, Random random, GameBalance balance)
    {
        List<IReadOnlyList<Vector2>> paths = CreatePaths(random, balance);
        List<Vector2> torches = CreateTorches(paths);
        List<Vector2> friends = CreateFriends(random, balance);
        List<Vector2> wood = CreateWood(random, balance, friends);
        var obstacles = new List<Obstacle>
        {
            new(ObstacleKind.Campfire, Vector2.Zero, 0.95f, 0.6f, 0f),
            new(ObstacleKind.Tent, new Vector2(5.2f, 3.4f), 1.6f, 2.1f, MathF.PI + 1f),
        };
        obstacles.AddRange(torches.Select(torch => new Obstacle(ObstacleKind.Torch, torch, 0.25f, 1.5f, 0f)));

        // What keeps a free space around it is an obstacle for the trees too. They may stand on the edge of the forest.
        float gap = balance.FreeSpaceBetweenObstacles;
        GroundWorld plan = GroundWorld.Round(balance.ForestRadius * 2f);
        plan.Add(GroundObstacle.Circle(FirstViewMiddle, FirstViewRadius - gap));
        foreach (Obstacle obstacle in obstacles)
            plan.Add(GroundObstacle.Circle(obstacle.Position, obstacle.Radius));
        foreach (Vector2 place in friends.Concat(wood))
            plan.Add(GroundObstacle.Circle(place, FreeSpaceAroundThings - gap));
        foreach (Vector2 point in paths.SelectMany(path => path))
            plan.Add(GroundObstacle.Circle(point, MathF.Max(PathHalfWidth - gap, 0.01f)));

        for (int rock = 0; rock < balance.Rocks; rock++)
            Plant(obstacles, plan, random, CreateRock(random), 1f, balance);
        for (int tree = 0; tree < balance.Trees; tree++)
            Plant(obstacles, plan, random, CreateTree(random), 1.5f, balance);

        return new ForestLayout(seed, balance.ForestRadius, obstacles, friends, wood, torches, paths);
    }

    private static List<IReadOnlyList<Vector2>> CreatePaths(Random random, GameBalance balance)
    {
        var paths = new List<IReadOnlyList<Vector2>>();
        float first = Between(random, 0f, MathF.Tau);
        for (int index = 0; index < PathCount; index++)
        {
            float heading = first + (index * MathF.Tau / PathCount) + Between(random, -0.25f, 0.25f);
            float bend = Between(random, 0.12f, 0.35f) * (random.Next(2) == 0 ? -1f : 1f);
            var points = new List<Vector2>();
            for (float distance = 5f; distance < balance.ForestRadius - 14f; distance += 0.8f)
                points.Add(Headings.Direction(heading + (bend * MathF.Sin(distance * 0.13f))) * distance);
            paths.Add(points);
        }

        return paths;
    }

    private static List<Vector2> CreateTorches(List<IReadOnlyList<Vector2>> paths)
    {
        var torches = new List<Vector2>();
        foreach (IReadOnlyList<Vector2> path in paths)
        {
            foreach (int point in new[] { 10, 25 })
            {
                Vector2 along = Vector2.Normalize(path[point + 1] - path[point]);
                torches.Add(path[point] + (new Vector2(-along.Y, along.X) * PathHalfWidth));
            }
        }

        return torches;
    }

    private static List<Vector2> CreateFriends(Random random, GameBalance balance)
    {
        // One friend in each fifth of the circle, each at another distance.
        int count = Enum.GetValues<AnimalKind>().Length;
        int[] places = Enumerable.Range(0, count).ToArray();
        random.Shuffle(places);
        float first = Between(random, 0f, MathF.Tau);
        float step = (balance.FarthestFriend - balance.NearestFriend) / (count - 1);
        var friends = new List<Vector2>();
        for (int index = 0; index < count; index++)
        {
            float heading = first + (index * MathF.Tau / count) + Between(random, -0.3f, 0.3f);
            friends.Add(Headings.Direction(heading) * (balance.NearestFriend + (step * places[index])));
        }

        return friends;
    }

    private static List<Vector2> CreateWood(Random random, GameBalance balance, List<Vector2> friends)
    {
        GroundWorld forest = GroundWorld.Round(balance.ForestRadius);
        var wood = new List<Vector2>();
        var taken = new List<Vector2>(friends);
        for (int piece = 0; piece < balance.WoodPieces; piece++)
        {
            bool isNear = piece < balance.WoodPiecesNearCamp;
            var rules = new GroundPlaceRules
            {
                Nearest = CampClearing + (isNear ? 1f : 8f),
                Farthest = isNear ? CampClearing + 8f : balance.ForestRadius - 3f,
                Others = taken,
                DistanceToOthers = isNear ? 6f : 5f,
            };
            if (!forest.TryFindPlace(random, rules, out Vector2 place))
                continue;

            wood.Add(place);
            taken.Add(place);
        }

        return wood;
    }

    private static void Plant(List<Obstacle> obstacles, GroundWorld plan, Random random, Obstacle thing, float fromCamp, GameBalance balance)
    {
        var rules = new GroundPlaceRules
        {
            Radius = thing.Radius + balance.FreeSpaceBetweenObstacles,
            Nearest = CampClearing + fromCamp,
            Farthest = balance.ForestRadius,
            Attempts = 60,
        };
        if (!plan.TryFindPlace(random, rules, out Vector2 place))
            return;

        obstacles.Add(thing with { Position = place });
        plan.Add(GroundObstacle.Circle(place, thing.Radius));
    }

    private static Obstacle CreateTree(Random random)
    {
        ObstacleKind kind = random.Next(10) switch
        {
            < 5 => ObstacleKind.Tree,
            < 9 => ObstacleKind.TallTree,
            _ => ObstacleKind.AutumnTree,
        };
        float height = kind == ObstacleKind.TallTree ? Between(random, 5.4f, 7.2f) : Between(random, 3.8f, 5.4f);
        return new Obstacle(kind, default, 0.4f, height, Between(random, 0f, MathF.Tau));
    }

    private static Obstacle CreateRock(Random random)
    {
        ObstacleKind kind = random.Next(2) == 0 ? ObstacleKind.Rock : ObstacleKind.RockHeap;
        float height = Between(random, 0.9f, 1.7f);
        return new Obstacle(kind, default, height * 0.8f, height, Between(random, 0f, MathF.Tau));
    }

    private static float Between(Random random, float from, float to) => from + (random.NextSingle() * (to - from));
}
