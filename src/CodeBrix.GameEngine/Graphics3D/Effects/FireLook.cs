using System;

namespace CodeBrix.GameEngine.Graphics3D.Effects;

/// <summary>
/// The numbers of a fire at one strength. A <see cref="FireEffect"/> has two of them, for a fire that nearly goes out and
/// for a full one, and takes the values between them. Lengths are in metres, for <see cref="FireEffect.Size"/> 1.
/// </summary>
public sealed class FireLook
{
    /// <summary>Gets or sets how many flames start in a second. Default 180.</summary>
    public float FlamesPerSecond { get; set; } = 180f;

    /// <summary>Gets or sets the radius of the ground the flames start on. Default 0.4.</summary>
    public float FlameRadius { get; set; } = 0.4f;

    /// <summary>Gets or sets how far the flames lean outwards, in radians. Default 0.1.</summary>
    public float FlameAngle { get; set; } = 0.1f;

    /// <summary>Gets or sets how high above the place the flames start. Default 0.25.</summary>
    public float FlameHeight { get; set; } = 0.25f;

    /// <summary>Gets or sets the speed of the slowest flame, in metres per second. Default 1.75.</summary>
    public float FlameSpeedMin { get; set; } = 1.75f;

    /// <summary>Gets or sets the speed of the fastest flame. Default 3.6.</summary>
    public float FlameSpeedMax { get; set; } = 3.6f;

    /// <summary>Gets or sets the shortest life of a flame, in seconds. Default 0.65.</summary>
    public float FlameLifetimeMin { get; set; } = 0.65f;

    /// <summary>Gets or sets the longest life of a flame. Default 1.15.</summary>
    public float FlameLifetimeMax { get; set; } = 1.15f;

    /// <summary>Gets or sets the width of a flame when it starts. Default 0.81.</summary>
    public float FlameSize { get; set; } = 0.81f;

    /// <summary>Gets or sets the width of a flame at its end. Default 0.13.</summary>
    public float FlameEndSize { get; set; } = 0.13f;

    /// <summary>Gets or sets how many sparks fly up in a second. Default 27.</summary>
    public float SparksPerSecond { get; set; } = 27f;

    /// <summary>Gets or sets the brightness of the light of the fire; 0 for none. Default 18.5.</summary>
    public float LightIntensity { get; set; } = 18.5f;

    /// <summary>Gets or sets how far the light reaches. Default 24.</summary>
    public float LightRange { get; set; } = 24f;

    /// <summary>
    /// Gets or sets how high above the place the light is. High above the flames it lights the ground around the fire
    /// evenly. Default 2.1.
    /// </summary>
    public float LightHeight { get; set; } = 2.1f;

    /// <summary>Gets or sets the width of the glow around the fire. Default 6.4.</summary>
    public float GlowSize { get; set; } = 6.4f;

    /// <summary>Gets or sets the brightness of the glow around the fire; 0 for none. Default 0.16.</summary>
    public float GlowStrength { get; set; } = 0.16f;

    /// <summary>Gets or sets how high above the place the middle of the glow is. Default 0.9.</summary>
    public float GlowHeight { get; set; } = 0.9f;

    /// <summary>Gets or sets the width of the glow that lies on the ground. Default 4.</summary>
    public float GroundGlowSize { get; set; } = 4f;

    /// <summary>Gets or sets the brightness of the glow on the ground; 0, the default, for none.</summary>
    public float GroundGlowStrength { get; set; }

    /// <summary>Gets or sets where the ground is, above the place; less than 0 for a torch on a post. Default 0.03.</summary>
    public float GroundGlowHeight { get; set; } = 0.03f;

    /// <summary>Makes a copy.</summary>
    /// <returns>The copy.</returns>
    public FireLook Clone() => (FireLook)MemberwiseClone();

