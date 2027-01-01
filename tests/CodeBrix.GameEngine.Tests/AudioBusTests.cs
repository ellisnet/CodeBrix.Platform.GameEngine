using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using CodeBrix.Audio.Wave;
using CodeBrix.GameEngine.Audio;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests;

/// <summary>
/// The buses of a game's own, mute and fades. The clock of the fades is moved by hand, and what is heard is calculated
/// without a sound device.
/// </summary>
public class AudioBusTests : IDisposable
{
    private const int Rate = 44100;

    private readonly OfflineSoundOutput _output = new();

    public AudioBusTests()
    {
        AudioMixer.Reset();
        AudioMixer.Fades.ManualTickingForTests = true;
    }

    public void Dispose()
    {
        AudioPauseRegistry.ResumeAll();
        AudioMixer.Reset();
        AudioMixer.Fades.ManualTickingForTests = false;
        AudioResourceManager.Instance.Clear();
        AudioSystem.Shutdown();
        GC.SuppressFinalize(this);
    }

    private static AudioBus Voices => AudioMixer.GetBus("test voices");

    private static CachedSound Tone() => new(new Constant(Rate));

    private float Level(int frames = Rate / 5) => _output.Render(frames)[^2..].Max();

    [Fact]
    public void A_bus_is_made_on_first_use_and_stays_the_same()
    {
        //Act
        AudioBus one = AudioMixer.GetBus("test one");
        AudioBus two = AudioMixer.GetBus("test two");

        //Assert
        AudioMixer.GetBus("test one").Should().Be(one);
        two.Should().NotBe(one);
        AudioMixer.GetBusName(one).Should().Be("test one");
        AudioMixer.GetBusVolume(one).Should().Be(1f);
        AudioMixer.IsBusMuted(one).Should().BeFalse();
        List<AudioBus> buses = AudioMixer.Buses.ToList();
        buses.Take(2).Should().Equal(AudioBus.Music, AudioBus.Sfx);
        (buses.IndexOf(one) >= 2 && buses.IndexOf(one) < buses.IndexOf(two)).Should().BeTrue();
    }

    [Theory]
    [InlineData("music", AudioBus.Music)]
    [InlineData("effects", AudioBus.Sfx)]
    [InlineData("master", AudioBus.None)]
    public void The_built_in_buses_have_names_too(string name, AudioBus bus)
    {
        //Act & Assert
        AudioMixer.GetBus(name).Should().Be(bus);
        AudioMixer.GetBusName(bus).Should().Be(name);
    }

    [Fact]
    public void An_own_bus_multiplies_with_the_master_and_with_no_other_slider()
    {
        //Arrange
        AudioMixer.MasterVolume = 0.5f;
        AudioMixer.MusicVolume = 0f;
        AudioMixer.SfxVolume = 0f;
        AudioMixer.SetMusicDuckMultiplier(0f);

        //Act
        AudioMixer.SetBusVolume(Voices, 0.5f);

        //Assert
        AudioMixer.EffectiveVolume(0.8f, Voices).Should().BeApproximately(0.2f, 1e-5f);
        AudioMixer.GetBusVolumeSetting(Voices).Should().Be(0.5f);
    }

    [Fact]
    public void The_volume_of_a_built_in_bus_is_its_property()
    {
        //Act
        AudioMixer.SetBusVolume(AudioBus.Music, 0.3f);
        AudioMixer.SfxVolume = 0.4f;

        //Assert
        AudioMixer.MusicVolume.Should().Be(0.3f);
        AudioMixer.GetBusVolumeSetting(AudioBus.Sfx).Should().Be(0.4f);
    }

    [Theory]
    [InlineData(-1f, 0f)]
    [InlineData(float.NaN, 0f)]
    [InlineData(float.PositiveInfinity, 1f)]
    public void A_volume_that_makes_no_sense_becomes_one_that_does(float set, float expected)
    {
        //Act
        AudioMixer.SetBusVolume(Voices, set);

        //Assert
        AudioMixer.GetBusVolume(Voices).Should().Be(expected);
    }

