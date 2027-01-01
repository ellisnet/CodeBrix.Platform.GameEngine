using System;
using System.Numerics;
using CodeBrix.Audio.Engine.Acoustics;
using CodeBrix.Audio.Spatial;
using CodeBrix.Audio.Spatial.Models;
using CodeBrix.Audio.Wave;

namespace CodeBrix.GameEngine.Audio;

/// <summary>How a <see cref="StageVoice"/> sounds in 3D.</summary>
internal readonly record struct SpatialPlacement(
    Vector3 Position,
    bool Doppler,
    float Occlusion,
    ThreeBandGains Transmission,
    float Echo,
    AirAbsorptionModel? Air);

/// <summary>
/// One sound in a <see cref="StageOutput"/>. It reads the sound once, block by block, and sends it the simple way (left and
/// right), into a 3D scene, or - while the one takes over from the other - both ways at the same moment.
/// </summary>
/// <remarks>
/// The 3D way takes a little time (the sound goes round a head). So the scene gets each sample that much earlier than the
/// simple way, and both are heard together.
/// </remarks>
internal sealed class StageVoice
{
    private const int Block = StageOutput.BlockFrames;
    private const float Silence = 0.0005f;
    private const double SecondsToEnd = 0.01;
    private const double SecondsToPause = 0.01;
    private const double SecondsToSwitch = 0.03;

    private readonly object _gate = new();
    private readonly ISampleProvider _sound;
    private readonly GlidingSampleProvider? _simple;
    private readonly StageVoiceSource? _simpleSource;
    private readonly StageHandover? _handover;
    private readonly int _channels;
    private readonly int _lead;
    private readonly float _monoLevel;
    private readonly float[] _line;
    private readonly float[] _mono = new float[Block];
    private readonly float[] _stereo = new float[Block * 2];
    private readonly float _followStep;
    private readonly float _endStep;
    private readonly float _pauseStep;
    private readonly float _switchStep;
    private volatile SpatialFeed[] _feeds = [];
    private volatile float _targetVolume;
    private volatile bool _isPaused;
    private volatile bool _isWaiting;
    private volatile bool _isEnding;
    private volatile bool _hasEnded;
    private volatile bool _isAsleep;
    private volatile bool _isStill;
    private volatile bool _isPending;
    private SpatialPlacement _placement;

    // Audio thread.
    private bool _hasStarted;
    private bool _isSimpleAsleep = true;
    private bool _isSoundOver;
    private int _framesAfterSound;
    private int _delay;
    private float _volume;
    private float _run;

    /// <summary>A started sound, which can go both ways.</summary>
    internal StageVoice(StageOutput output, StageVoiceSource source, GlidingSampleProvider simple, StageHandover? handover, double smoothingSeconds, float monoLevel)
        : this(output, source.Sound, smoothingSeconds, monoLevel)
    {
        _simpleSource = source;
        _simple = simple;
        _handover = handover;
        _isPending = handover is not null;
    }

    /// <summary>A short sound, which is in 3D from its start to its end.</summary>
    internal StageVoice(StageOutput output, ISampleProvider sound, double smoothingSeconds, float monoLevel)
    {
        int rate = output.SampleRate;
        _sound = sound;
        _channels = Math.Max(1, sound.WaveFormat.Channels);
        _lead = output.Lead;
        _monoLevel = _channels > 1 ? monoLevel : 1f;
        _line = new float[(_lead + Block) * _channels];
        _followStep = StepFor(smoothingSeconds, rate);
        _endStep = Math.Max(_followStep, StepFor(SecondsToEnd, rate));
        _pauseStep = (float)(1.0 / (SecondsToPause * rate));
        _switchStep = (float)(1.0 / (SecondsToSwitch * rate));
    }

    /// <summary>Where a short sound is in the world of the game.</summary>
    internal Vector3 Place { get; init; }

    internal bool IsShort => _simple is null;

    internal bool HasEnded => _hasEnded;

    /// <summary>Whether it waits for the player it had until now to be silent.</summary>
    internal bool IsPending => _isPending;

    /// <summary>Whether it goes on, for the pause of the engine.</summary>
    internal bool IsPlaying => !_hasEnded && !_isPaused && !_isWaiting;

    /// <summary>Whether it is sending something into a scene, so that the scene has to go on.</summary>
    internal bool IsSoundingInSpace
    {
        get
        {
            if (_hasEnded || _isStill || _isAsleep || _isPending)
                return false;

            foreach (SpatialFeed feed in _feeds)
            {
                if (!feed.HasEnded)
                    return true;
            }

            return false;
        }
    }

    internal bool IsInSpace
    {
        get
        {
            foreach (SpatialFeed feed in _feeds)
            {
                if (feed.WantedShare > 0f)
                    return true;
            }

            return false;
        }
    }

    /// <summary>The volume in 3D, without the master volume, which the scene has.</summary>
    internal void SetVolume(float volume) => _targetVolume = volume;

