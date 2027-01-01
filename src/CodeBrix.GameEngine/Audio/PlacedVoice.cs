using System;
using CodeBrix.Audio.Wave;

namespace CodeBrix.GameEngine.Audio;

/// <summary>
/// The player of one <see cref="PlacedSound"/>. It waits (paused) while the sound is not among those that are heard.
/// </summary>
/// <remarks>
/// It has a player of its own until the stage uses 3D sound. Then the <see cref="StageOutput"/> of the stage takes the sound
/// over, at the same sample, and keeps it to its end, also when 3D is switched off again.
/// </remarks>
internal sealed class PlacedVoice : IEnginePausableAudio, IMixerVoice, IDisposable
{
    // Two sides that have little in common lose 3 dB when they are put together, two that are alike lose none.
    private const float UnknownMonoLevel = 1.19f;

    private readonly object _gate = new();
    private readonly PlacedSound _sound;
    private readonly LoopingSampleProvider _reader;
    private readonly StageVoiceSource _source;
    private readonly GlidingSampleProvider _output;
    private readonly TimeSpan? _duration;
    private readonly double _smoothingSeconds;
    private readonly float _monoLevel;
    private IWavePlayer? _player;
    private StageHandover? _handover;
    private StageOutput? _stageOutput;
    private StageVoice? _stageVoice;
    private bool _shallPlay;
    private bool _enginePaused;
    private bool _disposed;
    private volatile bool _hasEnded;

    internal PlacedVoice(PlacedSound sound, LoopingSampleProvider reader, TimeSpan? duration, SoundStage stage, float monoLevel = UnknownMonoLevel)
    {
        _sound = sound;
        _reader = reader;
        _duration = duration;
        _smoothingSeconds = stage.SmoothingSeconds;
        _monoLevel = monoLevel;

        // The output of the engine takes one sample rate.
        ISampleProvider source = reader;
        int rate = source.WaveFormat.SampleRate;
        if (AudioSystem.IsInitialized)
            rate = AudioSystem.DeviceSampleRate;

        _stageOutput = stage.OutputFor(rate);
        if (_stageOutput is not null)
            rate = _stageOutput.SampleRate;
        if (source.WaveFormat.SampleRate != rate)
            source = new VariableRateSampleProvider(source, rate);

        _source = new StageVoiceSource(source);
        _output = new GlidingSampleProvider(_source, _smoothingSeconds);
        if (_stageOutput is null)
        {
            _handover = new StageHandover(_output);
            _player = stage.CreatePlayer();
            try
            {
                _player.Init(_handover);
            }
            catch
            {
                _player.Dispose();
                _reader.Dispose();
                throw;
            }

            _player.PlaybackStopped += OnPlaybackStopped;
        }

        AudioPauseRegistry.Register(this);
        AudioMixer.Register(this);
    }

    /// <summary>Whether the sound came to its end.</summary>
    internal bool HasEnded => _hasEnded || _stageVoice is { HasEnded: true } || _stageOutput is { IsAlive: false };

    internal int SampleRate => _source.WaveFormat.SampleRate;

    /// <summary>The voice in the output of the stage, if it is there.</summary>
    internal StageVoice? StageVoice => _stageVoice;

    /// <summary>Takes volume and side from the sound.</summary>
    internal void Follow()
    {
        float loudness = _sound.Loudness;
        AudioBus bus = _sound.Bus;
        _output.GlideTo(AudioMixer.EffectiveVolume(loudness * _sound.PartThatPasses, bus), _sound.Heard.Pan);
        _stageVoice?.SetVolume(Math.Clamp(loudness, 0f, 1f) * AudioMixer.GetBusVolume(bus));
    }

    internal void FadeOut()
    {
        _output.GlideTo(0f, _sound.Heard.Pan);
        _stageVoice?.SetVolume(0f);
    }

    /// <summary>The volume the sound goes to, both sides together.</summary>
    internal float TargetVolume => _output.TargetVolume;

    /// <summary>Starts at the full volume; only the changes after that are smooth.</summary>
    /// <param name="scene">The scene for a sound in 3D.</param>
    /// <param name="placement">Where it is there.</param>
    internal void Start(SceneSlot? scene, in SpatialPlacement placement)
    {
        _output.Snap();
        lock (_gate)
        {
            if (_stageOutput is { } output)
                Join(output, null, scene, placement);
        }

        Play();
    }

