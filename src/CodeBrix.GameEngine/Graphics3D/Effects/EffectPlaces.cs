using System;
using System.Collections;
using System.Collections.Generic;
using System.Numerics;

namespace CodeBrix.GameEngine.Graphics3D.Effects;

/// <summary>
/// The places of an effect that can be at several places at once, such as the torches along a path. Places may be added,
/// moved and removed at any time, for each picture if need be; nothing is allocated when the number stays the same.
/// </summary>
/// <remarks>
/// A place that is not a finite number is passed over. That is the way to take out one place and leave all others as they
/// are: what belongs to a place goes by its index, so after <see cref="RemoveAt"/> the places behind it change their part.
/// </remarks>
public sealed class EffectPlaces : IReadOnlyList<Vector3>
{
    private readonly List<Vector3> _places = [];

    /// <summary>Gets the number of places.</summary>
    public int Count => _places.Count;

    /// <summary>Gets or sets a place.</summary>
    /// <param name="index">The index, from 0.</param>
    public Vector3 this[int index]
    {
        get => _places[index];
        set => _places[index] = value;
    }

    /// <summary>Adds a place.</summary>
    /// <param name="place">The place.</param>
    public void Add(Vector3 place) => _places.Add(place);

    /// <summary>Removes the place with an index.</summary>
    /// <param name="index">The index, from 0.</param>
    public void RemoveAt(int index) => _places.RemoveAt(index);

    /// <summary>Removes all places.</summary>
    public void Clear() => _places.Clear();

    /// <summary>Replaces all places.</summary>
    /// <param name="places">The new places.</param>
    public void Set(ReadOnlySpan<Vector3> places)
    {
        _places.Clear();
        _places.AddRange(places);
    }

    /// <summary>Replaces all places.</summary>
    /// <param name="places">The new places.</param>
    public void Set(IReadOnlyList<Vector3> places)
    {
        ArgumentNullException.ThrowIfNull(places);
        if (ReferenceEquals(places, this))
            return;

        _places.Clear();
        for (int index = 0; index < places.Count; index++)
            _places.Add(places[index]);
    }

    /// <summary>Goes through the places.</summary>
    /// <returns>The enumerator.</returns>
    public List<Vector3>.Enumerator GetEnumerator() => _places.GetEnumerator();

    IEnumerator<Vector3> IEnumerable<Vector3>.GetEnumerator() => _places.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => _places.GetEnumerator();
}
