using System.Numerics;

namespace CodeBrix.GameEngine.Graphics3D;

/// <summary>Where somebody stands on the ground, where it looks and how fast it goes.</summary>
/// <param name="Position">The place on the ground.</param>
/// <param name="Heading">Where it looks.</param>
/// <param name="Speed">How fast it goes, in metres per second.</param>
/// <param name="Height">How high above the ground it is.</param>
public readonly record struct GroundPose(Vector2 Position, float Heading, float Speed = 0f, float Height = 0f)
{
    /// <summary>Gets the pose between two others, for a picture between two steps.</summary>
    /// <param name="from">The pose at 0.</param>
    /// <param name="to">The pose at 1. The speed is always that of this pose.</param>
    /// <param name="amount">How far, from 0 to 1.</param>
    /// <param name="farthest">
    /// The longest way that is walked between two steps. Somebody who is farther away than that was moved by the game,
    /// through a door for example: the result is <paramref name="to"/> at once.
    /// </param>
    /// <returns>The pose.</returns>
    public static GroundPose Between(GroundPose from, GroundPose to, float amount, float farthest = float.PositiveInfinity)
    {
        if (Vector2.DistanceSquared(from.Position, to.Position) > farthest * farthest)
            return to;

        return new GroundPose(
            Vector2.Lerp(from.Position, to.Position, amount),
            Headings.Between(from.Heading, to.Heading, amount),
            to.Speed,
            float.Lerp(from.Height, to.Height, amount));
    }
}
