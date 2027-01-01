using System;
using CodeBrix.Audio.Wave;

namespace CodeBrix.GameEngine.Audio;

/// <summary>
/// The sound of a <see cref="PlacedVoice"/> before its volume: it comes from the sound itself while the voice has a player of
/// its own, and from the block of its <see cref="StageVoice"/> after that.
/// </summary>
internal sealed class StageVoiceSource(ISampleProvider sound) : ISampleProvider
{
    private float[]? _block;
    private int _position;

    /// <inheritdoc />
    public WaveFormat WaveFormat => sound.WaveFormat;

    internal ISampleProvider Sound => sound;

    /// <summary>Gives the samples for the next read. Audio thread only.</summary>
    internal void Lay(float[] block, int position)
    {
        _block = block;
        _position = position;
    }

    /// <inheritdoc />
    public int Read(Span<float> buffer)
    {
        if (_block is not { } block)
            return sound.Read(buffer);

        block.AsSpan(_position, buffer.Length).CopyTo(buffer);
        _position += buffer.Length;
        return buffer.Length;
    }
}

/// <summary>
/// The last thing before the player of a <see cref="PlacedVoice"/>. When a <see cref="StageOutput"/> has taken the sound over,
/// the player reads only silence, until it is taken away.
/// </summary>
internal sealed class StageHandover(ISampleProvider output) : ISampleProvider
{
    private volatile bool _isTaken;

    /// <inheritdoc />
    public WaveFormat WaveFormat => output.WaveFormat;

    internal bool IsTaken => _isTaken;

    internal void Take() => _isTaken = true;

    /// <inheritdoc />
    public int Read(Span<float> buffer)
    {
        if (!_isTaken)
            return output.Read(buffer);

        buffer.Clear();
        return buffer.Length;
    }
}
