using System;
using System.Numerics;
using CodeBrix.GraphicsCore.Graphics3D;

namespace CodeBrix.GameEngine.Graphics3D.Effects;

/// <summary>
/// Small lights that drift around places and blink: fireflies, or the sparkle of magic. The places may move, and change
/// for each picture. The lights only glow; they light nothing around them.
/// </summary>
public sealed class DriftingLightsEffect : SceneEffect
{
    private const int MostLights = 20_000;

    private SharedGlows? _glows;
    private double _time;
    private double _blinkTime;

    /// <summary>Creates drifting lights.</summary>
    /// <param name="places">The places they drift around, on the ground; <see cref="Places"/> takes more.</param>
    public DriftingLightsEffect(params ReadOnlySpan<Vector3> places) => Places.Set(places);

    /// <summary>Gets the places the lights drift around.</summary>
    public EffectPlaces Places { get; } = new();

    /// <summary>Gets or sets how many lights each place has. Default 4.</summary>
    public int LightsPerPlace { get; set; } = 4;

    /// <summary>Gets or sets the colour. The default is the yellow green of fireflies.</summary>
    public Vector3 Color { get; set; } = new(0.65f, 1f, 0.25f);

    /// <summary>Gets or sets the brightness of a light; 0 shows none. Default 4.</summary>
    public float Strength { get; set; } = 4f;

    /// <summary>Gets or sets the width of a light, in metres. Default 0.2.</summary>
    public float Size { get; set; } = 0.2f;

    /// <summary>Gets or sets how far the lights go from their place, in metres. Default 0.65.</summary>
    public float Radius { get; set; } = 0.65f;

    /// <summary>Gets or sets how high above the place the lights are. Default 0.75.</summary>
    public float Height { get; set; } = 0.75f;

    /// <summary>Gets or sets how far the lights go up and down from there. Default 0.35.</summary>
    public float HeightRange { get; set; } = 0.35f;

    /// <summary>Gets or sets how fast the lights move; 1 is the usual, 0 is not at all.</summary>
    public float Speed { get; set; } = 1f;

    /// <summary>Gets or sets how fast the lights blink; 1 is the usual, about once in three seconds.</summary>
    public float BlinkSpeed { get; set; } = 1f;

    /// <summary>Gets or sets how much darker a light gets while it blinks, from 0 (steady) to 1 (out). Default 0.55.</summary>
    public float BlinkDepth { get; set; } = 0.55f;

    /// <summary>Gets or sets the width of the glow on the ground at each place, in metres. Default 2.2.</summary>
    public float GroundGlowSize { get; set; } = 2.2f;

    /// <summary>Gets or sets the brightness of the glow on the ground; 0 for none. Default 0.12.</summary>
    public float GroundGlowStrength { get; set; } = 0.12f;

    /// <summary>Gets or sets how high above the place the glow on the ground lies. Default 0.04.</summary>
    public float GroundGlowHeight { get; set; } = 0.04f;

    /// <summary>Gets or sets how far from the camera the lights can be seen, in metres; they fade softly before it. Default 45.</summary>
    public float VisibleDistance { get; set; } = 45f;

    /// <summary>Gets or sets a number that gives the lights other ways. The same number gives the same ways.</summary>
    public int Seed { get; set; }

    private double Phase => (Seed % 1000) * 0.618;

    /// <inheritdoc />
    protected override void OnLoad(GraphicsContext graphics) => _glows = SharedGlows.Of(graphics);

    /// <inheritdoc />
    protected override void OnUnload()
    {
        _glows?.Release();
        _glows = null;
    }

    /// <inheritdoc />
    public override void Update(GraphicsFrame frame, Camera camera, float seconds)
    {
        seconds = EffectMath.Seconds(seconds);
        _time += seconds * EffectMath.Positive(Speed);
        _blinkTime += seconds * EffectMath.Positive(BlinkSpeed);
    }

    /// <inheritdoc />
    public override void Draw(RenderPass pass, Camera camera, SceneLighting lighting)
    {
        if (_glows is null || Places.Count == 0)
            return;

        Vector3 color = EffectMath.Color(Color);
        float strength = EffectMath.Positive(Strength);
        float ground = strength > 0f ? EffectMath.Positive(GroundGlowStrength) : 0f;
        float radius = EffectMath.Finite(Radius);
        float height = EffectMath.Finite(Height);
        float heightRange = EffectMath.Finite(HeightRange);
        float size = EffectMath.Positive(Size);
        float depth = EffectMath.Unit(BlinkDepth);
        float farthest = VisibleDistance > 0f ? VisibleDistance : 0f;
        int each = Math.Clamp(LightsPerPlace, 0, MostLights / Places.Count);
        GlowLayer glows = _glows.Layer;
        glows.Begin(pass, camera, 0.0);
        for (int index = 0; index < Places.Count; index++)
        {
            Vector3 place = Places[index];
            if (!EffectMath.IsPlace(place))
                continue;

            float distance = Vector3.Distance(place, camera.Position);
            if (distance >= farthest)
                continue;

            float seen = float.IsFinite(farthest) ? 1f - EffectMath.SmoothStep(farthest * 0.8f, farthest, distance) : 1f;
            glows.AddOriented(
                new Glow(place + new Vector3(0f, EffectMath.Finite(GroundGlowHeight), 0f), EffectMath.Positive(GroundGlowSize), color, ground * seen),
                GlowFacing.Flat(Vector3.UnitY, 1f));
            for (int light = 0; light < each; light++)
            {
                double own = Phase + (index * 2.4) + (light * 1.7);
                Vector3 drift = new(
                    radius * (float)Math.Sin((_time * 0.7) + own),
                    height + (heightRange * (float)Math.Sin((_time * 1.1) + (own * 1.9))),
                    radius * (float)Math.Cos((_time * 0.9) + (own * 1.3)));
                float blink = 1f - depth + (depth * MathF.Max(0f, (float)Math.Sin((_blinkTime * 2.1) + (own * 3.0))));
                glows.Add(new Glow(place + drift, size, color, strength * blink * seen));
            }
        }

        glows.End();
    }
}
