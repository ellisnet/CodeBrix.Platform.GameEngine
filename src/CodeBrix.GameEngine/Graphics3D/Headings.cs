using System;
using System.Numerics;

namespace CodeBrix.GameEngine.Graphics3D;

/// <summary>
/// Directions on the ground. A place on the ground is the (X, Z) of the scene; a heading is an angle in radians, 0 along
/// +Z and a quarter turn along +X.
/// </summary>
public static class Headings
{
    /// <summary>Gets the direction of a heading.</summary>
    /// <param name="heading">The heading.</param>
    /// <returns>A vector of length 1.</returns>
    public static Vector2 Direction(float heading) => new(MathF.Sin(heading), MathF.Cos(heading));

    /// <summary>Gets the direction to the right of a heading, as somebody sees it who looks that way.</summary>
    /// <param name="heading">The heading.</param>
    /// <returns>A vector of length 1.</returns>
    public static Vector2 Right(float heading) => new(-MathF.Cos(heading), MathF.Sin(heading));

    /// <summary>Gets the heading of a direction.</summary>
    /// <param name="direction">The direction; it need not have length 1.</param>
    /// <returns>The heading; 0 for a direction without a length.</returns>
    public static float Of(Vector2 direction) => MathF.Atan2(direction.X, direction.Y);

    /// <summary>Gets the shortest turn from one heading to another.</summary>
    /// <param name="from">The heading at the start.</param>
    /// <param name="to">The heading at the end.</param>
    /// <returns>The turn, from minus half a turn to half a turn.</returns>
    public static float Turn(float from, float to) => MathF.IEEERemainder(to - from, MathF.Tau);

    /// <summary>Gets a heading between two others, on the shorter way.</summary>
    /// <param name="from">The heading at 0.</param>
    /// <param name="to">The heading at 1.</param>
    /// <param name="amount">How far, from 0 to 1.</param>
    /// <returns>The heading.</returns>
    public static float Between(float from, float to, float amount) => from + (Turn(from, to) * amount);

    /// <summary>Turns a place on the ground into a point of the scene.</summary>
    /// <param name="place">The place.</param>
    /// <param name="height">The height above the ground.</param>
    /// <returns>The point.</returns>
    public static Vector3 At(Vector2 place, float height = 0f) => new(place.X, height, place.Y);

    /// <summary>Gets the place on the ground under a point of the scene.</summary>
    /// <param name="point">The point.</param>
    /// <returns>The place.</returns>
    public static Vector2 Under(Vector3 point) => new(point.X, point.Z);
}
