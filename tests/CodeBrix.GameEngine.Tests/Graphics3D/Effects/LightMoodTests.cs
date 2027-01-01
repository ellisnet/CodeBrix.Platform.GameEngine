using System;
using System.Numerics;
using CodeBrix.GameEngine.Graphics3D.Effects;
using CodeBrix.GraphicsCore.Graphics3D;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests.Graphics3D.Effects;

/// <summary>Validates <see cref="LightMood"/> and <see cref="MoodSky"/>.</summary>
public class LightMoodTests
{
    [Fact]
    public void a_blend_has_the_two_moods_at_its_ends()
    {
        //Arrange
        LightMood day = LightMood.Day;
        LightMood night = LightMood.Night;

        //Act
        LightMood first = LightMood.Between(day, night, -1f);
        LightMood last = LightMood.Between(day, night, 2f);

        //Assert
        foreach (var property in typeof(LightMood).GetProperties())
        {
            if (!property.CanWrite)
                continue;

            property.GetValue(first).Should().Be(property.GetValue(day), property.Name);
            property.GetValue(last).Should().Be(property.GetValue(night), property.Name);
        }
    }

    [Fact]
    public void the_sun_moves_over_the_sky_between_two_moods_of_the_day()
    {
        //Arrange
        LightMood day = LightMood.Day;
        LightMood sunset = LightMood.Sunset;

        //Act
        LightMood middle = LightMood.Between(day, sunset, 0.5f);

        //Assert
        middle.LightDirection.Length().Should().BeApproximately(1f, 1e-4f);
        middle.LightDirection.Y.Should().BeGreaterThan(day.LightDirection.Y);
        middle.LightDirection.Y.Should().BeLessThan(sunset.LightDirection.Y);
        middle.LightIntensity.Should().BeGreaterThan(1f);
        middle.ZenithColor.Z.Should().BeLessThan(day.ZenithColor.Z);
        middle.ZenithColor.Z.Should().BeGreaterThan(sunset.ZenithColor.Z);
    }

    [Fact]
    public void the_sun_is_out_before_the_moon_comes_up()
    {
        //Arrange
        LightMood sunset = LightMood.Sunset;
        LightMood night = LightMood.Night;

        //Act
        LightMood early = LightMood.Between(sunset, night, 0.25f);
        LightMood middle = LightMood.Between(sunset, night, 0.5f);
        LightMood late = LightMood.Between(sunset, night, 0.75f);

        //Assert
        early.LightDirection.Should().Be(sunset.LightDirection);
        early.LightIntensity.Should().BeApproximately(sunset.LightIntensity / 2f, 1e-4f);
        early.IsMoon.Should().BeFalse();
        middle.LightIntensity.Should().Be(0f);
        middle.DiscStrength.Should().Be(0f);
        late.LightDirection.Should().Be(night.LightDirection);
        late.IsMoon.Should().BeTrue();
        late.LightIntensity.Should().BeApproximately(night.LightIntensity / 2f, 1e-4f);
    }

    [Fact]
    public void each_call_gives_a_new_mood_and_a_blend_allocates_nothing()
    {
        //Arrange
        LightMood day = LightMood.Day;
        LightMood night = LightMood.Night;
        var mood = new LightMood();
        mood.SetBetween(day, night, 0.3f);

        //Act
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int step = 0; step < 100; step++)
            mood.SetBetween(day, night, step * 0.01f);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        day.LightIntensity = 99f;

        //Assert
        allocated.Should().Be(0);
        LightMood.Day.LightIntensity.Should().NotBe(99f);
    }

    [Fact]
    public void a_mood_gives_its_light_to_a_scene_even_with_values_that_make_no_sense()
    {
        //Arrange
        var lighting = new SceneLighting();
        var broken = new LightMood
        {
            LightDirection = Vector3.Zero, LightColor = new Vector3(float.NaN), LightIntensity = -1f, EnvironmentIntensity = float.NaN, AirLight = new Vector3(-1f),
        };

        //Act
        LightMood.Night.ApplyTo(lighting);
        float intensity = lighting.LightIntensity;
        broken.ApplyTo(lighting);

        //Assert
        intensity.Should().Be(0.24f);
        lighting.LightDirection.Should().Be(-Vector3.UnitY);
        lighting.LightIntensity.Should().Be(0f);
        lighting.EnvironmentIntensity.Should().Be(0f);
        lighting.LightColor.R.Should().Be(0f);
        lighting.AmbientColor.R.Should().Be(0f);
    }

    [Fact]
    public void the_sky_is_made_anew_only_when_the_mood_changes_and_not_for_every_picture()
    {
        //Arrange
        using var stage = new EffectStage();
        using var sky = new MoodSky(stage.Graphics, 32);
        LightMood day = LightMood.Day;
        LightMood sunset = LightMood.Sunset;
        var mood = new LightMood();

        //Act
        mood.SetBetween(day, sunset, 0f);
        bool first = sky.Update(mood, 0f);
        for (int picture = 0; picture < 60; picture++)
            sky.Update(mood, 1f / 60f);
        int atRest = sky.BuildCount;
        for (int picture = 1; picture <= 60; picture++)
        {
            mood.SetBetween(day, sunset, picture / 60f);
            sky.Update(mood, 1f / 60f);
        }

        int whileChanging = sky.BuildCount - atRest;
        sky.Update(mood, 1f);
        sky.Update(mood, 1f);

        //Assert - the last state is always shown in the end.
        first.Should().BeTrue();
        atRest.Should().Be(1);
        whileChanging.Should().BeInRange(5, 11);
        (sky.BuildCount - atRest - whileChanging).Should().BeInRange(0, 1);
        sky.Environment.Should().NotBeNull();
        stage.Error.Should().BeNull();
    }
}
