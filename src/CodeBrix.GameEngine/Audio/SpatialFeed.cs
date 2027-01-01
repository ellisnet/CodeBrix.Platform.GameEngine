using System;
using System.Threading;
using CodeBrix.Audio.Spatial;
using CodeBrix.Audio.Wave;

namespace CodeBrix.GameEngine.Audio;

/// <summary>
/// What one emitter of a 3D scene reads: the blocks a <see cref="StageVoice"/> lays down for it. It ends when the voice has
/// faded it out, and the emitter then leaves the scene by itself after its echo.
/// </summary>
/// <remarks>Everything that is not about the state is for the audio thread only.</remarks>
internal sealed class SpatialFeed : ISampleProvider
{
    private const int Active = 0;
    private const int Releasing = 1;
    private const int Ended = 2;

    private bool _isFresh;
    private int _state;

    internal SpatialFeed(SceneSlot slot)
    {
        Slot = slot;
        WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(slot.Scene.SampleRate, 1);
    }

    /// <inheritdoc />
    public WaveFormat WaveFormat { get; }

    internal SceneSlot Slot { get; }

    /// <summary>The emitter; set by the thread that made the feed, before anyone else asks for it.</summary>
    internal SpatialEmitter? Emitter { get; set; }

    /// <summary>The block for the next read.</summary>
    internal float[] Block { get; } = new float[StageOutput.BlockFrames];

    /// <summary>How much of the sound goes this way, 0 to 1; the rest goes the simple way.</summary>
    internal float Share { get; set; }

    internal bool HasStarted { get; set; }

    internal bool HasEnded => Volatile.Read(ref _state) == Ended;

    internal float WantedShare => Volatile.Read(ref _state) == Active ? 1f : 0f;

    /// <summary>Lets it fade out and end.</summary>
    internal void Release() => Interlocked.CompareExchange(ref _state, Releasing, Active);

    /// <summary>Takes <see cref="Release"/> back.</summary>
    /// <returns><see langword="false"/> if it has ended in the meantime.</returns>
    internal bool Keep() => Interlocked.CompareExchange(ref _state, Active, Releasing) != Ended;

    /// <summary>Ends it if it was to be released; called when its share is 0.</summary>
    internal void EndReleased() => Interlocked.CompareExchange(ref _state, Ended, Releasing);

    internal void End() => Volatile.Write(ref _state, Ended);

    internal void Deliver()
    {
        _isFresh = true;
        Slot.Fed++;
    }

    /// <inheritdoc />
    public int Read(Span<float> buffer)
    {
        if (_isFresh)
        {
            _isFresh = false;
            int count = Math.Min(buffer.Length, Block.Length);
            Block.AsSpan(0, count).CopyTo(buffer);
            return count;
        }

        if (HasEnded)
            return 0;

        buffer.Clear();
        return buffer.Length;
    }
}
