using System;
using System.Numerics;
using CodeBrix.GraphicsCore.Graphics3D;

namespace CodeBrix.GameEngine.Graphics3D.Effects;

/// <summary>
/// A tall pillar of light that shows the way to a place from far away: it shows through trees and walls. A glow at its
/// foot and one on the ground belong to it.
/// </summary>
public sealed class LightPillarEffect : SceneEffect
{
    private SharedGlows? _glows;
    private double _time;

    /// <summary>Creates a pillar of light with no place yet; add one to <see cref="Places"/>.</summary>
    public LightPillarEffect()
    {
    }

    /// <summary>Creates a pillar of light.</summary>
    /// <param name="place">Its foot, on the ground.</param>
    public LightPillarEffect(Vector3 place) => Places.Add(place);

    /// <summary>Gets where the pillars stand.</summary>
    public EffectPlaces Places { get; } = new();

    /// <summary>Gets or sets the colour.</summary>
    public Vector3 Color { get; set; } = new(0.55f, 0.8f, 1f);

    /// <summary>Gets or sets the brightness of the pillar and of the glow at its foot; 0 shows neither. Default 0.8.</summary>
    public float Strength { get; set; } = 0.8f;

    /// <summary>Gets or sets the width of the pillar, in metres. Default 1.8.</summary>
    public float Width { get; set; } = 1.8f;

    /// <summary>Gets or sets the height of the pillar from end to end, in metres. Default 26.</summary>
    public float Height { get; set; } = 26f;

    /// <summary>Gets or sets how high above the place the middle of the pillar is, where it is brightest. Default 9.</summary>
    public float MiddleHeight { get; set; } = 9f;

    /// <summary>Gets or sets the width of the glow at the foot, in metres; 0 for none. Default 4.</summary>
    public float FootGlowSize { get; set; } = 4f;

    /// <summary>Gets or sets the brightness of the glow at the foot, as a part of <see cref="Strength"/>. Default 0.75.</summary>
    public float FootGlowStrength { get; set; } = 0.75f;

    /// <summary>Gets or sets the width of the glow on the ground, in metres. Default 2.6.</summary>
    public float GroundGlowSize { get; set; } = 2.6f;

    /// <summary>Gets or sets the brightness of the glow on the ground. It stays when <see cref="Strength"/> is 0. Default 0.13.</summary>
    public float GroundGlowStrength { get; set; } = 0.13f;

    /// <summary>Gets or sets how much the glow on the ground swells and fades, added to its brightness. Default 0.05.</summary>
    public float GroundGlowPulse { get; set; } = 0.05f;

    /// <summary>
    /// Gets or sets whether the pillar shows through what stands in front of it. What is nearer to the camera than
    /// <see cref="NearestDistance"/> still hides it, such as the hero of the game. Default true.
    /// </summary>
    public bool ShowsThrough { get; set; } = true;

    /// <summary>Gets or sets how near to the camera the pillar is drawn when it shows through things. Default 9.</summary>
    public float NearestDistance { get; set; } = 9f;

    /// <summary>
    /// Gets or sets from which distance on the pillar can be seen, measured over the ground; 0, the default, for always.
    /// Use it for a pillar that shows the way home and is not needed at home.
    /// </summary>
    public float HiddenWithin { get; set; }

    /// <summary>Gets or sets from which distance on the pillar has its full brightness, when <see cref="HiddenWithin"/> is used. Default 23.</summary>
    public float FullFrom { get; set; } = 23f;

    /// <inheritdoc />
    protected override void OnLoad(GraphicsContext graphics) => _glows = SharedGlows.Of(graphics);

    /// <inheritdoc />
    protected override void OnUnload()
    {
        _glows?.Release();
        _glows = null;
    }

    /// <inheritdoc />
    public override void Update(GraphicsFrame frame, Camera camera, float seconds) => _time += EffectMath.Seconds(seconds);

    /// <inheritdoc />
    public override void Draw(RenderPass pass, Camera camera, SceneLighting lighting)
    {
        if (_glows is null || Places.Count == 0)
            return;

        GlowLayer glows = _glows.Layer;
        glows.Begin(pass, camera, 0.0);
        for (int index = 0; index < Places.Count; index++)
        {
            if (EffectMath.IsPlace(Places[index]))
                AddPillar(glows, camera, Places[index]);
        }

        glows.End();
    }

    private void AddPillar(GlowLayer glows, Camera camera, Vector3 place)
    {
        Vector3 color = EffectMath.Color(Color);
        float ground = EffectMath.Positive(GroundGlowStrength);
        if (ground > 0f)
            ground = MathF.Max(0f, ground + (EffectMath.Finite(GroundGlowPulse) * (float)Math.Sin(_time * 2.0)));
        glows.AddOriented(
            new Glow(place + new Vector3(0f, 0.04f, 0f), EffectMath.Positive(GroundGlowSize), color, ground),
            GlowFacing.Flat(Vector3.UnitY, 1f));

        float strength = EffectMath.Positive(Strength);
        float hidden = EffectMath.Positive(HiddenWithin);
        if (hidden > 0f)
        {
            float away = new Vector2(camera.Position.X - place.X, camera.Position.Z - place.Z).Length();
            strength *= EffectMath.Unit((away - hidden) / MathF.Max(EffectMath.Positive(FullFrom) - hidden, 0.01f));
        }

        if (strength <= 0f)
            return;

        // A pillar that shows through things is drawn smaller and nearer in just the same direction: it looks the same,
        // but it stands in front of them.
        Vector3 way = place + new Vector3(0f, EffectMath.Finite(MiddleHeight), 0f) - camera.Position;
        float nearest = EffectMath.Positive(NearestDistance);
        bool comesNearer = ShowsThrough && nearest > 0f && camera.Projection == ProjectionKind.Perspective;
        float scale = comesNearer ? MathF.Min(1f, nearest / MathF.Max(way.Length(), 0.01f)) : 1f;
        glows.AddOriented(
            new Glow(camera.Position + (way * scale), 1f, color, strength),
            GlowFacing.Fixed(
                EffectMath.Across(camera) * (EffectMath.Positive(Width) * scale),
                Vector3.UnitY * (EffectMath.Positive(Height) * scale)));
        glows.Add(new Glow(place + Vector3.UnitY, EffectMath.Positive(FootGlowSize), color, strength * EffectMath.Positive(FootGlowStrength)));
    }
}
