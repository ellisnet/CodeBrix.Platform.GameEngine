using System;
using System.Linq;
using System.Numerics;
using EffectsDemo.Game.Play;
using EffectsDemo.Game.Settings;
using EffectsDemo.Game.Tour;
using SilverAssertions;
using Xunit;

namespace EffectsDemo.Game.Tests;

/// <summary>Tests for what the demo does: the tour, the panel and the camera.</summary>
public class DemoRulesTests
{
    private const float Step = 1f / 60f;

    private static DemoState Run(DemoRules rules, float seconds, DemoInput input = default)
    {
        DemoState state = null;
        int steps = Math.Max(1, (int)MathF.Round(seconds / Step));
        for (int step = 0; step < steps; step++)
            state = rules.Step(input, Step);
        return state;
    }

    private static DemoRules AfterTheTour()
    {
        var rules = new DemoRules();
        rules.Touch();
        Run(rules, 1f);
        return rules;
    }

    [Fact]
    public void The_tour_runs_from_the_start_through_all_pictures_and_begins_again()
    {
        //Arrange
        var rules = new DemoRules();
        var seen = new bool[TourPlan.Steps.Count];

        //Act
        float all = TourPlan.Steps.Sum(step => step.Seconds);
        for (float time = 0f; time < all - 1f; time += 1f)
        {
            Run(rules, 1f);
            seen[rules.TourStep] = true;
        }

        Run(rules, 3f);

        //Assert
        seen.Should().AllSatisfy(one => one.Should().BeTrue());
        rules.TourStep.Should().Be(0);
        rules.Bursts.Should().BeGreaterThan(10);
        rules.Sparks.Should().BeGreaterThan(5);
    }

    [Fact]
    public void Everything_somebody_does_ends_the_tour()
    {
        DemoInput[] inputs =
        [
            new() { Look = new Vector2(0.5f, 0f) }, new() { Nearer = -1f }, new() { Select = 1 }, new() { Change = -1 }, new() { Press = true },
            new() { TogglePanel = true }, new() { Tour = true }, new() { Sparks = true }, new() { Burst = true }, new() { WetLog = true }, new() { ToggleOrbit = true },
        ];
        foreach (DemoInput input in inputs)
        {
            //Arrange
            var rules = new DemoRules();
            Run(rules, 2f);

            //Act
            rules.Step(input, Step);

            //Assert
            rules.IsTour.Should().BeFalse(input.ToString());
            rules.IsPanelHidden.Should().BeFalse();
            rules.Selected.Should().Be(0);
        }
    }

    [Fact]
    public void After_the_tour_its_picture_stays_to_go_on_with_it()
    {
        //Arrange
        var rules = new DemoRules();
        Run(rules, TourPlan.Steps[0].Seconds + 2f);

        //Act
        rules.Touch();
        DemoState state = Run(rules, 5f);

        //Assert
        state.Settings.Should().Be(TourPlan.Steps[1].Settings);
    }

    [Fact]
    public void A_tour_that_began_by_itself_gives_the_own_settings_back()
    {
        //Arrange
        DemoRules rules = AfterTheTour();
        rules.Set(Panel.Items.Single(item => item.Title == "Wind"), 0.9f);
        DemoSettings own = rules.Settings;
        Run(rules, DemoRules.IdleSeconds - 1f);
        rules.IsTour.Should().BeFalse();

        //Act
        Run(rules, 3f);
        bool began = rules.IsTour;
        DemoSettings shown = rules.Settings;
        rules.Touch();

        //Assert
        began.Should().BeTrue();
        shown.Should().NotBe(own);
        rules.IsTour.Should().BeFalse();
        rules.Settings.Should().Be(own);
    }

