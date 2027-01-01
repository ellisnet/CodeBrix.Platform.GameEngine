using System;
using System.Collections.Generic;
using System.Numerics;
using CodeBrix.GraphicsCore.Graphics3D;

namespace CodeBrix.GameEngine.Graphics3D.Effects;

/// <summary>
/// An explosion that harms nothing: a flash, a ball of fire and a great many sparks that shoot out, slow down, hang in the
/// air for a moment and then float up in gentle swirls, twinkling, until they go out. One effect is added to the scene once;
/// each call of <see cref="Explode"/> shows it somewhere, and several can be in the air at once.
/// </summary>
/// <remarks>
/// An explosion keeps the settings it began with. Only <see cref="Strength"/>, <see cref="Wind"/> and
/// <see cref="GroundHeight"/> change those that are in the air already.
/// </remarks>
public sealed class SparkExplosionEffect : SceneEffect
{
    private const int MostExplosions = 16;

    private readonly SparkDrawing _drawing = new();
    private readonly List<SparkExplosion> _explosions = new(MostExplosions);
    private readonly List<PointLight> _pool = [];
    private readonly List<LocalLight> _lights = [];
    private SharedGlows? _glows;
    private int _number;

    /// <summary>Gets or sets how many sparks an explosion has, up to 20,000. Default 2200.</summary>
    public int Count { get; set; } = 2200;

    /// <summary>Gets or sets the size of everything: the way of the sparks, the sparks themselves and the fire. Default 1.</summary>
    public float Size { get; set; } = 1f;

    /// <summary>Gets or sets the brightness of everything; 0 shows nothing. Default 1.</summary>
    public float Strength { get; set; } = 1f;

    /// <summary>Gets or sets how far the sparks shoot out, in metres. Default 4.5.</summary>
    public float Reach { get; set; } = 4.5f;

    /// <summary>
    /// Gets or sets how hard the bang is: how quickly the sparks shoot out and slow down. 1 is a soft puff, 6 a hard bang.
    /// Default 3.2.
    /// </summary>
    public float Force { get; set; } = 3.2f;

    /// <summary>
    /// Gets or sets which part of the sparks floats up, from 0 to 1. The others fall and go out soon, as the sparks of a
    /// real fire. Default 0.7.
    /// </summary>
    public float FloatingPart { get; set; } = 0.7f;

    /// <summary>Gets or sets how long the sparks hang in the air before they float up, in seconds. Default 1.1.</summary>
    public float HangSeconds { get; set; } = 1.1f;

    /// <summary>Gets or sets how fast they float up, in metres per second; less than 0 lets them sink. Default 0.85.</summary>
    public float RiseSpeed { get; set; } = 0.85f;

    /// <summary>Gets or sets how fast they circle while they float, in radians per second; 0 for straight up. Default 0.35.</summary>
    public float Swirl { get; set; } = 0.35f;

    /// <summary>Gets or sets how far each of them sways from side to side, in metres. Default 0.25.</summary>
    public float Sway { get; set; } = 0.25f;

    /// <summary>Gets or sets how strongly they twinkle, from 0 to 1. Default 0.7.</summary>
    public float Twinkle { get; set; } = 0.7f;

    /// <summary>Gets or sets the shortest life of a floating spark, in seconds. Default 4.</summary>
    public float LifetimeMin { get; set; } = 4f;

    /// <summary>Gets or sets the longest life of a floating spark, in seconds, up to 60. Default 9.</summary>
    public float LifetimeMax { get; set; } = 9f;

    /// <summary>Gets or sets the width of a spark, in metres. Default 0.07.</summary>
    public float SparkSize { get; set; } = 0.07f;

    /// <summary>Gets or sets the brightness of the sparks. Default 3.5.</summary>
    public float Brightness { get; set; } = 3.5f;

    /// <summary>Gets or sets the colour of the flash and of the sparks at the bang.</summary>
    public Vector3 HotColor { get; set; } = new(1f, 0.74f, 0.34f);

