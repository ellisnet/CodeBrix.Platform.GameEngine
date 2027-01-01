using System;
using System.Collections.Generic;
using System.Numerics;
using CodeBrix.Audio.Wave;

namespace CodeBrix.GameEngine.Audio;

/// <summary>
/// The one player of a <see cref="SoundStage"/> that uses 3D sound: it mixes the sounds of the stage, those in a 3D scene and
/// those that go the simple way, so that a sound can change from the one to the other at the same sample.
/// </summary>
/// <remarks>
/// <see cref="Read"/> runs on the audio thread and neither locks nor allocates. Everything else is for the threads of the game.
/// </remarks>
internal sealed class StageOutput : ISampleProvider, IEnginePausableAudio, IMixerVoice, IDisposable
{
    /// <summary>The frames that are rendered at once.</summary>
    internal const int BlockFrames = 32;

    private const double SecondsToFreeze = 0.02;

    private readonly object _gate = new();
    private readonly IWavePlayer _player;
    private readonly int _generation = AudioSystem.Generation;
    private readonly float[] _mix = new float[BlockFrames * 2];
    private readonly float _freezeStep;
    private volatile StageVoice[] _voices = [];
    private volatile SceneSlot[] _slots;
    private volatile bool _enginePaused;
    private volatile bool _isClosing;
    private bool _isDisposed;
    private Quaternion _head = Quaternion.Identity;

    // Audio thread.
    private int _position = BlockFrames;
    private float _sceneLevel = 1f;

    internal StageOutput(int sampleRate, SpatialSoundSettings settings, Func<IWavePlayer> createPlayer)
    {
        SampleRate = sampleRate;
        WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, 2);
        _freezeStep = (float)(BlockFrames / (SecondsToFreeze * sampleRate));
        var slot = new SceneSlot(sampleRate, settings);
        _slots = [slot];
        Lead = slot.MeasureLatency();
        _player = createPlayer();
        try
        {
            _player.Init(this);
            _player.PlaybackStopped += OnPlaybackStopped;
            SoundOutput.Start(_player);
        }
        catch
        {
            _player.Dispose();
            throw;
        }