    internal void Pause(bool pause) => _isPaused = pause;

    internal void Wait(bool wait) => _isWaiting = wait;

    /// <summary>Fades out quickly and ends.</summary>
    internal void End() => _isEnding = true;

    /// <summary>Ends at once.</summary>
    internal void Kill()
    {
        _hasEnded = true;
        foreach (SpatialFeed feed in _feeds)
            feed.End();
    }

    /// <summary>Sends the sound into a scene from now on. Does nothing when it goes there already.</summary>
    internal void EnterSpace(SceneSlot slot, in SpatialPlacement placement)
    {
        lock (_gate)
        {
            if (_hasEnded)
                return;

            bool isThere = false;
            foreach (SpatialFeed feed in _feeds)
            {
                if (ReferenceEquals(feed.Slot, slot) && !isThere)
                    isThere = feed.Keep();
                else
                    feed.Release();
            }

            if (isThere)
            {
                MoveCore(placement);
                return;
            }

            _placement = placement;
            var added = new SpatialFeed(slot);
            added.Emitter = slot.Scene.AddEmitter(added, new SpatialEmitterOptions
            {
                Position = placement.Position,
                Gain = slot.Loudness,
                DopplerEnabled = placement.Doppler,
                Occlusion = placement.Occlusion,
                Transmission = placement.Transmission,
                ReverbSend = placement.Echo,
                AirAbsorption = placement.Air,
            });
            _feeds = [.. Array.FindAll(_feeds, feed => !feed.HasEnded), added];

            // The audio thread can have ended the sound in the meantime, without knowing of this feed.
            if (_hasEnded)
                added.End();
        }
    }

    /// <summary>Sends the sound the simple way from now on.</summary>
    internal void LeaveSpace()
    {
        if (_simple is null)
            return;

        lock (_gate)
        {
            foreach (SpatialFeed feed in _feeds)
                feed.Release();
        }
    }

    internal void Move(in SpatialPlacement placement)
    {
        lock (_gate)
            MoveCore(placement);
    }

    /// <summary>Tells where a short sound is now, seen from the listener.</summary>
    internal void Move(Vector3 position)
    {
        lock (_gate)
            MoveCore(_placement with { Position = position });
    }

    /// <summary>
    /// Takes the sound over from its player. It happens in the middle of a round of the audio thread in which the player has
    /// been read already, so the sound goes on here when that round is over.
    /// </summary>
    /// <param name="delay">The frames from the next block to the end of the round.</param>
    internal void TakeOver(int delay)
    {
        _handover!.Take();
        _delay = delay;
        _isPending = false;
    }

    /// <summary>Adds the next block to the mix, and lays down what the scenes will read for it. Audio thread only.</summary>
    internal void Render(Span<float> mix)
    {
        if (_hasEnded || _isPending)
            return;

        int from = 0;
        if (_delay > 0)
        {
            if (_delay >= Block)
            {
                _delay -= Block;
                return;
            }

            from = _delay;
            _delay = 0;
        }

        bool shallRun = !_isPaused;
        SpatialFeed[] feeds = _feeds;
        if (!_hasStarted)
            _run = shallRun ? 1f : 0f;

        if (StandsStill(shallRun, feeds))
            return;

        if (!_hasStarted)
            Begin(from, feeds);
        else
            ReadOn();

        float runFrom = _run;
        _run = MoveTo(_run, shallRun ? 1f : 0f, _pauseStep * Block);
        float shareBefore = 0f;
        float shareAfter = 0f;
        float runChange = (_run - runFrom) / Block;
        ReadMono(runFrom, runChange);
        foreach (SpatialFeed feed in feeds)
        {
            if (feed.HasEnded)
                continue;

            if (!feed.HasStarted)
            {
                feed.HasStarted = true;
                feed.Share = 0f;
            }

            float share = feed.Share;
            feed.Share = MoveTo(share, feed.WantedShare, _switchStep * Block);
            shareBefore += share;
            shareAfter += feed.Share;
            float change = (feed.Share - share) / Block;
            for (int frame = 0; frame < Block; frame++)
                feed.Block[frame] = _mono[frame] * (share + (change * (frame + 1)));

            feed.Deliver();
            if (feed.Share <= 0f)
                feed.EndReleased();
        }

        RenderSimple(mix, from, Math.Max(0f, 1f - shareBefore), Math.Max(0f, 1f - shareAfter), runFrom, runChange);
        if ((_isEnding && _volume < Silence) || (_isSoundOver && _framesAfterSound >= _lead + Block))
            Kill();
        else if (_isWaiting && _volume < Silence && _targetVolume == 0f)
            FallAsleep(feeds);
    }

