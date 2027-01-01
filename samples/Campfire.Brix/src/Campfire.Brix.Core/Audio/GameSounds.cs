using Campfire.Brix.Game.Play;
using CodeBrix.Platform.GameEngine.Audio;
using System;
using System.IO;

namespace Campfire.Brix.Audio;

/// <summary>
/// Plays what is heard: the engine's sound pool for everything short, and two endless sounds, the fire and the night,
/// that follow the game. Engine thread.
/// </summary>
internal sealed class GameSounds
{
    private const string FireKey = "campfire";
    private const string NightKey = "night";
    private const string CallKey = "call";
    private const string LowFireKey = "low-fire";
    private const string FoundKey = "found";
    private const string HomeKey = "home";
    private const string WonKey = "won";
    private const string LostKey = "lost";
    private const string TakeKey = "wood-take";
    private const string DropKey = "wood-drop";
    private const string FeedKey = "wood-feed";
    private const int PawCount = 5;

    private readonly AudioResourceManager _sounds = AudioResourceManager.Instance;
    private AudioResource _fire;
    private AudioResource _night;
    private int _paw;

    /// <summary>Loads the files and makes the other sounds.</summary>
    /// <param name="folder">The folder of the sound files.</param>
    public void Load(string folder)
    {
        // One format for the whole output: a sound with another rate is converted when it is loaded.
        AudioSystem.Initialize(44100, 2);
        for (int paw = 0; paw < PawCount; paw++)
            _sounds.LoadFromFile(PawKey(paw), Path.Combine(folder, $"footstep_grass_00{paw}.ogg"));
        _sounds.LoadFromFile(TakeKey, Path.Combine(folder, "impactWood_light_000.ogg"));
        _sounds.LoadFromFile(DropKey, Path.Combine(folder, "impactWood_medium_001.ogg"));
        _sounds.LoadFromFile(FeedKey, Path.Combine(folder, "impactWood_heavy_002.ogg"));

        Make(CallKey, SoundSynth.FoxCall());
        Make(LowFireKey, SoundSynth.LowFire());
        Make(FoundKey, SoundSynth.Found());
        Make(HomeKey, SoundSynth.Home());
        Make(WonKey, SoundSynth.Won());
        Make(LostKey, SoundSynth.Lost());
        foreach (AnimalKind kind in Enum.GetValues<AnimalKind>())
            Make(VoiceKey(kind), SoundSynth.Friend(kind));

        _fire = StartLoop(FireKey, SoundSynth.Fire());
        _night = StartLoop(NightKey, SoundSynth.Night());
    }

    /// <summary>Plays the sounds of one step.</summary>
    /// <param name="state">The game at the end of the step.</param>
    public void Follow(GameSnapshot state)
    {
        foreach (GameEvent happened in state.Events)
            Play(happened);

        // The fire is heard near the camp, and hardly while the game stands still.
        bool isStill = state.Phase == GamePhase.Help;
        float near = state.Phase is GamePhase.Introduction or GamePhase.Won ? 1f : 1f / (1f + (state.Fox.Position.Length() * 0.13f));
        SetVolume(_fire, isStill ? 0f : 0.75f * near * MathF.Min(1f, state.Fire * 2.2f));
        SetVolume(_night, isStill ? 0f : 0.5f);
    }

    private void Play(GameEvent happened)
    {
        switch (happened.Kind)
        {
            case GameEventKind.Step:
                _paw = (_paw + 1) % PawCount;
                _sounds.TryPlaySfx(PawKey(_paw), 0.22f);
                break;
            case GameEventKind.Called:
                _sounds.TryPlaySfx(CallKey, 0.6f);
                break;
            case GameEventKind.Answered:
                _sounds.TryPlaySfx(VoiceKey(happened.Friend), Loudness(happened, 0.3f), happened.Side * 0.85f, 2);
                break;
            case GameEventKind.Whimpered:
                _sounds.TryPlaySfx(VoiceKey(happened.Friend), Loudness(happened, 0.1f) * 0.8f, happened.Side * 0.85f, 1);
                break;
            case GameEventKind.Found:
                _sounds.TryPlaySfx(FoundKey, 0.7f, 0f, 2);
                break;
            case GameEventKind.CameHome:
                _sounds.TryPlaySfx(HomeKey, 0.75f, 0f, 2);
                break;
            case GameEventKind.WoodTaken:
                _sounds.TryPlaySfx(TakeKey, 0.7f);
                break;
            case GameEventKind.WoodDropped:
                _sounds.TryPlaySfx(DropKey, 0.6f);
                break;
            case GameEventKind.FireFed:
                _sounds.TryPlaySfx(FeedKey, 0.8f);
                break;
            case GameEventKind.FireLow:
                _sounds.TryPlaySfx(LowFireKey, 0.85f, 0f, 3);
                break;
            case GameEventKind.Won:
                _sounds.TryPlaySfx(WonKey, 0.8f, 0f, 3);
                break;
            case GameEventKind.Lost:
                _sounds.TryPlaySfx(LostKey, 0.8f, 0f, 3);
                break;
        }
    }

    // A far friend is quieter, but never so quiet that nobody hears it.
    private static float Loudness(GameEvent happened, float quietest) => MathF.Max(quietest, 1f - (happened.Distance / 60f));

    private static string PawKey(int paw) => "paw-" + paw;

    private static string VoiceKey(AnimalKind kind) => "voice-" + kind;

    private static void SetVolume(AudioResource sound, float volume)
    {
        if (MathF.Abs(sound.Volume - volume) > 0.01f)
            sound.Volume = volume;
    }

    private void Make(string key, byte[] wav)
    {
        using var file = new MemoryStream(wav);
        _sounds.LoadFromStream(key, file, ".wav");
    }

    private AudioResource StartLoop(string key, byte[] wav)
    {
        using var file = new MemoryStream(wav);
        AudioResource sound = _sounds.LoadFromStream(key, file, ".wav", 0f);
        sound.IsLooping = true;
        sound.Play();
        return sound;
    }
}
