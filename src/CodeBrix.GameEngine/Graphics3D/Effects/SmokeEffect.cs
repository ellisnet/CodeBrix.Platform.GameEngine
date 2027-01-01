using System;
using System.Numerics;
using CodeBrix.GraphicsCore.Graphics3D;

namespace CodeBrix.GameEngine.Graphics3D.Effects;

/// <summary>
/// Smoke or steam that rises and drifts away. It is lit by the scene: by its sun or moon, and by
/// <see cref="SceneLighting.AmbientColor"/>, which a <see cref="LightMood"/> sets. Lamps and fires do not light it.
/// </summary>
public sealed class SmokeEffect : SceneEffect
{
    // How much of the speed of the wind the smoke takes up in a second.
    private const float WindGrip = 0.25f;

    private readonly PlacedParticles _smoke = new("smoke", GlowBlend.Transparent);

    /// <summary>Creates smoke with no place yet; add one to <see cref="Places"/>.</summary>
    public SmokeEffect()
    {
    }

    /// <summary>Creates smoke.</summary>
    /// <param name="place">Where it comes from.</param>
    public SmokeEffect(Vector3 place) => Places.Add(place);

    /// <summary>Gets where smoke comes from. The first 255 places have smoke.</summary>
    public EffectPlaces Places { get; } = new();

    /// <summary>Gets or sets how much smoke there is, from 0 (none) to 1, the default. Smoke that is in the air already drifts away.</summary>
    public float Strength { get; set; } = 1f;

    /// <summary>Gets or sets how large the smoke is: 1, the default, suits a campfire.</summary>
    public float Size { get; set; } = 1f;

    /// <summary>Gets or sets how many puffs start in a second at each place, for <see cref="Strength"/> 1. Default 14.</summary>
    public float PuffsPerSecond { get; set; } = 14f;

    /// <summary>Gets or sets the radius of the place the smoke comes from, in metres. Default 0.2.</summary>
    public float Radius { get; set; } = 0.2f;

    /// <summary>Gets or sets the width of a puff when it starts, in metres. Default 0.5.</summary>
    public float PuffSize { get; set; } = 0.5f;

    /// <summary>Gets or sets the width of a puff at its end. Default 2.2.</summary>
    public float PuffEndSize { get; set; } = 2.2f;

    /// <summary>Gets or sets the speed of the slowest puff, in metres per second. Default 0.6.</summary>
    public float SpeedMin { get; set; } = 0.6f;

    /// <summary>Gets or sets the speed of the fastest puff. Default 1.</summary>
    public float SpeedMax { get; set; } = 1f;

    /// <summary>Gets or sets the shortest life of a puff, in seconds. Default 3.</summary>
    public float LifetimeMin { get; set; } = 3f;

    /// <summary>Gets or sets the longest life of a puff. Default 5.</summary>
    public float LifetimeMax { get; set; } = 5f;

    /// <summary>Gets or sets how fast the smoke gets faster on its way up, in metres per second squared. Default 0.05.</summary>
    public float Rise { get; set; } = 0.05f;

    /// <summary>Gets or sets the wind, in metres per second. Smoke takes it up slowly: a quarter of it in each second.</summary>
    public Vector3 Wind { get; set; } = new(0.8f, 0f, 0.2f);

    /// <summary>Gets or sets the colour of the smoke when it starts.</summary>
    public Vector3 Color { get; set; } = new(0.10f, 0.10f, 0.12f);

    /// <summary>Gets or sets the colour of the smoke at its end.</summary>
    public Vector3 EndColor { get; set; } = new(0.05f, 0.06f, 0.09f);

    /// <summary>Gets or sets how much a puff covers when it starts, from 0 to 1; it fades away from there. Default 0.4.</summary>
    public float Opacity { get; set; } = 0.4f;

    /// <summary>Gets or sets whether the scene lights the smoke. Without it the smoke has just its own colour. Default true.</summary>
    public bool IsLit { get; set; } = true;

    /// <summary>Gets or sets the seed of the random numbers. It is used when the effect is loaded.</summary>
    public int Seed { get; set; } = 11;

    /// <summary>Makes dark smoke, as from a fire.</summary>
    /// <param name="place">Where it comes from.</param>
    /// <returns>The effect.</returns>
    public static SmokeEffect Smoke(Vector3 place) => new(place);

    /// <summary>Makes white steam, as from a kettle or a warm spring: lighter, faster and sooner gone than smoke.</summary>
    /// <param name="place">Where it comes from.</param>
    /// <returns>The effect.</returns>
    public static SmokeEffect Steam(Vector3 place) => new(place)
    {
        Color = new Vector3(0.95f, 0.97f, 1f),
        EndColor = new Vector3(0.9f, 0.93f, 1f),
        Opacity = 0.16f,
        PuffsPerSecond = 22f,
        PuffSize = 0.3f,
        PuffEndSize = 1.5f,
        Radius = 0.12f,
        SpeedMin = 0.8f,
        SpeedMax = 1.4f,
        LifetimeMin = 1.4f,
        LifetimeMax = 2.8f,
    };

    /// <inheritdoc />
    protected override void OnLoad(GraphicsContext graphics)
    {
        _smoke.Seed = unchecked((uint)Seed);
        _smoke.Load(graphics);
    }

    /// <inheritdoc />
    protected override void OnUnload() => _smoke.Unload();

    /// <inheritdoc />
    public override void Update(GraphicsFrame frame, Camera camera, float seconds)
    {
        seconds = EffectMath.Seconds(seconds);
        float size = EffectMath.Positive(Size);
        float rate = size > 0f ? EffectMath.Positive(PuffsPerSecond) * EffectMath.Unit(Strength) : 0f;
        float longest = MathF.Min(MathF.Max(EffectMath.Positive(LifetimeMax), EffectMath.Positive(LifetimeMin)), 60f);
        if (rate > 0f && Places.Count > 0)
            _smoke.Reserve((rate * longest * 1.1f * Math.Min(Places.Count, PlacedParticles.MostPlaces)) + 8f);

        ParticleSettings settings = _smoke.Settings;
        settings.Acceleration = new Vector3(0f, EffectMath.Finite(Rise), 0f) + (EffectMath.Finite(Wind) * WindGrip);
        settings.SizeAtBirth = EffectMath.Positive(PuffSize) * size;
        settings.SizeAtDeath = EffectMath.Positive(PuffEndSize) * size;
        settings.ColorAtBirth = EffectMath.Color(Color);
        settings.ColorAtDeath = EffectMath.Color(EndColor);
        settings.OpacityAtBirth = EffectMath.Unit(Opacity);
        settings.OpacityAtDeath = 0f;
        var source = new ParticleSource(
            Vector3.Zero,
            EmitterShape.Sphere(EffectMath.Positive(Radius) * size),
            0.2f,
            rate,
            EffectMath.Positive(SpeedMin),
            EffectMath.Positive(SpeedMax),
            MathF.Min(EffectMath.Positive(LifetimeMin), 60f),
            longest);
        _smoke.Place(Places, source, seconds);
        _smoke.Update(frame, seconds);
    }

    /// <inheritdoc />
    public override void Draw(RenderPass pass, Camera camera, SceneLighting lighting) => _smoke.Draw(pass, camera, IsLit ? lighting : null);
}
