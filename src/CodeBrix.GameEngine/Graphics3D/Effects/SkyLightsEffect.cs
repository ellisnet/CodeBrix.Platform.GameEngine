using System;
using System.Numerics;
using CodeBrix.GraphicsCore.Graphics3D;

namespace CodeBrix.GameEngine.Graphics3D.Effects;

/// <summary>
/// What shines in the sky: the stars, and the sun or the moon with its glow. It goes with the camera, as everything does
/// that is very far away, and things in the scene hide it.
/// </summary>
public sealed class SkyLightsEffect : SceneEffect
{
    private SharedGlows? _glows;
    private Glow[] _stars = [];
    private int _starsSeed;
    private double _time;

    /// <summary>Creates the lights of a night sky.</summary>
    public SkyLightsEffect()
        : this(LightMood.Night)
    {
    }

    /// <summary>Creates the lights that belong to a mood.</summary>
    /// <param name="mood">The mood.</param>
    public SkyLightsEffect(LightMood mood) => Use(mood);

    /// <summary>Gets or sets how many stars there are, at most 5000. Default 420.</summary>
    public int StarCount { get; set; } = 420;

    /// <summary>Gets or sets the brightness of the stars; 0 for none.</summary>
    public float StarStrength { get; set; }

    /// <summary>Gets or sets the size of the stars; 1 is the usual.</summary>
    public float StarSize { get; set; } = 1f;

    /// <summary>Gets or sets the colour of the stars.</summary>
    public Vector3 StarColor { get; set; } = new(0.8f, 0.88f, 1f);

    /// <summary>Gets or sets how much the stars twinkle, from 0 (not at all) to 1. Default 0.35.</summary>
    public float Twinkle { get; set; } = 0.35f;

    /// <summary>Gets or sets the brightness of the sun or the moon; 0 for none.</summary>
    public float DiscStrength { get; set; }

    /// <summary>Gets or sets the way the light of the sun or the moon goes, as in <see cref="LightMood.LightDirection"/>.</summary>
    public Vector3 DiscDirection { get; set; }

    /// <summary>Gets or sets the width of the sun or the moon with its soft edge, as an angle in radians.</summary>
    public float DiscSize { get; set; }

    /// <summary>Gets or sets the colour of the sun or the moon.</summary>
    public Vector3 DiscColor { get; set; }

    /// <summary>Gets or sets the width of the wide glow around the sun or the moon, as an angle in radians.</summary>
    public float HaloSize { get; set; }

    /// <summary>Gets or sets the colour of the wide glow; its brightness is in it.</summary>
    public Vector3 HaloColor { get; set; }

    /// <summary>Gets or sets the seed of the places of the stars.</summary>
    public int Seed { get; set; } = 12;

    /// <summary>Takes the stars and the sun or the moon from a mood. It allocates nothing, so it may be called for each picture.</summary>
    /// <param name="mood">The mood.</param>
    public void Use(LightMood mood)
    {
        ArgumentNullException.ThrowIfNull(mood);
        StarStrength = mood.StarStrength;
        DiscStrength = mood.DiscStrength;
        DiscDirection = mood.LightDirection;
        if (mood.IsMoon)
        {
            DiscSize = 0.118f;
            DiscColor = new Vector3(0.75f, 0.85f, 1f) * 1.4f;
            HaloSize = 0.409f;
            HaloColor = new Vector3(0.35f, 0.5f, 0.9f) * 0.12f;
        }
        else
        {
            DiscSize = 0.085f;
            DiscColor = mood.LightColor * 14f;
            HaloSize = 0.6f;
            HaloColor = mood.LightColor * 0.35f;
        }
    }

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
        float stars = EffectMath.Positive(StarStrength);
        float disc = EffectMath.Positive(DiscStrength);
        if (_glows is null || (stars <= 0f && disc <= 0f) || camera.Projection != ProjectionKind.Perspective)
            return;

        // Just before the end of what the camera sees, so that everything in the scene is in front of it.
        float distance = camera.FarPlane * 0.72f;
        if (!float.IsFinite(distance) || distance <= 0f)
            distance = 220f;
        GlowLayer glows = _glows.Layer;
        glows.Begin(pass, camera, _time);
        if (stars > 0f)
            AddStars(glows, camera.Position, distance, stars);
        if (disc > 0f)
        {
            Vector3 place = camera.Position - (EffectMath.Direction(DiscDirection, -Vector3.UnitY) * distance);
            glows.Add(new Glow(place, EffectMath.Positive(DiscSize) * distance, EffectMath.Color(DiscColor), disc));
            glows.Add(new Glow(place, EffectMath.Positive(HaloSize) * distance, EffectMath.Color(HaloColor), disc));
        }

        glows.End();
    }

    private void AddStars(GlowLayer glows, Vector3 middle, float distance, float strength)
    {
        int count = Math.Clamp(StarCount, 0, 5000);
        if (_stars.Length != count || _starsSeed != Seed)
            _stars = CreateStars(count);

        Vector3 color = EffectMath.Color(StarColor);
        float size = EffectMath.Positive(StarSize) * distance;
        float twinkle = EffectMath.Unit(Twinkle);
        foreach (ref readonly Glow star in _stars.AsSpan())
        {
            Glow shown = star with { Position = middle + (star.Position * distance), Size = star.Size * size, Color = color, Intensity = star.Intensity * strength };
            if (twinkle > 0f)
                shown = shown with { Pulse = star.Pulse!.Value with { Depth = twinkle } };
            else
                shown = shown with { Pulse = null };
            glows.Add(shown);
        }
    }

    private Glow[] CreateStars(int count)
    {
        _starsSeed = Seed;
        var random = new Random(Seed);
        var stars = new Glow[count];
        for (int index = 0; index < stars.Length; index++)
        {
            float heading = random.NextSingle() * MathF.Tau;
            float height = 0.06f + (random.NextSingle() * 0.85f);
            float across = MathF.Sqrt(1f - (height * height));
            Vector3 direction = new(MathF.Sin(heading) * across, height, MathF.Cos(heading) * across);
            float brightness = 0.5f + (random.NextSingle() * random.NextSingle() * 2f);
            stars[index] = new Glow(direction, (1.3f + (brightness * 0.7f)) / 230f, Vector3.One, brightness)
            {
                Pulse = new GlowPulse(0.15f + ((index % 7) * 0.06f), 0f, (index * 0.37f) % 1f),
            };
        }

        return stars;
    }
}