    [Fact]
    public void The_key_for_the_tour_starts_it_although_the_page_reports_the_same_press_too()
    {
        //Arrange
        DemoRules rules = AfterTheTour();

        //Act and assert: the key is read first, and the page comes later
        rules.Step(new DemoInput { Tour = true }, Step);
        rules.Touch();
        rules.Step(default, Step);
        rules.IsTour.Should().BeTrue();

        //Act and assert: the page comes first
        Run(rules, 1f);
        rules.Touch();
        rules.Step(new DemoInput { Tour = true }, Step);
        rules.IsTour.Should().BeFalse();
    }

    [Fact]
    public void Keys_choose_a_line_and_change_it()
    {
        //Arrange
        DemoRules rules = AfterTheTour();
        int mood = Panel.Items.ToList().FindIndex(item => item.Title == "Mood");

        //Act
        rules.Step(new DemoInput { Select = mood }, Step);
        rules.Step(new DemoInput { Change = 1 }, Step);

        //Assert
        rules.Selected.Should().Be(mood);
        rules.Settings.Mood.Should().Be(HourOfDay.Overcast);
        rules.Step(new DemoInput { Select = -mood - 1 }, Step);
        rules.Selected.Should().Be(Panel.Items.Count - 1);
    }

    [Fact]
    public void A_hidden_panel_changes_nothing_unseen()
    {
        //Arrange
        DemoRules rules = AfterTheTour();
        rules.Step(new DemoInput { TogglePanel = true }, Step);
        DemoSettings before = rules.Settings;

        //Act
        rules.Step(new DemoInput { Select = 3, Change = 1, Press = true }, Step);

        //Assert
        rules.IsPanelHidden.Should().BeTrue();
        rules.Selected.Should().Be(0);
        rules.Settings.Should().Be(before);
        rules.IsTour.Should().BeFalse();
    }

    [Fact]
    public void Sparks_and_bursts_are_counted_for_the_picture()
    {
        //Arrange
        DemoRules rules = AfterTheTour();
        int sparks = rules.Sparks;
        int bursts = rules.Bursts;

        //Act
        rules.Press(Panel.Items.Single(item => item.Title == "Sparks"));
        rules.Press(Panel.Items.Single(item => item.Title == "Burst"));
        DemoState state = rules.Step(new DemoInput { Burst = true }, Step);

        //Assert
        state.Sparks.Should().Be(sparks + 1);
        state.Bursts.Should().Be(bursts + 2);
    }

    [Fact]
    public void A_wet_log_lies_on_the_fire_for_a_while_and_goes_off_once()
    {
        //Arrange
        DemoRules rules = AfterTheTour();
        PanelItem line = Panel.Items.Single(item => item.Title == "Wet log");
        rules.Set(Panel.Items.Single(item => item.Title == "Campfire"), 0f);

        //Act
        rules.Press(line);
        rules.Press(line);
        DemoState lying = Run(rules, WetLog.Seconds - 0.2f);
        DemoState after = Run(rules, 0.5f);
        DemoState later = Run(rules, 10f);

        //Assert
        lying.Settings.Fire.Should().BeTrue();
        lying.Log.IsThere.Should().BeTrue();
        lying.Log.Laid.Should().Be(1);
        lying.Log.Exploded.Should().Be(0);
        lying.Log.PopCount.Should().Be(WetLog.Pops.Count);
        after.Log.IsThere.Should().BeFalse();
        after.Log.Exploded.Should().Be(1);
        later.Log.Exploded.Should().Be(1);
    }

    [Fact]
    public void The_tour_lays_a_log_on_the_fire_once_in_its_picture()
    {
        //Arrange
        var rules = new DemoRules();

        //Act
        DemoState state = Run(rules, TourPlan.Steps.Sum(step => step.Seconds) - 1f);

        //Assert
        state.Log.Laid.Should().Be(TourPlan.Steps.Count(step => step.WetLogAt > 0f));
        state.Log.Exploded.Should().Be(state.Log.Laid);
        foreach (TourStep step in TourPlan.Steps.Where(step => step.WetLogAt > 0f))
            step.Seconds.Should().BeGreaterThan(step.WetLogAt + WetLog.Seconds + 8f);
    }

