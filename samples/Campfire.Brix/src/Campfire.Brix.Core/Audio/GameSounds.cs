using Campfire.Brix.Game.Play;
using Campfire.Brix.Hosting;
using CodeBrix.Audio.Engine.Acoustics;
using CodeBrix.GameEngine.Audio;
using CodeBrix.GameEngine.Graphics3D;
using System;
using System.IO;
using System.Numerics;

namespace Campfire.Brix.Audio;

/// <summary>
/// Plays what is heard: the voices of the friends and the fire where they are, what the fox does without a place, and the
/// night everywhere. Engine thread.
/// </summary>
internal sealed class GameSounds
{
    private const string Folder = "Assets/sounds/";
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
    private const float FireWidth = 0.85f;

    private readonly AudioResourceManager _sounds = AudioResourceManager.Instance;

    // A far friend is quieter, but never so quiet that nobody hears it.
    private readonly SoundFalloff _answers = SoundFalloff.Linear(0f, 60f, smallestVolume: 0.3f);
    private readonly SoundFalloff _whimpers = SoundFalloff.Linear(0f, 60f, smallestVolume: 0.1f);
    private readonly SoundStage _voices = new();

    // Without 3D sound the fire has no side: it is heard in the middle, near the camp more than far away.
    private readonly SoundStage _camp = new() { PanWidth = 0f, PanSoftDistance = 0f, Falloff = SoundFalloff.Inverse(0.13f) };

    private PlacedSound _fire;
    private AudioResource _night;
    private int _paw;

    /// <summary>Loads the files and makes the other sounds.</summary>
    public void Load()
    {
        _voices.Spatial.Location = AcousticLocations.Forest;
        _camp.Spatial.Location = AcousticLocations.Forest;

        // One format for the whole output: a sound with another rate is converted when it is loaded.
        AudioSystem.Initialize(44100, 2);
        for (int paw = 0; paw < PawCount; paw++)
            _sounds.LoadFromGameFile(PawKey(paw), $"{Folder}footstep_grass_00{paw}.ogg");
        _sounds.LoadFromGameFile(TakeKey, Folder + "impactWood_light_000.ogg");
        _sounds.LoadFromGameFile(DropKey, Folder + "impactWood_medium_001.ogg");
        _sounds.LoadFromGameFile(FeedKey, Folder + "impactWood_heavy_002.ogg");

        Make(CallKey, SoundSynth.FoxCall());
        Make(LowFireKey, SoundSynth.LowFire());
        Make(FoundKey, SoundSynth.Found());
        Make(HomeKey, SoundSynth.Home());
        Make(WonKey, SoundSynth.Won());
        Make(LostKey, SoundSynth.Lost());
        foreach (AnimalKind kind in Enum.GetValues<AnimalKind>())
            Make(VoiceKey(kind), SoundSynth.Friend(kind));

        Make(FireKey, SoundSynth.Fire());
        _fire = _camp.Start(FireKey, Vector3.Zero, 0f);
        _night = Make(NightKey, SoundSynth.Night());
        _night.Volume = 0f;
        _night.IsLooping = true;
        _night.Play();
    }

    /// <summary>Takes over what the player chose, at the start and after every change. Any thread.</summary>
    /// <param name="settings">What the player chose.</param>
    public void Apply(GameSettings settings)
    {
        _voices.Use3DSound = settings.ThreeDSound;

        // In 3D the fire is heard where it is, so that the ears find the way back to the camp too.
        _camp.PanWidth = settings.ThreeDSound ? FireWidth : 0f;
        _camp.Use3DSound = settings.ThreeDSound;
    }

    /// <summary>Plays the sounds of one step.</summary>
    /// <param name="state">The game at the end of the step.</param>
    public void Follow(GameSnapshot state)
    {
        _voices.Listener.Position = Headings.At(state.Fox.Position);
        _voices.Listener.Forward = Headings.At(Headings.Direction(state.CameraHeading));
        foreach (GameEvent happened in state.Events)
            Play(happened, state);

        // A friend stays where it is while the fox turns round.
        _voices.Update();

        // The fire is heard near the camp, and hardly while the game stands still.
        bool isStill = state.Phase == GamePhase.Help;
        _camp.Listener.Position = state.Phase is GamePhase.Introduction or GamePhase.Won ? Vector3.Zero : _voices.Listener.Position;
        _camp.Listener.Forward = _voices.Listener.Forward;
        _fire.Volume = isStill ? 0f : 0.75f * MathF.Min(1f, state.Fire * 2.2f);
        _camp.Update();
        _night.Volume = isStill ? 0f : 0.5f;
    }

    private void Play(GameEvent happened, GameSnapshot state)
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
                _voices.TryPlay(VoiceKey(happened.Friend), PlaceOf(happened, state), 1f, 2, _answers);
                break;
            case GameEventKind.Whimpered:
                _voices.TryPlay(VoiceKey(happened.Friend), PlaceOf(happened, state), 0.8f, 1, _whimpers);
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

    private static Vector3 PlaceOf(GameEvent happened, GameSnapshot state) => Headings.At(state.Friends[(int)happened.Friend].Pose.Position);

    private static string PawKey(int paw) => "paw-" + paw;

    private static string VoiceKey(AnimalKind kind) => "voice-" + kind;

    private AudioResource Make(string key, byte[] wav)
    {
        using var file = new MemoryStream(wav);
        return _sounds.LoadFromStream(key, file, ".wav");
    }
}