    [Fact]
    public void A_bus_without_a_volume_of_its_own_says_what_to_use()
    {
        //Arrange
        Action none = () => AudioMixer.SetBusVolume(AudioBus.None, 0.5f);
        Action unknown = () => AudioMixer.SetBusMuted((AudioBus)77, true);

        //Act & Assert
        none.Should().Throw<ArgumentException>().WithMessage("*MasterVolume*");
        unknown.Should().Throw<ArgumentException>().WithMessage("*GetBus*");
        AudioMixer.EffectiveVolume(0.5f, (AudioBus)77).Should().Be(0.5f);
    }

    [Fact]
    public void Mute_silences_a_bus_and_keeps_its_volume()
    {
        //Arrange
        AudioMixer.SetBusVolume(Voices, 0.6f);

        //Act
        AudioMixer.SetBusMuted(Voices, true);
        float silent = AudioMixer.EffectiveVolume(1f, Voices);
        float other = AudioMixer.EffectiveVolume(1f, AudioBus.Sfx);
        float setting = AudioMixer.GetBusVolumeSetting(Voices);
        AudioMixer.SetBusVolume(Voices, 0.7f);
        float stillSilent = AudioMixer.GetBusVolume(Voices);
        AudioMixer.SetBusMuted(Voices, false);

        //Assert
        silent.Should().Be(0f);
        other.Should().Be(1f);
        setting.Should().Be(0.6f);
        stillSilent.Should().Be(0f);
        AudioMixer.EffectiveVolume(1f, Voices).Should().Be(0.7f);
    }

    [Fact]
    public void Mute_of_everything_reaches_every_bus()
    {
        //Arrange
        AudioMixer.MasterVolume = 0.5f;

        //Act
        AudioMixer.MasterMuted = true;
        float[] muted = [.. new[] { AudioBus.None, AudioBus.Music, AudioBus.Sfx, Voices }.Select(bus => AudioMixer.EffectiveVolume(1f, bus))];
        AudioMixer.MasterMuted = false;

        //Assert
        muted.Should().OnlyContain(volume => volume == 0f);
        AudioMixer.MasterVolume.Should().Be(0.5f);
        AudioMixer.EffectiveVolume(1f, Voices).Should().Be(0.5f);
    }

    [Fact]
    public void A_fade_moves_evenly_and_the_setting_is_its_goal_at_once()
    {
        //Act
        AudioMixer.FadeBus(Voices, 0.2f, TimeSpan.FromSeconds(2));
        float setting = AudioMixer.GetBusVolumeSetting(Voices);
        float start = AudioMixer.GetBusVolume(Voices);
        AudioMixer.Fades.Tick(1);
        float half = AudioMixer.GetBusVolume(Voices);
        AudioMixer.Fades.Tick(5);

        //Assert
        setting.Should().Be(0.2f);
        start.Should().Be(1f);
        half.Should().BeApproximately(0.6f, 1e-5f);
        AudioMixer.GetBusVolume(Voices).Should().Be(0.2f);
        AudioMixer.Fades.ActiveFadeCount.Should().Be(0);
    }

    [Fact]
    public void A_new_fade_goes_on_from_where_the_running_one_stands()
    {
        //Arrange
        AudioMixer.FadeBus(AudioBus.Music, 0f, TimeSpan.FromSeconds(2));
        AudioMixer.Fades.Tick(1);

        //Act
        AudioMixer.FadeBus(AudioBus.Music, 1f, TimeSpan.FromSeconds(1));
        float before = AudioMixer.GetBusVolume(AudioBus.Music);
        AudioMixer.Fades.Tick(0.5);

        //Assert
        before.Should().BeApproximately(0.5f, 1e-5f);
        AudioMixer.GetBusVolume(AudioBus.Music).Should().BeApproximately(0.75f, 1e-5f);
        AudioMixer.Fades.ActiveFadeCount.Should().Be(1);
    }

