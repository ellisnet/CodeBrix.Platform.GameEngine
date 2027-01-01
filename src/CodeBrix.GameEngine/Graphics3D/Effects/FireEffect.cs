using System;
using System.Collections.Generic;
using System.Numerics;
using CodeBrix.GraphicsCore.Graphics3D;

namespace CodeBrix.GameEngine.Graphics3D.Effects;

/// <summary>
/// A fire: flames, sparks, a glow and a light that flickers. One effect can burn at many places, which costs hardly more
/// than one fire; all of them have the same size and strength.
/// </summary>
/// <remarks>
/// <see cref="Campfire"/> and <see cref="Torches"/> make the two usual ones. Flames cost little, but every light makes the
/// whole picture slower, so only the places nearest to the camera have one (<see cref="MostLights"/>). A fire has no
/// smoke until it gets some (<see cref="Smoke"/>).
/// </remarks>
public sealed class FireEffect : SceneEffect
{
    private const int MostPossibleLights = 16;

    private readonly PlacedParticles _flames = new("flames", GlowBlend.Transparent);
    private readonly PlacedParticles _sparks = new("sparks", GlowBlend.Additive) { Stretch = new ParticleStretch() };
    private readonly List<PointLight> _pool = [];
    private readonly List<LocalLight> _lights = [];
    private readonly FireLook _look = new();
    private SharedGlows? _glows;
    private FireLook _weak;
    private FireLook _full;
    private double _time;
    private float _strength = 1f;
    private bool _hasStarted;
    private int _sparksToThrow;
    private int _sparksPlace = -1;

    /// <summary>Creates a campfire with no place yet; add one to <see cref="Places"/>.</summary>
    public FireEffect()
        : this(FireLook.WeakCampfire(), new FireLook())
    {
    }

    /// <summary>Creates a campfire.</summary>
    /// <param name="place">Where it burns, on the ground.</param>
    public FireEffect(Vector3 place)
        : this() => Places.Add(place);

    private FireEffect(FireLook weak, FireLook full)
    {
        _weak = weak;
        _full = full;
    }

    /// <summary>Gets where the fire burns. The first 255 places have flames.</summary>
    public EffectPlaces Places { get; } = new();

    /// <summary>Gets or sets how large the fire is; 1, the default, is a campfire as high as a man. Its light goes with it.</summary>
    public float Size { get; set; } = 1f;

    /// <summary>
    /// Gets or sets how strongly the fire burns, from 0 (out) to 1, the default. The fire grows and shrinks softly towards
    /// it (<see cref="StrengthSpeed"/>).
    /// </summary>
    public float Strength { get; set; } = 1f;

    /// <summary>Gets how strongly the fire burns now, on its way to <see cref="Strength"/>.</summary>
    public float CurrentStrength => _strength;

    /// <summary>Gets or sets how fast the fire follows <see cref="Strength"/>: 3, the default, is most of the way in a second; infinity is at once.</summary>
    public float StrengthSpeed { get; set; } = 3f;

