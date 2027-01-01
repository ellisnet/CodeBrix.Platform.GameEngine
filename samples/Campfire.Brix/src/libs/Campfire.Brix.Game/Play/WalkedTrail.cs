using System.Collections.Generic;
using System.Numerics;

namespace Campfire.Brix.Game.Play;

/// <summary>The way the fox has walked. The friends of the line walk on it, so they never meet a tree.</summary>
internal sealed class WalkedTrail
{
    private const float PointSpacing = 0.15f;
    private readonly List<Vector2> _points = [];
    private readonly float _length;

    /// <summary>Creates the trail.</summary>
    /// <param name="length">How much of the way is remembered, in metres.</param>
    public WalkedTrail(float length)
    {
        _length = length;
    }

    /// <summary>Forgets the way and starts at a place.</summary>
    /// <param name="position">The place.</param>
    public void Restart(Vector2 position)
    {
        _points.Clear();
        _points.Add(position);
    }

    /// <summary>Remembers where the fox is.</summary>
    /// <param name="position">The place.</param>
    public void Add(Vector2 position)
    {
        if (Vector2.Distance(_points[^1], position) < PointSpacing)
            return;

        _points.Add(position);
        int most = (int)(_length / PointSpacing);
        if (_points.Count > most * 2)
            _points.RemoveRange(0, _points.Count - most);
    }

    /// <summary>Gets the place on the way that is a distance behind the fox.</summary>
    /// <param name="fox">Where the fox is.</param>
    /// <param name="distance">The distance along the way.</param>
    /// <returns>The place; the start of the way if it is shorter than that.</returns>
    public Vector2 Behind(Vector2 fox, float distance)
    {
        Vector2 from = fox;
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
