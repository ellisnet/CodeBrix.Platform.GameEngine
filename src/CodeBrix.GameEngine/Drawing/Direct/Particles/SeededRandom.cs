using System;

namespace CodeBrix.GameEngine.Drawing.Direct.Particles;

/// <summary>
/// A random generator that gives the same numbers for the same seed, on every platform and in every version. Its
/// whole state is one number that can be read and set, so a saved game can go on with the same sequence. It is for
/// what is seen, and not for anything that nobody must be able to predict.
/// </summary>
/// <remarks>One thread at a time uses a generator.</remarks>
public sealed class SeededRandom
{
    /// <summary>The seed of a generator that is made without one.</summary>
    public const ulong DefaultSeed = 0x00C0_DEB1_2E5E_ED00;

    /// <summary>Initializes a new instance of the <see cref="SeededRandom"/> class.</summary>
    /// <param name="seed">The seed.</param>
    public SeededRandom(ulong seed = DefaultSeed) => State = seed;

    /// <summary>Makes a generator from a seed of 32 bits.</summary>
    /// <param name="seed">The seed.</param>
    /// <returns>The generator.</returns>
    public static SeededRandom FromInt32(int seed) => new(unchecked((ulong)(long)seed) ^ 0x9E37_79B9_7F4A_7C15);

    /// <summary>Gets or sets the whole state: read it to save the generator, set it to go on from there.</summary>
    public ulong State { get; set; }

    /// <summary>Gets the next 64 random bits.</summary>
    /// <returns>The bits.</returns>
    public ulong NextUInt64()
    {
        unchecked
        {
            // SplitMix64
            State += 0x9E37_79B9_7F4A_7C15;
            ulong z = State;
            z = (z ^ (z >> 30)) * 0xBF58_476D_1CE4_E5B9;
            z = (z ^ (z >> 27)) * 0x94D0_49BB_1331_11EB;
            return z ^ (z >> 31);
        }
    }

    /// <summary>Gets a number from 0 up to, but not including, 1.</summary>
    /// <returns>The number.</returns>
    public double NextDouble() => (NextUInt64() >> 11) * (1.0 / (1UL << 53));

    /// <summary>Gets a number from 0 up to, but not including, 1.</summary>
    /// <returns>The number.</returns>
    public float NextSingle() => (NextUInt64() >> 40) * (1f / (1U << 24));

    /// <summary>Gets a number between two others, which may come in either order.</summary>
    /// <param name="min">One end of the range. When it is not finite, the other end is used.</param>
    /// <param name="max">The other end.</param>
    /// <returns>The number.</returns>
    public float Range(float min, float max)
    {
        (min, max) = Order(min, max);
        float t = NextSingle();
        return min + ((max - min) * t);
    }

    /// <summary>Gets a whole number from 0 up to, but not including, <paramref name="count"/>.</summary>
    /// <param name="count">How many numbers there are.</param>
    /// <returns>The number; 0 when <paramref name="count"/> is not positive.</returns>
    public int Below(int count) => count <= 0 ? 0 : (int)(NextUInt64() % (ulong)count);

    /// <summary>Gets a number of the standard normal distribution (mean 0, standard deviation 1).</summary>
    /// <returns>The number.</returns>
    public float Gaussian()
    {
        double u1 = Math.Max(NextDouble(), 1e-12);
        double u2 = NextDouble();
        return (float)(Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(Math.Tau * u2));
    }

    /// <summary>Gets a number between two others that is mostly near the middle.</summary>
    /// <param name="min">One end of the range.</param>
    /// <param name="max">The other end.</param>
    /// <param name="stdDev01">The standard deviation as a part of half the range. 0.33 is usual.</param>
    /// <returns>The number, never outside the range.</returns>
    public float GaussianRange(float min, float max, float stdDev01)
    {
        (min, max) = Order(min, max);
        float half = (max - min) * 0.5f;
        float deviation = float.IsFinite(stdDev01) ? MathF.Max(stdDev01, 0f) : 0f;
        return Math.Clamp(min + half + (Gaussian() * deviation * half), min, max);
    }

    private static (float Min, float Max) Order(float a, float b)
    {
        float first = float.IsFinite(a) ? a : float.IsFinite(b) ? b : 0f;
        float second = float.IsFinite(b) ? b : first;
        return first <= second ? (first, second) : (second, first);
    }
}
