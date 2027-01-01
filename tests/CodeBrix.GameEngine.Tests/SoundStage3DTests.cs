using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.Audio.Engine.Acoustics;
using CodeBrix.Audio.Spatial;
using CodeBrix.Audio.Wave;
using CodeBrix.GameEngine.Audio;
using CodeBrix.GameEngine.Files;
using CodeBrix.GameEngine.Graphics3D;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests;

/// <summary>
/// The 3D sound of a stage, by calculation: where a sound is heard, how loud it is, and that the switch is not heard.
/// </summary>
public class SoundStage3DTests : IDisposable
{
    private const int Rate = 44100;

    private readonly ITestOutputHelper _log;
    private readonly OfflineSoundOutput _output = new();
    private readonly SfxVoicePool _pool;
    private readonly SoundStage _stage;

    public SoundStage3DTests(ITestOutputHelper log)
    {
        _log = log;
        AudioMixer.Reset();
        _pool = new SfxVoicePool(4, _output.CreatePlayer);
        _stage = new SoundStage(_pool, _output.CreatePlayer) { Falloff = SoundFalloff.Everywhere };
    }

    public void Dispose()
    {
        AudioPauseRegistry.ResumeAll();
        _stage.Dispose();
        _pool.Dispose();
        AudioMixer.Reset();
        GC.SuppressFinalize(this);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_sound_that_cannot_be_played_does_not_end_the_step_of_the_game(bool isSpatial)
    {
        //Arrange
        using var stage = new SoundStage(_pool, () => new PlayerWithoutDevice()) { Falloff = SoundFalloff.Everywhere, Use3DSound = isSpatial };

        //Act
        PlacedSound sound = stage.Start(Noise(), Vector3.UnitX);
        sound.Volume = 0.5f;
        stage.Update();
        stage.Update();

        //Assert
        sound.IsPlaying.Should().BeFalse();
        sound.IsHeard.Should().BeFalse();
        stage.Sounds.Should().BeEmpty();
    }

    private static CachedSound Noise(double seconds = 2, int channels = 1, int rate = Rate, bool alike = false, float level = 0.3f) =>
        new(new Samples(seconds, channels, rate, NoiseOf(channels, alike, level)));

    private static CachedSound Tone(double hertz, double seconds = 4, int rate = Rate) =>
        new(new Samples(seconds, 1, rate, (frame, _) => 0.5f * MathF.Sin((float)(frame * hertz / rate % 1.0) * MathF.Tau)));

    // As much energy in each octave, which is nearer to the sounds of a game than white noise.
    private static CachedSound PinkNoise(int channels = 1, bool alike = false)
    {
        Func<int, int, float> white = NoiseOf(channels, alike, 0.3f);
        var low = new float[channels, 3];
        return new CachedSound(new Samples(3, channels, Rate, (frame, channel) =>
        {
            float sample = white(frame, channel);
            low[channel, 0] = (0.99765f * low[channel, 0]) + (sample * 0.0990460f);
            low[channel, 1] = (0.96300f * low[channel, 1]) + (sample * 0.2965164f);
            low[channel, 2] = (0.57000f * low[channel, 2]) + (sample * 1.0526913f);
            return (low[channel, 0] + low[channel, 1] + low[channel, 2] + (sample * 0.1848f)) * 0.2f;
        }));
    }

    private static Func<int, int, float> NoiseOf(int channels, bool alike, float level)
    {
        var random = new Random(11);
        float last = 0f;
        return (_, channel) => channel > 0 && alike ? last : last = (float)((random.NextDouble() * 2.0) - 1.0) * level;
    }

    private static float[] Side(float[] mix, int side, int from = 0) =>
        mix.Skip(from * 2).Where((_, index) => index % 2 == side).ToArray();

    private static double Energy(IEnumerable<float> samples) => samples.Sum(sample => (double)sample * sample);

    private static double Loudness(float[] mix, int from, int frames) =>
        Math.Sqrt(Energy(mix.Skip(from * 2).Take(frames * 2)) / frames);

    private static float LargestStep(float[] mix)
    {
        float largest = 0f;
        for (int i = 2; i < mix.Length; i++)
            largest = MathF.Max(largest, MathF.Abs(mix[i] - mix[i - 2]));
        return largest;
    }

    // How much of the sound is above about 3 kHz.
    private static double Brightness(float[] samples)
    {
        double high = 0.0;
        for (int i = 1; i < samples.Length; i++)
        {
            double change = samples[i] - samples[i - 1];
            high += change * change;
        }

        return high / Energy(samples);
    }

    private float[] HearAt(Vector3 place)
    {
        PlacedSound sound = _stage.Start(Noise(), place);
        _output.Render(2000);
        float[] heard = _output.Render(20000);
        sound.Stop();
        _output.Render(4000);
        _stage.Update();
        return heard;
    }

    private double RightToLeft(Vector3 place)
    {
        float[] heard = HearAt(place);
        return 10.0 * Math.Log10(Energy(Side(heard, 1)) / Energy(Side(heard, 0)));
    }

    [Fact]
    public void It_is_off_at_first_and_then_nothing_of_it_exists()
    {
        //Arrange
        _stage.Start(Noise(), new Vector3(3f, 0f, 0f));

        //Act
        _stage.TryPlay(Noise(0.1), Vector3.Zero);
        _stage.Update();
        _output.Render(1000);

        //Assert
        _stage.Use3DSound.Should().BeFalse();
        _stage.Output.Should().BeNull();
        _stage.Spatial.Location.Should().BeNull();
    }

    [Fact]
    public void Without_it_the_samples_are_those_of_the_volumes_of_both_sides()
    {
        //Arrange - what the engine did before there was 3D sound.
        CachedSound sound = Noise(1, channels: 2);
        _stage.PanSoftDistance = 0f;
        _stage.Start(sound, new Vector3(3f, 0f, 0f), 0.8f, loop: false);
        var expected = new float[30000 * 2];
        float angle = 1.85f * (MathF.PI / 4f);
        for (int i = 0; i < expected.Length; i++)
            expected[i] = sound.AudioData[i] * (i % 2 == 0 ? 0.8f * MathF.Cos(angle) : 0.8f * MathF.Sin(angle));

        //Act
        float[] heard = _output.Render(30000);

        //Assert
        heard.Should().Equal(expected);
    }

    [Fact]
    public void After_the_switch_off_the_samples_are_those_of_a_stage_that_never_had_it()
    {
        //Arrange
        CachedSound sound = Noise(3, channels: 2);
        using var simplePool = new SfxVoicePool(1, _output.CreatePlayer);
        var simpleOutput = new OfflineSoundOutput();
        using var simple = new SoundStage(simplePool, simpleOutput.CreatePlayer) { Falloff = SoundFalloff.Everywhere };
        simple.Start(sound, new Vector3(3f, 0f, 1f));
        _stage.Start(sound, new Vector3(3f, 0f, 1f));

        //Act
        var heard = new List<float>(_output.Render(10000));
        _stage.Use3DSound = true;
        heard.AddRange(_output.Render(10000));
        _stage.Use3DSound = false;
        heard.AddRange(_output.Render(30000));
        float[] expected = simpleOutput.Render(50000);

        //Assert - the same sample at the same moment, before and (when the fade is over) after.
        heard.Take(20000).Should().Equal(expected.Take(20000));
        for (int i = 2 * 23000; i < expected.Length; i++)
            heard[i].Should().BeApproximately(expected[i], 2e-4f);
    }

    [Fact]
    public void Right_is_right_for_every_facing()
    {
        //Arrange
        _stage.Use3DSound = true;

        for (int turn = 0; turn < 8; turn++)
        {
            float heading = (turn * MathF.Tau / 8f) + 0.1f;
            _stage.Listener.Position = new Vector3(40f, 3f, -7f);
            _stage.Listener.Forward = Headings.At(Headings.Direction(heading));
            Vector3 right = Headings.At(Headings.Right(heading)) * 5f;

            //Act
            double onTheRight = RightToLeft(_stage.Listener.Position + right);
            double onTheLeft = RightToLeft(_stage.Listener.Position - right);
            double ahead = RightToLeft(_stage.Listener.Position + (_stage.Listener.Forward * 5f));

            //Assert
            onTheRight.Should().BeGreaterThan(6.0);
            onTheLeft.Should().BeLessThan(-6.0);
            ahead.Should().BeApproximately(0.0, 0.3);
        }
    }

    [Fact]
    public void In_a_flat_game_right_is_right_on_the_screen_and_up_on_the_screen_is_ahead()
    {
        //Arrange - pixels.
        _stage.Use3DSound = true;
        var middle = new Vector2(640f, 360f);
        _stage.Listener.MoveTo(middle);

        //Act
        double right = RightToLeft(SoundStage.OnGround(middle + new Vector2(300f, 0f)));
        double left = RightToLeft(SoundStage.OnGround(middle - new Vector2(300f, 0f)));
        double above = Brightness(Side(HearAt(SoundStage.OnGround(middle - new Vector2(0f, 300f))), 0));
        double below = Brightness(Side(HearAt(SoundStage.OnGround(middle + new Vector2(0f, 300f))), 0));
        _stage.Listener.Face(new Vector2(1f, 0f));
        double turned = RightToLeft(SoundStage.OnGround(middle + new Vector2(0f, 300f)));

        //Assert
        right.Should().BeGreaterThan(6.0);
        left.Should().BeLessThan(-6.0);
        above.Should().BeGreaterThan(below * 1.2);
        turned.Should().BeGreaterThan(6.0);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(1.9f)]
    [InlineData(4f)]
    public void Front_behind_and_above_are_where_the_scene_expects_them(float heading)
    {
        //Arrange
        SoundListener listener = _stage.Listener;
        listener.Position = new Vector3(2f, 1f, 3f);
        listener.Forward = Headings.At(Headings.Direction(heading), -0.5f);
        Vector3 ahead = listener.Ahead;
        Quaternion toHead = Quaternion.Conjugate(listener.Orientation);

        //Act
        Vector3 front = Vector3.Transform(SpatialSpace.PositionOf(listener.Position + (listener.Forward * 9f), listener, 1f, false), toHead);
        Vector3 right = Vector3.Transform(SpatialSpace.PositionOf(listener.Position + (listener.Right * 9f), listener, 1f, false), toHead);
        Vector3 above = Vector3.Transform(SpatialSpace.PositionOf(listener.Position + (Vector3.Cross(listener.Right, ahead) * 9f), listener, 1f, false), toHead);

        //Assert - +X right, +Y up, -Z ahead.
        Vector3.Distance(front, new Vector3(0f, 0f, -2f)).Should().BeLessThan(1e-4f);
        Vector3.Distance(right, new Vector3(2f, 0f, 0f)).Should().BeLessThan(1e-4f);
        Vector3.Distance(above, new Vector3(0f, 2f, 0f)).Should().BeLessThan(1e-4f);
    }

    [Fact]
    public void Front_behind_and_above_sound_different_while_they_are_the_same_without_it()
    {
        //Arrange
        var front = new Vector3(0f, 0f, -5f);
        var behind = new Vector3(0f, 0f, 5f);
        var above = new Vector3(0f, 5f, -0.01f);
        double[] simple = [Brightness(Side(HearAt(front), 0)), Brightness(Side(HearAt(behind), 0)), Brightness(Side(HearAt(above), 0))];
        _stage.Use3DSound = true;

        //Act
        double[] spatial = [Brightness(Side(HearAt(front), 0)), Brightness(Side(HearAt(behind), 0)), Brightness(Side(HearAt(above), 0))];

        //Assert
        simple[1].Should().BeApproximately(simple[0], 1e-6);
        simple[2].Should().BeApproximately(simple[0], 1e-6);
        spatial[1].Should().BeLessThan(spatial[0] * 0.8);
        Math.Abs(spatial[2] - spatial[0]).Should().BeGreaterThan(0.03);
    }

    [Fact]
    public void A_listener_who_looks_straight_up_or_says_nothing_has_a_head_all_the_same()
    {
        //Arrange
        SoundListener listener = _stage.Listener;
        Vector3[] looks = [Vector3.UnitY, -Vector3.UnitY, Vector3.Zero, Vector3.UnitX, new(1e-20f, 0f, 0f), new(3f, 4f, 5f)];

        foreach (Vector3 look in looks)
        {
            //Act
            listener.Forward = look;

            //Assert
            listener.Orientation.Length().Should().BeApproximately(1f, 1e-4f);
            listener.Ahead.Length().Should().BeApproximately(1f, 1e-4f);
            Vector3.Dot(listener.Ahead, listener.Right).Should().BeApproximately(0f, 1e-4f);
            Vector3.Distance(Vector3.Transform(Vector3.UnitX, listener.Orientation), listener.Right).Should().BeLessThan(1e-4f);
        }
    }

    [Fact]
    public void A_very_near_sound_moves_to_the_front_and_numbers_without_a_sense_do_no_harm()
    {
        //Arrange
        SoundListener listener = _stage.Listener;

        //Act
        Vector3 here = SpatialSpace.PositionOf(Vector3.Zero, listener, 1f, false);
        Vector3 before = SpatialSpace.PositionOf(new Vector3(0.001f, 0f, 0f), listener, 1f, false);
        Vector3 after = SpatialSpace.PositionOf(new Vector3(-0.001f, 0f, 0f), listener, 1f, false);
        Vector3 huge = SpatialSpace.PositionOf(new Vector3(1e30f, 0f, 0f), listener, 1e30f, true);

        //Assert
        here.Should().Be(new Vector3(0f, 0f, -0.5f));
        Vector3.Distance(before, after).Should().BeLessThan(0.01f);
        float.IsFinite(huge.Length()).Should().BeTrue();
    }

    [Theory]
    [InlineData(SpatialOutputMode.Headphones)]
    [InlineData(SpatialOutputMode.AmbisonicHeadphones)]
    [InlineData(SpatialOutputMode.Speakers)]
    public void The_loudness_stays_when_it_is_switched_on(SpatialOutputMode mode)
    {
        //Arrange
        _stage.Spatial.Output = mode;
        (CachedSound Sound, string Name)[] sounds = [(PinkNoise(), "mono"), (PinkNoise(2), "stereo"), (PinkNoise(2, alike: true), "stereo, both sides alike"), (Tone(300, 3), "300 Hz")];
        Vector3[] places = [new(0f, 0f, -5f), new(5f, 0f, 0f), new(-5f, 0f, -5f), new(0f, 0f, 5f), new(0f, 5f, 0f), new(0.3f, 0f, 0f)];
        double sum = 0.0;

        foreach ((CachedSound sound, string name) in sounds)
        {
            foreach (Vector3 place in places)
            {
                //Act
                _stage.Use3DSound = false;
                PlacedSound placed = _stage.Start(sound, place, 0.7f);
                double before = Loudness(_output.Render(40000), 0, 40000);
                _stage.Use3DSound = true;
                double after = Loudness(_output.Render(44000), 4000, 40000);
                placed.Stop();
                _output.Render(4000);
                _stage.Use3DSound = false;

                //Assert
                double decibels = 20.0 * Math.Log10(after / before);
                _log.WriteLine($"{mode}, {name}, {place}: {decibels:0.00} dB");
                decibels.Should().BeInRange(-3.2, 3.2);
                sum += decibels;
            }
        }

        _log.WriteLine($"{mode}: {sum / (sounds.Length * places.Length):0.00} dB on average");
        (sum / (sounds.Length * places.Length)).Should().BeInRange(-0.3, 0.3);
    }

    [Theory]
    [InlineData(441)]
    [InlineData(512)]
    [InlineData(1000)]
    [InlineData(17)]
    public void The_switch_is_neither_a_click_nor_a_gap(int round)
    {
        //Arrange
        _output.RoundFrames = round;
        _stage.Start(Tone(200), new Vector3(3f, 0f, -4f));
        float[] before = _output.Render(8000);
        float step = LargestStep(before);
        double loudness = Loudness(before, 4000, 4000);

        //Act
        _stage.Use3DSound = true;
        float[] on = _output.Render(8000);
        _stage.Use3DSound = false;
        float[] off = _output.Render(8000);

        //Assert - 441 frames are two waves of the tone.
        float[] all = [.. before, .. on, .. off];
        LargestStep(all).Should().BeLessThan(step * 1.6f);
        for (int frame = 0; frame + 441 <= all.Length / 2; frame += 147)
            (Loudness(all, frame, 441) / loudness).Should().BeInRange(0.75, 1.35);
        _stage.Output!.Voices.Count.Should().Be(1);
    }

    [Fact]
    public void Switching_very_quickly_many_times_is_not_heard_either()
    {
        //Arrange
        _stage.Start(Tone(200), new Vector3(3f, 0f, -4f));
        float step = LargestStep(_output.Render(4000));
        var random = new Random(3);
        var all = new List<float>();

        //Act
        for (int i = 0; i < 300; i++)
        {
            _stage.Use3DSound = !_stage.Use3DSound;
            if (i % 7 == 0)
                _stage.Spatial.Output = (SpatialOutputMode)(i / 7 % 3);
            all.AddRange(_output.Render(random.Next(1, 900)));
        }

        _stage.Use3DSound = false;
        _output.Render(Rate * 4);
        _stage.Update();

        //Assert
        LargestStep([.. all]).Should().BeLessThan(step * 1.8f);
        _stage.Output!.SceneCount.Should().Be(0);
        _stage.Output.Voices.Count.Should().Be(1);
        Loudness(_output.Render(4410), 0, 4410).Should().BeApproximately(0.5 / Math.Sqrt(2), 0.01);
    }

    [Fact]
    public void In_the_pause_of_the_engine_it_can_be_switched_and_the_sound_goes_on_from_the_same_point()
    {
        //Arrange - the sample tells where the sound is.
        var ramp = new CachedSound(new Samples(4, 1, Rate, (frame, _) => frame / (4f * Rate)));
        PlacedSound sound = _stage.Start(ramp, new Vector3(0f, 0f, -5f));
        _output.Render(20000);

        //Act
        AudioPauseRegistry.SuspendAll(1.0);
        _stage.Use3DSound = true;
        float[] paused = _output.Render(8000);
        _stage.Use3DSound = false;
        _output.Render(8000);
        _stage.Use3DSound = true;
        _output.Render(8000);
        _stage.Use3DSound = false;
        AudioPauseRegistry.ResumeAll();
        float[] resumed = _output.Render(4000);

        //Assert
        paused.Max().Should().Be(0f);
        sound.IsPlaying.Should().BeTrue();
        float point = Side(resumed, 0)[^1] / MathF.Sqrt(0.5f) * 4f * Rate;
        point.Should().BeApproximately(24000f, 500f);
    }

    [Fact]
    public void Switched_on_in_the_pause_it_is_in_3D_after_it()
    {
        //Arrange
        _stage.Start(Noise(), new Vector3(5f, 0f, 0f));
        _output.Render(2000);

        //Act
        AudioPauseRegistry.SuspendAll(1.0);
        _stage.Use3DSound = true;
        float[] paused = _output.Render(4000);
        AudioPauseRegistry.ResumeAll();
        _output.Render(4000);
        float[] after = _output.Render(8000);

        //Assert
        Energy(paused).Should().Be(0.0);
        _stage.Output!.Voices[0].IsInSpace.Should().BeTrue();
        Energy(after).Should().BeGreaterThan(100.0);
    }

    [Fact]
    public void A_pause_stops_loops_and_echoes_but_a_short_sound_rings_out()
    {
        //Arrange
        _stage.Spatial.Location = AcousticLocations.Cathedral;
        _stage.Use3DSound = true;
        PlacedSound loop = _stage.Start(Noise(), new Vector3(2f, 0f, 0f));
        PlacedSound other = _stage.Start(Noise(), new Vector3(2f, 0f, 0f));
        other.SuspendOnEnginePause = false;
        other.Volume = 0.5f;
        _output.Render(20000);
        _stage.TryPlay(Noise(0.2), new Vector3(1f, 0f, 1f));

        //Act
        AudioPauseRegistry.SuspendAll(1.0);
        float[] others = _output.Render(20000);
        other.Stop();
        _output.Render(8000);
        float[] silence = _output.Render(8000);
        AudioPauseRegistry.ResumeAll();
        float[] resumed = _output.Render(8000);

        //Assert
        Loudness(others, 12000, 8000).Should().BeGreaterThan(0.02);
        Energy(silence).Should().Be(0.0);
        Loudness(resumed, 4000, 4000).Should().BeGreaterThan(0.1);
        loop.IsPlaying.Should().BeTrue();
    }

    [Fact]
    public void The_sliders_apply_also_when_the_game_does_not_update_and_reach_the_echo()
    {
        //Arrange
        _stage.Spatial.Location = AcousticLocations.Cathedral;
        _stage.Use3DSound = true;
        PlacedSound sound = _stage.Start(Noise(), new Vector3(2f, 0f, 0f));
        _stage.TryPlay(Noise(2), new Vector3(-2f, 0f, 0f), 0.5f);
        _output.Render(20000);
        double full = Loudness(_output.Render(10000), 0, 10000);

        //Act
        AudioMixer.MasterVolume = 0.5f;
        _output.Render(4000);
        double half = Loudness(_output.Render(10000), 0, 10000);
        AudioMixer.MasterVolume = 0f;
        _output.Render(4000);
        double none = Loudness(_output.Render(4000), 0, 4000);
        AudioMixer.MasterVolume = 1f;
        AudioMixer.SfxVolume = 0f;
        _output.Render(Rate * 9);
        double noEffects = Loudness(_output.Render(4000), 0, 4000);

        //Assert
        (half / full).Should().BeInRange(0.4, 0.6);
        none.Should().BeLessThan(1e-4);
        noEffects.Should().BeLessThan(1e-3);
        sound.IsPlaying.Should().BeTrue();
    }

    [Fact]
    public void A_sound_ends_by_itself_and_its_echo_rings_out()
    {
        //Arrange
        _stage.Spatial.Location = AcousticLocations.Cathedral;
        _stage.Use3DSound = true;
        PlacedSound sound = _stage.Start(Noise(0.5), new Vector3(2f, 0f, -2f), loop: false);

        //Act
        _output.Render(Rate / 2);
        _stage.Update();
        bool isPlayingNearTheEnd = sound.IsPlaying;
        _output.Render(1000);
        _stage.Update();
        float[] echo = _output.Render(4000);

        //Assert
        isPlayingNearTheEnd.Should().BeTrue();
        sound.IsPlaying.Should().BeFalse();
        Loudness(echo, 0, 4000).Should().BeGreaterThan(0.005);
        _stage.Output!.Voices.Count.Should().Be(0);
    }

    [Fact]
    public void Everything_of_it_goes_when_it_is_off_and_nothing_is_heard_any_more()
    {
        //Arrange
        _stage.Use3DSound = true;
        PlacedSound sound = _stage.Start(Noise(), new Vector3(2f, 0f, 0f));
        _output.Render(5000);

        //Act
        sound.Stop();
        _stage.Use3DSound = false;
        _output.Render(Rate * 4);
        _stage.Update();

        //Assert
        _stage.Output.Should().BeNull();
        _output.PlayersPlaying.Should().Be(0);
    }

    [Fact]
    public void Disposed_with_a_short_sound_in_3D_the_sound_plays_to_its_end_and_then_the_output_goes()
    {
        //Arrange
        _stage.Use3DSound = true;
        PlacedSound sound = _stage.Start(Noise(), new Vector3(2f, 0f, 0f));
        _stage.TryPlay(Noise(0.5), new Vector3(0f, 0f, -2f));
        _output.Render(5000);

        //Act
        _stage.Dispose();
        float[] after = _output.Render(8000);
        _output.Render(Rate * 5);

        //Assert
        sound.IsPlaying.Should().BeFalse();
        Loudness(after, 2000, 4000).Should().BeGreaterThan(0.05);
        _output.PlayersPlaying.Should().Be(0);
        _pool.ActiveVoiceCount.Should().Be(0);
    }

    [Fact]
    public void Short_sounds_are_in_3D_up_to_their_limit_and_keep_the_limits_of_the_pool()
    {
        //Arrange
        _stage.Use3DSound = true;
        _stage.Spatial.MaximumShortSounds = 2;
        CachedSound sound = Noise(0.5);
        _pool.CullPolicy = SfxCullPolicy.RejectNew;

        //Act
        bool[] played = [.. Enumerable.Range(0, 6).Select(_ => _stage.TryPlay(sound, new Vector3(2f, 0f, 0f)))];
        int inSpace = _stage.Output!.Voices.Count;
        int active = _pool.ActiveVoiceCount;
        _output.Render(Rate);

        //Assert
        played.Should().Equal(true, true, true, true, false, false);
        inSpace.Should().Be(2);
        active.Should().Be(4);
        _pool.ActiveVoiceCount.Should().Be(0);
        _stage.TryPlay(sound, new Vector3(2f, 0f, 0f)).Should().BeTrue();
    }

    [Fact]
    public void A_short_sound_that_has_to_go_for_another_one_goes_in_3D_too()
    {
        //Arrange
        _stage.Use3DSound = true;
        _pool.CullPolicy = SfxCullPolicy.CullOldest;
        CachedSound sound = Noise(1);

        //Act
        for (int i = 0; i < 9; i++)
        {
            _stage.TryPlay(sound, new Vector3(2f, 0f, 0f)).Should().BeTrue();
            _output.Render(1500);
        }

        _output.Render(5000);
        _stage.Update();
        int active = _pool.ActiveVoiceCount;
        int voices = _stage.Output!.Voices.Count;
        _pool.StopAll();
        _output.Render(5000);
        _stage.Update();

        //Assert
        active.Should().Be(4);
        voices.Should().Be(4);
        _pool.ActiveVoiceCount.Should().Be(0);
        _stage.Output!.Voices.Count.Should().Be(0);
    }

    [Fact]
    public void Short_sounds_that_are_over_are_forgotten_without_an_update()
    {
        //Arrange
        _stage.Use3DSound = true;
        CachedSound sound = Noise(0.05);

        //Act
        for (int i = 0; i < 20; i++)
        {
            _stage.TryPlay(sound, new Vector3(2f, 0f, 0f)).Should().BeTrue();
            _output.Render(5000);
        }

        //Assert
        _stage.Output!.Voices.Count.Should().Be(1);
    }

    [Fact]
    public void A_short_sound_keeps_its_place_in_the_world_when_the_listener_turns()
    {
        //Arrange
        _stage.Use3DSound = true;
        _stage.TryPlay(Noise(2), new Vector3(5f, 0f, 0f));
        _output.Render(2000);
        float[] before = _output.Render(10000);

        //Act
        _stage.Listener.Forward = Vector3.UnitZ;
        _stage.Update();
        _output.Render(6000);
        float[] after = _output.Render(10000);

        //Assert
        Energy(Side(before, 1)).Should().BeGreaterThan(Energy(Side(before, 0)) * 3.0);
        Energy(Side(after, 0)).Should().BeGreaterThan(Energy(Side(after, 1)) * 3.0);
    }

    [Fact]
    public void A_loop_out_of_reach_leaves_the_scene_and_comes_back_to_it()
    {
        //Arrange
        _stage.Use3DSound = true;
        _stage.Falloff = SoundFalloff.Linear(0f, 20f);
        PlacedSound fire = _stage.Start(Noise(), new Vector3(2f, 0f, 0f));
        _output.Render(4000);

        //Act
        fire.Place = new Vector3(100f, 0f, 0f);
        _stage.Update();
        _output.Render(Rate);
        _stage.Update();
        bool isInSpace = _stage.Output!.Voices[0].IsInSpace;
        int emitters = _stage.Output.Scene!.Scene.Emitters.Count;
        fire.Place = new Vector3(2f, 0f, 0f);
        _stage.Update();
        _output.Render(8000);
        double back = Loudness(_output.Render(8000), 0, 8000);

        //Assert
        isInSpace.Should().BeFalse();
        emitters.Should().Be(0);
        fire.IsHeard.Should().BeTrue();
        back.Should().BeGreaterThan(0.1);
        _stage.Output.Scene!.Scene.Emitters.Count.Should().Be(1);
    }

    [Fact]
    public void A_wall_makes_a_sound_quieter_without_3D_and_dull_with_it()
    {
        //Arrange
        PlacedSound sound = _stage.Start(Noise(), new Vector3(0f, 0f, -5f));
        double free = Loudness(_output.Render(10000), 0, 10000);

        //Act
        sound.Occlusion = 1f;
        _stage.Update();
        _output.Render(Rate);
        double simple = Loudness(_output.Render(10000), 0, 10000);
        _stage.Use3DSound = true;
        _output.Render(Rate);
        float[] muffled = _output.Render(10000);
        sound.Occlusion = 0f;
        _stage.Update();
        _output.Render(Rate);
        float[] clear = _output.Render(10000);

        //Assert
        (simple / free).Should().BeApproximately(0.18, 0.02);
        Energy(muffled).Should().BeLessThan(Energy(clear) * 0.1);
        Brightness(Side(muffled, 0)).Should().BeLessThan(Brightness(Side(clear, 0)) * 0.5);
        sound.Occlusion = float.NaN;
        sound.Transmission = new ThreeBandGains(0.5f, 5f, 0f);
        sound.Occlusion.Should().Be(0f);
        sound.Transmission.Mid.Should().Be(1f);
    }

    [Fact]
    public void With_doppler_a_sound_that_comes_nearer_is_higher()
    {
        //Arrange - 34.3 metres per second are a tenth of the speed of sound.
        _stage.Use3DSound = true;
        PlacedSound car = _stage.Start(Tone(441, 10), new Vector3(0f, 0f, -100f));
        car.Doppler = true;
        _stage.Update();
        _output.Render(Rate / 2);

        //Act
        var heard = new List<float>();
        for (int step = 1; step <= 120; step++)
        {
            car.Place = new Vector3(0f, 0f, -100f + (34.3f * step / 60f));
            _stage.Update();
            heard.AddRange(_output.Render(Rate / 60));
        }

        //Assert
        float[] left = Side([.. heard], 0, Rate);
        int waves = 0;
        for (int i = 1; i < left.Length; i++)
        {
            if (left[i - 1] < 0f && left[i] >= 0f)
                waves++;
        }

        ((double)waves * Rate / left.Length).Should().BeApproximately(441 * 1.1, 8.0);
    }

    [Fact]
    public void A_stage_without_a_width_stays_in_the_middle_and_keeps_its_two_sides()
    {
        //Arrange
        _stage.PanWidth = 0f;
        CachedSound sound = Noise(1, channels: 2);

        //Act
        _stage.Use3DSound = true;
        _stage.Start(sound, new Vector3(5f, 0f, 0f));
        float[] heard = _output.Render(5000);

        //Assert
        _stage.Output.Should().BeNull();
        float half = MathF.Cos(MathF.PI / 4f);
        heard.Should().Equal(sound.AudioData.Take(10000).Select(sample => sample * half));
    }

    [Fact]
    public void A_sound_of_another_rate_has_the_right_pitch()
    {
        //Arrange
        _stage.Use3DSound = true;
        _stage.Start(Noise(level: 0f), Vector3.Zero);
        _stage.Start(Tone(300, 2, 22050), new Vector3(0f, 0f, -3f));
        _stage.TryPlay(Tone(300, 2, 48000), new Vector3(0f, 0f, -3f), 0.0011f);

        //Act
        _output.Render(4410);
        float[] left = Side(_output.Render(Rate), 0);

        //Assert
        int waves = left.Skip(1).Where((sample, index) => left[index] < 0f && sample >= 0f).Count();
        waves.Should().BeInRange(299, 301);
    }

    [Fact]
    public void Other_settings_and_places_are_taken_while_it_plays()
    {
        //Arrange
        _stage.Use3DSound = true;
        _stage.Start(Tone(200, 8), new Vector3(3f, 0f, -4f));
        float step = LargestStep(_output.Render(8000));
        var all = new List<float>();

        //Act
        foreach (SpatialOutputMode mode in new[] { SpatialOutputMode.Speakers, SpatialOutputMode.AmbisonicHeadphones, SpatialOutputMode.Headphones })
        {
            _stage.Spatial.Output = mode;
            all.AddRange(_output.Render(8000));
            _stage.Output!.Scene!.Output.Should().Be(mode);
        }

        _stage.Spatial.Location = AcousticLocations.Forest;
        all.AddRange(_output.Render(Rate * 2));
        _stage.Spatial.Echo = 0f;
        _stage.Spatial.Location = null;
        all.AddRange(_output.Render(Rate * 4));
        _stage.Update();

        //Assert
        LargestStep([.. all]).Should().BeLessThan(step * 1.6f);
        _stage.Output!.SceneCount.Should().Be(1);
    }

    [Fact]
    public void The_settings_refuse_what_makes_no_sense()
    {
        SpatialSoundSettings settings = _stage.Spatial;
        Action[] bad =
        [
            () => settings.Echo = float.NaN,
            () => settings.Echo = -1f,
            () => settings.MetresPerUnit = 0f,
            () => settings.MetresPerUnit = float.NaN,
            () => settings.MaximumShortSounds = -1,
            () => settings.Output = (SpatialOutputMode)99,
        ];

        foreach (Action set in bad)
            set.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void The_audio_thread_allocates_nothing()
    {
        //Arrange
        _stage.Spatial.Location = AcousticLocations.Forest;
        _stage.Use3DSound = true;
        for (int i = 0; i < 12; i++)
            _stage.Start(i % 2 == 0 ? Noise(1) : Noise(1, 2, 22050), new Vector3(i - 6, 0f, -3f));
        _stage.TryPlay(Noise(4), new Vector3(1f, 0f, 0f));
        var round = new float[441 * 2];
        for (int i = 0; i < 100; i++)
            _output.RenderInto(round);

        //Act
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 200; i++)
            _output.RenderInto(round);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        //Assert
        allocated.Should().Be(0L);
    }

    [Fact]
    public void Many_sounds_keep_to_the_maximum_and_all_go()
    {
        //Arrange
        _stage.Use3DSound = true;
        _stage.MaximumVoices = 32;
        _stage.Falloff = SoundFalloff.Linear(1f, 60f);
        CachedSound sound = Noise(1);
        var random = new Random(5);

        //Act
        for (int i = 0; i < 100; i++)
            _stage.Start(sound, new Vector3(random.Next(-50, 50), 0f, random.Next(-50, 50)));
        for (int step = 0; step < 60; step++)
        {
            foreach (PlacedSound placed in _stage.Sounds)
                placed.Place += new Vector3(random.Next(-5, 6), 0f, random.Next(-5, 6));
            _stage.Update();
            _output.Render(735);
        }

        int heard = _stage.Sounds.Count(placed => placed.IsHeard);
        _stage.StopAll();
        _output.Render(4000);
        _stage.Update();

        //Assert
        heard.Should().Be(32);
        _stage.Sounds.Count.Should().Be(0);
        _stage.Output!.Voices.Count.Should().Be(0);
    }

    [Fact]
    public void After_the_sound_system_was_shut_down_new_sounds_play_again()
    {
        //Arrange
        _stage.Use3DSound = true;
        PlacedSound before = _stage.Start(Noise(), new Vector3(1f, 0f, 0f));
        StageOutput first = _stage.Output!;

        //Act
        AudioSystem.Shutdown();
        _stage.Update();
        PlacedSound after = _stage.Start(Noise(), new Vector3(1f, 0f, 0f));

        //Assert
        before.IsPlaying.Should().BeFalse();
        after.IsPlaying.Should().BeTrue();
        _stage.Output.Should().NotBeSameAs(first);
    }

    [Fact]
    public async Task The_game_can_do_anything_while_the_audio_thread_reads()
    {
        //Arrange
        _stage.Spatial.Location = AcousticLocations.SmallRoom;
        _stage.MaximumVoices = 6;
        _stage.Falloff = SoundFalloff.Linear(1f, 30f);
        CachedSound sound = Noise(0.3, level: 0.1f);
        var random = new Random(9);
        using var done = new CancellationTokenSource();
        Task<float> audio = Task.Run(
            () =>
            {
                float peak = 0f;
                var round = new float[441 * 2];
                while (!done.IsCancellationRequested)
                {
                    _output.RenderInto(round);
                    foreach (float sample in round)
                        peak = float.IsFinite(sample) ? MathF.Max(peak, MathF.Abs(sample)) : float.PositiveInfinity;
                }

                return peak;
            },
            TestContext.Current.CancellationToken);

        //Act
        for (int step = 0; step < 3000; step++)
        {
            var place = new Vector3(random.Next(-35, 36), 0f, random.Next(-35, 36));
            switch (random.Next(9))
            {
                case 0: _stage.Use3DSound = !_stage.Use3DSound; break;
                case 1: _stage.Start(sound, place, loop: random.Next(2) == 0); break;
                case 2: _stage.TryPlay(sound, place); break;
                case 3: _stage.Spatial.Output = (SpatialOutputMode)random.Next(3); break;
                case 4: AudioPauseRegistry.SuspendAll(0.1); break;
                case 5: AudioPauseRegistry.ResumeAll(); break;
                case 6: AudioMixer.SfxVolume = random.NextSingle(); break;
                case 7 when _stage.Sounds.Count > 8: _stage.Sounds[0].Stop(); break;
                default: _stage.Listener.Forward = place; break;
            }

            _stage.Update();
        }

        AudioPauseRegistry.ResumeAll();
        _stage.StopAll();
        _stage.Use3DSound = false;
        bool allGone = SpinWait.SpinUntil(
            () =>
            {
                _stage.Update();
                return _stage.Output is null;
            },
            TimeSpan.FromSeconds(20));
        await done.CancelAsync();
        float peak = await audio;

        //Assert
        allGone.Should().BeTrue();
        peak.Should().BeInRange(0.001f, 20f);
        _output.PlayersPlaying.Should().Be(0);
    }

    [Fact]
    public void A_sound_that_is_read_while_it_plays_goes_over_too()
    {
        //Arrange
        string folder = Path.Combine(Path.GetTempPath(), "codebrix-soundstage3d-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        IGameFileSource before = GameFiles.Source;
        double preload = AudioResourceManager.Instance.PreloadShortSoundEffectMaxSeconds;
        try
        {
            CachedSound noise = Noise(0.5, 2);
            using (var writer = new WaveFileWriter(Path.Combine(folder, "hum.wav"), new WaveFormat(Rate, 16, 2)))
                writer.WriteSamples(noise.AudioData, 0, noise.AudioData.Length);
            GameFiles.Source = new FolderGameFileSource(folder);
            AudioResourceManager.Instance.PreloadShortSoundEffectMaxSeconds = 0;
            AudioResource hum = AudioResourceManager.Instance.LoadFromGameFile("hum3d", "hum.wav");

            //Act
            PlacedSound placed = _stage.Start("hum3d", new Vector3(3f, 0f, 0f));
            _output.Render(5000);
            _stage.Use3DSound = true;
            _output.Render(Rate);
            float[] heard = _output.Render(10000);

            //Assert - after its end it has begun again.
            hum.IsPreloaded.Should().BeFalse();
            placed.IsPlaying.Should().BeTrue();
            Energy(Side(heard, 1)).Should().BeGreaterThan(Energy(Side(heard, 0)) * 3.0);
        }
        finally
        {
            GameFiles.Source = before;
            AudioResourceManager.Instance.PreloadShortSoundEffectMaxSeconds = preload;
            _stage.StopAll();
            AudioResourceManager.Instance.Clear();
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void The_shared_output_of_the_engine_takes_part_in_it()
    {
        //Arrange - silence, through the players a game has.
        using var pool = new SfxVoicePool(2);
        using var stage = new SoundStage(pool);
        try
        {
            stage.Start(Noise(level: 0f), new Vector3(3f, 0f, 0f));

            //Act
            stage.Use3DSound = true;
            bool isTaken = SpinWait.SpinUntil(() => !stage.Output!.Voices[0].IsPending, TimeSpan.FromSeconds(5));
            bool isPlayed = stage.TryPlay(Noise(0.05, level: 0f), new Vector3(3f, 0f, 0f));
            bool hasEnded = SpinWait.SpinUntil(() => pool.ActiveVoiceCount == 0, TimeSpan.FromSeconds(5));

            //Assert
            isTaken.Should().BeTrue();
            isPlayed.Should().BeTrue();
            hasEnded.Should().BeTrue();
        }
        finally
        {
            stage.Dispose();
            AudioSystem.Shutdown();
        }
    }

    [Fact]
    public void It_says_what_it_costs()
    {
        // A measurement, not a check: machines differ.
        foreach (SpatialOutputMode? mode in new SpatialOutputMode?[] { null, SpatialOutputMode.Headphones, SpatialOutputMode.AmbisonicHeadphones, SpatialOutputMode.Speakers })
        {
            foreach (int count in new[] { 1, 8, 32 })
            {
                foreach (AcousticLocation? location in new[] { null, AcousticLocations.Forest })
                {
                    if (mode is null && location is not null)
                        continue;

                    var output = new OfflineSoundOutput { RoundFrames = 480 };
                    using var pool = new SfxVoicePool(1, output.CreatePlayer);
                    using var stage = new SoundStage(pool, output.CreatePlayer) { MaximumVoices = 64 };
                    stage.Spatial.Output = mode ?? SpatialOutputMode.Headphones;
                    stage.Spatial.Location = location;
                    stage.Use3DSound = mode is not null;
                    CachedSound sound = Noise(1);
                    for (int i = 0; i < count; i++)
                        stage.Start(sound, new Vector3(i - (count / 2), 0f, -3f));
                    var round = new float[960];
                    // The first passes are for the compiler; of the others the quickest was disturbed least.
                    const int Rounds = 100;
                    double used = double.MaxValue;
                    for (int pass = 0; pass < 4; pass++)
                    {
                        long start = Stopwatch.GetTimestamp();
                        for (int i = 0; i < Rounds; i++)
                            output.RenderInto(round);
                        used = Math.Min(used, Stopwatch.GetElapsedTime(start).TotalSeconds);
                    }

                    _log.WriteLine($"{mode?.ToString() ?? "without 3D",-20} {count,2} sounds, {(location is null ? "no place" : "forest  ")}: {used / (Rounds * 480.0 / Rate) * 100:0.00} % of one core");
                }
            }
        }
    }

    private sealed class Samples(double seconds, int channels, int rate, Func<int, int, float> sample) : ISampleProvider
    {
        private readonly int _frames = (int)(seconds * rate);
        private int _frame;

        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(rate, channels);

        public int Read(Span<float> buffer)
        {
            int written = 0;
            while (written + channels <= buffer.Length && _frame < _frames)
            {
                for (int channel = 0; channel < channels; channel++)
                    buffer[written++] = sample(_frame, channel);
                _frame++;
            }

            return written;
        }
    }

    private sealed class PlayerWithoutDevice : IWavePlayer
    {
        public event EventHandler<StoppedEventArgs>? PlaybackStopped
        {
            add { }
            remove { }
        }

        public float Volume { get; set; } = 1f;

        public PlaybackState PlaybackState => PlaybackState.Stopped;

        public WaveFormat OutputWaveFormat { get; private set; } = new(Rate, 2);

        public void Init(IWaveProvider waveProvider) => OutputWaveFormat = waveProvider.WaveFormat;

        public void Play() => throw new InvalidOperationException("There is no sound device.");

        public void Pause()
        {
        }

        public void Stop()
        {
        }

        public void Dispose()
        {
        }
    }
}
