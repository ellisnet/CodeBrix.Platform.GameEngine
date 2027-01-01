using System.Collections.Generic;
using System.Numerics;

namespace CodeBrix.GameEngine.Graphics3D;

/// <summary>Says what a random place on a <see cref="GroundWorld"/> has to be like.</summary>
public sealed class GroundPlaceRules
{
    /// <summary>Gets or sets how much room there is around the place, free of obstacles.</summary>
    public float Radius { get; set; } = 0.5f;

    /// <summary>Gets or sets the place the distances are measured from; <see langword="null"/> for the middle of the world.</summary>
    public Vector2? Around { get; set; }

    /// <summary>Gets or sets the smallest distance from there.</summary>
    public float Nearest { get; set; }

    /// <summary>Gets or sets the largest distance from there.</summary>
    public float Farthest { get; set; } = float.PositiveInfinity;

    /// <summary>Gets or sets other places the new one keeps away from; <see langword="null"/> for none.</summary>
    public IReadOnlyList<Vector2>? Others { get; set; }

    /// <summary>Gets or sets how far it is from each of the <see cref="Others"/> at least.</summary>
    public float DistanceToOthers { get; set; }

    /// <summary>Gets or sets how often a place is tried before there is none.</summary>
    public int Attempts { get; set; } = 500;
}
