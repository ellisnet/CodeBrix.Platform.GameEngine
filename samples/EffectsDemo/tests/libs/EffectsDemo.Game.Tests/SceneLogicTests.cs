using System;
using System.Linq;
using System.Numerics;
using CodeBrix.GameEngine.Graphics3D.Effects;
using EffectsDemo.Game.Scene;
using EffectsDemo.Game.Settings;
using SilverAssertions;
using Xunit;

namespace EffectsDemo.Game.Tests;

/// <summary>Tests for the light that follows the settings, and for the place.</summary>
public class SceneLogicTests
{
    private const float Frame = 1f / 60f;

    private static void Run(SoftMood mood, DemoSettings settings, float seconds)
    {
        for (float time = 0f; time < seconds; time += Frame)
            mood.Update(settings, Frame);
    }

    [Fact]
    public void The_first_light_is_there_at_once()
    {
        //Arrange
        var mood = new SoftMood();

        //Act
        mood.Update(new DemoSettings { Mood = HourOfDay.Sunset }, 0f);

        //Assert
        mood.Mood.LightColor.Should().Be(LightMood.Sunset.LightColor);
        mood.Mood.ZenithColor.Should().Be(LightMood.Sunset.ZenithColor);
    }

    [Fact]
    public void Another_mood_comes_softly()
    {
        //Arrange
        var mood = new SoftMood();
        mood.Update(new DemoSettings { Mood = HourOfDay.Night }, Frame);
        var day = new DemoSettings { Mood = HourOfDay.Day };
        float night = mood.Mood.HorizonColor.Length();
        float longest = 0f;

        //Act
        for (int step = 0; step < 240; step++)
        {
            Vector3 before = mood.Mood.HorizonColor;
            mood.Update(day, Frame);
            longest = MathF.Max(longest, Vector3.Distance(before, mood.Mood.HorizonColor));
        }

        //Assert
        mood.Mood.HorizonColor.Should().Be(LightMood.Day.HorizonColor);
        mood.Mood.LightIntensity.Should().BeApproximately(LightMood.Day.LightIntensity, 0.001f);
        longest.Should().BeLessThan((LightMood.Day.HorizonColor.Length() - night) * 0.03f);
    }

    [Fact]
    public void The_slider_leads_from_one_mood_to_the_other()
    {
        //Arrange
        var mood = new SoftMood();
        var settings = new DemoSettings { Mood = HourOfDay.Sunset, BlendTo = HourOfDay.Night };
        mood.Update(settings, Frame);

        //Act
        Run(mood, settings with { Blend = 0.5f }, 2f);
        LightMood half = mood.Mood.Clone();
        Run(mood, settings with { Blend = 1f }, 2f);

        //Assert
        half.ZenithColor.Should().Be(LightMood.Between(LightMood.Sunset, LightMood.Night, 0.5f).ZenithColor);
        mood.Mood.ZenithColor.Should().Be(LightMood.Night.ZenithColor);
        mood.Mood.IsMoon.Should().BeTrue();
    }

    [Fact]
    public void The_second_mood_does_not_matter_without_a_blend()
    {
        //Arrange
        var mood = new SoftMood();
        mood.Update(new DemoSettings { Mood = HourOfDay.Night, BlendTo = HourOfDay.Day }, Frame);

        //Act
        mood.Update(new DemoSettings { Mood = HourOfDay.Night, BlendTo = HourOfDay.Overcast }, Frame);

        //Assert
        mood.Mood.ZenithColor.Should().Be(LightMood.Night.ZenithColor);
    }

    [Fact]
    public void The_places_of_the_demo_are_always_the_same_and_nothing_stands_in_the_water()
    {
        //Act
        PlacedThing[] things = DemoPlace.Things().ToArray();

        //Assert
        things.SequenceEqual(DemoPlace.Things()).Should().BeTrue();
        things.All(thing => Vector2.Distance(thing.Place, DemoPlace.Spring) > DemoPlace.SpringRadius).Should().BeTrue();
        things.Where(thing => thing.Model.StartsWith("tree", StringComparison.Ordinal) && thing.Model != "tree-log-small")
            .All(thing => Vector2.Distance(thing.Place, DemoPlace.Cabin) > 4f).Should().BeTrue();
    }
}
