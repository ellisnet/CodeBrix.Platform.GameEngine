using System.Collections.Generic;

namespace EffectsDemo.Game.Play;

/// <summary>The wet log on the campfire: it lies there and hisses until it goes off. It never changes; each step makes a new one.</summary>
/// <param name="Age">How long it has been lying there, in seconds; less than 0 when there is none.</param>
/// <param name="Laid">How many logs were laid on the fire until now.</param>
/// <param name="Exploded">How many of them went off until now.</param>
public readonly record struct WetLog(float Age, int Laid, int Exploded)
{
    /// <summary>How long a log lies on the fire before it goes off, in seconds.</summary>
    public const float Seconds = 4.6f;

    /// <summary>Gets no log.</summary>
    public static WetLog None { get; } = new(-1f, 0, 0);

    /// <summary>Gets when sparks jump out of it, in seconds after it was laid: a small warning, quicker and quicker.</summary>
    public static IReadOnlyList<float> Pops { get; } = [1.5f, 2.6f, 3.4f, 3.9f, 4.2f, 4.4f];

    /// <summary>Gets whether a log lies on the fire.</summary>
    public bool IsThere => Age >= 0f;

    /// <summary>Lays a log on the fire, when there is none.</summary>
    /// <returns>The log.</returns>
    public WetLog Lay() => IsThere ? this : this with { Age = 0f, Laid = Laid + 1 };

    /// <summary>Lets time pass.</summary>
    /// <param name="seconds">The length of the step.</param>
    /// <returns>The log after it.</returns>
    public WetLog After(float seconds)
    {
        if (!IsThere)
            return this;
        float age = Age + seconds;
        return age < Seconds ? this with { Age = age } : this with { Age = -1f, Exploded = Exploded + 1 };
    }

    /// <summary>Gets how many times sparks have jumped out of it.</summary>
    public int PopCount
    {
        get
        {
            int count = 0;
            while (count < Pops.Count && Age >= Pops[count])
                count++;
            return count;
        }
    }
}
