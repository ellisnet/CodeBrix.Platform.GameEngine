using System.Numerics;
using Campfire.Brix.Game.Forest;

namespace Campfire.Brix.Game.Play;

/// <summary>Where an animal is and what it is doing.</summary>
/// <param name="Position">Its place on the ground.</param>
/// <param name="Heading">Where it looks.</param>
/// <param name="Speed">How fast it goes, in metres per second.</param>
public readonly record struct AnimalPose(Vector2 Position, float Heading, float Speed)
{
    /// <summary>Gets the pose between two others.</summary>
    /// <param name="from">The pose at 0.</param>
    /// <param name="to">The pose at 1.</param>
    /// <param name="amount">How far, from 0 to 1.</param>
    /// <returns>The pose.</returns>
    public static AnimalPose Between(AnimalPose from, AnimalPose to, float amount) => new(
        Vector2.Lerp(from.Position, to.Position, amount),
        Headings.Between(from.Heading, to.Heading, amount),
        to.Speed);
}