        AudioPauseRegistry.Register(this);
        AudioMixer.Register(this);
    }

    /// <inheritdoc />
    public WaveFormat WaveFormat { get; }

    internal int SampleRate { get; }

    /// <summary>How many frames earlier a scene gets its samples, because they take that long to be heard.</summary>
    internal int Lead { get; }

    /// <summary>Whether it still plays; the whole sound system can have been shut down.</summary>
    internal bool IsAlive => !_isDisposed && _generation == AudioSystem.Generation;

    internal bool IsEmpty => _voices.Length == 0 && _slots.Length == 0;

    /// <summary>Gets the scene for new sounds; <see langword="null"/> while 3D is off.</summary>
    internal SceneSlot? Scene
    {
        get
        {
            foreach (SceneSlot slot in _slots)
            {
                if (slot.IsLive)
                    return slot;
            }

            return null;
        }
    }

    internal int SceneCount => _slots.Length;

    internal IReadOnlyList<StageVoice> Voices => _voices;

    /// <summary>Makes sure that there is a scene with the settings. One with others fades out.</summary>
    internal SceneSlot UseScene(SpatialSoundSettings settings)
    {
        lock (_gate)
        {
            SceneSlot? used = null;
            foreach (SceneSlot slot in _slots)
            {
                if (used is null && slot.Fits(settings) && slot.Revive())
                    used = slot;
                else
                    slot.Retire();
            }

            if (used is null)
            {
                used = new SceneSlot(SampleRate, settings);
                used.Scene.Listener.Orientation = _head;
                _slots = [.. _slots, used];
            }

            used.Apply(settings);
            return used;
        }
    }

    /// <summary>Lets the scenes end as soon as nothing of them is heard.</summary>
    internal void RetireScenes()
    {
        foreach (SceneSlot slot in _slots)
            slot.Retire();
    }

    internal void Add(StageVoice voice)
    {
        lock (_gate)
            _voices = [.. _voices, voice];
    }

    /// <summary>Plays a short sound in 3D.</summary>
    /// <returns>Its voice; <see langword="null"/> when there are as many as allowed, or no scene.</returns>
    internal StageVoice? TryAddShort(CachedSound sound, float volume, in StageShot shot)
    {
        if (!IsAlive || Scene is not { } slot)
            return null;

        int count = 0;
        foreach (StageVoice other in _voices)
        {
            if (other.IsShort && !other.HasEnded)
                count++;
        }

        if (count >= shot.Limit)
            return null;

        ISampleProvider source = new CachedSoundSampleProvider(sound);
        if (sound.SampleRate != SampleRate)
            source = new VariableRateSampleProvider(source, SampleRate);

        var voice = new StageVoice(this, source, 0.01, sound.MonoLevel) { Place = shot.Place };
        voice.SetVolume(volume);
        voice.EnterSpace(slot, shot.Placement);
        Add(voice);
        return voice;
    }

    /// <summary>Turns the head of the listener, and with it every short sound.</summary>
    internal void Listen(SoundListener listener, float metresPerUnit)
    {
        Quaternion head = listener.Orientation;
        if (head != _head)
        {
            _head = head;
            foreach (SceneSlot slot in _slots)
                slot.Scene.Listener.Orientation = head;
        }

        foreach (StageVoice voice in _voices)
        {
            if (voice.IsShort && !voice.HasEnded)
                voice.Move(SpatialSpace.PositionOf(voice.Place, listener, metresPerUnit, isTrue: false));
        }
    }

    /// <summary>Forgets the voices and the scenes that are over.</summary>
    internal void Tidy()
    {
        lock (_gate)
        {
            if (Array.Exists(_voices, voice => voice.HasEnded))
                _voices = Array.FindAll(_voices, voice => !voice.HasEnded);
            if (Array.Exists(_slots, slot => slot.IsDone))
                _slots = Array.FindAll(_slots, slot => !slot.IsDone);
        }
    }

    /// <summary>Lets the short sounds play to their end and then goes.</summary>
    internal void Close()
    {
        RetireScenes();
        Tidy();
        _isClosing = true;
        if (_voices.Length == 0 || !IsAlive)
            Dispose();
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_isDisposed)
                return;

            _isDisposed = true;
        }

        _player.PlaybackStopped -= OnPlaybackStopped;
        _player.Dispose();
        foreach (StageVoice voice in _voices)
            voice.Kill();

        _voices = [];
        _slots = [];
    }

    /// <inheritdoc />
    public int Read(Span<float> buffer)
    {
        int frames = buffer.Length / 2;
        StageVoice[] voices = _voices;

        // The players of these sounds have been read in this round already: they are older than this one.
        int delay = frames - (BlockFrames - _position);
        foreach (StageVoice voice in voices)
        {
            if (voice.IsPending && delay >= 0)
                voice.TakeOver(delay);
        }

        int done = 0;
        while (done < frames)
        {
            if (_position == BlockFrames)
            {
                if (_isClosing && IsOver())
                    return done * 2;

                RenderBlock();
                _position = 0;
            }

            int count = Math.Min(BlockFrames - _position, frames - done);
            _mix.AsSpan(_position * 2, count * 2).CopyTo(buffer[(done * 2)..]);
            _position += count;
            done += count;
        }

        return frames * 2;
    }

    private bool IsOver()
    {
        foreach (StageVoice voice in _voices)
        {
            if (!voice.HasEnded)
                return false;
        }

        foreach (SceneSlot slot in _slots)
        {
            if (!slot.IsDone)
                return false;
        }

        return true;
    }

    private void RenderBlock()
    {
        Array.Clear(_mix);
        bool isSounding = false;
        foreach (StageVoice voice in _voices)
        {
            voice.Render(_mix);
            isSounding |= voice.IsSoundingInSpace;
        }

        // In the pause of the engine the echoes stop too, but not before the short sounds that ring out.
        float level = _sceneLevel;
        bool shallStop = _enginePaused && !isSounding;
        _sceneLevel = shallStop ? MathF.Max(0f, level - _freezeStep) : MathF.Min(1f, level + _freezeStep);
        if (level <= 0f && _sceneLevel <= 0f)
            return;

        foreach (SceneSlot slot in _slots)
        {
            if (!slot.IsDone)
                slot.Render(_mix, level, _sceneLevel);
        }
    }

    private void OnPlaybackStopped(object? sender, StoppedEventArgs e) => Dispose();

    // The whole volume belongs to the scene, so that a slider at zero is silent at once, echoes too.
    void IMixerVoice.ApplyMixerVolume()
    {
        float volume = AudioMixer.HeardMasterVolume;
        foreach (SceneSlot slot in _slots)
            slot.Scene.MasterGain = volume;
    }

    bool IEnginePausableAudio.IsPlayingForEnginePause => IsAlive;

    TimeSpan? IEnginePausableAudio.KnownDurationForEnginePause => null;

    bool? IEnginePausableAudio.SuspendOnEnginePause => true;

    void IEnginePausableAudio.EnginePause() => _enginePaused = true;

    void IEnginePausableAudio.EngineResume() => _enginePaused = false;
}

/// <summary>A short sound that a <see cref="SfxVoicePool"/> plays in 3D.</summary>
internal readonly record struct StageShot(StageOutput Output, Vector3 Place, SpatialPlacement Placement, int Limit);
