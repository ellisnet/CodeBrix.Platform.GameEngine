using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.Audio.Wave;
using CodeBrix.Audio.Wave.SampleProviders;
using CodeBrix.GameEngine.Audio;
using CodeBrix.GameEngine.Files;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests;

/// <summary>
/// Sounds with a place: volume by distance, side by direction, loops that follow, the limit of voices, and the smooth
/// change of what goes to the loudspeakers.
/// </summary>
public class SoundStageTests : IDisposable
{
    private readonly SfxVoicePool _pool = new(4);
    private readonly SoundStage _stage;

    public SoundStageTests()
    {
        AudioMixer.Reset();
        _stage = new SoundStage(_pool) { PanSoftDistance = 0f };
    }

    public void Dispose()
    {
        _stage.Dispose();
        _pool.Dispose();
        AudioMixer.Reset();
        AudioResourceManager.Instance.Clear();
        AudioSystem.Shutdown();
        GC.SuppressFinalize(this);
    }

    private static CachedSound Sound(int samples = 44100, int channels = 1) => new(new Constant(samples, channels));

    [Theory]
    [InlineData(0f, 1f)]
    [InlineData(10f, 1f)]
    [InlineData(20f, 0.5f)]
    [InlineData(30f, 0f)]
    [InlineData(99f, 0f)]
    public void Linear_falls_evenly_from_near_to_far(float distance, float expected) =>
        SoundFalloff.Linear(10f, 30f).VolumeAt(distance).Should().BeApproximately(expected, 1e-5f);

    [Fact]
    public void Inverse_falls_as_in_nature_and_reaches_nothing_at_a_far_distance()
    {
        //Arrange
        var open = SoundFalloff.Inverse(0.5f, near: 2f);
        var ended = SoundFalloff.Inverse(0.5f, near: 2f, far: 20f);

        //Act
        float half = open.VolumeAt(4f);

        //Assert
        half.Should().BeApproximately(0.5f, 1e-5f);
        open.VolumeAt(1e9f).Should().BeInRange(0f, 1e-6f);
        ended.VolumeAt(2f).Should().Be(1f);
        ended.VolumeAt(19.99f).Should().BeInRange(0f, 0.001f);
        ended.VolumeAt(20f).Should().Be(0f);
    }

    [Fact]
    public void The_smallest_volume_is_always_left_also_for_a_distance_that_is_not_a_number()
    {
        //Arrange
        var falloff = SoundFalloff.Linear(0f, 60f, smallestVolume: 0.3f);

        //Act & Assert
        falloff.VolumeAt(59f).Should().Be(0.3f);
        falloff.VolumeAt(float.PositiveInfinity).Should().Be(0.3f);
        falloff.VolumeAt(float.NaN).Should().Be(0.3f);
        SoundFalloff.Everywhere.VolumeAt(float.NaN).Should().Be(1f);
    }

