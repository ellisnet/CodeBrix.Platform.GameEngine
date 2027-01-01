using System;
using System.Collections.Generic;
using System.Numerics;

namespace CodeBrix.GameEngine.Graphics3D;

/// <summary>
/// The way somebody has walked. Those who follow walk on it and so never meet an obstacle: each asks for the place a
/// distance <see cref="Behind"/> the leader.
/// </summary>
public sealed class WalkedTrail
{
    private const float PointSpacing = 0.15f;
    private readonly List<Vector2> _points = [];
    private readonly int _most;

    /// <summary>Creates the trail.</summary>
    /// <param name="length">How much of the way is remembered, in metres: the length of the line of followers and some more.</param>
    /// <exception cref="ArgumentOutOfRangeException">The length is not a positive number.</exception>
    public WalkedTrail(float length)
    {
        if (!(length > 0f) || !float.IsFinite(length))
            throw new ArgumentOutOfRangeException(nameof(length), length, "A trail has a length.");
        _most = Math.Max(1, (int)MathF.Ceiling(length / PointSpacing));
    }

    /// <summary>Forgets the way and starts at a place, for a new game or after a jump.</summary>
    /// <param name="position">The place.</param>
    public void Restart(Vector2 position)
    {
        _points.Clear();
        _points.Add(position);
    }

    /// <summary>Remembers where the leader is. Call it in each step.</summary>
    /// <param name="position">The place.</param>
    public void Add(Vector2 position)
    {
        if (!float.IsFinite(position.X + position.Y) || (_points.Count > 0 && Vector2.Distance(_points[^1], position) < PointSpacing))
            return;

        _points.Add(position);
        if (_points.Count > _most * 2)
            _points.RemoveRange(0, _points.Count - _most);
    }

    /// <summary>Gets the place on the way that is a distance behind the leader.</summary>
    /// <param name="leader">Where the leader is.</param>
    /// <param name="distance">The distance along the way.</param>
    /// <returns>The place; the start of the way if it is shorter than that.</returns>
    public Vector2 Behind(Vector2 leader, float distance)
    {
        Vector2 from = leader;
        for (int index = _points.Count - 1; index >= 0; index--)
        {
            float part = Vector2.Distance(from, _points[index]);
            if (part >= distance)
                return part > 0f ? Vector2.Lerp(from, _points[index], distance / part) : from;

            distance -= part;
            from = _points[index];
        }

        return from;
    }
}
