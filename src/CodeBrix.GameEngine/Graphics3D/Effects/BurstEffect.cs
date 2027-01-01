using System;
using System.Collections.Generic;
using System.Numerics;
using CodeBrix.GraphicsCore.Graphics3D;

namespace CodeBrix.GameEngine.Graphics3D.Effects;

/// <summary>
/// A short burst of sparks at a place, with a flash: something is found, hit or broken. One effect is added to the scene
/// once; each call of <see cref="Burst"/> shows it somewhere, and several can be in the air at once.
/// </summary>
public sealed class BurstEffect : SceneEffect
{
    private const int MostBursts = 32;

    private readonly PlacedParticles _pieces = new("burst", GlowBlend.Additive);
    private readonly Flash[] _flashes = new Flash[MostBursts];
    private readonly List<PointLight> _pool = [];
    private readonly List<LocalLight> _lights = [];
    private readonly List<Vector3> _waiting = new(MostBursts);
    private SharedGlows? _glows;
    private int _nextFlash;

    /// <summary>Gets or sets how many pieces a burst has. Default 70.</summary>
    public int Count { get; set; } = 70;

    /// <summary>Gets or sets the size of the whole burst: how far the pieces fly and how large they are. Default 1, about two metres.</summary>
    public float Size { get; set; } = 1f;

    /// <summary>Gets or sets the brightness of everything; 0 shows nothing. Default 1.</summary>
    public float Strength { get; set; } = 1f;

    /// <summary>Gets or sets the colour of the pieces when they start.</summary>
    public Vector3 Color { get; set; } = new(1f, 0.85f, 0.45f);

    /// <summary>Gets or sets the colour of the pieces at their end.</summary>
    public Vector3 EndColor { get; set; } = new(1f, 0.4f, 0.1f);

    /// <summary>Gets or sets the brightness of the pieces. Default 5.</summary>
    public float Brightness { get; set; } = 5f;

    /// <summary>Gets or sets the width of a piece when it starts, in metres. Default 0.12.</summary>
    public float PieceSize { get; set; } = 0.12f;

    /// <summary>Gets or sets the speed of the slowest piece, in metres per second. Default 1.</summary>
    public float SpeedMin { get; set; } = 1f;

    /// <summary>Gets or sets the speed of the fastest piece. Default 5.</summary>
    public float SpeedMax { get; set; } = 5f;

    /// <summary>Gets or sets the shortest life of a piece, in seconds. Default 0.4.</summary>
    public float LifetimeMin { get; set; } = 0.4f;

    /// <summary>Gets or sets the longest life of a piece. Default 1.</summary>
    public float LifetimeMax { get; set; } = 1f;

    /// <summary>Gets or sets how fast the pieces fall, in metres per second squared; less than 0 lets them rise. Default 4.</summary>
    public float Gravity { get; set; } = 4f;

    /// <summary>Gets or sets how much the air holds the pieces back. Default 2.</summary>
    public float Drag { get; set; } = 2f;

    /// <summary>Gets or sets how far the pieces may fly from straight up, in radians; pi, the default, is to every side.</summary>
    public float Spread { get; set; } = MathF.PI;

    /// <summary>Gets or sets whether pieces are drawn out along their way. Default true.</summary>
    public bool IsStretched { get; set; } = true;

    /// <summary>Gets or sets how long the flash takes to go out, in seconds; 0 for no flash. Default 0.35.</summary>
    public float FlashSeconds { get; set; } = 0.35f;

    /// <summary>Gets or sets the brightness of the light of the flash; 0 for none. Default 8.</summary>
    public float LightIntensity { get; set; } = 8f;

    /// <summary>Gets or sets how far the light of the flash reaches, in metres. Default 8.</summary>
    public float LightRange { get; set; } = 8f;

    /// <summary>Gets or sets the seed of the random numbers. It is used when the effect is loaded.</summary>
    public int Seed { get; set; } = 21;

    /// <inheritdoc />
    public override IReadOnlyList<LocalLight> Lights => _lights;

    /// <summary>Shows a burst with the settings of the effect. When more than 32 wait for the next picture, the oldest is left out.</summary>
    /// <param name="place">The middle of the burst.</param>
    public void Burst(Vector3 place)
    {
        if (!EffectMath.IsPlace(place))
            return;

        if (_waiting.Count == MostBursts)
            _waiting.RemoveAt(0);
        _waiting.Add(place);
    }

    /// <inheritdoc />
    protected override void OnLoad(GraphicsContext graphics)
    {
        _pieces.Seed = unchecked((uint)Seed);
        _pieces.Load(graphics);
        _glows = SharedGlows.Of(graphics);
    }

