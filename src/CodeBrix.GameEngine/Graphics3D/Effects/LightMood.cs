using System;
using System.Numerics;
using CodeBrix.GraphicsCore.Graphics3D;

namespace CodeBrix.GameEngine.Graphics3D.Effects;

/// <summary>
/// The light of a time of day or a weather: the colours of the sky, the sun or the moon, and how bright the picture is
/// shown. <see cref="Day"/>, <see cref="Sunset"/>, <see cref="Night"/> and <see cref="Overcast"/> are ready-made; each
/// call gives a new mood, and every value of it may be changed.
/// </summary>
/// <remarks>
/// Colours are linear. Going from one mood to another: keep a mood of your own and call <see cref="SetBetween"/> with an
/// amount that grows. A <see cref="MoodSky"/> makes the sky of a mood.
/// </remarks>
public sealed class LightMood
{
    /// <summary>Gets or sets the colour of the sky straight up.</summary>
    public Vector3 ZenithColor { get; set; } = new(0.12f, 0.24f, 0.52f);

    /// <summary>Gets or sets the colour of the sky at the horizon.</summary>
    public Vector3 HorizonColor { get; set; } = new(0.56f, 0.64f, 0.74f);

    /// <summary>Gets or sets the colour below the horizon, which also lights things from below.</summary>
    public Vector3 GroundColor { get; set; } = new(0.16f, 0.14f, 0.12f);

    /// <summary>Gets or sets how hazy the sky is, from 1 (clear) to 10.</summary>
    public float Haze { get; set; } = 2.5f;

    /// <summary>Gets or sets the brightness of the glow in the sky around the sun or the moon.</summary>
    public float SkyGlow { get; set; } = 1f;

    /// <summary>Gets or sets the colour of the glow in the sky.</summary>
    public Vector3 SkyGlowColor { get; set; } = new(1f, 0.95f, 0.86f);

    /// <summary>Gets or sets the way the light of the sun or the moon goes: from it into the scene.</summary>
    public Vector3 LightDirection { get; set; } = Vector3.Normalize(new Vector3(-0.4f, -1f, -0.5f));

    /// <summary>Gets or sets the colour of the light of the sun or the moon.</summary>
    public Vector3 LightColor { get; set; } = Vector3.One;

    /// <summary>Gets or sets the brightness of the light of the sun or the moon.</summary>
    public float LightIntensity { get; set; } = 1f;

    /// <summary>
    /// Gets or sets whether the light is the moon and not the sun. Between two moods that differ in this, one goes out
    /// before the other comes up, so that no light runs across the sky.
    /// </summary>
    public bool IsMoon { get; set; }

    /// <summary>Gets or sets how strongly the sky lights the scene and is seen.</summary>
    public float EnvironmentIntensity { get; set; } = 1f;

    /// <summary>Gets or sets the light from everywhere on smoke, rain and snow, which the sky itself does not light.</summary>
    public Vector3 AirLight { get; set; } = new(0.25f, 0.25f, 0.25f);

    /// <summary>Gets or sets the exposure that suits the mood, for the tone mapper of the scene.</summary>
    public float Exposure { get; set; } = 1f;

    /// <summary>Gets or sets from which brightness on things shine, for the bloom of the scene.</summary>
    public float BloomThreshold { get; set; } = 1.1f;

    /// <summary>Gets or sets how strongly they shine.</summary>
    public float BloomIntensity { get; set; } = 0.7f;

    /// <summary>Gets or sets the brightness of the stars, from 0 to 1 and more, for a <see cref="SkyLightsEffect"/>.</summary>
    public float StarStrength { get; set; }

    /// <summary>Gets or sets the brightness of the sun or the moon itself in the sky, for a <see cref="SkyLightsEffect"/>.</summary>
    public float DiscStrength { get; set; } = 1f;

    /// <summary>Gets a clear day.</summary>
    public static LightMood Day => new()
    {
        ZenithColor = new Vector3(0.07f, 0.19f, 0.52f),
        HorizonColor = new Vector3(0.46f, 0.62f, 0.82f),
        GroundColor = new Vector3(0.15f, 0.14f, 0.11f),
        Haze = 2.2f,
        SkyGlow = 0.7f,
        SkyGlowColor = new Vector3(1f, 0.94f, 0.82f),
        LightDirection = Vector3.Normalize(new Vector3(-0.55f, -0.85f, -0.45f)),
        LightColor = new Vector3(1f, 0.94f, 0.84f),
        LightIntensity = 1.7f,
        EnvironmentIntensity = 0.85f,
        AirLight = new Vector3(0.5f, 0.56f, 0.64f),
        Exposure = 1f,
        BloomThreshold = 1.6f,
        BloomIntensity = 0.45f,
    };