    [Fact]
    public void The_tour_leaves_the_sound_as_it_is()
    {
        //Arrange
        DemoRules rules = AfterTheTour();
        rules.Set(Panel.Items.Single(item => item.Title == "Sound"), 0f);

        //Act
        rules.StartTour();
        bool inTheTour = Run(rules, TourPlan.Steps[0].Seconds + 2f).Settings.Sound;
        rules.Touch();

        //Assert
        inTheTour.Should().BeFalse();
        rules.Settings.Sound.Should().BeFalse();
    }

    [Fact]
    public void The_light_of_a_blending_picture_goes_from_one_mood_to_the_other()
    {
        foreach (TourStep step in TourPlan.Steps)
        {
            //Assert
            step.SettingsAt(0f).Should().Be(step.Settings);
            step.SettingsAt(step.Seconds).Blend.Should().Be(step.LastBlend, step.Title);
        }

        TourPlan.Steps.Count(step => step.LastBlend != step.Settings.Blend).Should().BeGreaterThan(0);
    }

    [Fact]
    public void The_camera_goes_round_by_itself_and_stops_when_it_is_told()
    {
        //Arrange
        DemoRules rules = AfterTheTour();
        float first = rules.Step(default, Step).View.Heading;

        //Act
        float second = Run(rules, 2f).View.Heading;
        rules.Step(new DemoInput { ToggleOrbit = true }, Step);
        float third = Run(rules, 2f).View.Heading;
        float fourth = Run(rules, 2f).View.Heading;

        //Assert
        second.Should().BeGreaterThan(first + 0.1f);
        fourth.Should().BeApproximately(third, 0.0001f);
    }

    [Fact]
    public void The_camera_never_jumps()
    {
        //Arrange
        var rules = new DemoRules();
        CameraView before = rules.Step(default, Step).View;
        var random = new Random(5);

        for (int step = 0; step < 60 * 150; step++)
        {
            //Act
            if (step % 977 == 0)
                rules.Touch();
            if (step % 1500 == 0)
                rules.StartTour();
            DemoInput input = step % 700 < 30 ? new DemoInput { Look = new Vector2(random.NextSingle(), random.NextSingle()), Nearer = random.NextSingle() - 0.5f } : default;
            CameraView view = rules.Step(input, Step).View;

            //Assert
            MathF.Abs(view.Heading - before.Heading).Should().BeLessThan(0.1f);
            MathF.Abs(view.Pitch - before.Pitch).Should().BeLessThan(0.05f);
            MathF.Abs(view.Distance - before.Distance).Should().BeLessThan(0.3f);
            before = view;
        }
    }

    [Fact]
    public void The_camera_stays_within_its_limits_and_forgets_what_is_no_number()
    {
        //Arrange
        DemoRules rules = AfterTheTour();

        //Act
        rules.Turn(float.NaN, 1f);
        rules.MoveNearer(float.NaN);
        rules.Turn(0f, 50f);
        rules.MoveNearer(50f);
        CameraView near = Run(rules, 3f).View;
        rules.Turn(0f, -50f);
        rules.MoveNearer(-50f);
        CameraView far = Run(rules, 3f).View;

        //Assert
        near.Distance.Should().BeApproximately(CameraRig.Nearest, 0.01f);
        near.Pitch.Should().BeLessThan(MathF.PI / 2f);
        far.Distance.Should().BeApproximately(CameraRig.Farthest, 0.01f);
        far.Pitch.Should().BeGreaterThan(0f);
    }

    [Fact]
    public void Turning_to_the_right_makes_the_heading_smaller()
    {
        //Arrange
        DemoRules rules = AfterTheTour();
        rules.Step(new DemoInput { ToggleOrbit = true }, Step);
        CameraView before = Run(rules, 1f).View;

        //Act
        CameraView after = Run(rules, 0.5f, new DemoInput { Look = new Vector2(1f, 1f) }).View;

        //Assert
        after.Heading.Should().BeLessThan(before.Heading);
        after.Pitch.Should().BeLessThan(before.Pitch);
    }
}