    /// <summary>Gets or sets the numbers of the fire just before it goes out.</summary>
    public FireLook WeakLook
    {
        get => _weak;
        set => _weak = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>Gets or sets the numbers of the fire at strength 1.</summary>
    public FireLook FullLook
    {
        get => _full;
        set => _full = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>Gets or sets the colour of a flame when it starts (linear, as all colours of the effects).</summary>
    public Vector3 FlameColor { get; set; } = new(1f, 0.68f, 0.13f);

    /// <summary>Gets or sets the colour of a flame at its end.</summary>
    public Vector3 FlameEndColor { get; set; } = new(0.85f, 0.1f, 0.01f);

    /// <summary>Gets or sets the brightness of the flames; more than 1 makes them shine. Default 1.5.</summary>
    public float FlameBrightness { get; set; } = 1.5f;

    /// <summary>Gets or sets how much a flame covers when it starts, from 0 to 1. Default 0.75.</summary>
    public float FlameOpacity { get; set; } = 0.75f;

    /// <summary>Gets or sets how much a flame covers at its end. Default 0.5.</summary>
    public float FlameEndOpacity { get; set; } = 0.5f;

    /// <summary>Gets or sets how fast the flames get faster on their way up, in metres per second squared. Default 1.2.</summary>
    public float FlameRise { get; set; } = 1.2f;

    /// <summary>Gets or sets the colour of a spark when it starts.</summary>
    public Vector3 SparkColor { get; set; } = new(1f, 0.7f, 0.3f);

    /// <summary>Gets or sets the colour of a spark at its end.</summary>
    public Vector3 SparkEndColor { get; set; } = new(1f, 0.25f, 0.05f);

    /// <summary>Gets or sets the brightness of the sparks. Default 7.</summary>
    public float SparkBrightness { get; set; } = 7f;

    /// <summary>Gets or sets the width of a spark, in metres. Default 0.06.</summary>
    public float SparkSize { get; set; } = 0.06f;

    /// <summary>Gets or sets the draught that carries the sparks away, in metres per second squared.</summary>
    public Vector3 SparkDraught { get; set; } = new(0.25f, 0.5f, 0.1f);

    /// <summary>Gets or sets the colour of the light on the things around the fire.</summary>
    public Vector3 LightColor { get; set; } = new(1f, 0.52f, 0.2f);

    /// <summary>Gets or sets the colour of the glow.</summary>
    public Vector3 GlowColor { get; set; } = new(1f, 0.5f, 0.16f);

    /// <summary>Gets or sets how much the brightness of the light flickers, as a part of it. Default 0.12.</summary>
    public float LightFlicker { get; set; } = 0.12f;

    /// <summary>Gets or sets how far the light moves to and fro, in metres, which lets the picture live. Default 0.15.</summary>
    public float LightSway { get; set; } = 0.15f;

    /// <summary>
    /// Gets the smoke of the fire, or null. It rises behind the flames and in front of the glow, so that dark smoke stays
    /// dark. It has its own places and settings; do not add it to the scene as well.
    /// </summary>
    public SmokeEffect? Smoke { get; init; }

    /// <summary>Gets or sets how unsteady the glow is; 1 is the usual, 0 is steady.</summary>
    public float GlowFlicker { get; set; } = 1f;

    /// <summary>
    /// Gets or sets how many places have a light at the same time: those nearest to the camera. A light comes and goes
    /// softly when the camera moves on. Default 6.
    /// </summary>
    public int MostLights { get; set; } = 6;

    /// <summary>Gets or sets the wind, in metres per second. Flames lean with it and sparks fly with it.</summary>
    public Vector3 Wind { get; set; }

    /// <summary>Gets or sets the seed of the random numbers, for the same fire each time. It is used when the effect is loaded.</summary>
    public int Seed { get; set; } = 3;

    /// <inheritdoc />
    public override IReadOnlyList<LocalLight> Lights => _lights;

    /// <summary>Makes a campfire with its stones in mind: about as high as a man, with sparks.</summary>
    /// <param name="place">Where it burns, on the ground.</param>
    /// <returns>The effect.</returns>
    public static FireEffect Campfire(Vector3 place) => new(place);

    /// <summary>Makes the flames of torches: small, without sparks, and with a glow on the ground 1.5 metres below.</summary>
    /// <param name="places">Where the flames are; <see cref="Places"/> takes more.</param>
    /// <returns>The effect.</returns>
    public static FireEffect Torches(params ReadOnlySpan<Vector3> places)
    {
        var effect = new FireEffect(FireLook.WeakTorch(), FireLook.FullTorch()) { Seed = 5, LightFlicker = 0.18f, LightSway = 0f, GlowFlicker = 0f };
        effect.Places.Set(places);
        return effect;
    }

    /// <summary>Makes the whole fire burn in another colour: flames, sparks, glow and light.</summary>
    /// <param name="color">The colour; its darker parts show at the ends of the flames.</param>
    public void SetColor(Vector3 color)
    {
        color = EffectMath.Color(color);
        float brightest = MathF.Max(color.X, MathF.Max(color.Y, color.Z));
        if (brightest > 0f)
            color /= brightest;
        FlameColor = Vector3.Lerp(color, Vector3.One, 0.2f);
        FlameEndColor = color * color * 0.8f;
        SparkColor = Vector3.Lerp(color, Vector3.One, 0.35f);
        SparkEndColor = color;
        LightColor = Vector3.Lerp(color, Vector3.One, 0.1f);
        GlowColor = color;
    }

    /// <summary>Lets sparks fly up at every place, as when wood is put on the fire.</summary>
    /// <param name="count">The number at each place.</param>
    public void ThrowSparks(int count = 90)
    {
        _sparksToThrow = Math.Clamp(count, 0, 2000);
        _sparksPlace = -1;
    }

    /// <summary>Lets sparks fly up at one place.</summary>
    /// <param name="place">The index of the place.</param>
    /// <param name="count">The number.</param>
    public void ThrowSparks(int place, int count)
    {
        _sparksToThrow = Math.Clamp(count, 0, 2000);
        _sparksPlace = place;
    }

    /// <inheritdoc />
    protected override void OnLoad(GraphicsContext graphics)
    {
        _flames.Seed = unchecked((uint)Seed);
        _sparks.Seed = unchecked((uint)Seed + 4);
        _flames.Load(graphics);
        _sparks.Load(graphics);
        Smoke?.Load(graphics);
        _glows = SharedGlows.Of(graphics);
    }

    /// <inheritdoc />
    protected override void OnUnload()
    {
        _flames.Unload();
        _sparks.Unload();
        Smoke?.Unload();
        _glows?.Release();
        _glows = null;
    }

    /// <inheritdoc />
    public override void Update(GraphicsFrame frame, Camera camera, float seconds)
    {
        seconds = EffectMath.Seconds(seconds);
        _time += seconds;
        FollowStrength(seconds);
        _look.SetBetween(_weak, _full, _strength);

        // A fire of half the size is not a slow one: real flames get quicker as they get smaller.
        float size = EffectMath.Positive(Size);
        float pace = MathF.Sqrt(size);
        bool burns = _strength > 0f && size > 0f;
        UpdateFlames(frame, seconds, size, pace, burns);
        UpdateSparks(frame, seconds, size, pace, burns);
        UpdateLights(camera, size, burns);
        if (Smoke is { IsEnabled: true })
            Smoke.Update(frame, camera, seconds);
    }

    /// <inheritdoc />
    public override void Draw(RenderPass pass, Camera camera, SceneLighting lighting)
    {
        float size = EffectMath.Positive(Size);
        if (_glows is not null && _strength > 0f && size > 0f && Places.Count > 0)
            DrawGlows(_glows.Layer, pass, camera, size);
        if (Smoke is { IsEnabled: true })
            Smoke.Draw(pass, camera, lighting);
        _flames.Draw(pass, camera);
        _sparks.Draw(pass, camera);
    }

    private void FollowStrength(float seconds)
    {
        float wanted = EffectMath.Unit(Strength);
        if (!_hasStarted)
        {
            _strength = wanted;
            _hasStarted = true;
            return;
        }

        if (seconds > 0f)
            _strength += (wanted - _strength) * (1f - MathF.Exp(-EffectMath.Positive(StrengthSpeed) * seconds));
        if (MathF.Abs(wanted - _strength) < 0.004f)
            _strength = wanted;
    }

    private void UpdateFlames(GraphicsFrame frame, float seconds, float size, float pace, bool burns)
    {
        float longest = EffectMath.Positive(_full.FlameLifetimeMax) * EffectMath.Positive(_full.FlamesPerSecond);
        longest = MathF.Max(longest, EffectMath.Positive(_weak.FlameLifetimeMax) * EffectMath.Positive(_weak.FlamesPerSecond));
        if (burns && Places.Count > 0)
            _flames.Reserve((longest * 1.1f * Math.Min(Places.Count, PlacedParticles.MostPlaces)) + 16f);

        ParticleSettings settings = _flames.Settings;
        settings.Acceleration = new Vector3(0f, EffectMath.Finite(FlameRise), 0f) + (EffectMath.Finite(Wind) * 0.9f);
        settings.Drag = 0.4f / MathF.Max(pace, 0.01f);
        settings.SizeAtBirth = _look.FlameSize * size;
        settings.SizeAtDeath = _look.FlameEndSize * size;
        settings.ColorAtBirth = EffectMath.Color(FlameColor);
        settings.ColorAtDeath = EffectMath.Color(FlameEndColor);
        settings.OpacityAtBirth = EffectMath.Unit(FlameOpacity);
        settings.OpacityAtDeath = EffectMath.Unit(FlameEndOpacity);
        settings.Intensity = EffectMath.Positive(FlameBrightness);
        settings.FadeOut = 0.5f;
        var source = new ParticleSource(
            new Vector3(0f, _look.FlameHeight * size, 0f),
            EmitterShape.Cone(_look.FlameRadius * size, _look.FlameAngle),
            0f,
            burns ? _look.FlamesPerSecond / MathF.Max(pace, 0.1f) : 0f,
            _look.FlameSpeedMin * pace,
            _look.FlameSpeedMax * pace,
            _look.FlameLifetimeMin * pace,
            _look.FlameLifetimeMax * pace);
        _flames.Place(Places, source, seconds);
        _flames.Update(frame, seconds);
    }

    private void UpdateSparks(GraphicsFrame frame, float seconds, float size, float pace, bool burns)
    {
        float rate = burns ? _look.SparksPerSecond : 0f;
        int places = Math.Min(Places.Count, PlacedParticles.MostPlaces);
        bool throws = _sparksToThrow > 0 && size > 0f;
        if (places > 0 && (rate > 0f || throws))
        {
            float thrown = _sparksToThrow * (_sparksPlace < 0 ? places : 1f);
            _sparks.Reserve((MathF.Max(rate, EffectMath.Positive(_full.SparksPerSecond)) * 2.2f * places) + (thrown * 1.5f) + 64f);
        }

        ParticleSettings settings = _sparks.Settings;
        float width = EffectMath.Positive(SparkSize) * size;
        settings.Acceleration = EffectMath.Finite(SparkDraught) + (EffectMath.Finite(Wind) * 0.5f);
        settings.Drag = 0.5f;
        settings.SizeAtBirth = width;
        settings.SizeAtDeath = width / 3f;
        settings.ColorAtBirth = EffectMath.Color(SparkColor);
        settings.ColorAtDeath = EffectMath.Color(SparkEndColor);
        settings.Intensity = EffectMath.Positive(SparkBrightness);
        var source = new ParticleSource(
            new Vector3(0f, (_look.FlameHeight + 0.25f) * size, 0f),
            EmitterShape.Cone(0.3f * size, 0.4f),
            0f,
            rate,
            1.2f * pace,
            3f * pace,
            0.9f * pace,
            2.2f * pace);
        _sparks.Place(Places, source, seconds);
        if (throws && seconds > 0f)
        {
            for (int index = 0; index < places; index++)
            {
                if ((_sparksPlace < 0 || _sparksPlace == index) && EffectMath.IsPlace(Places[index]))
                    _sparks.Burst(index, _sparksToThrow);
            }

            _sparksToThrow = 0;
        }

        _sparks.Update(frame, seconds);
    }

    private void UpdateLights(Camera camera, float size, bool burns)
    {
        _lights.Clear();
        int most = Math.Clamp(MostLights, 0, MostPossibleLights);
        if (!burns || most == 0 || _look.LightIntensity <= 0f || _look.LightRange <= 0f)
            return;

        // The nearest places, sorted, and the distance of the first one that gets no light.
        Span<float> distances = stackalloc float[MostPossibleLights + 1];
        Span<int> nearest = stackalloc int[MostPossibleLights + 1];
        int count = 0;
        for (int index = 0; index < Places.Count; index++)
        {
            float distance = Vector3.Distance(Places[index], camera.Position);
            if (!float.IsFinite(distance) || (count > most && distance >= distances[count - 1]))
                continue;

            int at = count <= most ? count++ : count - 1;
            for (; at > 0 && distances[at - 1] > distance; at--)
            {
                distances[at] = distances[at - 1];
                nearest[at] = nearest[at - 1];
            }

            distances[at] = distance;
            nearest[at] = index;
        }

        Color4 color = EffectMath.ToColor4(LightColor);
        float flicker = EffectMath.Positive(LightFlicker);
        float sway = EffectMath.Positive(LightSway);
        for (int rank = 0; rank < Math.Min(count, most); rank++)
        {
            // A light that is about to lose its turn to another is nearly out by then.
            float shown = count > most ? EffectMath.Unit((distances[most] - distances[rank]) / MathF.Max(distances[most] * 0.15f, 0.01f)) : 1f;
            int index = nearest[rank];
            Vector3 place = Places[index];
            if (_lights.Count == _pool.Count)
                _pool.Add(new PointLight(place, color, 0f, 1f));
            PointLight light = _pool[_lights.Count];
            float own = index * 7f;
            light.Position = place + (new Vector3(
                sway * EffectMath.Flicker(_time, own + 4f), _look.LightHeight, sway * EffectMath.Flicker(_time, own + 9f)) * size);
            light.Color = color;
            light.Intensity = _look.LightIntensity * size * size * shown * MathF.Max(0f, 1f + (flicker * EffectMath.Flicker(_time, own)));
            light.Range = _look.LightRange * size;
            _lights.Add(light);
        }
    }

    private void DrawGlows(GlowLayer glows, RenderPass pass, Camera camera, float size)
    {
        Vector3 color = EffectMath.Color(GlowColor);
        float unsteady = EffectMath.Positive(GlowFlicker);
        glows.Begin(pass, camera, 0.0);
        for (int index = 0; index < Places.Count; index++)
        {
            Vector3 place = Places[index];
            if (!EffectMath.IsPlace(place))
                continue;

            double time = _time + (index * 1.9);
            float flicker = MathF.Max(0f, 1f + (unsteady * (float)((0.1 * Math.Sin(time * 9.0)) + (0.06 * Math.Sin(time * 17.0)))));
            glows.Add(new Glow(place + new Vector3(0f, _look.GlowHeight * size, 0f), _look.GlowSize * size, color, _look.GlowStrength * flicker));
            glows.AddOriented(
                new Glow(place + new Vector3(0f, _look.GroundGlowHeight * size, 0f), _look.GroundGlowSize * size, color, _look.GroundGlowStrength * flicker),
                GlowFacing.Flat(Vector3.UnitY, 1f));
        }

        glows.End();
    }
}
