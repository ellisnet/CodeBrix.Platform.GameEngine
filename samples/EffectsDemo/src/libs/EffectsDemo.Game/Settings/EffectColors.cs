using System.Numerics;

namespace EffectsDemo.Game.Settings;

/// <summary>The colours in numbers.</summary>
public static class EffectColors
{
    /// <summary>Gets a colour as linear red, green and blue.</summary>
    /// <param name="color">The colour.</param>
    /// <param name="natural">The colour the effect has by itself.</param>
    /// <returns>The linear colour.</returns>
    public static Vector3 Linear(EffectColor color, Vector3 natural) => color switch
    {
        EffectColor.Red => new Vector3(1f, 0.12f, 0.08f),
        EffectColor.Green => new Vector3(0.15f, 1f, 0.3f),
        EffectColor.Blue => new Vector3(0.15f, 0.5f, 1f),
        EffectColor.Violet => new Vector3(0.65f, 0.22f, 1f),
        EffectColor.White => new Vector3(0.9f, 0.95f, 1f),
        _ => natural,
    };
}
