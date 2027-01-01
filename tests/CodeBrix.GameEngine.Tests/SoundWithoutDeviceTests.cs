using System;
using System.IO;
using System.Numerics;
using System.Threading;
using CodeBrix.Audio.Engine.Backends.MiniAudio;
using CodeBrix.Audio.Wave;
using CodeBrix.GameEngine.Audio;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests;

/// <summary>
/// A computer without a sound device: every way to play a sound goes on in silence. Nothing throws, and sounds and music
/// still come to their end. The missing device is simulated, so nothing is heard during these tests.
/// </summary>
public class SoundWithoutDeviceTests : IDisposable
{
    private const int Rate = 44100;

    public SoundWithoutDeviceTests()
    {
        AudioResourceManager.Instance.Clear();
        AudioMixer.Reset();
        AudioSystem.Shutdown();
        SharedAudioOutput.UseEngineFactory(static () => throw new InvalidOperationException("There is no sound device."));
    }

    public void Dispose()
    {
        AudioResourceManager.Instance.Clear();
        AudioSystem.Shutdown();
        SharedAudioOutput.UseEngineFactory(static () => new MiniAudioEngine());
        GC.SuppressFinalize(this);
    }

    private static byte[] Pcm(double seconds) => new byte[(int)(seconds * Rate) * 2];

    private static bool Within(double seconds, Func<bool> reached) =>
        SpinWait.SpinUntil(reached, TimeSpan.FromSeconds(seconds));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_sound_plays_in_silence_and_comes_to_its_end(bool isPinned)
    {
        //Arrange
        if (isPinned)
            AudioSystem.Initialize(48000);
        AudioResource sound = AudioResourceManager.Instance.LoadFromPcm("short", Pcm(0.3), Rate, 16);

        //Act
        sound.Play();
        bool played = sound.IsPlaying;
        bool ended = Within(5, () => !sound.IsPlaying);

        //Assert
        played.Should().BeTrue();
        ended.Should().BeTrue();
        SoundOutput.IsSilent.Should().BeTrue();
    }

    [Fact]
    public void A_sound_can_be_paused_resumed_and_played_again()
    {
        //Arrange
        AudioResource sound = AudioResourceManager.Instance.LoadFromPcm("long", Pcm(5), Rate, 16);

        //Act
        sound.Play();
        sound.Pause();
        bool paused = sound.IsPaused;
        sound.Resume();
        bool resumed = sound.IsPlaying;
        sound.Stop();
        sound.Play();

        //Assert
        paused.Should().BeTrue();
        resumed.Should().BeTrue();
        sound.IsPlaying.Should().BeTrue();
    }

    [Fact]
    public void The_voices_for_short_sounds_become_free_again()
    {
        //Arrange
        using var pool = new SfxVoicePool(1);
        var sound = new CachedSound(new Silence(0.3));

        //Act
        bool first = pool.TryPlay(sound);
        bool again = Within(5, () => pool.TryPlay(sound));

        //Assert
        first.Should().BeTrue();
        again.Should().BeTrue();
    }

    [Fact]
    public void A_channel_plays_its_clip()
    {
        //Arrange
        AudioSystem.Initialize();
        AudioResourceManager.Instance.LoadFromPcm("clip", Pcm(5), Rate, 16);
        using var channel = new SoundChannel();
        channel.SetClip("clip");

        //Act
        channel.Play();

        //Assert
        channel.State.Should().Be(PlaybackState.Playing);
    }

