using System;
using System.Numerics;

namespace CodeBrix.GameEngine.Audio;

/// <summary>Turns places of the game into positions of a 3D scene, in which the listener is always in the middle.</summary>
internal static class SpatialSpace
{
    /// <summary>Nearer than this, a sound moves in front of the listener, so that it does not jump from side to side.</summary>
    internal const float SoftMetres = 1f;

    /// <summary>A head hears well where something is at this distance.</summary>
    internal const float FarthestMetres = 2f;

    /// <summary>Nearer than this is inside the head, or nearly.</summary>
    internal const float NearestMetres = 0.5f;

    private const float FarthestTrueMetres = 100_000f;

    /// <summary>Gets the position of a place.</summary>
    /// <param name="place">The place in the world of the game.</param>
    /// <param name="listener">The listener.</param>
    /// <param name="metresPerUnit">How long a unit of the game is.</param>
    /// <param name="isTrue">
    /// Whether the distance has to be right, for Doppler and air. Otherwise only the direction is, and the distance stays
    /// where the head model sounds best: the loudness comes from the stage.
    /// </param>
    /// <returns>The position in metres; the axes are those of the world of the game.</returns>
    internal static Vector3 PositionOf(Vector3 place, SoundListener listener, float metresPerUnit, bool isTrue)
    {
        Vector3 ahead = listener.Ahead;
        Vector3 way = place - listener.Position;
        float metres = way.Length() * metresPerUnit;
        if (!float.IsFinite(metres))
            return ahead * FarthestMetres;

        Vector3 position = way * metresPerUnit;
        if (metres < SoftMetres)
            position += ahead * (NearestMetres * (1f - (metres / SoftMetres)));

        float distance = position.Length();
        if (distance < 1e-4f)
            return ahead * NearestMetres;

        return position * (Math.Clamp(distance, NearestMetres, isTrue ? FarthestTrueMetres : FarthestMetres) / distance);
    }
}