    /// <summary>Gets or sets the colour of the sparks in the air.</summary>
    public Vector3 Color { get; set; } = new(1f, 0.5f, 0.1f);

    /// <summary>Gets or sets the colour of the sparks when they go out.</summary>
    public Vector3 EndColor { get; set; } = new(1f, 0.1f, 0.02f);

    /// <summary>Gets or sets the strength of the ball of fire and of the smoke it leaves, from 0 to 1. Default 0.6.</summary>
    public float Fireball { get; set; } = 0.6f;

    /// <summary>Gets or sets how long the flash takes to go out, in seconds; 0 for no flash. Default 0.5.</summary>
    public float FlashSeconds { get; set; } = 0.5f;

    /// <summary>
    /// Gets or sets the brightness of the light of the flash; 0 for none. The floating sparks light the place a little, as
    /// long as they are there. Default 110.
    /// </summary>
    public float LightIntensity { get; set; } = 110f;

    /// <summary>Gets or sets how far that light reaches, in metres. Default 28.</summary>
    public float LightRange { get; set; } = 28f;

    /// <summary>Gets or sets the wind, in metres per second. It carries the sparks away.</summary>
    public Vector3 Wind { get; set; }

    /// <summary>Gets or sets the height of flat ground, on which sparks bounce, or null for none.</summary>
    public float? GroundHeight { get; set; }

    /// <summary>Gets or sets the seed of the random numbers. No two explosions of an effect are the same.</summary>
    public int Seed { get; set; } = 37;

    /// <summary>Gets how many explosions are to be seen now.</summary>
    public int ActiveCount => _explosions.Count;

    /// <inheritdoc />
    public override IReadOnlyList<LocalLight> Lights => _lights;

    /// <summary>Gives the sparks, the flash and the fire shades of one colour, as magic has it.</summary>
    /// <param name="color">The colour, linear.</param>
    public void SetColor(Vector3 color)
    {
        HotColor = Vector3.Lerp(color, Vector3.One, 0.55f);
        Color = color;
        EndColor = color * 0.6f;
    }

    /// <summary>Sets off an explosion with the settings of the effect. When 16 are to be seen already, the oldest goes.</summary>
    /// <param name="place">The middle of the explosion.</param>
    public void Explode(Vector3 place)
    {
        float size = EffectMath.Positive(Size);
        if (!EffectMath.IsPlace(place) || size <= 0f)
            return;

        float longest = MathF.Min(EffectMath.Positive(LifetimeMax), 60f);
        if (_explosions.Count == MostExplosions)
            _explosions.RemoveAt(0);
        _explosions.Add(new SparkExplosion
        {
            Place = place,
            Number = _number++ & 0xFFF,
            Count = Math.Clamp(Count, 0, 20_000),
            Size = MathF.Min(size, 1000f),
            Reach = MathF.Min(EffectMath.Positive(Reach), 1000f),
            Force = Math.Clamp(EffectMath.Positive(Force), 0.1f, 50f),
            FloatingPart = EffectMath.Unit(FloatingPart),
            HangSeconds = MathF.Min(EffectMath.Positive(HangSeconds), 60f),
            RiseSpeed = Math.Clamp(EffectMath.Finite(RiseSpeed), -1000f, 1000f),
            Swirl = Math.Clamp(EffectMath.Finite(Swirl), -50f, 50f),
            Sway = Math.Clamp(EffectMath.Finite(Sway), -100f, 100f),
            Twinkle = EffectMath.Unit(Twinkle),
            LifetimeMin = MathF.Min(EffectMath.Positive(LifetimeMin), longest),
            LifetimeMax = longest,
            SparkSize = MathF.Min(EffectMath.Positive(SparkSize), 100f),
            Brightness = MathF.Min(EffectMath.Positive(Brightness), 1000f),
            HotColor = Limited(HotColor),
            Color = Limited(Color),
            EndColor = Limited(EndColor),
            Fireball = EffectMath.Unit(Fireball),
            FlashSeconds = MathF.Min(EffectMath.Positive(FlashSeconds), 60f),
            LightIntensity = EffectMath.Positive(LightIntensity),
            LightRange = EffectMath.Positive(LightRange),
        });
    }

