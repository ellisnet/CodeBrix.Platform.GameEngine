using System.Collections.Generic;
using System.Numerics;

namespace Campfire.Brix.Game.Forest;

/// <summary>
/// One forest: what stands where at the start of a game. It never changes, so every thread may read it. The campfire
/// is at (0, 0).
/// </summary>
public sealed class ForestLayout
{
    /// <summary>Creates a forest.</summary>
    /// <param name="seed">The number the forest was made from.</param>
    /// <param name="radius">The radius of the part the animals can walk in.</param>
    /// <param name="obstacles">What stands in the way.</param>
    /// <param name="friends">Where the friends wait, one for each <see cref="Play.AnimalKind"/>, in that order.</param>
    /// <param name="wood">Where the wood lies.</param>
    /// <param name="torches">Where the torches stand.</param>
    /// <param name="paths">The middle lines of the paths, each from the camp outwards.</param>
    public ForestLayout(
        int seed,
        float radius,
        IReadOnlyList<Obstacle> obstacles,
        IReadOnlyList<Vector2> friends,
        IReadOnlyList<Vector2> wood,
        IReadOnlyList<Vector2> torches,
        IReadOnlyList<IReadOnlyList<Vector2>> paths)
    {
        Seed = seed;
        Radius = radius;
        Obstacles = obstacles;
        Friends = friends;
        Wood = wood;
        Torches = torches;
        Paths = paths;
    }

    /// <summary>Gets where the fox stands at the start of a game: in front of the fire.</summary>
    public static Vector2 FoxStart { get; } = new(0f, -4.2f);

    /// <summary>Gets the number the forest was made from.</summary>
    public int Seed { get; }

    /// <summary>Gets the radius of the part the animals can walk in.</summary>
    public float Radius { get; }

    /// <summary>Gets what stands in the way.</summary>
    public IReadOnlyList<Obstacle> Obstacles { get; }

    /// <summary>Gets where the friends wait, one for each <see cref="Play.AnimalKind"/>, in that order.</summary>
    public IReadOnlyList<Vector2> Friends { get; }

    /// <summary>Gets where the wood lies.</summary>
    public IReadOnlyList<Vector2> Wood { get; }

    /// <summary>Gets where the torches stand.</summary>
    public IReadOnlyList<Vector2> Torches { get; }

    /// <summary>Gets the middle lines of the paths, each from the camp outwards.</summary>
    public IReadOnlyList<IReadOnlyList<Vector2>> Paths { get; }

    /// <summary>
    /// Moves a circle out of everything it stands in, and back into the forest if it left it. A circle that walks
    /// against a tree slides along it.
    /// </summary>
    /// <param name="position">The middle of the circle.</param>
    /// <param name="radius">The radius of the circle.</param>
    /// <returns>The nearest free position.</returns>
    public Vector2 PushOut(Vector2 position, float radius)
    {
        // Three rounds: being pushed out of one obstacle can move the circle against its neighbour.
        for (int round = 0; round < 3; round++)
        {
            for (int index = 0; index < Obstacles.Count; index++)
            {
                Obstacle obstacle = Obstacles[index];
                Vector2 away = position - obstacle.Position;
                float reach = obstacle.Radius + radius;
                float squared = away.LengthSquared();
                if (squared >= reach * reach)
                    continue;

                float distance = System.MathF.Sqrt(squared);
                Vector2 direction = distance > 1e-4f ? away / distance : Vector2.UnitY;
                position = obstacle.Position + (direction * reach);
            }
        }

        float edge = Radius - radius;
        return position.LengthSquared() > edge * edge ? Vector2.Normalize(position) * edge : position;
    }
}