    [Fact]
    public void A_stream_is_still_asked_for_its_samples()
    {
        //Arrange
        AudioSystem.Initialize();
        int calls = 0;
        using var stream = new StreamingAudioSource(buffer =>
        {
            buffer.Clear();
            Interlocked.Increment(ref calls);
        });

        //Act
        stream.Start();
        bool asked = Within(5, () => Volatile.Read(ref calls) > 3);

        //Assert
        stream.IsPlaying.Should().BeTrue();
        asked.Should().BeTrue();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Sounds_with_a_place_play_on_without_an_error(bool isSpatial)
    {
        //Arrange
        using var pool = new SfxVoicePool(2);
        using var stage = new SoundStage(pool) { Falloff = SoundFalloff.Everywhere, Use3DSound = isSpatial };
        var sound = new CachedSound(new Silence(5));

        //Act
        PlacedSound loop = stage.Start(sound, Vector3.UnitX);
        bool shot = stage.TryPlay(sound, Vector3.UnitZ);
        stage.Update();
        stage.Update();

        //Assert
        loop.IsPlaying.Should().BeTrue();
        loop.IsHeard.Should().BeTrue();
        shot.Should().BeTrue();
    }

    [Fact]
    public void Midi_music_loads_and_keeps_its_time()
    {
        //Arrange
        string folder = Path.Combine(Path.GetTempPath(), "codebrix-gameengine-silent-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            WriteTone(Path.Combine(folder, "tone.wav"));
            File.WriteAllText(Path.Combine(folder, "tone.sfz"), "<region> sample=tone.wav lokey=0 hikey=127 pitch_keycenter=60");
            WriteMidi(Path.Combine(folder, "song.mid"));
            using var track = new MidiMusicTrack("song", Path.Combine(folder, "tone.sfz"), Path.Combine(folder, "song.mid"));

            //Act
            track.StartCore(fromStart: true);
            bool moved = Within(5, () => track.Position > TimeSpan.FromSeconds(0.2));

            //Assert
            track.IsPlaying.Should().BeTrue();
            moved.Should().BeTrue();
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void After_a_shutdown_the_sound_device_is_looked_for_again()
    {
        //Arrange
        AudioResourceManager.Instance.LoadFromPcm("short", Pcm(0.3), Rate, 16).Play();
        bool before = SoundOutput.IsSilent;
        AudioResourceManager.Instance.Clear();

        //Act
        AudioSystem.Shutdown();

        //Assert
        before.Should().BeTrue();
        SoundOutput.IsSilent.Should().BeFalse();
        SharedAudioOutput.IsRunning.Should().BeFalse();
    }

    [Fact]
    public void A_sound_device_that_is_missing_again_is_no_error_either()
    {
        //Arrange
        AudioResourceManager.Instance.LoadFromPcm("first", Pcm(0.3), Rate, 16).Play();
        AudioResourceManager.Instance.Clear();
        SharedAudioOutput.Shutdown();
        SharedAudioOutput.UseEngineFactory(static () => throw new InvalidOperationException("There is no sound device."));
        AudioResource sound = AudioResourceManager.Instance.LoadFromPcm("second", Pcm(5), Rate, 16);

        //Act
        sound.Play();

        //Assert
        sound.IsPlaying.Should().BeTrue();
    }

    [Fact]
    public void A_player_without_a_source_still_says_what_is_wrong()
    {
        //Arrange
        using var player = new WaveOutEvent();

        //Act
        Action start = () => SoundOutput.Start(player);

        //Assert
        start.Should().Throw<InvalidOperationException>().WithMessage("*Init*");
    }

    private static void WriteTone(string path)
    {
        using var writer = new WaveFileWriter(path, new WaveFormat(Rate, 16, 1));
        byte[] samples = Pcm(0.5);
        writer.Write(samples, 0, samples.Length);
    }

    private static void WriteMidi(string path)
    {
        // One track: a note of four beats at the usual 120 beats a minute, so two seconds.
        byte[] track = [0x00, 0x90, 60, 100, 0x8F, 0x00, 0x80, 60, 0, 0x00, 0xFF, 0x2F, 0x00];
        File.WriteAllBytes(path,
        [
            .. "MThd"u8, 0, 0, 0, 6, 0, 0, 0, 1, 0x01, 0xE0,
            .. "MTrk"u8, 0, 0, 0, (byte)track.Length, .. track,
        ]);
    }

    private sealed class Silence(double seconds) : ISampleProvider
    {
        private int _left = (int)(seconds * Rate);

        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(Rate, 1);

        public int Read(Span<float> buffer)
        {
            int count = Math.Min(_left, buffer.Length);
            buffer[..count].Clear();
            _left -= count;
            return count;
        }
    }
}
