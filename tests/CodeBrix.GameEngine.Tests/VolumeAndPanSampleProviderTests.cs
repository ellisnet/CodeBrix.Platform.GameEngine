using System;
using System.Linq;
using CodeBrix.Audio.Wave;
using CodeBrix.GameEngine.Audio;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests;

/// <summary>Covers the last stage of a sound: a change is a short glide, and a start is not.</summary>
public class VolumeAndPanSampleProviderTests
{
    private const int Rate = 48000;
    private const int GlideFrames = (int)(Rate * VolumeAndPanSampleProvider.GlideSeconds);

    // The largest step a glide from 1 to 0 makes, with room for rounding.
    private const float LargestStep = (1f / GlideFrames) + 1e-4f;

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(2, false)]
    public void A_new_volume_is_reached_without_a_step_and_within_the_glide(int channels, bool hasPan)
    {
        //Arrange
        var sound = new VolumeAndPanSampleProvider(new Ones(channels), hasPan);
        float[] before = Read(sound, 100);

        //Act
        sound.Volume = 0f;
        float[] after = Read(sound, GlideFrames + 10);

        //Assert
        float full = before[^1];
        before.Should().OnlyContain(sample => sample == full);
        LargestStepOf([.. before, .. after]).Should().BeLessThan(LargestStep);
        after[GlideFrames].Should().BeGreaterThan(0f);
        after[(GlideFrames * 2)..].Should().OnlyContain(sample => sample == 0f);
    }

    [Fact]
    public void A_sound_starts_at_its_volume_and_pan()
    {
        //Arrange
        var sound = new VolumeAndPanSampleProvider(new Ones(2), hasPan: true) { Volume = 0.5f, Pan = -1f };

        //Act
        float[] first = Read(sound, 1);

        //Assert
        first[0].Should().BeApproximately(0.5f, 1e-5f);
        first[1].Should().BeApproximately(0f, 1e-5f);
    }

    [Fact]
    public void Begin_gives_a_restarted_sound_its_new_volume_at_once()
    {
        //Arrange
        var sound = new VolumeAndPanSampleProvider(new Ones(2), hasPan: false) { Volume = 0.1f };
        _ = Read(sound, 100);

        //Act
        sound.Volume = 0.9f;
        sound.Begin();
        float[] first = Read(sound, 1);

        //Assert
        first[0].Should().BeApproximately(0.9f, 1e-5f);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_new_pan_is_reached_without_a_step_and_within_the_glide(int channels)
    {
        //Arrange
        var sound = new VolumeAndPanSampleProvider(new Ones(channels), hasPan: true) { Pan = -1f };
        float[] before = Read(sound, 100);

        //Act
        sound.Pan = 1f;
        float[] after = Read(sound, GlideFrames + 10);

        //Assert
        LargestStepOf([.. before, .. after]).Should().BeLessThan(LargestStep);
        after[^2].Should().BeApproximately(0f, 1e-5f);
        after[^1].Should().BeApproximately(1f, 1e-5f);
    }

    [Fact]
    public void A_change_during_a_glide_goes_on_from_where_it_is()
    {
        //Arrange
        var sound = new VolumeAndPanSampleProvider(new Ones(2), hasPan: false);
        _ = Read(sound, 100);
        sound.Volume = 0f;
        float[] down = Read(sound, GlideFrames / 2);

        //Act
        sound.Volume = 1f;
        float[] up = Read(sound, GlideFrames + 10);

        //Assert
        down[^1].Should().BeApproximately(0.5f, 0.01f);
        LargestStepOf([.. down, .. up]).Should().BeLessThan(LargestStep);
        up[^1].Should().Be(1f);
    }

    [Fact]
    public void All_channels_of_a_sound_without_a_pan_get_the_same_volume()
    {
        //Arrange
        var sound = new VolumeAndPanSampleProvider(new Ones(6), hasPan: false) { Volume = 0.25f };

        //Act
        float[] samples = Read(sound, 4);

        //Assert
        sound.WaveFormat.Channels.Should().Be(6);
        samples.Should().OnlyContain(sample => sample == 0.25f);
    }

    [Fact]
    public void Glides_do_not_depend_on_how_much_is_read_at_once()
    {
        //Arrange
        var whole = new VolumeAndPanSampleProvider(new Ones(1), hasPan: true);
        var parts = new VolumeAndPanSampleProvider(new Ones(1), hasPan: true);
        _ = Read(whole, 1);
        _ = Read(parts, 1);

        //Act
        (whole.Volume, parts.Volume) = (0.2f, 0.2f);
        float[] atOnce = Read(whole, 700);
        float[] inParts = [.. Enumerable.Range(0, 100).SelectMany(_ => Read(parts, 7))];

        //Assert
        inParts.Should().Equal(atOnce);
    }

    private static float[] Read(VolumeAndPanSampleProvider sound, int frames)
    {
        var buffer = new float[frames * sound.WaveFormat.Channels];
        sound.Read(buffer).Should().Be(buffer.Length);
        return buffer;
    }

    private static float LargestStepOf(float[] stereo)
    {
        float largest = 0f;
        for (int i = 2; i < stereo.Length; i++)
            largest = Math.Max(largest, Math.Abs(stereo[i] - stereo[i - 2]));
        return largest;
    }

    private sealed class Ones(int channels) : ISampleProvider
    {
        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(Rate, channels);

        public int Read(Span<float> buffer)
        {
            buffer.Fill(1f);
            return buffer.Length;
        }
    }
}
