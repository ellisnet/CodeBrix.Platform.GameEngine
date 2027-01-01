using System;
using System.Numerics;

namespace CodeBrix.GameEngine.Graphics3D;

/// <summary>A thing on a <see cref="GroundWorld"/> that nobody walks through: a circle or a turned rectangle.</summary>
public readonly record struct GroundObstacle
{
    private GroundObstacle(Vector2 position, Vector2 half, float heading, float radius)
    {
        Position = position;
        HalfSize = half;
        Heading = heading;
        Radius = radius;
    }

    /// <summary>Gets where its middle is.</summary>
    public Vector2 Position { get; }

    /// <summary>Gets half the sides of a rectangle: to its right, and ahead. Zero for a circle.</summary>
    public Vector2 HalfSize { get; }

    /// <summary>Gets how a rectangle is turned.</summary>
    public float Heading { get; }

    /// <summary>Gets the radius of a circle. Zero for a rectangle.</summary>
    public float Radius { get; }

    /// <summary>Gets whether it is a rectangle.</summary>
    public bool IsBox => HalfSize != Vector2.Zero;

    /// <summary>Gets how far it goes from its middle at most.</summary>
    internal float Reach => Radius + HalfSize.Length();

    /// <summary>Makes a circle, for a tree, a rock or a post.</summary>
    /// <param name="position">Where its middle is.</param>
    /// <param name="radius">Its radius.</param>
    /// <returns>The obstacle.</returns>
    public static GroundObstacle Circle(Vector2 position, float radius)
    {
        ThrowIfBad(position, radius);
        return new GroundObstacle(position, Vector2.Zero, 0f, radius);
    }

    /// <summary>Makes a rectangle, for a house or a wall.</summary>
    /// <param name="position">Where its middle is.</param>
    /// <param name="size">How wide it is, and how deep.</param>
    /// <param name="heading">Where its depth points to. See <see cref="Headings"/>.</param>
    /// <returns>The obstacle.</returns>
    public static GroundObstacle Box(Vector2 position, Vector2 size, float heading = 0f)
    {
        ThrowIfBad(position, MathF.Min(size.X, size.Y));
        if (!float.IsFinite(heading) || !float.IsFinite(size.X + size.Y))
            throw new ArgumentOutOfRangeException(nameof(size), "An obstacle is made of finite numbers.");
        return new GroundObstacle(position, size / 2f, heading, 0f);
    }

    /// <summary>Moves a circle out of the obstacle if it is in it.</summary>
    /// <param name="position">The middle of the circle.</param>
    /// <param name="radius">The radius of the circle.</param>
    /// <returns>Whether it was moved.</returns>
    internal bool Push(ref Vector2 position, float radius)
    {
        Vector2 away = position - Position;
        if (!IsBox)
        {
            float reach = Radius + radius;
            float squared = away.LengthSquared();
            if (squared >= reach * reach)
                return false;

            float distance = MathF.Sqrt(squared);
            position = Position + ((distance > 1e-4f ? away / distance : Vector2.UnitY) * reach);
            return true;
        }

        Vector2 local = ToLocal(away);
        Vector2 nearest = Vector2.Clamp(local, -HalfSize, HalfSize);
        Vector2 beyond = local - nearest;
        float outside = beyond.Length();
        if (outside >= radius && outside > 0f)
            return false;

        if (outside > 1e-4f)
        {
            local = nearest + (beyond / outside * radius);
        }
        else
        {
            // Inside: out through the nearest side.
            Vector2 left = HalfSize - Vector2.Abs(local);
            if (left.X < left.Y)
                local.X = (local.X < 0f ? -1f : 1f) * (HalfSize.X + radius);
            else
                local.Y = (local.Y < 0f ? -1f : 1f) * (HalfSize.Y + radius);
        }

        position = Position + FromLocal(local);
        return true;
    }

    /// <summary>Gets how far a point is from the obstacle; 0 inside.</summary>
    /// <param name="position">The point.</param>
    internal float DistanceTo(Vector2 position)
    {
        Vector2 away = position - Position;
        if (!IsBox)
            return MathF.Max(0f, away.Length() - Radius);
        Vector2 local = ToLocal(away);
        return Vector2.Distance(local, Vector2.Clamp(local, -HalfSize, HalfSize));
    }

    /// <summary>Gets how far a straight way passes from the obstacle; 0 when it goes through it.</summary>
    /// <param name="from">The start of the way.</param>
    /// <param name="to">The end of the way.</param>
    internal float DistanceToWay(Vector2 from, Vector2 to)
    {
        if (!IsBox)
            return MathF.Max(0f, DistanceToSegment(Position, from, to) - Radius);

        Vector2 start = ToLocal(from - Position);
        Vector2 end = ToLocal(to - Position);
        if (Crosses(start, end))
            return 0f;

        // Two shapes that do not touch are nearest at a corner of one of them.
        float nearest = MathF.Min(
            Vector2.Distance(start, Vector2.Clamp(start, -HalfSize, HalfSize)),
            Vector2.Distance(end, Vector2.Clamp(end, -HalfSize, HalfSize)));
        nearest = MathF.Min(nearest, DistanceToSegment(HalfSize, start, end));
        nearest = MathF.Min(nearest, DistanceToSegment(-HalfSize, start, end));
        nearest = MathF.Min(nearest, DistanceToSegment(new Vector2(HalfSize.X, -HalfSize.Y), start, end));
        return MathF.Min(nearest, DistanceToSegment(new Vector2(-HalfSize.X, HalfSize.Y), start, end));
    }

    private bool Crosses(Vector2 start, Vector2 end)
    {
        float first = 0f;
        float last = 1f;
        return Cut(start.X, end.X - start.X, HalfSize.X, ref first, ref last)
            && Cut(start.Y, end.Y - start.Y, HalfSize.Y, ref first, ref last);
    }

    // Keeps the part of the way that is between the two sides of the box in one direction.
    private static bool Cut(float start, float way, float half, ref float first, ref float last)
    {
        if (MathF.Abs(way) < 1e-9f)
            return MathF.Abs(start) <= half;
        float a = (-half - start) / way;
        float b = (half - start) / way;
        first = MathF.Max(first, MathF.Min(a, b));
        last = MathF.Min(last, MathF.Max(a, b));
        return first <= last;
    }

    private static float DistanceToSegment(Vector2 point, Vector2 from, Vector2 to)
    {
        Vector2 way = to - from;
        float squared = way.LengthSquared();
        float along = squared > 0f ? Math.Clamp(Vector2.Dot(point - from, way) / squared, 0f, 1f) : 0f;
        return Vector2.Distance(point, from + (way * along));
    }

    private Vector2 ToLocal(Vector2 way) =>
        new(Vector2.Dot(way, Headings.Right(Heading)), Vector2.Dot(way, Headings.Direction(Heading)));

    private Vector2 FromLocal(Vector2 local) => (Headings.Right(Heading) * local.X) + (Headings.Direction(Heading) * local.Y);

    private static void ThrowIfBad(Vector2 position, float size)
    {
        if (!float.IsFinite(position.X + position.Y))
            throw new ArgumentOutOfRangeException(nameof(position), position, "An obstacle is somewhere.");
        if (!(size > 0f) || !float.IsFinite(size))
            throw new ArgumentOutOfRangeException(nameof(size), size, "An obstacle has a size.");
    }
}
