using System;
using CodeBrix.Audio.Wave;

namespace CodeBrix.GameEngine.Audio; //CodeBrix (not from Gondwana)

/// <summary>
/// The last stage of a sound: its volume and, if it has one, its pan. A change while the sound plays is reached within
/// <see cref="GlideSeconds"/> along a straight line, because a step would be heard as a click. A sound that starts has its
/// volume and pan from the first sample on.
/// </summary>
internal sealed class VolumeAndPanSampleProvider : ISampleProvider
{
    /// <summary>How long a change takes: too short to be heard as a fade.</summary>
    internal const double GlideSeconds = 0.01;

    private readonly ISampleProvider _source;
    private readonly int _sourceChannels;
    private readonly bool _hasPan;
    private readonly int _glideFrames;
    private float[] _buffer = [];
    private float _volume = 1f;
    private float _pan;

    // Where it goes to, set by the game; then where it is, which only the audio thread knows.
    private volatile float _targetLeft = 1f;
    private volatile float _targetRight = 1f;
    private volatile bool _isStart = true;
    private float _left;
    private float _right;
    private float _goalLeft;
    private float _goalRight;
    private int _framesToGo;

    /// <param name="source">The sound.</param>
    /// <param name="hasPan">
    /// Whether it has a pan: then a sound with one or two channels comes out with two. Otherwise all its channels stay, and
    /// get the same volume.
    /// </param>
    internal VolumeAndPanSampleProvider(ISampleProvider source, bool hasPan)
    {
        _source = source;
        _hasPan = hasPan;
        _sourceChannels = Math.Max(1, source.WaveFormat.Channels);
        if (hasPan && _sourceChannels > 2)
            throw new ArgumentException("Only a sound with one or two channels has a pan.", nameof(source));

        WaveFormat = hasPan ? WaveFormat.CreateIeeeFloatWaveFormat(source.WaveFormat.SampleRate, 2) : source.WaveFormat;
        _glideFrames = Math.Max(1, (int)(GlideSeconds * source.WaveFormat.SampleRate));
        SetTargets();
    }

    /// <inheritdoc />
    public WaveFormat WaveFormat { get; }

    /// <summary>The volume it has or goes to, 0 to 1.</summary>
    internal float Volume
    {
        get => _volume;
        set
        {
            _volume = value;
            SetTargets();
        }
    }

    /// <summary>The pan it has or goes to, -1 (left) to 1 (right), with the same loudness everywhere.</summary>
    internal float Pan
    {
        get => _pan;
        set
        {
            _pan = Math.Clamp(value, -1f, 1f);
            SetTargets();
        }
    }

    /// <summary>
    /// Says that the sound starts or goes on after a silence, so that it has its volume and pan at once. Call it before the
    /// player plays.
    /// </summary>
    internal void Begin() => _isStart = true;

    /// <inheritdoc />
    public int Read(Span<float> buffer)
    {
        int read = _hasPan && _sourceChannels == 1 ? ReadMono(buffer) : _source.Read(buffer);
        FollowTargets();

        int channels = WaveFormat.Channels;
        int done = 0;
        for (; _framesToGo > 0 && done < read; done += channels)
        {
            _left += (_goalLeft - _left) / _framesToGo;
            _right += (_goalRight - _right) / _framesToGo;
            _framesToGo--;
            for (int channel = 0; channel < channels && done + channel < read; channel++)
                buffer[done + channel] *= channel == 1 ? _right : _left;
        }

        if (_framesToGo == 0)
            (_left, _right) = (_goalLeft, _goalRight);

        if (_left == 1f && _right == 1f)
            return read;

        for (; done < read; done += channels)
        {
            for (int channel = 0; channel < channels && done + channel < read; channel++)
                buffer[done + channel] *= channel == 1 ? _right : _left;
        }

        return read;
    }

    private int ReadMono(Span<float> buffer)
    {
        int frames = buffer.Length / 2;
        if (_buffer.Length < frames)
            _buffer = new float[frames];

        int read = _source.Read(_buffer.AsSpan(0, frames));
        for (int frame = 0; frame < read; frame++)
            buffer[frame * 2] = buffer[(frame * 2) + 1] = _buffer[frame];

        return read * 2;
    }

    private void FollowTargets()
    {
        float left = _targetLeft;
        float right = _targetRight;
        if (_isStart)
        {
            _isStart = false;
            (_left, _right) = (left, right);
            (_goalLeft, _goalRight) = (left, right);
            _framesToGo = 0;
        }
        else if (left != _goalLeft || right != _goalRight)
        {
            (_goalLeft, _goalRight) = (left, right);
            _framesToGo = _glideFrames;
        }
    }

    private void SetTargets()
    {
        // Equal power: -1 to 1 is a quarter of a circle.
        float angle = (_pan + 1f) * (MathF.PI / 4f);
        _targetLeft = _hasPan ? _volume * MathF.Cos(angle) : _volume;
        _targetRight = _hasPan ? _volume * MathF.Sin(angle) : _volume;
    }
}
