using System;
using CodeBrix.Audio.Wave;

namespace CodeBrix.GameEngine.Audio;

/// <summary>
/// Places a sound between the two loudspeakers. Volume and pan move to a new value over a short time, sample by sample,
/// so that a change is never heard as a click.
/// </summary>
internal sealed class GlidingSampleProvider : ISampleProvider
{
    private const float Silence = 0.0005f;
    private const double SecondsToEnd = 0.01;

    private readonly ISampleProvider _source;
    private readonly int _sourceChannels;
    private readonly float _endStep;
    private readonly float _followStep;
    private float[] _buffer = [];
    private float _left;
    private float _right;
    private volatile float _targetLeft;
    private volatile float _targetRight;
    private volatile bool _ending;
    private volatile bool _isSilent;

    internal GlidingSampleProvider(ISampleProvider source, double smoothingSeconds)
    {
        _source = source;
        _sourceChannels = Math.Max(1, source.WaveFormat.Channels);
        WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(source.WaveFormat.SampleRate, 2);
        _followStep = StepFor(smoothingSeconds);
        _endStep = Math.Max(_followStep, StepFor(SecondsToEnd));
    }

    /// <inheritdoc />
    public WaveFormat WaveFormat { get; }

    /// <summary>Whether the sound has become silent and is to stay so.</summary>
    internal bool IsSilent => _isSilent && _targetLeft == 0f && _targetRight == 0f;

    /// <summary>The volume it goes to.</summary>
    internal float TargetVolume => MathF.Sqrt((_targetLeft * _targetLeft) + (_targetRight * _targetRight));

    /// <summary>The volume it has now. Audio thread only.</summary>
    internal float CurrentVolume => MathF.Sqrt((_left * _left) + (_right * _right));

    /// <summary>Goes on after a time in which it was not read, with a part of the volume it goes to. Audio thread only.</summary>
    internal void Resume(float part)
    {
        _left = _targetLeft * part;
        _right = _targetRight * part;
        _isSilent = false;
    }

    /// <summary>Sets where volume and pan go to, with the same loudness on both sides as the other sounds of the engine.</summary>
    internal void GlideTo(float volume, float pan)
    {
        float angle = (pan + 1f) * (MathF.PI / 4f);
        _targetLeft = volume * MathF.Cos(angle);
        _targetRight = volume * MathF.Sin(angle);
        if (volume > 0f)
            _isSilent = false;
    }

    /// <summary>Takes the values at once. Only before the sound plays.</summary>
    internal void Snap()
    {
        _left = _targetLeft;
        _right = _targetRight;
        _isSilent = _left == 0f && _right == 0f;
    }

    /// <summary>Fades out quickly and then ends the sound.</summary>
    internal void End()
    {
        _targetLeft = 0f;
        _targetRight = 0f;
        _ending = true;
    }

    /// <inheritdoc />
    public int Read(Span<float> buffer)
    {
        float targetLeft = _targetLeft;
        float targetRight = _targetRight;
        bool isEnding = _ending;
        if (isEnding && IsQuiet())
            return 0;

        int frames = buffer.Length / 2;
        int needed = frames * _sourceChannels;
        if (_buffer.Length < needed)
            _buffer = new float[needed];

        int got = _source.Read(_buffer.AsSpan(0, needed)) / _sourceChannels;
        int rightChannel = _sourceChannels > 1 ? 1 : 0;
        float step = isEnding ? _endStep : _followStep;
        for (int frame = 0; frame < got; frame++)
        {
            _left += (targetLeft - _left) * step;
            _right += (targetRight - _right) * step;
            int from = frame * _sourceChannels;
            buffer[frame * 2] = _buffer[from] * _left;
            buffer[(frame * 2) + 1] = _buffer[from + rightChannel] * _right;
        }

        if (targetLeft == 0f && targetRight == 0f && IsQuiet())
        {
            _left = 0f;
            _right = 0f;
            _isSilent = true;
        }

        return got * 2;
    }

    private bool IsQuiet() => _left < Silence && _right < Silence;

    private float StepFor(double seconds) =>
        seconds > 0 ? (float)(1.0 - Math.Exp(-1.0 / (seconds * WaveFormat.SampleRate))) : 1f;
}
