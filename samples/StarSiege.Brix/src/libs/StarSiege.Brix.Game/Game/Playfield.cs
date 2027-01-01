using System.Numerics;

namespace StarSiege.Brix.Game; //was previously: Gondwana.Demos.StarSiege;

/// <summary>
/// The space the mission is flown in. Its size is also the render resolution, so one unit is one pixel.
/// </summary>
public static class Playfield
{
    /// <summary>The width.</summary>
    public const int Width = 720;

    /// <summary>The height.</summary>
    public const int Height = 840;

    /// <summary>
    /// Tells whether two circles touch. Everything that can be hit is a circle.
    /// </summary>
    /// <param name="a">The centre of the first circle.</param>
    /// <param name="aRadius">The radius of the first circle.</param>
    /// <param name="b">The centre of the second circle.</param>
    /// <param name="bRadius">The radius of the second circle.</param>
    /// <returns><see langword="true"/> if they touch; otherwise, <see langword="false"/>.</returns>
    public static bool Touches(Vector2 a, float aRadius, Vector2 b, float bRadius) =>
        Vector2.DistanceSquared(a, b) <= (aRadius + bRadius) * (aRadius + bRadius);
}