    /// <inheritdoc />
    protected override void OnLoad(GraphicsContext graphics)
    {
        _drawing.Load(graphics);
        _glows = SharedGlows.Of(graphics);
    }

    /// <inheritdoc />
    protected override void OnUnload()
    {
        _drawing.Unload();
        _glows?.Release();
        _glows = null;
    }

    /// <inheritdoc />
    public override void Update(GraphicsFrame frame, Camera camera, float seconds)
    {
        seconds = EffectMath.Seconds(seconds);
        Vector3 blown = EffectMath.Finite(Wind) * seconds;
        for (int index = _explosions.Count - 1; index >= 0; index--)
        {
            SparkExplosion explosion = _explosions[index];
            explosion.Age += seconds;
            explosion.Blown += blown;
            if (explosion.Age >= explosion.Seconds)
                _explosions.RemoveAt(index);
            else
                _explosions[index] = explosion;
        }

        UpdateLights(EffectMath.Positive(Strength));
    }

    /// <inheritdoc />
    public override void Draw(RenderPass pass, Camera camera, SceneLighting lighting)
    {
        float strength = MathF.Min(EffectMath.Positive(Strength), 1000f);
        if (_explosions.Count == 0 || strength <= 0f)
            return;

        if (_glows is not null)
            DrawFlashes(_glows.Layer, pass, camera, strength);
        foreach (SparkExplosion explosion in _explosions)
        {
            // Nothing is seen before the first moment has passed: an explosion waits while the game stands still.
            if (explosion.Age > 0f)
                _drawing.Draw(pass, camera, explosion, strength, GroundHeight, Seed);
        }
    }

    private void DrawFlashes(GlowLayer glows, RenderPass pass, Camera camera, float strength)
    {
        glows.Begin(pass, camera, 0.0);
        foreach (SparkExplosion explosion in _explosions)
        {
            float flash = explosion.Flash;
            if (flash <= 0f || explosion.Age <= 0f)
                continue;

            // A white core that is gone at once, and a wide shine that grows while it goes out.
            float grown = 1f - (flash * flash);
            glows.Add(new Glow(explosion.Place, (1.2f + (1.6f * grown)) * explosion.Size, explosion.HotColor, 4f * flash * flash * flash * strength));
            glows.Add(new Glow(explosion.Place, (4f + (5f * grown)) * explosion.Size, explosion.Color, 0.9f * flash * flash * strength));
        }

        glows.End();
    }

    private void UpdateLights(float strength)
    {
        _lights.Clear();
        foreach (SparkExplosion explosion in _explosions)
        {
            if (explosion.Age <= 0f)
                continue;

            float flash = explosion.Flash;
            float embers = 0.02f * explosion.FloatingPart * (1f - EffectMath.SmoothStep(0.25f, 1f, explosion.Age / MathF.Max(explosion.LifetimeMax, 0.01f)));
            float intensity = explosion.LightIntensity * strength * explosion.Size * explosion.Size * MathF.Max(flash * flash, embers);
            if (intensity <= 0f || explosion.LightRange <= 0f || !float.IsFinite(intensity))
                continue;

            if (_lights.Count == _pool.Count)
                _pool.Add(new PointLight(explosion.Place, Color4.Black, 0f, 1f));
            PointLight light = _pool[_lights.Count];
            float risen = explosion.RiseSpeed * MathF.Max(explosion.Age - explosion.HangSeconds, 0f);
            light.Position = explosion.Place + new Vector3(0f, (1f + MathF.Max(risen, 0f)) * explosion.Size, 0f);
            light.Color = EffectMath.ToColor4(Vector3.Lerp(explosion.Color, explosion.HotColor, flash * 0.6f));
            light.Intensity = intensity;
            light.Range = explosion.LightRange * explosion.Size;
            _lights.Add(light);
        }
    }

    private static Vector3 Limited(Vector3 color) => Vector3.Min(EffectMath.Color(color), new Vector3(1000f));
}
