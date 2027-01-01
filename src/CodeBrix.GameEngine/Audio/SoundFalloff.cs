using System;

namespace CodeBrix.GameEngine.Audio;

/// <summary>
/// How a sound becomes quieter with the distance. Make one with <see cref="Linear"/>, <see cref="Inverse"/> or
/// <see cref="Everywhere"/>; distances are in the units of the game (metres, tiles, pixels).
/// </summary>
public readonly record struct SoundFalloff
{
    private readonly bool _isInverse;
    private readonly bool _falls;

    private SoundFalloff(bool isInverse, float near, float far, float rolloff, float smallestVolume)
    {
        _falls = true;
        _isInverse = isInverse;
        Near = near;
        Far = far;
        Rolloff = rolloff;
        SmallestVolume = smallestVolume;
    }

    /// <summary>Gets a falloff that does not fall: the sound has its full volume everywhere.</summary>
    public static SoundFalloff Everywhere => default;

    /// <summary>Gets the distance up to which the sound has its full volume.</summary>
    public float Near { get; }

    /// <summary>Gets the distance from which the sound has only its smallest volume; it can be infinite.</summary>
    public float Far { get; }

    /// <summary>Gets how fast the volume falls; see <see cref="Linear"/> and <see cref="Inverse"/>.</summary>
    public float Rolloff { get; }

    /// <summary>Gets the volume, 0 to 1, that is always left, however far away the sound is.</summary>
    public float SmallestVolume { get; }

    /// <summary>
    /// The volume falls evenly from full at <paramref name="near"/> to nothing at <paramref name="far"/>. This is easy to
    /// plan with and suits voices and things a player must find.
    /// </summary>
    /// <param name="near">The distance up to which the volume is full.</param>
    /// <param name="far">The distance at which nothing is left.</param>
    /// <param name="rolloff">The bend: 1 is even, a larger number falls faster at first.</param>
    /// <param name="smallestVolume">The volume that is always left, 0 to 1.</param>
    /// <returns>The falloff.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A value is out of range or not a number.</exception>
    public static SoundFalloff Linear(float near, float far, float rolloff = 1f, float smallestVolume = 0f)
    {
        Check(near, far, rolloff, smallestVolume);
        if (float.IsInfinity(far))
            throw new ArgumentOutOfRangeException(nameof(far), far, "An even falloff needs an end.");

        return new SoundFalloff(false, near, far, rolloff, smallestVolume);
    }

    /// <summary>
    /// The volume falls as it does in nature: 1 / (1 + rolloff * distance beyond near). This suits a fire, a stream, an
    /// engine. With a <paramref name="far"/> distance the curve is bent a little so that it reaches nothing there.
    /// </summary>
    /// <param name="rolloff">How fast it falls: at 1 / rolloff units beyond near, half of the volume is left.</param>
    /// <param name="near">The distance up to which the volume is full.</param>
    /// <param name="far">The distance at which nothing is left.</param>
    /// <param name="smallestVolume">The volume that is always left, 0 to 1.</param>
    /// <returns>The falloff.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A value is out of range or not a number.</exception>
    public static SoundFalloff Inverse(float rolloff, float near = 0f, float far = float.PositiveInfinity, float smallestVolume = 0f)
    {
        Check(near, far, rolloff, smallestVolume);
        return new SoundFalloff(true, near, far, rolloff, smallestVolume);
    }

    /// <summary>Returns the volume at a distance.</summary>
    /// <param name="distance">The distance.</param>
    /// <returns>The volume, 0 to 1. A distance that is not a number counts as very far.</returns>
    public float VolumeAt(float distance)
    {
        if (!_falls || distance <= Near)
            return 1f;
        if (float.IsNaN(distance) || distance >= Far)
            return SmallestVolume;

        float volume;
        if (_isInverse)
        {
            float atFar = float.IsInfinity(Far) ? 0f : InverseAt(Far);
            volume = (InverseAt(distance) - atFar) / (1f - atFar);
        }
        else
        {
            float left = 1f - ((distance - Near) / (Far - Near));
            volume = Rolloff == 1f ? left : MathF.Pow(left, Rolloff);
        }

        return Math.Clamp(volume, SmallestVolume, 1f);
    }

    private float InverseAt(float distance) => 1f / (1f + (Rolloff * (distance - Near)));

    private static void Check(float near, float far, float rolloff, float smallestVolume)
    {
        if (!(near >= 0f) || float.IsInfinity(near))
            throw new ArgumentOutOfRangeException(nameof(near), near, "The near distance must be zero or more.");
        if (!(far > near))
            throw new ArgumentOutOfRangeException(nameof(far), far, "The far distance must be larger than the near one.");
        if (!(rolloff > 0f) || float.IsInfinity(rolloff))
            throw new ArgumentOutOfRangeException(nameof(rolloff), rolloff, "The roll-off must be above zero.");
        if (!(smallestVolume >= 0f && smallestVolume <= 1f))
            throw new ArgumentOutOfRangeException(nameof(smallestVolume), smallestVolume, "The smallest volume must be from 0 to 1.");
    }
}
