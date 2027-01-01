using System;
using System.Collections.Generic;
using System.Numerics;
using CodeBrix.GraphicsCore.Graphics3D;

namespace CodeBrix.GameEngine.Graphics3D.Effects;

/// <summary>How the particles of a source start.</summary>
internal readonly record struct ParticleSource(
    Vector3 Offset, EmitterShape Shape, float Spread, float Rate, float SpeedMin, float SpeedMax, float LifetimeMin, float LifetimeMax);

/// <summary>
/// One particle system with a source at each place of an effect. It is one step of the graphics processor and one draw,
/// however many places there are.
/// </summary>
internal sealed class PlacedParticles
{
    /// <summary>The most places that have a source; the first source of the system is never used.</summary>
    public const int MostPlaces = ParticleSystem.MaxEmitters - 1;

    // A place that moves faster than this was put somewhere else: its particles must not trail along the way.
    private const float FastestMove = 60f;
    private const int MostParticles = 1 << 16;

    private readonly string _label;
    private readonly GlowBlend _blend;
    private readonly List<ParticleEmitter> _sources = [];
    private GraphicsContext? _graphics;
    private ParticleSystem? _system;

    public PlacedParticles(string label, GlowBlend blend)
    {
        _label = label;
        _blend = blend;
    }

    /// <summary>The seed of the random numbers; it is read when the system is made.</summary>
    public uint Seed { get; set; } = 1;

    /// <summary>The look of the particles. It belongs to the effect and outlives the device.</summary>
    public ParticleSettings Settings { get; } = new();

    /// <summary>How far particles are drawn out along their way, or null.</summary>
    public ParticleStretch? Stretch { get; set; }

    /// <summary>Gets the system, or null before the first update with a device.</summary>
    public ParticleSystem? System => _system;

    public void Load(GraphicsContext graphics) => _graphics = graphics;

    public void Unload()
    {
        _system?.Dispose();
        _system = null;
        _graphics = null;
        _sources.Clear();
    }

    /// <summary>Makes the system large enough.</summary>
    /// <param name="particles">The most particles that are alive at once.</param>
    public void Reserve(float particles)
    {
        int needed = (int)Math.Clamp(particles, 64f, MostParticles);
        if (_graphics is null || (_system is not null && _system.Capacity >= needed))
            return;

        _system?.Dispose();
        _sources.Clear();
        int capacity = (int)BitOperations.RoundUpToPowerOf2((uint)needed);
        _system = _graphics.CreateParticleSystem(new ParticleSystemOptions { Capacity = capacity, Seed = Seed, Blend = _blend, Label = _label });
        _system.Settings = Settings;
        _system.Emitter.Rate = 0f;
    }

    /// <summary>Puts a source at each place.</summary>
    public void Place(EffectPlaces places, in ParticleSource source, float seconds)
    {
        if (_system is null)
            return;

        int count = Math.Min(places.Count, MostPlaces);
        while (_sources.Count > count)
        {
            _system.RemoveEmitter(_sources.Count);
            _sources.RemoveAt(_sources.Count - 1);
        }

        for (int index = 0; index < count; index++)
        {
            Vector3 place = places[index];
            bool isNew = index >= _sources.Count;
            if (isNew)
            {
                var added = new ParticleEmitter();
                _sources.Add(added);
                _system.AddEmitter(added);
            }

            ParticleEmitter emitter = _sources[index];
            if (!EffectMath.IsPlace(place))
            {
                emitter.Rate = 0f;
                continue;
            }

            Vector3 position = place + source.Offset;
            float way = Vector3.Distance(position, emitter.Position);
            bool wasMovedAway = !isNew && way > 0.5f && way > FastestMove * seconds;
            emitter.Position = position;
            emitter.Shape = source.Shape;
            emitter.Spread = source.Spread;
            emitter.Rate = wasMovedAway ? 0f : source.Rate;
            emitter.SpeedMin = source.SpeedMin;
            emitter.SpeedMax = source.SpeedMax;
            emitter.LifetimeMin = source.LifetimeMin;
            emitter.LifetimeMax = source.LifetimeMax;
        }
    }

    /// <summary>Lets particles out at once, with the next step that takes time.</summary>
    public void Burst(int place, int count)
    {
        if (_system is not null && place >= 0 && place < _sources.Count && count > 0)
            _system.BurstFrom(place + 1, count);
    }

    /// <summary>Puts a new source somewhere and lets particles out of it. The oldest source goes when there are too many.</summary>
    public void BurstAt(Vector3 place, in ParticleSource source, int count, int mostSources)
    {
        if (_system is null)
            return;

        ParticleEmitter emitter;
        if (_sources.Count >= mostSources)
        {
            // A source that is added again starts where it is and leaves no trail from its old place.
            emitter = _system.RemoveEmitter(1);
            _sources.RemoveAt(0);
        }
        else
        {
            emitter = new ParticleEmitter();
        }

        emitter.Position = place + source.Offset;
        emitter.Shape = source.Shape;
        emitter.Spread = source.Spread;
        emitter.Rate = 0f;
        emitter.SpeedMin = source.SpeedMin;
        emitter.SpeedMax = source.SpeedMax;
        emitter.LifetimeMin = source.LifetimeMin;
        emitter.LifetimeMax = source.LifetimeMax;
        _sources.Add(emitter);
        _system.BurstFrom(_system.AddEmitter(emitter), count);
    }

    /// <summary>Moves the particles on.</summary>
    public void Update(GraphicsFrame frame, float seconds)
    {
        if (_system is null)
            return;

        _system.Stretch = Stretch;
        _system.Update(frame, seconds);
    }

    /// <summary>Draws the particles, lit when a lighting is given.</summary>
    public void Draw(RenderPass pass, Camera camera, SceneLighting? lighting = null)
    {
        // Without a living particle there is nothing to draw.
        if (_system is null || _system.AliveAtMost == 0)
            return;

        if (lighting is null)
            _system.Draw(pass, camera);
        else
            _system.DrawLit(pass, camera, lighting);
    }
}