    [Fact]
    public void Setting_a_volume_ends_a_running_fade_also_when_it_is_the_same_goal()
    {
        //Arrange
        AudioMixer.FadeMaster(0.5f, TimeSpan.FromSeconds(2));
        AudioMixer.Fades.Tick(1);

        //Act
        AudioMixer.MasterVolume = 0.5f;
        AudioMixer.Fades.Tick(0.5);

        //Assert
        AudioMixer.EffectiveVolume(1f, AudioBus.None).Should().Be(0.5f);
        AudioMixer.Fades.ActiveFadeCount.Should().Be(0);
    }

    [Fact]
    public void Mute_ends_a_fade_at_its_goal_and_a_fade_of_a_muted_bus_is_done_at_once()
    {
        //Arrange
        AudioMixer.FadeBus(Voices, 0.4f, TimeSpan.FromSeconds(2));
        AudioMixer.Fades.Tick(1);

        //Act
        AudioMixer.SetBusMuted(Voices, true);
        AudioMixer.SetBusMuted(Voices, false);
        float afterMute = AudioMixer.GetBusVolume(Voices);
        AudioMixer.SetBusMuted(Voices, true);
        AudioMixer.FadeBus(Voices, 0.9f, TimeSpan.FromSeconds(2));
        AudioMixer.SetBusMuted(Voices, false);

        //Assert
        afterMute.Should().Be(0.4f);
        AudioMixer.GetBusVolume(Voices).Should().Be(0.9f);
        AudioMixer.Fades.ActiveFadeCount.Should().Be(0);
    }

    [Fact]
    public void A_fade_goes_on_during_the_pause_of_the_engine()
    {
        //Arrange
        AudioMixer.FadeBus(Voices, 0f, TimeSpan.FromSeconds(2));

        //Act
        AudioPauseRegistry.SuspendAll(1);

        //Assert
        AudioMixer.Fades.IsFrozen.Should().BeFalse();
    }

    [Fact]
    public void The_clock_of_the_fades_runs_by_itself()
    {
        //Arrange
        AudioMixer.Fades.ManualTickingForTests = false;

        //Act
        AudioMixer.FadeBus(Voices, 0f, TimeSpan.FromSeconds(0.1));
        bool ended = System.Threading.SpinWait.SpinUntil(() => AudioMixer.GetBusVolume(Voices) == 0f, TimeSpan.FromSeconds(10));

        //Assert
        ended.Should().BeTrue();
    }

    [Fact]
    public void Reset_keeps_the_buses_and_gives_them_their_first_volume()
    {
        //Arrange
        AudioBus bus = Voices;
        AudioMixer.FadeBus(bus, 0.1f, TimeSpan.FromSeconds(1));
        AudioMixer.SetBusMuted(AudioBus.Music, true);
        AudioMixer.MasterMuted = true;

        //Act
        AudioMixer.Reset();
        AudioMixer.Fades.Tick(1);

        //Assert
        Voices.Should().Be(bus);
        AudioMixer.EffectiveVolume(1f, bus).Should().Be(1f);
        AudioMixer.EffectiveVolume(1f, AudioBus.Music).Should().Be(1f);
    }

    [Fact]
    public void A_short_sound_of_the_pool_plays_on_the_bus_it_was_given()
    {
        //Arrange
        using var pool = new SfxVoicePool(2, _output.CreatePlayer);
        pool.TryPlay(Tone());
        float usual = Level();
        pool.StopAll();

        //Act
        pool.TryPlayOnBus(Tone(), Voices);
        AudioMixer.SfxVolume = 0f;
        float apart = Level();
        AudioMixer.SetBusVolume(Voices, 0.5f);
        float half = Level();
        AudioMixer.SetBusMuted(Voices, true);
        float muted = Level();

        //Assert
        usual.Should().BeGreaterThan(0.1f);
        apart.Should().BeApproximately(usual, 1e-4f);
        half.Should().BeApproximately(usual / 2, 1e-4f);
        muted.Should().Be(0f);
    }

