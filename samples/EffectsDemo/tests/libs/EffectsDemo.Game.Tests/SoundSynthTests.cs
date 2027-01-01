using System;
using System.Linq;
using System.Runtime.InteropServices;
using EffectsDemo.Game.Hosting;
using EffectsDemo.Game.Play;
using SilverAssertions;
using Xunit;

namespace EffectsDemo.Game.Tests;

/// <summary>Tests for the sounds that are made in code.</summary>
public class SoundSynthTests
{
    private static short[] Values(byte[] wav) => MemoryMarshal.Cast<byte, short>(wav.AsSpan(44)).ToArray();

    private static double Loudness(short[] sound, float from, float to)
    {
        short[] part = sound[(int)(from * SoundSynth.Rate)..(int)(to * SoundSynth.Rate)];
        return Math.Sqrt(part.Average(value => (double)value * value)) / short.MaxValue;
    }

    [Fact]
    public void The_hiss_lasts_until_the_log_goes_off_and_gets_stronger()
    {
        //Act
        short[] sound = Values(SoundSynth.Hiss());

        //Assert
        sound.Length.Should().Be((int)(WetLog.Seconds * SoundSynth.Rate));
        Loudness(sound, 0f, 0.3f).Should().BeLessThan(0.001);
        Loudness(sound, 1.7f, 2.5f).Should().BeGreaterThan(0.01);
        Loudness(sound, 4f, 4.5f).Should().BeGreaterThan(Loudness(sound, 1.7f, 2.5f) * 1.3);
        MathF.Abs(sound[^1]).Should().BeLessThan(50f);
    }

    [Fact]
    public void The_bang_is_loud_at_once_and_ends_softly_without_being_cut_off()
    {
        //Act
        short[] sound = Values(SoundSynth.Bang());

        //Assert
        Loudness(sound, 0f, 0.15f).Should().BeGreaterThan(0.3);
        Loudness(sound, 2f, 3f).Should().BeLessThan(0.1);
        Loudness(sound, 2f, 3f).Should().BeGreaterThan(0.001);
        sound.Count(value => Math.Abs((int)value) >= 32000).Should().BeLessThan(50);
        MathF.Abs(sound[^1]).Should().BeLessThan(50f);
    }
}
