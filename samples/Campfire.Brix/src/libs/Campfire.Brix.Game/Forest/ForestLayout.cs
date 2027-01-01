using System.Collections.Generic;
using System.Numerics;
using CodeBrix.GameEngine.Graphics3D;

namespace Campfire.Brix.Game.Forest;

/// <summary>
/// One forest: what stands where at the start of a game. It never changes, so every thread may read it. The campfire
/// is at (0, 0).
/// </summary>
/// <param name="Seed">The number the forest was made from.</param>
/// <param name="Radius">The radius of the part the animals can walk in.</param>
/// <param name="Obstacles">What stands in the way.</param>
/// <param name="Friends">Where the friends wait, one for each <see cref="Play.AnimalKind"/>, in that order.</param>
/// <param name="Wood">Where the wood lies.</param>
/// <param name="Torches">Where the torches stand.</param>
/// <param name="Paths">The middle lines of the paths, each from the camp outwards.</param>
public sealed record ForestLayout(
    int Seed,
    float Radius,
    IReadOnlyList<Obstacle> Obstacles,
    IReadOnlyList<Vector2> Friends,
    IReadOnlyList<Vector2> Wood,
    IReadOnlyList<Vector2> Torches,
    IReadOnlyList<IReadOnlyList<Vector2>> Paths)
{
    /// <summary>Gets where the fox stands at the start of a game: in front of the fire.</summary>
    public static Vector2 FoxStart { get; } = new(0f, -4.2f);

    /// <summary>Gets the ground with everything that stands in the way, for walking and for finding ways.</summary>
    public GroundWorld Ground { get; } = CreateGround(Radius, Obstacles);

    private static GroundWorld CreateGround(float radius, IReadOnlyList<Obstacle> obstacles)
    {
        GroundWorld ground = GroundWorld.Round(radius);
        foreach (Obstacle obstacle in obstacles)
            ground.Add(GroundObstacle.Circle(obstacle.Position, obstacle.Radius));
        return ground;
    }
}