    [Fact]
    public void Muting_a_bus_takes_a_playing_sound_down_without_a_step()
    {
        //Arrange - a sound that is the same everywhere, so that every step heard comes from the volume
        using var pool = new SfxVoicePool(1, _output.CreatePlayer);
        pool.TryPlayOnBus(Tone(), Voices);
        float[] before = _output.Render(100);

        //Act
        AudioMixer.SetBusMuted(Voices, true);
        float[] after = _output.Render(1000);

        //Assert
        before[0].Should().BeGreaterThan(0.1f);
        float last = before[^2];
        for (int i = 0; i < after.Length; i += 2)
        {
            Math.Abs(after[i] - last).Should().BeLessThan(0.005f);
            last = after[i];
        }

        last.Should().Be(0f);
    }

    [Fact]
    public void A_voice_forgets_the_bus_of_the_sound_before()
    {
        //Arrange
        using var pool = new SfxVoicePool(1, _output.CreatePlayer);
        pool.TryPlayOnBus(Tone(), Voices);
        AudioMixer.SetBusVolume(Voices, 0f);

        //Act
        pool.TryPlay(Tone());

        //Assert
        Level().Should().BeGreaterThan(0.1f);
    }

    [Fact]
    public void A_loaded_sound_on_an_own_bus_plays_there_through_the_pool_and_on_a_stage()
    {
        //Arrange
        using var pool = new SfxVoicePool(2, _output.CreatePlayer);
        using var stage = new SoundStage(pool, _output.CreatePlayer) { Falloff = SoundFalloff.Everywhere };
        AudioResource sound = LoadShort("hello");
        sound.Bus = Voices;
        AudioMixer.SetBusVolume(Voices, 0f);

        //Act
        bool pooled = pool.TryPlay("hello");
        bool placedShort = stage.TryPlay("hello", Vector3.UnitZ);
        PlacedSound placed = stage.Start("hello", Vector3.UnitZ);
        AudioResource? clone = AudioResourceManager.Instance.Clone("hello");

        //Assert
        pooled.Should().BeTrue();
        placedShort.Should().BeTrue();
        placed.Bus.Should().Be(Voices);
        clone!.Bus.Should().Be(Voices);
        Level().Should().Be(0f);
    }

