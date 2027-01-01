using System;
using System.Threading;
using CodeBrix.Audio.Engine.Backends.MiniAudio;
using CodeBrix.Audio.Engine.Backends.MiniAudio.Enums;
using CodeBrix.Audio.Wave;
using Microsoft.Extensions.Logging;

namespace CodeBrix.GameEngine.Audio; //CodeBrix (not from Gondwana)

/// <summary>
/// Starts the players of the engine, also on a computer without a sound device. There the shared output of CodeBrix.Audio
/// changes to one that is silent but runs at the normal speed. So nothing is heard and nothing throws, and music and sounds
/// still go on, come to their end and say so, as on every other computer.
/// </summary>
internal static class SoundOutput
{
    private const int DefaultRate = 44100;
    private static readonly Lock _gate = new();
    private static bool _isSilent;

    /// <summary>Whether the silent output is used, because no sound device could be opened.</summary>
    internal static bool IsSilent => Volatile.Read(ref _isSilent);

    /// <summary>Plays or resumes the player.</summary>
    internal static void Start(IWavePlayer player)
    {
        try
        {
            player.Play();
        }
        catch (Exception) when (!SharedAudioOutput.IsRunning)
        {
            // Either there is no sound device, or the player itself cannot play; then it says so once more.
            Open(player.OutputWaveFormat?.SampleRate ?? DefaultRate);
            player.Play();
        }
    }

    /// <summary>Opens the sound device if it is not open yet; without one, the silent output.</summary>
    /// <param name="sampleRate">The sample rate to open it with, if no other is set.</param>
    internal static void Open(int sampleRate)
    {
        lock (_gate)
        {
            if (SharedAudioOutput.IsRunning)
                return;

            try
            {
                PlayNothing(sampleRate);
            }
            catch (Exception ex) when (!SharedAudioOutput.IsRunning)
            {
                Engine.Logger.LogWarning("No sound device could be opened, so the game goes on without sound: {Reason}", ex.Message);
                SharedAudioOutput.UseEngineFactory(static () => new MiniAudioEngine([MiniAudioBackend.Null]));
                Volatile.Write(ref _isSilent, true);
                PlayNothing(sampleRate);
            }
        }
    }

    /// <summary>After the shared output was shut down: the next sound looks for a sound device again.</summary>
    internal static void Reset()
    {
        lock (_gate)
        {
            // On Android the application chooses the way to the sound device, and only it can choose it again.
            if (!_isSilent || OperatingSystem.IsAndroid())
                return;

            SharedAudioOutput.UseEngineFactory(static () => new MiniAudioEngine());
            Volatile.Write(ref _isSilent, false);
        }
    }

    // The shared output opens with the first player. One without any sound shows whether that works.
    private static void PlayNothing(int sampleRate)
    {
        int rate = SharedAudioOutput.SampleRate;
        using var player = new WaveOutEvent();
        player.Init(new Nothing(WaveFormat.CreateIeeeFloatWaveFormat(rate > 0 ? rate : sampleRate, 2)));
        player.Play();
    }

    private sealed class Nothing(WaveFormat format) : ISampleProvider
    {
        public WaveFormat WaveFormat => format;

        public int Read(Span<float> buffer) => 0;
    }
}
