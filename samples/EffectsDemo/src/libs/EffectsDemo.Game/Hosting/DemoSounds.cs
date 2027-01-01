using System;
using System.IO;
using System.Numerics;
using CodeBrix.GameEngine.Audio;
using CodeBrix.GameEngine.Graphics3D;
using EffectsDemo.Game.Play;
using EffectsDemo.Game.Scene;

namespace EffectsDemo.Game.Hosting;

/// <summary>Plays what is heard: the wet log on the campfire, from where it lies. Engine thread.</summary>
public sealed class DemoSounds
{
    private const string HissKey = "wet-log-hiss";
    private const string BangKey = "wet-log-bang";

    private readonly SoundStage _stage = new() { Falloff = SoundFalloff.Linear(6f, 60f, smallestVolume: 0.25f), PanWidth = 0.6f };
    private PlacedSound _hiss;
    private PlacedSound _bang;
    private int _laid;
    private int _exploded;

    /// <summary>Makes the sounds.</summary>
    public void Load()
    {
        AudioSystem.Initialize(SoundSynth.Rate, 2);
        Make(HissKey, SoundSynth.Hiss());
        Make(BangKey, SoundSynth.Bang());
    }

    /// <summary>Plays the sounds of one step.</summary>
    /// <param name="state">The demo after the step.</param>
    public void Follow(DemoState state)
    {
        Vector3 ahead = Headings.At(Headings.Direction(state.View.Heading));
        _stage.Listener.Forward = ahead;
        _stage.Listener.Position = state.Target + (((Vector3.UnitY * MathF.Sin(state.View.Pitch)) - (ahead * MathF.Cos(state.View.Pitch))) * state.View.Distance);

        // The switch works at once, also for what is heard already.
        float volume = state.Settings.Sound ? 1f : 0f;
        if (state.Log.Laid > _laid)
            _hiss = _stage.Start(HissKey, DemoPlace.WetLog, loop: false);
        if (state.Log.Exploded > _exploded)
            _bang = _stage.Start(BangKey, DemoPlace.WetLog, loop: false);
        (_laid, _exploded) = (state.Log.Laid, state.Log.Exploded);
        if (_hiss is not null)
            _hiss.Volume = 0.8f * volume;
        if (_bang is not null)
            _bang.Volume = volume;
        _stage.Update();
    }

    private static void Make(string key, byte[] wav)
    {
        using var file = new MemoryStream(wav);
        AudioResourceManager.Instance.LoadFromStream(key, file, ".wav");
    }
}