    [Fact]
    public void A_falloff_refuses_what_makes_no_sense()
    {
        Action[] bad =
        [
            () => SoundFalloff.Linear(5f, 5f),
            () => SoundFalloff.Linear(float.NaN, 5f),
            () => SoundFalloff.Linear(0f, float.PositiveInfinity),
            () => SoundFalloff.Linear(0f, 5f, rolloff: 0f),
            () => SoundFalloff.Inverse(float.NaN),
            () => SoundFalloff.Inverse(1f, smallestVolume: 1.5f),
        ];

        foreach (var make in bad)
            make.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void A_sound_on_the_right_is_heard_on_the_right_and_follows_the_facing()
    {
        //Arrange
        var place = new Vector3(10f, 0f, 0f);

        //Act
        float ahead = _stage.Hear(place).Pan;
        _stage.Listener.Forward = Vector3.UnitX;
        float facingIt = _stage.Hear(place).Pan;
        _stage.Listener.Forward = Vector3.UnitZ;
        float turned = _stage.Hear(place).Pan;

        //Assert
        ahead.Should().BeApproximately(0.85f, 1e-5f);
        facingIt.Should().BeApproximately(0f, 1e-5f);
        turned.Should().BeApproximately(-0.85f, 1e-5f);
    }

    [Fact]
    public void A_flat_game_has_right_on_the_right_of_the_screen()
    {
        //Arrange
        _stage.Listener.MoveTo(new Vector2(100f, 100f));
        _stage.Falloff = SoundFalloff.Linear(0f, 200f);

        //Act
        HeardSound right = _stage.Hear(SoundStage.OnGround(new Vector2(200f, 100f)));
        HeardSound below = _stage.Hear(SoundStage.OnGround(new Vector2(100f, 150f)));

        //Assert
        right.Pan.Should().BeApproximately(0.85f, 1e-5f);
        right.Volume.Should().BeApproximately(0.5f, 1e-5f);
        below.Pan.Should().BeApproximately(0f, 1e-5f);
        below.Distance.Should().Be(50f);
    }

    [Fact]
    public void A_near_sound_moves_to_the_middle()
    {
        //Arrange
        _stage.PanSoftDistance = 4f;

        //Act & Assert
        _stage.Hear(new Vector3(4f, 0f, 0f)).Pan.Should().BeApproximately(0.85f, 1e-5f);
        _stage.Hear(new Vector3(1f, 0f, 0f)).Pan.Should().BeApproximately(0.85f / 4f, 1e-5f);
        _stage.Hear(Vector3.Zero).Pan.Should().Be(0f);
    }

    [Fact]
    public void Numbers_that_are_none_never_reach_the_sound()
    {
        //Arrange
        _stage.Listener.Position = new Vector3(1f, 2f, 3f);

        //Act
        _stage.Listener.Position = new Vector3(float.NaN, 0f, 0f);
        _stage.Listener.Forward = new Vector3(0f, float.PositiveInfinity, 0f);
        _stage.Listener.Forward = Vector3.UnitY; // straight up
        HeardSound nowhere = _stage.Hear(new Vector3(float.NaN, 0f, 0f));
        bool played = _stage.TryPlay(Sound(), new Vector3(0f, 0f, float.NaN));

        //Assert
        _stage.Listener.Position.Should().Be(new Vector3(1f, 2f, 3f));
        _stage.Listener.Right.Should().Be(Vector3.UnitX);
        nowhere.Volume.Should().Be(0f);
        nowhere.Pan.Should().Be(0f);
        played.Should().BeFalse();
    }

    [Fact]
    public void A_short_sound_takes_a_voice_of_the_pool_only_when_it_is_heard()
    {
        //Arrange
        var sound = Sound();
        _stage.Falloff = SoundFalloff.Linear(0f, 10f);

        //Act
        bool far = _stage.TryPlay(sound, new Vector3(20f, 0f, 0f));
        int afterFar = _pool.ActiveVoiceCount;
        bool near = _stage.TryPlay(sound, new Vector3(5f, 0f, 0f));

        //Assert
        far.Should().BeFalse();
        afterFar.Should().Be(0);
        near.Should().BeTrue();
        _pool.ActiveVoiceCount.Should().Be(1);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(17f)]
    [InlineData(45f)]
    [InlineData(80f)]
    public void The_voices_and_the_fire_of_Campfire_can_be_said_with_a_stage(float distance)
    {
        //Arrange - what the sample computes by itself.
        float voice = MathF.Max(0.3f, 1f - (distance / 60f));
        float fire = 1f / (1f + (distance * 0.13f));
        var place = new Vector3(distance * 0.6f, 0f, distance * 0.8f);

        //Act
        HeardSound heard = _stage.Hear(place, SoundFalloff.Linear(0f, 60f, smallestVolume: 0.3f));
        HeardSound heardFire = _stage.Hear(place, SoundFalloff.Inverse(0.13f));

        //Assert
        heard.Volume.Should().BeApproximately(voice, 1e-5f);
        heard.Pan.Should().BeApproximately(distance > 0f ? 0.6f * 0.85f : 0f, 1e-5f);
        heardFire.Volume.Should().BeApproximately(fire, 1e-5f);
    }

    [Fact]
    public void A_loop_follows_its_place_and_the_listener()
    {
        //Arrange
        PlacedSound fire = _stage.Start(Sound(), new Vector3(10f, 0f, 0f), 0.8f, falloff: SoundFalloff.Linear(0f, 20f));
        HeardSound start = fire.Heard;

        //Act
        fire.Place = new Vector3(-5f, 0f, 0f);
        _stage.Update();
        HeardSound moved = fire.Heard;
        _stage.Listener.Position = new Vector3(-10f, 0f, 0f);
        _stage.Update();
        HeardSound walked = fire.Heard;

        //Assert
        start.Volume.Should().BeApproximately(0.5f, 1e-5f);
        start.Pan.Should().BeGreaterThan(0.8f);
        moved.Volume.Should().BeApproximately(0.75f, 1e-5f);
        moved.Pan.Should().BeLessThan(-0.8f);
        walked.Pan.Should().BeGreaterThan(0.8f);
        fire.IsHeard.Should().BeTrue();
    }

    [Fact]
    public void A_loop_out_of_reach_waits_without_a_voice_and_comes_back()
    {
        //Arrange
        PlacedSound fire = _stage.Start(Sound(), new Vector3(100f, 0f, 0f), falloff: SoundFalloff.Linear(0f, 20f));
        bool atStart = fire.IsHeard;

        //Act
        fire.Place = Vector3.Zero;
        _stage.Update();
        bool near = fire.IsHeard;
        fire.Place = new Vector3(100f, 0f, 0f);
        _stage.Update();

        //Assert
        atStart.Should().BeFalse();
        near.Should().BeTrue();
        fire.IsHeard.Should().BeFalse();
        fire.IsPlaying.Should().BeTrue();
    }

    [Fact]
    public void With_too_few_voices_the_important_and_then_the_loud_sounds_are_heard()
    {
        //Arrange
        _stage.MaximumVoices = 2;
        _stage.Falloff = SoundFalloff.Linear(0f, 100f);
        var sound = Sound();

        //Act
        PlacedSound quiet = _stage.Start(sound, new Vector3(60f, 0f, 0f));
        PlacedSound loud = _stage.Start(sound, new Vector3(10f, 0f, 0f));
        PlacedSound important = _stage.Start(sound, new Vector3(80f, 0f, 0f));
        important.Priority = 1;
        _stage.Update();

        //Assert
        important.IsHeard.Should().BeTrue();
        loud.IsHeard.Should().BeTrue();
        quiet.IsHeard.Should().BeFalse();
    }

    [Fact]
    public void A_voice_does_not_change_for_a_sound_that_is_hardly_louder()
    {
        //Arrange
        _stage.MaximumVoices = 1;
        _stage.Falloff = SoundFalloff.Linear(0f, 100f);
        PlacedSound first = _stage.Start(Sound(), new Vector3(50f, 0f, 0f));
        PlacedSound second = _stage.Start(Sound(), new Vector3(48f, 0f, 0f));

        //Act
        _stage.Update();
        bool keeps = first.IsHeard && !second.IsHeard;
        second.Place = new Vector3(20f, 0f, 0f);
        _stage.Update();

        //Assert
        keeps.Should().BeTrue();
        second.IsHeard.Should().BeTrue();
        first.IsHeard.Should().BeFalse();
    }

    [Fact]
    public void Stop_ends_a_sound_for_good_and_Dispose_ends_all()
    {
        //Arrange
        PlacedSound one = _stage.Start(Sound(), Vector3.Zero);
        PlacedSound two = _stage.Start(Sound(), Vector3.Zero);

        //Act
        one.Stop();
        one.Stop();
        int left = _stage.Sounds.Count;
        _stage.Dispose();
        _stage.Update();

        //Assert
        one.IsPlaying.Should().BeFalse();
        left.Should().Be(1);
        two.IsPlaying.Should().BeFalse();
        var start = () => _stage.Start(Sound(), Vector3.Zero);
        start.Should().Throw<ObjectDisposedException>();
    }

    [Fact]
    public void A_sound_that_is_not_loaded_is_reported()
    {
        var start = () => _stage.Start("not-there", Vector3.Zero);

        start.Should().Throw<System.Collections.Generic.KeyNotFoundException>();
        _stage.TryPlay("not-there", Vector3.Zero).Should().BeFalse();
    }

    [Fact]
    public void A_sound_from_the_game_files_plays_at_a_place_also_when_it_is_read_while_it_plays()
    {
        //Arrange
        string folder = Path.Combine(Path.GetTempPath(), "codebrix-soundstage-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        IGameFileSource before = GameFiles.Source;
        double preload = AudioResourceManager.Instance.PreloadShortSoundEffectMaxSeconds;
        try
        {
            using (var writer = new WaveFileWriter(Path.Combine(folder, "hum.wav"), new WaveFormat(44100, 16, 1)))
                writer.Write(new byte[8820], 0, 8820);
            GameFiles.Source = new FolderGameFileSource(folder);
            AudioResourceManager.Instance.PreloadShortSoundEffectMaxSeconds = 0;

            //Act
            AudioResource hum = AudioResourceManager.Instance.LoadFromGameFile("hum", "hum.wav");
            PlacedSound placed = _stage.Start("hum", new Vector2(3f, 0f));

            //Assert
            hum.IsPreloaded.Should().BeFalse();
            placed.IsHeard.Should().BeTrue();
        }
        finally
        {
            GameFiles.Source = before;
            AudioResourceManager.Instance.PreloadShortSoundEffectMaxSeconds = preload;
            _stage.StopAll();
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void The_pause_of_the_engine_stops_a_loop_and_the_update_during_it_does_not_wake_it()
    {
        //Arrange
        PlacedSound fire = _stage.Start(Sound(), Vector3.Zero);
        IEnginePausableAudio voice = fire.Voice!;
        bool before = voice.IsPlayingForEnginePause;

        //Act
        AudioPauseRegistry.SuspendAll(1.0);
        _stage.Update();
        bool during = voice.IsPlayingForEnginePause;
        AudioPauseRegistry.ResumeAll();
        bool after = voice.IsPlayingForEnginePause;

        //Assert
        before.Should().BeTrue();
        voice.KnownDurationForEnginePause.Should().BeNull();
        during.Should().BeFalse();
        after.Should().BeTrue();
    }

    [Fact]
    public void A_slider_of_the_mixer_reaches_a_sound_without_an_update_but_wakes_none_that_ends()
    {
        //Arrange
        PlacedSound fire = _stage.Start(Sound(), new Vector3(10f, 0f, 0f), 0.8f, falloff: SoundFalloff.Linear(0f, 20f));
        PlacedVoice voice = fire.Voice!;
        float before = voice.TargetVolume;

        //Act
        AudioMixer.MasterVolume = 0.5f;
        AudioMixer.SfxVolume = 0.5f;
        float half = voice.TargetVolume;
        fire.Stop();
        AudioMixer.MasterVolume = 1f;

        //Assert
        before.Should().BeApproximately(0.4f, 1e-4f);
        half.Should().BeApproximately(0.1f, 1e-4f);
        voice.TargetVolume.Should().Be(0f);
    }

    [Fact]
    public void Attached_to_the_engine_it_updates_by_itself()
    {
        //Arrange
        PlacedSound fire = _stage.Start(Sound(), new Vector3(10f, 0f, 0f));
        _stage.Attach(Engine.Instance);
        var twice = () => _stage.Attach(Engine.Instance);
        twice.Should().Throw<InvalidOperationException>();
        Engine.Instance.StartTimerDriven(new SynchronizationContext());

        try
        {
            //Act
            fire.Place = new Vector3(-10f, 0f, 0f);
            bool followed = SpinWait.SpinUntil(
                () =>
                {
                    Engine.Instance.Tick();
                    return fire.Heard.Pan < 0f;
                },
                TimeSpan.FromSeconds(5));

            //Assert
            followed.Should().BeTrue();
        }
        finally
        {
            Engine.Instance.StopAndWait();
            _stage.Detach();
            _stage.Detach();
        }
    }

    [Fact]
    public void A_loop_has_no_gap_where_it_starts_over()
    {
        //Arrange
        var sound = new CachedSound(new Ramp(10));
        var reader = new LoopingSampleProvider(sound, loops: true);
        var buffer = new float[25];

        //Act
        int read = reader.Read(buffer);

        //Assert
        read.Should().Be(25);
        buffer.Should().Equal(Enumerable.Range(0, 25).Select(i => (float)(i % 10)));
    }

    [Fact]
    public void A_sound_that_does_not_loop_ends_and_an_empty_one_does_not_hang()
    {
        //Arrange
        var once = new LoopingSampleProvider(new CachedSound(new Ramp(10)), loops: false);
        var empty = new LoopingSampleProvider(new CachedSound(new Ramp(0)), loops: true);

        //Act & Assert
        once.Read(new float[25]).Should().Be(10);
        once.Read(new float[25]).Should().Be(0);
        empty.Read(new float[25]).Should().Be(0);
    }

    [Fact]
    public async Task A_sound_can_be_disposed_while_the_output_reads_it()
    {
        //Arrange - the output reads on its own thread, and must never meet a closed stream.
        for (int round = 0; round < 50; round++)
        {
            var file = new MemoryStream();
            using (var writer = new WaveFileWriter(file, new WaveFormat(44100, 16, 1)))
                writer.Write(new byte[200], 0, 200);
            var reader = new LoopingSampleProvider(new WaveFileReader(new MemoryStream(file.ToArray())), loops: true);
            using var started = new ManualResetEventSlim();

            //Act
            Task reading = Task.Run(() =>
            {
                var buffer = new float[64];
                started.Set();
                while (reader.Read(buffer) > 0)
                {
                }
            }, TestContext.Current.CancellationToken);
            started.Wait(TestContext.Current.CancellationToken);
            reader.Dispose();

            //Assert
            await reading.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        }
    }

    [Theory]
    [InlineData(1, 0f)]
    [InlineData(1, -0.85f)]
    [InlineData(2, 0.4f)]
    public void Volume_and_pan_sound_like_those_of_every_other_sound(int channels, float pan)
    {
        //Arrange - the stages AudioResource and SfxVoicePool use.
        var sound = Sound(1000, channels);
        ISampleProvider usual;
        if (channels == 1)
        {
            usual = new PanningSampleProvider(new CachedSoundSampleProvider(sound)) { Pan = pan };
        }
        else
        {
            var stereo = new StereoPanSampleProvider(new CachedSoundSampleProvider(sound));
            AudioResource.ApplyStereoPan(stereo, pan);
            usual = stereo;
        }

        var expected = new float[20];
        usual.Read(expected);
        var placed = new GlidingSampleProvider(new LoopingSampleProvider(sound, true), 0.05);

        //Act
        placed.GlideTo(0.5f, pan);
        placed.Snap();
        var actual = new float[20];
        placed.Read(actual);

        //Assert
        for (int i = 0; i < expected.Length; i++)
            actual[i].Should().BeApproximately(expected[i] * 0.5f, 1e-4f);
    }

    [Fact]
    public void A_change_of_volume_has_no_step_and_arrives()
    {
        //Arrange
        var placed = new GlidingSampleProvider(new LoopingSampleProvider(Sound(), true), 0.05);
        placed.GlideTo(1f, 0f);
        placed.Snap();
        placed.Read(new float[200]);

        //Act
        placed.GlideTo(0f, 0f);
        var buffer = new float[44100 * 2];
        placed.Read(buffer);

        //Assert
        float largestStep = 0f;
        for (int i = 2; i < buffer.Length; i += 2)
            largestStep = MathF.Max(largestStep, MathF.Abs(buffer[i] - buffer[i - 2]));
        buffer[0].Should().BeGreaterThan(0.7f);
        largestStep.Should().BeLessThan(0.001f);
        buffer[^1].Should().BeLessThan(0.0005f);
        placed.IsSilent.Should().BeTrue();
    }

    [Fact]
    public void An_ended_sound_fades_within_a_moment_and_then_gives_nothing()
    {
        //Arrange
        var placed = new GlidingSampleProvider(new LoopingSampleProvider(Sound(), true), 0.05);
        placed.GlideTo(1f, 0.5f);
        placed.Snap();

        //Act
        placed.End();
        int fading = placed.Read(new float[44100 / 5]);
        int after = placed.Read(new float[100]);

        //Assert
        fading.Should().BeGreaterThan(0);
        after.Should().Be(0);
    }

    /// <summary>A sound of ones.</summary>
    private sealed class Constant(int frames, int channels) : ISampleProvider
    {
        private int _left = frames * channels;

        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(44100, channels);

        public int Read(Span<float> buffer)
        {
            int count = Math.Min(_left, buffer.Length);
            buffer[..count].Fill(1f);
            _left -= count;
            return count;
        }
    }

    /// <summary>A sound of 0, 1, 2 and so on.</summary>
    private sealed class Ramp(int samples) : ISampleProvider
    {
        private int _next;

        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(44100, 1);

        public int Read(Span<float> buffer)
        {
            int count = Math.Min(samples - _next, buffer.Length);
            for (int i = 0; i < count; i++)
                buffer[i] = _next++;
            return count;
        }
    }
}
