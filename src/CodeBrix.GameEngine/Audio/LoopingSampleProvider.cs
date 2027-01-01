using System;
using CodeBrix.Audio.Wave;

namespace CodeBrix.GameEngine.Audio;

/// <summary>
/// Reads a sound once or round and round. The end is joined to the start without a gap.
/// </summary>
internal sealed class LoopingSampleProvider : ISampleProvider, IDisposable
{
    // The output can be in the middle of a read on its own thread when the sound is disposed.
    private readonly object _gate = new();
    private volatile bool _disposed;
    private readonly CachedSound? _sound;
    private readonly WaveStream? _stream;
    private readonly ISampleProvider? _samples;
    private readonly bool _loops;
    private int _position;

    /// <summary>Reads a sound that is in memory.</summary>
    internal LoopingSampleProvider(CachedSound sound, bool loops)
    {
        _sound = sound;
        _loops = loops;
        WaveFormat = sound.WaveFormat;
    }

    /// <summary>Reads a stream, which belongs to this reader from now on.</summary>
    internal LoopingSampleProvider(WaveStream stream, bool loops)
    {
        _stream = stream;
        _samples = stream.ToSampleProvider();
        _loops = loops;
        WaveFormat = _samples.WaveFormat;
    }

    /// <inheritdoc />
    public WaveFormat WaveFormat { get; }

    /// <inheritdoc />
    public int Read(Span<float> buffer)
    {
        // A sound in memory has nothing that could be taken away during the read.
        if (_stream is null)
            return _disposed ? 0 : ReadCore(buffer);

        lock (_gate)
            return _disposed ? 0 : ReadCore(buffer);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _stream?.Dispose();
        }
    }

    private int ReadCore(Span<float> buffer)
    {
        int written = 0;
        bool startedOver = false;
        while (written < buffer.Length)
        {
            int read = ReadOn(buffer[written..]);
            if (read > 0)
            {
                written += read;
                startedOver = false;
                continue;
            }

            // A sound without any samples would go round forever.
            if (!_loops || startedOver)
                break;

            startedOver = true;
            _position = 0;
            if (_stream is not null)
                _stream.Position = 0;
        }

        return written;
    }

    private int ReadOn(Span<float> buffer)
    {
        if (_samples is not null)
            return _samples.Read(buffer);

        float[] data = _sound!.AudioData;
        int count = Math.Min(data.Length - _position, buffer.Length);
        data.AsSpan(_position, count).CopyTo(buffer);
        _position += count;
        return count;
    }
}
