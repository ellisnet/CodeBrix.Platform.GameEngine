using System;
using System.Linq;
using EffectsDemo.Game.Settings;
using EffectsDemo.Game.Tour;
using SilverAssertions;
using Xunit;

namespace EffectsDemo.Game.Tests;

/// <summary>Tests for the lines of the panel.</summary>
public class PanelTests
{
    private static PanelItem Line(string title) => Panel.Items.Single(item => item.Title == title);

    [Fact]
    public void Every_line_has_its_own_plain_name()
    {
        //Assert
        Panel.Items.Select(item => item.Title).Distinct().Count().Should().Be(Panel.Items.Count);
        foreach (PanelItem item in Panel.Items)
            (item.Title + item.Group + item.ActionText + string.Concat(item.Words)).All(character => character is >= ' ' and <= '~').Should().BeTrue(item.Title);
    }

    [Fact]
    public void Lines_with_the_same_heading_stand_together()
    {
        //Act
        int headings = Panel.Items.Where((item, index) => index == 0 || Panel.Items[index - 1].Group != item.Group).Count();

        //Assert
        headings.Should().Be(Panel.Items.Select(item => item.Group).Distinct().Count());
    }

    [Fact]
    public void Every_setting_can_be_changed_with_the_panel()
    {
        foreach (PanelItem item in Panel.Items.Where(item => item.Kind != PanelItemKind.Action))
        {
            //Arrange
            var settings = new DemoSettings();
            float other = item.Get(settings) == item.Lowest ? item.Highest : item.Lowest;

            //Act
            DemoSettings changed = item.Set(settings, other);

            //Assert
            item.Get(changed).Should().Be(other, item.Title);
            item.Set(changed, item.Get(settings)).Should().Be(settings, item.Title);
        }

        // One line for each setting.
        Panel.Items.Count(item => item.Kind != PanelItemKind.Action).Should().Be(typeof(DemoSettings).GetProperties().Length);
    }

    [Fact]
    public void A_choice_goes_round_and_says_its_words()
    {
        //Arrange
        PanelItem mood = Line("Mood");
        var settings = new DemoSettings { Mood = HourOfDay.Overcast };

        //Assert
        mood.Press(settings).Mood.Should().Be(HourOfDay.Day);
        mood.Change(new DemoSettings { Mood = HourOfDay.Day }, -1).Mood.Should().Be(HourOfDay.Overcast);
        mood.Text(settings).Should().Be("Overcast");
        Line("Look at").Text(new DemoSettings { LookAt = LookAt.HotSpring }).Should().Be("Hot spring");
    }

    [Fact]
    public void A_number_stops_at_its_limits_and_goes_on_whole_steps()
    {
        //Arrange
        PanelItem strength = Line("Strength");

        //Assert
        strength.Change(new DemoSettings { FireStrength = 0.98f }, 1).FireStrength.Should().Be(1f);
        strength.Change(new DemoSettings { FireStrength = 0f }, -3).FireStrength.Should().Be(0f);
        strength.Change(new DemoSettings { FireStrength = 0.52f }, 1).FireStrength.Should().BeApproximately(0.55f, 0.0001f);
        strength.Set(new DemoSettings(), 7f).FireStrength.Should().Be(1f);
        strength.Text(new DemoSettings { FireStrength = 0.55f }).Should().Be("55 %");
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void A_value_that_is_no_number_changes_nothing(float value)
    {
        foreach (PanelItem item in Panel.Items)
        {
            //Arrange
            var settings = new DemoSettings();

            //Act
            DemoSettings changed = item.Set(settings, value);

            //Assert
            changed.Should().Be(settings, item.Title);
        }
    }

    [Fact]
    public void The_tour_shows_every_mood_and_switches_everything_on_once()
    {
        //Arrange
        DemoSettings[] all = TourPlan.Steps.Select(step => step.Settings).ToArray();

        //Assert
        foreach (PanelItem item in Panel.Items.Where(item => item.Kind == PanelItemKind.Switch))
            all.Any(settings => item.Get(settings) == 1f).Should().BeTrue(item.Title);
        foreach (HourOfDay hour in Enum.GetValues<HourOfDay>())
            all.Any(settings => settings.Mood == hour).Should().BeTrue(hour.ToString());
        TourPlan.Steps.Any(step => step.BurstsEvery > 0f).Should().BeTrue();
        TourPlan.Steps.Any(step => step.WetLogAt > 0f).Should().BeTrue();
        TourPlan.Steps.Any(step => step.SparksEvery > 0f).Should().BeTrue();
        foreach (TourStep step in TourPlan.Steps)
            (step.Title + step.Text).All(character => character is >= ' ' and <= '~').Should().BeTrue(step.Title);
    }
}
