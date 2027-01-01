using System;
using System.Collections.Generic;
using CodeBrix.Audio.Wave;
using CodeBrix.Audio.Wave.SampleProviders;

namespace CodeBrix.GameEngine.Tests;

/// <summary>
/// The shared sound output without a device: its players are mixed in the order in which they began, as in the real one, and
/// the mix is read when the test asks for it.
/// </summary>
internal sealed class OfflineSoundOutput
{
    private readonly object _gate = new();
    private readonly List<Player> _playing = [];
    private float[] _buffer = [];

    internal int PlayersCreated { get; private set; }

    internal int PlayersPlaying
    {
        get
        {
            lock (_gate)
                return _playing.FindAll(player => player.PlaybackState == PlaybackState.Playing).Count;
        }
    }

    /// <summary>The frames of one round of the audio thread. Not a multiple of the blocks inside, which is harder.</summary>
    internal int RoundFrames { get; set; } = 441;

    internal IWavePlayer CreatePlayer()
    {
        PlayersCreated++;
        return new Player(this);
    }

    internal float[] Render(int frames)
    {
        var mix = new float[frames * 2];
        for (int done = 0; done < frames;)
        {
            int count = Math.Min(RoundFrames, frames - done);
            RenderInto(mix.AsSpan(done * 2, count * 2));
            done += count;
        }

        return mix;
    }

    /// <summary>One round. It allocates only when a player ends or the round is longer than any before.</summary>
    internal void RenderInto(Span<float> mix)
    {
        if (_buffer.Length < mix.Length)
            _buffer = new float[mix.Length];

        mix.Clear();
        Span<float> buffer = _buffer.AsSpan(0, mix.Length);
        for (int index = 0; index < Count; index++)
        {
            Player player = At(index);
            if (player.PlaybackState != PlaybackState.Playing)
                continue;

            int read = player.Source!.Read(buffer);
            for (int i = 0; i < read; i++)
                mix[i] += buffer[i] * player.Volume;

            if (read == 0)
                player.ReachEnd();
        }

        lock (_gate)
            _playing.RemoveAll(static player => player.PlaybackState == PlaybackState.Stopped);
    }

    private int Count
    {
        get
        {
            lock (_gate)
                return _playing.Count;
        }
    }

    private Player At(int index)
    {
        lock (_gate)
            return _playing[index];
    }

    private void Add(Player player)
    {
        lock (_gate)
        {
            if (!_playing.Contains(player))
                _playing.Add(player);
        }
    }

    private sealed class Player(OfflineSoundOutput output) : IWavePlayer
    {
        public event EventHandler<StoppedEventArgs>? PlaybackStopped;

        internal ISampleProvider? Source { get; private set; }

        public float Volume { get; set; } = 1f;

        public PlaybackState PlaybackState { get; private set; } = PlaybackState.Stopped;

        public WaveFormat OutputWaveFormat => Source!.WaveFormat;

        public void Init(IWaveProvider waveProvider)
        {
            ISampleProvider source = waveProvider.ToSampleProvider();
            Source = source.WaveFormat.Channels == 1 ? new MonoToStereoSampleProvider(source) : source;
        }

        public void Play()
        {
            PlaybackState = PlaybackState.Playing;
            output.Add(this);
        }

        public void Pause()
        {
            if (PlaybackState == PlaybackState.Playing)
                PlaybackState = PlaybackState.Paused;
        }

        public void Stop()
        {
            if (PlaybackState != PlaybackState.Stopped)
                ReachEnd();
        }

        public void Dispose() => PlaybackState = PlaybackState.Stopped;

        internal void ReachEnd()
        {
            PlaybackState = PlaybackState.Stopped;
            PlaybackStopped?.Invoke(this, new StoppedEventArgs());
        }
    }
}