    // Paused or waiting: nothing is read, so that the sound goes on from the same point.
    private bool StandsStill(bool shallRun, SpatialFeed[] feeds)
    {
        if (_isWaiting && !_hasStarted)
            _isAsleep = true;

        bool isStill = !shallRun && _run <= 0f;
        _isStill = isStill;
        if (_isAsleep && !_isWaiting)
        {
            _isAsleep = false;
            TakeShares(feeds);
        }

        if (!isStill && !_isAsleep)
            return false;

        // Nothing is heard, so a switch or an end needs no time.
        TakeShares(feeds);
        if (_isEnding)
            Kill();
        return true;
    }

    private static void TakeShares(SpatialFeed[] feeds)
    {
        foreach (SpatialFeed feed in feeds)
        {
            feed.HasStarted = true;
            feed.Share = feed.WantedShare;
            if (feed.Share <= 0f)
                feed.EndReleased();
        }
    }

    private void FallAsleep(SpatialFeed[] feeds)
    {
        _volume = 0f;
        _isAsleep = true;
        foreach (SpatialFeed feed in feeds)
            feed.End();
    }

    private void Begin(int from, SpatialFeed[] feeds)
    {
        _hasStarted = true;
        bool isHeardAlready = _handover is not null;
        _volume = _targetVolume;
        if (isHeardAlready)
        {
            // The simple way has to go on without a break, so the scene's part is read ahead at once.
            float target = _simple!.TargetVolume;
            _volume = target > 0f ? _simple.CurrentVolume / target * _targetVolume : _simple.CurrentVolume;
            _isSimpleAsleep = false;
        }
        else
        {
            TakeShares(feeds);
        }

        int first = isHeardAlready || feeds.Length == 0 ? from : _lead;
        _isSimpleAsleep = !isHeardAlready && feeds.Length > 0;
        ReadSound(first * _channels);
    }

    private void ReadOn()
    {
        int kept = _lead * _channels;
        Array.Copy(_line, Block * _channels, _line, 0, kept);
        ReadSound(kept);
    }

    private void ReadSound(int position)
    {
        while (!_isSoundOver && position < _line.Length)
        {
            int read = _sound.Read(_line.AsSpan(position));
            if (read <= 0)
                _isSoundOver = true;
            else
                position += read;
        }

        if (_isSoundOver)
        {
            _framesAfterSound += (_line.Length - position) / _channels;
            Array.Clear(_line, position, _line.Length - position);
        }
    }

    private void ReadMono(float run, float runChange)
    {
        float target = _isEnding ? 0f : _targetVolume;
        float step = _isEnding ? _endStep : _followStep;
        int position = _lead * _channels;
        for (int frame = 0; frame < Block; frame++)
        {
            _volume += (target - _volume) * step;
            float sample = _channels == 1
                ? _line[position]
                : (_line[position] + _line[position + 1]) * 0.5f * _monoLevel;
            _mono[frame] = sample * _volume * (run + (runChange * (frame + 1)));
            position += _channels;
        }
    }

    private void RenderSimple(Span<float> mix, int from, float shareFrom, float shareTo, float run, float runChange)
    {
        if (_simple is not { } simple)
            return;

        if (shareFrom <= 0f && shareTo <= 0f)
        {
            _isSimpleAsleep = true;
            return;
        }

        if (_isSimpleAsleep)
        {
            _isSimpleAsleep = false;
            simple.Resume(_targetVolume > 0f ? _volume / _targetVolume : 0f);
        }

        int frames = Block - from;
        _simpleSource!.Lay(_line, from * _channels);
        int got = simple.Read(_stereo.AsSpan(0, frames * 2)) / 2;
        float shareChange = (shareTo - shareFrom) / Block;
        for (int frame = 0; frame < got; frame++)
        {
            int at = from + frame;
            float gain = (shareFrom + (shareChange * (at + 1))) * (run + (runChange * (at + 1)));
            mix[at * 2] += _stereo[frame * 2] * gain;
            mix[(at * 2) + 1] += _stereo[(frame * 2) + 1] * gain;
        }
    }

    private void MoveCore(in SpatialPlacement placement)
    {
        SpatialPlacement before = _placement;
        _placement = placement;
        if (placement == before)
            return;

        foreach (SpatialFeed feed in _feeds)
        {
            if (feed.HasEnded || feed.Emitter is not { } emitter)
                continue;

            emitter.Position = placement.Position;
            if (placement.Doppler != before.Doppler)
                emitter.DopplerEnabled = placement.Doppler;
            if (placement.Occlusion != before.Occlusion)
                emitter.Occlusion = placement.Occlusion;
            if (placement.Transmission != before.Transmission)
                emitter.Transmission = placement.Transmission;
            if (placement.Echo != before.Echo)
                emitter.ReverbSend = placement.Echo;
            if (!ReferenceEquals(placement.Air, before.Air))
                emitter.AirAbsorption = placement.Air;
        }
    }

    private static float MoveTo(float value, float target, float step) =>
        MathF.Abs(target - value) <= step ? target : value + (MathF.Sign(target - value) * step);

    private static float StepFor(double seconds, int rate) =>
        seconds > 0 ? (float)(1.0 - Math.Exp(-1.0 / (seconds * rate))) : 1f;
}