    /// <summary>Sends the sound into a 3D scene, or back the simple way.</summary>
    /// <param name="output">The output of the stage; <see langword="null"/> if it has none.</param>
    /// <param name="scene">The scene; <see langword="null"/> for the simple way.</param>
    /// <param name="placement">Where it is there.</param>
    internal void Place(StageOutput? output, SceneSlot? scene, in SpatialPlacement placement)
    {
        lock (_gate)
        {
            if (_disposed || _hasEnded)
                return;

            LeavePlayer();
            if (_stageVoice is { } voice)
            {
                if (scene is null)
                    voice.LeaveSpace();
                else
                    voice.EnterSpace(scene, placement);
            }
            else if (scene is not null && output is not null && output.SampleRate == SampleRate)
            {
                _stageOutput = output;
                Join(output, _handover, scene, placement);
                Follow();
            }
        }
    }

    internal void Play()
    {
        lock (_gate)
        {
            _shallPlay = true;
            _stageVoice?.Wait(false);
            PlayOwnPlayer();
        }
    }

    /// <summary>Lets the voice wait as soon as it has faded out.</summary>
    internal void Wait()
    {
        lock (_gate)
        {
            _shallPlay = false;
            _stageVoice?.Wait(true);
            if (!_disposed && _output.IsSilent && _player is { PlaybackState: PlaybackState.Playing } player)
                player.Pause();
        }
    }

    /// <summary>Fades out and ends.</summary>
    internal void End()
    {
        lock (_gate)
        {
            _shallPlay = false;
            _output.End();
            if (_stageVoice is { } voice)
                voice.End();
            else if (_disposed || _player is not { PlaybackState: PlaybackState.Playing })
                _hasEnded = true;
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
                return;

            _disposed = true;
            _hasEnded = true;
            _stageVoice?.Kill();
        }

        ReleasePlayer();
        _reader.Dispose();
    }

    private void Join(StageOutput output, StageHandover? handover, SceneSlot? scene, in SpatialPlacement placement)
    {
        var voice = new StageVoice(output, _source, _output, handover, _smoothingSeconds, _monoLevel);
        voice.Pause(_enginePaused);
        voice.Wait(handover is not null && !_shallPlay);
        voice.SetVolume(Math.Clamp(_sound.Loudness, 0f, 1f) * AudioMixer.GetBusVolume(_sound.Bus));
        if (scene is not null)
            voice.EnterSpace(scene, placement);

        _stageVoice = voice;
        output.Add(voice);
    }

    private void PlayOwnPlayer()
    {
        if (!_disposed && !_enginePaused && !_hasEnded && _handover is { IsTaken: false } && _player is { } player
            && player.PlaybackState != PlaybackState.Playing)
        {
            SoundOutput.Start(player);
        }
    }

    // The output of the stage has taken over: the player only plays silence now.
    private void LeavePlayer()
    {
        if (_handover is { IsTaken: true })
            ReleasePlayer();
    }

    private void ReleasePlayer()
    {
        if (_player is not { } player)
            return;

        _player = null;
        player.PlaybackStopped -= OnPlaybackStopped;
        player.Dispose();
    }

    // A slider that is moved while the game does not update the stage, in its own pause menu for example.
    void IMixerVoice.ApplyMixerVolume()
    {
        lock (_gate)
        {
            if (_shallPlay)
                Follow();
        }
    }

    private void OnPlaybackStopped(object? sender, StoppedEventArgs e) => _hasEnded = true;

    bool IEnginePausableAudio.IsPlayingForEnginePause => !_disposed
        && (_stageVoice is { } voice ? voice.IsPlaying : _player is { PlaybackState: PlaybackState.Playing });

    TimeSpan? IEnginePausableAudio.KnownDurationForEnginePause => _duration;

    bool? IEnginePausableAudio.SuspendOnEnginePause => _sound.SuspendOnEnginePause;

    void IEnginePausableAudio.EnginePause()
    {
        lock (_gate)
        {
            _enginePaused = true;
            _stageVoice?.Pause(true);
            if (!_disposed && _handover is { IsTaken: false })
                _player?.Pause();
        }
    }

    void IEnginePausableAudio.EngineResume()
    {
        lock (_gate)
        {
            _enginePaused = false;
            _stageVoice?.Pause(false);
            if (_shallPlay)
                PlayOwnPlayer();
        }
    }
}