    /// <inheritdoc />
    protected override void OnUnload()
    {
        _pieces.Unload();
        _glows?.Release();
        _glows = null;
        Array.Clear(_flashes);
        _lights.Clear();
    }

    /// <inheritdoc />
    public override void Update(GraphicsFrame frame, Camera camera, float seconds)
    {
        seconds = EffectMath.Seconds(seconds);
        float size = EffectMath.Positive(Size);
        float strength = EffectMath.Positive(Strength);
        float flash = EffectMath.Positive(FlashSeconds);
        for (int index = 0; index < _flashes.Length; index++)
        {
            if (_flashes[index].Left > 0f)
                _flashes[index].Left = flash > 0f ? MathF.Max(0f, _flashes[index].Left - (seconds / flash)) : 0f;
        }

        ParticleSettings settings = _pieces.Settings;
        float width = EffectMath.Positive(PieceSize) * size;
        settings.Acceleration = new Vector3(0f, -EffectMath.Finite(Gravity) * size, 0f);
        settings.Drag = EffectMath.Positive(Drag);
        settings.SizeAtBirth = width;
        settings.SizeAtDeath = width * 0.3f;
        settings.ColorAtBirth = EffectMath.Color(Color);
        settings.ColorAtDeath = EffectMath.Color(EndColor);
        settings.Intensity = EffectMath.Positive(Brightness) * strength;
        _pieces.Stretch = IsStretched ? new ParticleStretch(0.04f, 5f) : null;
        if (seconds > 0f && _waiting.Count > 0)
            LetOut(size, strength, flash);

        _pieces.Update(frame, seconds);
        UpdateLights(size, strength);
    }

    /// <inheritdoc />
    public override void Draw(RenderPass pass, Camera camera, SceneLighting lighting)
    {
        float size = EffectMath.Positive(Size);
        float strength = EffectMath.Positive(Strength);
        if (_glows is not null && strength > 0f)
        {
            Vector3 color = EffectMath.Color(Color);
            _glows.Layer.Begin(pass, camera, 0.0);
            foreach (Flash flash in _flashes)
            {
                if (flash.Left <= 0f)
                    continue;

                // The flash grows while it goes out.
                float grown = 1f - (flash.Left * flash.Left);
                _glows.Layer.Add(new Glow(flash.Place, (0.8f + (2.2f * grown)) * size, color, 1.6f * flash.Left * flash.Left * strength));
            }

            _glows.Layer.End();
        }

        if (strength > 0f)
            _pieces.Draw(pass, camera);
    }

    private void LetOut(float size, float strength, float flash)
    {
        int count = Math.Clamp(Count, 0, 4000);
        if (size > 0f && strength > 0f)
        {
            _pieces.Reserve(MathF.Max(count * 8f, 512f));
            var source = new ParticleSource(
                Vector3.Zero,
                EmitterShape.Sphere(0.1f * size),
                MathF.Min(EffectMath.Positive(Spread), MathF.PI),
                0f,
                EffectMath.Positive(SpeedMin) * size,
                EffectMath.Positive(SpeedMax) * size,
                MathF.Min(EffectMath.Positive(LifetimeMin), 60f),
                MathF.Min(EffectMath.Positive(LifetimeMax), 60f));
            for (int index = 0; index < _waiting.Count; index++)
            {
                _pieces.BurstAt(_waiting[index], source, count, MostBursts);
                _flashes[_nextFlash] = new Flash { Place = _waiting[index], Left = flash > 0f ? 1f : 0f };
                _nextFlash = (_nextFlash + 1) % _flashes.Length;
            }
        }

        _waiting.Clear();
    }

    private void UpdateLights(float size, float strength)
    {
        _lights.Clear();
        float intensity = EffectMath.Positive(LightIntensity) * strength * size * size;
        if (intensity <= 0f)
            return;

        Color4 color = EffectMath.ToColor4(Color);
        foreach (Flash flash in _flashes)
        {
            if (flash.Left <= 0f)
                continue;

            if (_lights.Count == _pool.Count)
                _pool.Add(new PointLight(flash.Place, color, 0f, 1f));
            PointLight light = _pool[_lights.Count];
            light.Position = flash.Place + new Vector3(0f, 0.4f * size, 0f);
            light.Color = color;
            light.Intensity = intensity * flash.Left * flash.Left;
            light.Range = EffectMath.Positive(LightRange) * size;
            _lights.Add(light);
        }
    }

    private struct Flash
    {
        public Vector3 Place;
        public float Left;
    }
}