    /// <summary>Gets a sunset: a low, golden sun under a violet sky.</summary>
    public static LightMood Sunset => new()
    {
        ZenithColor = new Vector3(0.05f, 0.075f, 0.21f),
        HorizonColor = new Vector3(0.62f, 0.25f, 0.17f),
        GroundColor = new Vector3(0.075f, 0.05f, 0.05f),
        Haze = 4.5f,
        SkyGlow = 1.1f,
        SkyGlowColor = new Vector3(1f, 0.42f, 0.11f),
        LightDirection = Vector3.Normalize(new Vector3(-0.8f, -0.17f, 0.55f)),
        LightColor = new Vector3(1f, 0.5f, 0.2f),
        LightIntensity = 2.3f,
        EnvironmentIntensity = 1.1f,
        AirLight = new Vector3(0.24f, 0.16f, 0.17f),
        Exposure = 1.1f,
        BloomThreshold = 1.2f,
        BloomIntensity = 0.6f,
        StarStrength = 0.06f,
    };

    /// <summary>Gets a night with a moon: dark enough for fires and lamps, and still bright enough to see the ways.</summary>
    public static LightMood Night => new()
    {
        ZenithColor = new Vector3(0.018f, 0.032f, 0.085f),
        HorizonColor = new Vector3(0.05f, 0.085f, 0.16f),
        GroundColor = new Vector3(0.015f, 0.022f, 0.03f),
        Haze = 1.5f,
        SkyGlow = 0.05f,
        LightDirection = Vector3.Normalize(new Vector3(-0.5f, -0.75f, -0.45f)),
        LightColor = new Vector3(0.55f, 0.7f, 1f),
        LightIntensity = 0.24f,
        IsMoon = true,
        Exposure = 1.25f,
        StarStrength = 1f,
    };

    /// <summary>Gets a grey day for rain and snow: soft light from everywhere and no sun in the sky.</summary>
    public static LightMood Overcast => new()
    {
        ZenithColor = new Vector3(0.17f, 0.2f, 0.25f),
        HorizonColor = new Vector3(0.3f, 0.34f, 0.39f),
        GroundColor = new Vector3(0.09f, 0.09f, 0.09f),
        Haze = 6f,
        SkyGlow = 0.05f,
        LightDirection = Vector3.Normalize(new Vector3(-0.3f, -1f, -0.3f)),
        LightColor = new Vector3(0.8f, 0.88f, 1f),
        LightIntensity = 0.35f,
        EnvironmentIntensity = 0.95f,
        AirLight = new Vector3(0.6f, 0.64f, 0.7f),
        Exposure = 1.05f,
        BloomThreshold = 1.4f,
        BloomIntensity = 0.5f,
        DiscStrength = 0f,
    };

    /// <summary>Makes a copy.</summary>
    /// <returns>The copy.</returns>
    public LightMood Clone() => (LightMood)MemberwiseClone();

    /// <summary>Makes a mood between two others.</summary>
    /// <param name="first">The mood for amount 0.</param>
    /// <param name="second">The mood for amount 1.</param>
    /// <param name="amount">The amount, from 0 to 1.</param>
    /// <returns>The new mood.</returns>
    public static LightMood Between(LightMood first, LightMood second, float amount)
    {
        var mood = new LightMood();
        mood.SetBetween(first, second, amount);
        return mood;
    }

    /// <summary>Gives this mood the values between two others. It allocates nothing, so it may be called for each picture.</summary>
    /// <param name="first">The mood for amount 0.</param>
    /// <param name="second">The mood for amount 1. Either may be this mood itself.</param>
    /// <param name="amount">The amount, from 0 to 1.</param>
    public void SetBetween(LightMood first, LightMood second, float amount)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        amount = EffectMath.Unit(amount);
        bool changesLight = first.IsMoon != second.IsMoon;
        bool isSecond = amount >= 0.5f;
        LightMood nearer = isSecond ? second : first;