    [Fact]
    public void A_loaded_sound_on_a_built_in_bus_stays_on_the_bus_of_the_pool()
    {
        //Arrange
        using var pool = new SfxVoicePool(2, _output.CreatePlayer);
        AudioResource sound = LoadShort("tune");
        sound.Bus = AudioBus.Music;
        AudioMixer.MusicVolume = 0f;

        //Act
        pool.TryPlay("tune");

        //Assert
        Level().Should().BeGreaterThan(0.1f);
        AudioResourceManager.Instance.Clone("tune")!.Bus.Should().Be(AudioBus.Sfx);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_mute_while_sounds_with_a_place_play_makes_no_click(bool isSpatial)
    {
        //Arrange
        using var pool = new SfxVoicePool(2, _output.CreatePlayer);
        using var stage = new SoundStage(pool, _output.CreatePlayer) { Falloff = SoundFalloff.Everywhere, Use3DSound = isSpatial };
        PlacedSound sound = stage.Start(Tone(), Vector3.UnitZ);
        sound.Bus = Voices;
        stage.Update();
        float usual = Level();

        //Act
        AudioMixer.SetBusMuted(Voices, true);
        float[] heard = _output.Render(Rate / 2);

        //Assert
        float largestStep = 0f;
        for (int i = 2; i < heard.Length; i++)
            largestStep = MathF.Max(largestStep, MathF.Abs(heard[i] - heard[i - 2]));
        usual.Should().BeGreaterThan(0.1f);
        largestStep.Should().BeLessThan(usual / 20);
        MathF.Abs(heard[^1]).Should().BeLessThan(0.001f);
    }

    [Fact]
    public void Mute_of_everything_silences_3d_sound_too()
    {
        //Arrange
        using var pool = new SfxVoicePool(2, _output.CreatePlayer);
        using var stage = new SoundStage(pool, _output.CreatePlayer) { Falloff = SoundFalloff.Everywhere, Use3DSound = true };
        stage.Start(Tone(), Vector3.UnitZ);

        //Act
        float before = Level();
        AudioMixer.MasterMuted = true;
        Level();
        float muted = Level();

        //Assert
        before.Should().BeGreaterThan(0.1f);
        muted.Should().Be(0f);
    }

    [Fact]
    public void A_short_sound_on_a_stage_plays_on_the_bus_it_was_given()
    {
        //Arrange
        using var pool = new SfxVoicePool(4, _output.CreatePlayer);
        using var stage = new SoundStage(pool, _output.CreatePlayer) { Falloff = SoundFalloff.Everywhere };
        AudioMixer.SetBusVolume(Voices, 0f);

        //Act
        bool plays = stage.TryPlayOnBus(Tone(), Voices, Vector3.UnitZ);
        float onBus = Level();
        stage.TryPlay(Tone(), Vector3.UnitZ);

        //Assert
        plays.Should().BeTrue();
        onBus.Should().Be(0f);
        Level().Should().BeGreaterThan(0.1f);
    }

    [Fact]
    public void Music_can_leave_the_music_bus()
    {
        //Arrange
        AudioResource loop = AudioResourceManager.Instance.LoadFromPcm("wind", Pcm(0.5), Rate, 16);
        var track = new FileMusicTrack("wind", loop);
        var first = track.Bus;

        //Act
        track.Bus = Voices;

        //Assert
        first.Should().Be(AudioBus.Music);
        loop.Bus.Should().Be(Voices);
    }

    [Fact]
    public void A_stream_follows_its_bus_from_the_first_sample()
    {
        //Arrange
        using var stream = new StreamingAudioSource(new Constant(Rate));
        AudioMixer.SetBusVolume(Voices, 0.25f);

        //Act
        stream.Bus = Voices;
        float gain = stream.AppliedGain;
        AudioMixer.FadeBus(Voices, 0.75f, TimeSpan.FromSeconds(1));
        AudioMixer.Fades.Tick(0.5);

        //Assert
        gain.Should().Be(0.25f);
        stream.AppliedGain.Should().BeApproximately(0.5f, 1e-5f);
    }

    [Fact]
    public void A_saved_state_keeps_the_buses_and_finds_an_own_one_by_its_name()
    {
        //Arrange
        string folder = Path.Combine(Path.GetTempPath(), $"ge_audiobus_{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            string wave = Path.Combine(folder, "hello.wav");
            using (var writer = new WaveFileWriter(wave, new WaveFormat(Rate, 16, 1)))
                writer.Write(Pcm(0.1), 0, 1000);
            AudioResourceManager.Instance.LoadFromFile("hello", wave).Bus = Voices;
            AudioResourceManager.Instance.LoadFromFile("theme", wave).Bus = AudioBus.Music;
            string save = Path.Combine(folder, "save.json");
            Engine.Instance.State.SaveToFile(save);

            // In the next run the game may ask for its buses in another order.
            string text = File.ReadAllText(save);
            string changed = Regex.Replace(text, $@":\s*{(int)Voices}\b", ": 1999");
            File.WriteAllText(save, changed);

            //Act
            EngineState.LoadFromFile(save);

            //Assert
            changed.Should().NotBe(text);
            AudioResourceManager.Instance.Get("hello")!.Bus.Should().Be(Voices);
            AudioResourceManager.Instance.Get("theme")!.Bus.Should().Be(AudioBus.Music);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // From a file, so that it is preloaded, as the pool wants it.
    private static AudioResource LoadShort(string key)
    {
        using var file = new MemoryStream();
        using (var writer = new WaveFileWriter(file, new WaveFormat(Rate, 16, 1)))
            writer.Write(Pcm(0.5), 0, Rate);
        return AudioResourceManager.Instance.LoadFromStream(key, new MemoryStream(file.ToArray()), ".wav");
    }

    private static byte[] Pcm(double seconds)
    {
        var samples = new byte[(int)(seconds * Rate) * 2];
        for (int i = 1; i < samples.Length; i += 2)
            samples[i] = 0x40; // half of the full level
        return samples;
    }

    private sealed class Constant(int samples) : ISampleProvider
    {
        private int _left = samples;

        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(Rate, 1);

        public int Read(Span<float> buffer)
        {
            int count = Math.Min(_left, buffer.Length);
            buffer[..count].Fill(0.5f);
            _left -= count;
            return count;
        }
    }
}