    internal static FireLook WeakCampfire() => new()
    {
        FlamesPerSecond = 60f,
        FlameRadius = 0.1f,
        FlameSpeedMin = 0.45f,
        FlameSpeedMax = 0.8f,
        FlameLifetimeMin = 0.4f,
        FlameLifetimeMax = 0.6f,
        FlameSize = 0.26f,
        FlameEndSize = 0.05f,
        SparksPerSecond = 3f,
        LightIntensity = 1.5f,
        LightRange = 7f,
        GlowSize = 2.2f,
    };

    internal static FireLook FullTorch() => new()
    {
        FlamesPerSecond = 26f,
        FlameRadius = 0.07f,
        FlameHeight = 0f,
        FlameSpeedMin = 0.5f,
        FlameSpeedMax = 1f,
        FlameLifetimeMin = 0.35f,
        FlameLifetimeMax = 0.7f,
        FlameSize = 0.3f,
        FlameEndSize = 0.06f,
        SparksPerSecond = 0f,
        LightIntensity = 4.5f,
        LightRange = 9f,
        LightHeight = 0f,
        GlowSize = 1.5f,
        GlowStrength = 0.22f,
        GlowHeight = 0f,
        GroundGlowStrength = 0.05f,
        GroundGlowHeight = -1.52f,
    };

    internal static FireLook WeakTorch()
    {
        FireLook look = FullTorch();
        look.FlamesPerSecond = 14f;
        look.FlameSpeedMin = 0.25f;
        look.FlameSpeedMax = 0.5f;
        look.FlameSize = 0.14f;
        look.FlameEndSize = 0.03f;
        look.LightIntensity = 0.8f;
        look.LightRange = 5f;
        look.GlowSize = 0.8f;
        look.GlowStrength = 0.1f;
        look.GroundGlowStrength = 0.01f;
        return look;
    }

    /// <summary>Takes the values between two looks. Values that make no sense become 0.</summary>
    internal void SetBetween(FireLook weak, FireLook full, float amount)
    {
        FlamesPerSecond = Between(weak.FlamesPerSecond, full.FlamesPerSecond, amount);
        FlameRadius = Between(weak.FlameRadius, full.FlameRadius, amount);
        FlameAngle = MathF.Min(Between(weak.FlameAngle, full.FlameAngle, amount), MathF.PI);
        FlameHeight = Signed(weak.FlameHeight, full.FlameHeight, amount);
        FlameSpeedMin = Between(weak.FlameSpeedMin, full.FlameSpeedMin, amount);
        FlameSpeedMax = Between(weak.FlameSpeedMax, full.FlameSpeedMax, amount);
        FlameLifetimeMin = MathF.Min(Between(weak.FlameLifetimeMin, full.FlameLifetimeMin, amount), 60f);
        FlameLifetimeMax = MathF.Min(Between(weak.FlameLifetimeMax, full.FlameLifetimeMax, amount), 60f);
        FlameSize = Between(weak.FlameSize, full.FlameSize, amount);
        FlameEndSize = Between(weak.FlameEndSize, full.FlameEndSize, amount);
        SparksPerSecond = Between(weak.SparksPerSecond, full.SparksPerSecond, amount);
        LightIntensity = Between(weak.LightIntensity, full.LightIntensity, amount);
        LightRange = Between(weak.LightRange, full.LightRange, amount);
        LightHeight = Signed(weak.LightHeight, full.LightHeight, amount);
        GlowSize = Between(weak.GlowSize, full.GlowSize, amount);
        GlowStrength = Between(weak.GlowStrength, full.GlowStrength, amount);
        GlowHeight = Signed(weak.GlowHeight, full.GlowHeight, amount);
        GroundGlowSize = Between(weak.GroundGlowSize, full.GroundGlowSize, amount);
        GroundGlowStrength = Between(weak.GroundGlowStrength, full.GroundGlowStrength, amount);
        GroundGlowHeight = Signed(weak.GroundGlowHeight, full.GroundGlowHeight, amount);
    }

    private static float Between(float weak, float full, float amount) => float.Lerp(EffectMath.Positive(weak), EffectMath.Positive(full), amount);

    private static float Signed(float weak, float full, float amount) => float.Lerp(EffectMath.Finite(weak), EffectMath.Finite(full), amount);
}