        // The sun goes down before the moon comes up: each has half of the way, and is out in the middle.
        float shown = changesLight ? MathF.Abs((amount * 2f) - 1f) : 1f;
        Vector3 direction = changesLight ? nearer.LightDirection : Turn(first.LightDirection, second.LightDirection, amount);
        Vector3 lightColor = changesLight ? nearer.LightColor : Mix(first.LightColor, second.LightColor, amount);
        Vector3 glowColor = changesLight ? nearer.SkyGlowColor : Mix(first.SkyGlowColor, second.SkyGlowColor, amount);
        float lightIntensity = changesLight ? nearer.LightIntensity * shown : Mix(first.LightIntensity, second.LightIntensity, amount);
        float glow = changesLight ? nearer.SkyGlow * shown : Mix(first.SkyGlow, second.SkyGlow, amount);
        float disc = changesLight ? nearer.DiscStrength * shown : float.Lerp(first.DiscStrength, second.DiscStrength, amount);

        ZenithColor = Mix(first.ZenithColor, second.ZenithColor, amount);
        HorizonColor = Mix(first.HorizonColor, second.HorizonColor, amount);
        GroundColor = Mix(first.GroundColor, second.GroundColor, amount);
        Haze = float.Lerp(first.Haze, second.Haze, amount);

        // While neither of them shines, the sky gives the light that they do not.
        EnvironmentIntensity = float.Lerp(first.EnvironmentIntensity, second.EnvironmentIntensity, amount) * (2f - shown);
        AirLight = Mix(first.AirLight, second.AirLight, amount);
        Exposure = float.Lerp(first.Exposure, second.Exposure, amount);
        BloomThreshold = float.Lerp(first.BloomThreshold, second.BloomThreshold, amount);
        BloomIntensity = float.Lerp(first.BloomIntensity, second.BloomIntensity, amount);
        StarStrength = float.Lerp(first.StarStrength, second.StarStrength, amount);
        IsMoon = nearer.IsMoon;
        LightDirection = direction;
        LightColor = lightColor;
        LightIntensity = lightIntensity;
        SkyGlow = glow;
        SkyGlowColor = glowColor;
        DiscStrength = disc;
    }

    /// <summary>
    /// Gives a scene the light of this mood: the sun or the moon, the strength of the sky and the light in the air. The sky
    /// itself comes from a <see cref="MoodSky"/>; exposure and bloom belong to the picture and are not touched.
    /// </summary>
    /// <param name="lighting">The light of the scene.</param>
    public void ApplyTo(SceneLighting lighting)
    {
        ArgumentNullException.ThrowIfNull(lighting);
        lighting.LightDirection = EffectMath.Direction(LightDirection, -Vector3.UnitY);
        lighting.LightColor = EffectMath.ToColor4(LightColor);
        lighting.LightIntensity = EffectMath.Positive(LightIntensity);
        lighting.EnvironmentIntensity = EffectMath.Positive(EnvironmentIntensity);
        lighting.AmbientColor = EffectMath.ToColor4(AirLight);
    }

    // Halfway for the eye, which sees the difference of dark colours better than that of bright ones.
    private static float Mix(float first, float second, float amount)
    {
        if (amount <= 0f || amount >= 1f)
            return amount <= 0f ? first : second;

        float mixed = float.Lerp(MathF.Sqrt(EffectMath.Positive(first)), MathF.Sqrt(EffectMath.Positive(second)), amount);
        return mixed * mixed;
    }

    private static Vector3 Mix(Vector3 first, Vector3 second, float amount) =>
        new(Mix(first.X, second.X, amount), Mix(first.Y, second.Y, amount), Mix(first.Z, second.Z, amount));

    private static Vector3 Turn(Vector3 first, Vector3 second, float amount)
    {
        first = EffectMath.Direction(first, -Vector3.UnitY);
        second = EffectMath.Direction(second, -Vector3.UnitY);
        float angle = MathF.Acos(Math.Clamp(Vector3.Dot(first, second), -1f, 1f));
        float sine = MathF.Sin(angle);
        return sine < 1e-3f
            ? (amount < 0.5f ? first : second)
            : ((first * MathF.Sin((1f - amount) * angle)) + (second * MathF.Sin(amount * angle))) / sine;
    }
}
