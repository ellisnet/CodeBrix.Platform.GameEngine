using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.Platform.GameEngine.Drawing;
using CodeBrix.Platform.GameEngine.Drawing.Animation;
using CodeBrix.Platform.GameEngine.Drawing.Sprites;
using CodeBrix.Platform.GameEngine.Drawing.Tilesheets;
using CodeBrix.Platform.GameEngine.Scenes;
using CodeBrix.Platform.GameEngine.Timers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Platform.GameEngine.Tests; //was previously: Gondwana.Tests;

/// <summary>
/// A sprite that is bound to a state machine plays the animation of its state and those of the transitions,
/// changes its state by itself where the rules say so, and is as it was after a save and a load.
/// </summary>
public class AnimationStateMachineTests : IDisposable
{
    private const string MachineKey = "test.locomotion";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"ge_states_{Guid.NewGuid():N}");
    private readonly Tilesheet _sheet;
    private readonly Scene _scene = new() { ID = "states" };
    private readonly SceneLayer _layer;

    /// <summary>Creates a sheet of four frames and a clock that only the tests move.</summary>
    public AnimationStateMachineTests()
    {
        Directory.CreateDirectory(_folder);
        TilesheetRegistry.Instance.Clear();
        Cycle.ClearAllAnimationCycles();
        EngineSimulationClock.BeginTimerDriven(0);

        string path = Path.Combine(_folder, "sheet.png");
        using (var bitmap = new GfxBitmap(64, 16))
        using (var image = GfxImage.FromBitmap(bitmap))
        using (var data = image.Encode(GfxEncodedImageFormat.Png, 100))
            File.WriteAllBytes(path, data.ToArray());

        _sheet = TilesheetRegistry.Instance.LoadFromImageFile("states_sheet", path);
        _sheet.DefaultRegion.TileSize = new Size(16, 16);
        _layer = _scene.AddLayer(4, 1, 16, 16);
    }

    /// <summary>Clears the global registries and gives the engine its clock back.</summary>
    public void Dispose()
    {
        SpriteManager.Instance.ClearImmediate();
        Tile.TilesAnimating.Clear();
        AnimationStateMachine.Unregister(MachineKey);
        Cycle.ClearAllAnimationCycles();
        Scene.ClearAllScenes();
        TilesheetRegistry.Instance.Clear();
        EngineSimulationClock.UseWallClock();
        Directory.Delete(_folder, recursive: true);
        GC.SuppressFinalize(this);
    }

    private Cycle NewCycle(string key, CycleType type, params int[] frames)
        => new(new FrameSequence(frames.Select(x => new Frame(_sheet, x, 0)).ToList()) { SequenceCycleType = type }, 0.1, key);

    private Sprite NewSprite() => SpriteManager.Instance.CreateSprite(_layer, new Frame(_sheet, 3, 0));

    // What the engine does in every cycle.
    private static void At(double seconds)
    {
        long tick = (long)(seconds * HighResTimer.TicksPerSecond);
        EngineSimulationClock.SetTimerDrivenTick(tick);

        for (int i = 0; i < Tile.TilesAnimating.Count; i++)
            Tile.TilesAnimating[i].TileAnimator.CycleAnimation(tick);
    }

    private static string Playing(Sprite sprite)
        => sprite.TileAnimator.IsCycling ? sprite.TileAnimator.CurrentCycle.CycleKey : "-";

    // Idle keeps its frame; Idle to Walk plays "rise" (0, 1) and "step" (2), Walk to Hurt plays "step".
    private static AnimationStateMachineDefinition LocomotionRules() => new()
    {
        Key = MachineKey,
        DefaultState = "Idle",
        States = [new() { Name = "Idle" }, new() { Name = "Walk", AnimationKey = "walk" }, new() { Name = "Hurt" }],
        Transitions =
        [
            new() { From = "Idle", To = "Walk", AnimationKeys = ["rise", "step"] },
            new() { From = "Walk", To = "Hurt", AnimationKeys = ["step"] }
        ]
    };

    private AnimationStateMachine NewLocomotion()
    {
        NewCycle("walk", CycleType.Repeating, 2, 3);
        NewCycle("rise", CycleType.Simple, 0, 1);
        NewCycle("step", CycleType.Simple, 2);
        NewCycle("rest", CycleType.Repeating, 3);

        return AnimationStateMachine.Register(new AnimationStateMachine(LocomotionRules()));
    }

    // Idle attacks on a trigger, and is idle again when the strike has ended.
    private AnimationStateMachineDefinition FighterRules(AnimationParameterKind? gate = null)
    {
        NewCycle("strike", CycleType.Simple, 0, 1);

        return new()
        {
            Key = MachineKey,
            DefaultState = "idle",
            States = [new() { Name = "idle" }, new() { Name = "attack", AnimationKey = "strike" }],
            Parameters =
            [
                new() { Name = "pressed", Kind = AnimationParameterKind.Trigger },
                new() { Name = "ready", Kind = AnimationParameterKind.Boolean },
                new() { Name = "speed", Kind = AnimationParameterKind.Number }
            ],
            Transitions =
            [
                new()
                {
                    From = "idle", To = "attack",
                    Conditions = [new() { Parameter = "pressed", Comparison = AnimationComparison.Triggered }]
                },
                new()
                {
                    From = "attack", To = "idle", Timing = AnimationTransitionTiming.OnCycleEnd,
                    Conditions = gate is null ? [] : [new() { Parameter = "ready", Comparison = AnimationComparison.IsTrue }]
                }
            ]
        };
    }

    #region playback

    [Fact]
    public void SetState_plays_the_animations_of_the_transition_and_then_that_of_the_state()
    {
        //Arrange
        var sprite = NewSprite();
        sprite.BindStateMachine(NewLocomotion());
        var shown = new List<string>();
        void Show() => shown.Add($"{Playing(sprite)} {sprite.CurrentFrame.XTile} {sprite.StateMachine!.IsTransitioning}");

        //Act
        Show();
        bool changed = sprite.SetState("WALK");
        bool again = sprite.SetState("Walk");
        Show();

        foreach (double time in new[] { 0.11, 0.21, 0.31, 0.41 })
        {
            At(time);
            Show();
        }

        //Assert
        changed.Should().BeTrue();
        again.Should().BeFalse("the sprite is in that state from the beginning of the transition");
        sprite.CurrentState.Should().Be("Walk");
        shown.Should().Equal("- 3 False", "rise 0 True", "rise 1 True", "step 2 True", "walk 2 False", "walk 3 False");
    }

    [Fact]
    public void An_update_that_is_late_goes_through_all_animations_that_have_ended()
    {
        //Arrange
        var sprite = NewSprite();
        sprite.BindStateMachine(NewLocomotion());
        sprite.SetState("Walk");

        //Act - rise takes 0.2 s, step 0.1 s, and the second frame of walk begins at 0.4 s.
        At(0.45);

        //Assert
        Playing(sprite).Should().Be("walk");
        sprite.CurrentFrame.XTile.Should().Be(3);
    }

    [Fact]
    public void A_transition_can_be_interrupted_and_a_state_without_animation_keeps_the_last_frame()
    {
        //Arrange
        var sprite = NewSprite();
        sprite.BindStateMachine(NewLocomotion());
        var stops = new List<string>();
        sprite.TileAnimator.Stopped += e => stops.Add($"{e.Animator.CurrentCycle.CycleKey} {e.StopReason}");

        //Act
        sprite.SetState("Walk");
        sprite.SetState("Hurt");
        string between = Playing(sprite);
        At(0.11);
        string hurt = Playing(sprite);
        int hurtFrame = sprite.CurrentFrame.XTile;
        sprite.SetState("Walk");
        sprite.TileAnimator.StopAnimation();

        //Assert
        between.Should().Be("step");
        hurt.Should().Be("-");
        hurtFrame.Should().Be(2);
        stops.Should().Equal("rise Interrupted", "step Completed", "walk Stopped");
        sprite.CurrentState.Should().Be("Walk");
    }

    [Fact]
    public void Sprites_with_the_same_state_machine_do_not_disturb_each_other()
    {
        //Arrange
        var machine = NewLocomotion();
        var first = NewSprite();
        var second = NewSprite();
        first.BindStateMachine(machine, "Walk");
        second.BindStateMachine(machine);

        //Act
        At(0.11);
        second.SetState("Walk");

        //Assert
        (Playing(first), first.CurrentFrame.XTile).Should().Be(("walk", 3));
        (Playing(second), second.CurrentFrame.XTile).Should().Be(("rise", 0));
        first.StateMachine!.Definition.Should().BeSameAs(second.StateMachine!.Definition);
    }

    [Fact]
    public void A_finished_animation_takes_no_other_tile_its_turn()
    {
        //Arrange - the sprite after the one that changes its animation is due at the same time.
        var machine = NewLocomotion();
        var first = NewSprite();
        var second = NewSprite();
        first.BindStateMachine(machine);
        first.SetState("Walk");
        second.BindStateMachine(machine, "Walk");

        //Act
        At(0.21);

        //Assert
        Playing(first).Should().Be("step");
        second.CurrentFrame.XTile.Should().Be(2, "it has moved two frames on");
        Tile.TilesAnimating.Should().Equal(first, second);
    }

    [Fact]
    public void The_state_changes_while_the_animation_is_paused_and_its_first_frame_shows_afterwards()
    {
        //Arrange
        var sprite = NewSprite();
        sprite.BindStateMachine(NewLocomotion());
        sprite.PauseAnimation = true;

        //Act
        sprite.SetState("Walk");
        At(10);
        int paused = sprite.CurrentFrame.XTile;
        sprite.PauseAnimation = false;
        At(11);

        //Assert
        sprite.CurrentState.Should().Be("Walk");
        paused.Should().Be(3);
        sprite.CurrentFrame.XTile.Should().Be(0);
    }

    [Fact]
    public void A_bound_state_machine_has_precedence_over_NextCycle_and_hiding()
    {
        //Arrange
        var rest = NewCycle("rest", CycleType.Repeating, 3);
        var strike = new Cycle(new FrameSequence(new Frame(_sheet, 0, 0)), 0.1, "strike", hideTileOnCycleEnd: true) { NextCycle = rest };
        var sprite = NewSprite();
        sprite.Visible = true;
        sprite.BindStateMachine(new AnimationStateMachine(new()
        {
            Key = MachineKey, DefaultState = "attack", States = [new() { Name = "attack", AnimationKey = "strike" }]
        }));

        //Act
        At(0.11);

        //Assert
        sprite.Visible.Should().BeTrue();
        sprite.TileAnimator.IsCycling.Should().BeFalse();
        sprite.TileAnimator.CurrentCycle.CycleKey.Should().Be(strike.CycleKey);
        Tile.TilesAnimating.Should().BeEmpty();
    }

    [Theory]
    [InlineData("start")]
    [InlineData("cycle")]
    [InlineData("null")]
    [InlineData("unbind")]
    public void Another_animation_or_unbinding_takes_the_state_machine_off(string how)
    {
        //Arrange
        var sprite = NewSprite();
        sprite.BindStateMachine(NewLocomotion(), "Walk");
        var changes = RecordChanges(sprite);

        //Act
        switch (how)
        {
            case "start": sprite.TileAnimator.StartAnimation("rest"); break;
            case "cycle": sprite.TileAnimator.SetCurrentCycle("rest"); break;
            case "null": sprite.TileAnimator.CurrentCycle = null!; break;
            default: sprite.UnbindStateMachine(); break;
        }

        //Assert
        sprite.StateMachine.Should().BeNull();
        sprite.CurrentState.Should().BeNull();
        changes.Should().Equal("Walk>");
        Playing(sprite).Should().Be(how is "start" or "cycle" ? "rest" : "-");
        Tile.TilesAnimating.Count.Should().Be(how is "start" or "cycle" ? 1 : 0);
        ((Action)(() => sprite.SetState("Walk"))).Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void StartAnimation_begins_the_animation_of_the_state_again()
    {
        //Arrange
        var sprite = NewSprite();
        sprite.BindStateMachine(NewLocomotion(), "Walk", startAnimation: false);
        string before = Playing(sprite);

        //Act
        sprite.TileAnimator.StartAnimation();
        At(0.11);
        int second = sprite.CurrentFrame.XTile;
        sprite.TileAnimator.StartAnimation();

        //Assert
        before.Should().Be("-");
        second.Should().Be(3);
        (Playing(sprite), sprite.CurrentFrame.XTile, sprite.CurrentState).Should().Be(("walk", 2, "Walk"));
    }

    #endregion playback

    #region rules

    [Fact]
    public void A_trigger_starts_the_attack_and_its_end_leads_back()
    {
        //Arrange
        var machine = new AnimationStateMachine(FighterRules());
        var fighter = NewSprite();
        var other = NewSprite();
        fighter.BindStateMachine(machine);
        other.BindStateMachine(machine);
        var changes = RecordChanges(fighter);
        var otherChanges = RecordChanges(other);

        //Act
        fighter.StateMachine!.Trigger("PRESSED");
        int beforeUpdate = changes.Count;
        At(1);
        At(1.11);
        string? during = fighter.CurrentState;
        At(1.21);
        At(2);

        //Assert
        beforeUpdate.Should().Be(0);
        during.Should().Be("attack");
        changes.Should().Equal("idle>attack", "attack>idle");
        otherChanges.Should().BeEmpty();
    }

    [Fact]
    public void A_condition_can_hold_back_the_way_out_of_an_ended_animation()
    {
        //Arrange
        var sprite = NewSprite();
        sprite.BindStateMachine(new AnimationStateMachine(FighterRules(AnimationParameterKind.Boolean)), "attack");

        //Act
        At(0.21);
        string? held = sprite.CurrentState;
        sprite.StateMachine!.SetBoolean("ready", true);
        At(0.22);

        //Assert
        held.Should().Be("attack");
        sprite.CurrentState.Should().Be("idle");
    }

    [Fact]
    public void Stopping_an_animation_is_not_its_end()
    {
        //Arrange
        var sprite = NewSprite();
        sprite.BindStateMachine(new AnimationStateMachine(FighterRules()), "attack");

        //Act
        sprite.TileAnimator.StopAnimation();
        At(5);

        //Assert
        sprite.CurrentState.Should().Be("attack");
        sprite.TileAnimator.IsCycling.Should().BeFalse();
    }

    [Fact]
    public void The_highest_priority_wins_then_the_order_and_only_the_winner_uses_its_trigger()
    {
        //Arrange
        var rules = new AnimationStateMachineDefinition
        {
            Key = MachineKey,
            DefaultState = "Closed",
            States = [new() { Name = "Closed" }, new() { Name = "Open" }, new() { Name = "Locked" }],
            Parameters =
            [
                new() { Name = "open", Kind = AnimationParameterKind.Trigger },
                new() { Name = "lock", Kind = AnimationParameterKind.Boolean },
                new() { Name = "distance", Kind = AnimationParameterKind.Number }
            ],
            Transitions =
            [
                new() { From = "Closed", To = "Open", Conditions = [new() { Parameter = "open", Comparison = AnimationComparison.Triggered }] },
                new() { From = "Closed", To = "Locked", Priority = 1, Conditions = [new() { Parameter = "lock", Comparison = AnimationComparison.IsTrue }] },
                new()
                {
                    From = "Locked", To = "Open",
                    Conditions =
                    [
                        new() { Parameter = "open", Comparison = AnimationComparison.Triggered },
                        new() { Parameter = "distance", Comparison = AnimationComparison.Less, Value = 10 }
                    ]
                }
            ]
        };
        var ranked = NewSprite();
        ranked.BindStateMachine(new AnimationStateMachine(rules));
        rules.Transitions[1].Priority = 0;
        var ordered = NewSprite();
        ordered.BindStateMachine(new AnimationStateMachine(rules));

        foreach (var sprite in new[] { ranked, ordered })
        {
            sprite.StateMachine!.Trigger("open");
            sprite.StateMachine!.SetBoolean("lock", true);
            sprite.StateMachine!.SetNumber("distance", 100);
        }

        //Act
        At(1);
        string? first = ranked.CurrentState;
        At(2);
        string? tooFar = ranked.CurrentState;
        ranked.StateMachine!.SetNumber("distance", 5);
        At(3);

        //Assert
        first.Should().Be("Locked");
        tooFar.Should().Be("Locked");
        ranked.CurrentState.Should().Be("Open", "the trigger was still set");
        ordered.CurrentState.Should().Be("Open");
    }

    [Theory]
    [InlineData(AnimationComparison.Equal, 5, true)]
    [InlineData(AnimationComparison.NotEqual, 5, false)]
    [InlineData(AnimationComparison.Less, 5, false)]
    [InlineData(AnimationComparison.Less, 4, true)]
    [InlineData(AnimationComparison.LessOrEqual, 5, true)]
    [InlineData(AnimationComparison.Greater, 5, false)]
    [InlineData(AnimationComparison.Greater, 6, true)]
    [InlineData(AnimationComparison.GreaterOrEqual, 5, true)]
    public void Numbers_are_compared_as_asked(AnimationComparison comparison, double speed, bool changes)
    {
        //Arrange
        var rules = FighterRules();
        rules.Transitions[0].Conditions = [new() { Parameter = "speed", Comparison = comparison, Value = 5 }];
        var sprite = NewSprite();
        sprite.BindStateMachine(new AnimationStateMachine(rules));

        //Act
        sprite.StateMachine!.SetNumber("speed", speed);
        At(1);

        //Assert
        sprite.CurrentState.Should().Be(changes ? "attack" : "idle");
    }

    [Fact]
    public void Nothing_changes_by_itself_before_the_binding_is_started_or_after_it_is_taken_off()
    {
        //Arrange
        var rules = FighterRules();
        rules.Transitions[0].Conditions = [];
        rules.Transitions[0].Timing = AnimationTransitionTiming.Automatic;
        var sprite = NewSprite();
        sprite.BindStateMachine(new AnimationStateMachine(rules), startAnimation: false);

        //Act
        At(1);
        string? waiting = sprite.CurrentState;
        sprite.TileAnimator.StartAnimation();
        At(2);
        string? started = sprite.CurrentState;
        sprite.UnbindStateMachine();

        //Assert
        waiting.Should().Be("idle");
        started.Should().Be("attack");
        Tile.TilesAnimating.Should().BeEmpty();
    }

    [Fact]
    public void Wrong_names_kinds_and_values_are_refused_and_change_nothing()
    {
        //Arrange
        var machine = new AnimationStateMachine(FighterRules());
        var sprite = NewSprite();
        sprite.BindStateMachine(machine);
        Action[] wrong =
        [
            () => sprite.SetState("missing"),
            () => sprite.BindStateMachine(machine, "missing"),
            () => sprite.StateMachine!.SetNumber("pressed", 1),
            () => sprite.StateMachine!.SetBoolean("missing", true),
            () => sprite.StateMachine!.SetNumber("speed", double.NaN)
        ];

        //Act
        int refused = wrong.Count(action => Record.Exception(action) is ArgumentException);

        //Assert
        refused.Should().Be(wrong.Length);
        sprite.CurrentState.Should().Be("idle");
    }

    #endregion rules

    #region events

    private static List<string> RecordChanges(Sprite sprite)
    {
        var changes = new List<string>();
        sprite.StateChanged += e => changes.Add($"{e.PreviousState}>{e.CurrentState}");

        return changes;
    }

    [Fact]
    public void Every_change_is_told_once_and_before_its_first_animation()
    {
        //Arrange
        var machine = NewLocomotion();
        var sprite = NewSprite();
        var changes = RecordChanges(sprite);
        sprite.TileAnimator.Started += e => changes.Add(e.Animator.CurrentCycle.CycleKey);

        //Act
        sprite.BindStateMachine(machine);
        sprite.SetState("Walk");
        At(0.31);
        sprite.BindStateMachine(machine, "walk", startAnimation: false);
        sprite.UnbindStateMachine();
        sprite.UnbindStateMachine();

        //Assert
        changes.Should().Equal(">Idle", "Idle>Walk", "rise", "step", "walk", "Walk>");
    }

    [Fact]
    public void A_state_that_a_handler_sets_has_precedence()
    {
        //Arrange
        var sprite = NewSprite();
        sprite.BindStateMachine(NewLocomotion());
        var started = new List<string>();
        sprite.TileAnimator.Started += e => started.Add(e.Animator.CurrentCycle.CycleKey);
        sprite.StateChanged += e =>
        {
            if (e.CurrentState == "Walk")
                e.Sprite.SetState("Hurt");
        };

        //Act
        sprite.SetState("Walk");

        //Assert
        sprite.CurrentState.Should().Be("Hurt");
        started.Should().Equal("step");
        Playing(sprite).Should().Be("step");
    }

    [Fact]
    public void A_handler_of_Stopped_can_set_another_state()
    {
        //Arrange
        var sprite = NewSprite();
        sprite.BindStateMachine(NewLocomotion());
        sprite.SetState("Walk");
        sprite.TileAnimator.Stopped += _ => sprite.SetState("Hurt");

        //Act
        At(0.21);
        string interrupted = Playing(sprite);
        At(0.32);

        //Assert
        interrupted.Should().Be("step");
        sprite.CurrentState.Should().Be("Hurt");
        sprite.TileAnimator.IsCycling.Should().BeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_state_machine_that_a_handler_binds_again_stays(bool start)
    {
        //Arrange
        var machine = NewLocomotion();
        var sprite = NewSprite();
        sprite.BindStateMachine(machine, "Walk");
        sprite.StateChanged += e =>
        {
            if (e.CurrentState is null)
                sprite.BindStateMachine(machine, "Walk");
        };

        //Act
        if (start)
            sprite.TileAnimator.StartAnimation("rest");
        else
            sprite.TileAnimator.SetCurrentCycle("rest");

        //Assert
        sprite.CurrentState.Should().Be("Walk");
        Playing(sprite).Should().Be("walk");
    }

    [Fact]
    public void A_handler_can_remove_the_sprite()
    {
        //Arrange
        var sprite = NewSprite();
        sprite.BindStateMachine(NewLocomotion());
        sprite.StateChanged += e => e.Sprite.DisposeImmediate();

        //Act
        sprite.SetState("Walk");

        //Assert
        Tile.TilesAnimating.Should().BeEmpty();
        ((Action)(() => sprite.SetState("Hurt"))).Should().Throw<ObjectDisposedException>();
    }

    [Fact]
    public void A_handler_that_throws_leaves_the_animation_of_the_new_state()
    {
        //Arrange
        var sprite = NewSprite();
        sprite.BindStateMachine(NewLocomotion());
        sprite.StateChanged += _ => throw new InvalidOperationException("handler");

        //Act
        Action act = () => sprite.SetState("Walk");

        //Assert
        act.Should().Throw<InvalidOperationException>();
        (sprite.CurrentState, Playing(sprite)).Should().Be(("Walk", "rise"));
    }

    [Fact]
    public void Stopped_tells_without_a_state_machine_too_why()
    {
        //Arrange
        NewLocomotion();
        var sprite = NewSprite();
        var reasons = new List<AnimationStopReason?>();
        sprite.TileAnimator.Stopped += e => reasons.Add(e.StopReason);

        //Act
        sprite.TileAnimator.StartAnimation("step");
        At(0.11);
        sprite.TileAnimator.StartAnimation("walk");
        sprite.TileAnimator.StopAnimation();

        //Assert
        reasons.Should().Equal(AnimationStopReason.Completed, AnimationStopReason.Stopped);
    }

    #endregion events

    #region definition and registry

    [Fact]
    public void A_wrong_description_is_refused_with_all_its_faults()
    {
        //Arrange
        NewLocomotion();
        var rules = LocomotionRules();
        rules.DefaultState = "nowhere";
        rules.States.Add(new() { Name = "iDLe" });
        rules.Parameters.Add(new() { Name = "speed", Kind = AnimationParameterKind.Number });
        rules.Transitions[0].Conditions = [new() { Parameter = "speed", Comparison = AnimationComparison.IsTrue }];
        rules.Transitions[1].Conditions = [new() { Parameter = "speed", Comparison = AnimationComparison.Less }];
        rules.Transitions.Add(new() { From = "idle", To = "WALK" });
        rules.Transitions.Add(new() { From = "Walk", To = "Walk" });
        rules.Transitions.Add(new() { From = "Walk", To = "missing" });
        rules.Transitions.Add(new() { From = "Hurt", To = "Idle", Timing = AnimationTransitionTiming.OnCycleEnd });

        //Act
        var act = () => new AnimationStateMachine(rules);

        //Assert
        string message = act.Should().Throw<ArgumentException>().Which.Message;
        message.Should().Contain("DefaultState").And.Contain("duplicate state name 'iDLe'")
            .And.Contain("does not fit it, 'speed'").And.Contain("invalid value").And.Contain("is there twice")
            .And.Contain("leads back").And.Contain("to 'missing'").And.Contain("waits for the end");
    }

    [Fact]
    public void A_cycle_that_is_missing_or_never_ends_is_refused()
    {
        //Arrange
        NewLocomotion();
        var missing = LocomotionRules();
        missing.States[0].AnimationKey = "absent";
        var endless = LocomotionRules();
        endless.Transitions[0].AnimationKeys = ["walk"];
        var timeless = LocomotionRules();
        timeless.Transitions[0].AnimationKeys = ["still"];
        NewCycle("still", CycleType.Simple, 0).ThrottleTime = 0;

        //Act
        var messages = new[] { missing, endless, timeless }
            .Select(rules => Record.Exception(() => new AnimationStateMachine(rules))?.Message).ToArray();

        //Assert
        messages[0].Should().Contain("no cycle 'absent'");
        messages[1].Should().Contain("'walk' has to end");
        messages[2].Should().Contain("no display time");
    }

    [Fact]
    public void A_cycle_registered_later_is_used_if_it_can_be()
    {
        //Arrange
        var sprite = NewSprite();
        sprite.BindStateMachine(NewLocomotion());
        NewCycle("rise", CycleType.Repeating, 3);
        NewCycle("walk", CycleType.Repeating, 1);

        //Act
        sprite.SetState("Walk");
        int rise = sprite.CurrentFrame.XTile;
        At(0.31);

        //Assert
        rise.Should().Be(0, "an endless cycle cannot take the place of one that has to end");
        (Playing(sprite), sprite.CurrentFrame.XTile).Should().Be(("walk", 1));
    }

    [Fact]
    public void The_registry_finds_state_machines_without_regard_to_case_and_replaces_them()
    {
        //Arrange
        var first = NewLocomotion();
        var sprite = NewSprite();
        sprite.BindStateMachine(first);

        //Act
        var second = AnimationStateMachine.Register(new AnimationStateMachine(LocomotionRules()));
        var found = AnimationStateMachine.Get(MachineKey.ToUpperInvariant());
        bool removed = AnimationStateMachine.Unregister(MachineKey);
        bool isStillThere = AnimationStateMachine.TryGet(MachineKey, out _);
        Action act = () => AnimationStateMachine.Get(MachineKey);

        //Assert
        found.Should().BeSameAs(second);
        removed.Should().BeTrue();
        isStillThere.Should().BeFalse();
        act.Should().Throw<KeyNotFoundException>();
        sprite.StateMachine!.Definition.Should().BeSameAs(first);
    }

    #endregion definition and registry

    #region clones and saves

    [Fact]
    public void A_clone_has_the_state_and_the_inputs_of_its_own()
    {
        //Arrange
        var sprite = NewSprite();
        sprite.BindStateMachine(new AnimationStateMachine(FighterRules(AnimationParameterKind.Boolean)), "attack");
        sprite.StateMachine!.SetBoolean("ready", true);

        //Act
        var clone = SpriteManager.Instance.CloneSprite(sprite);
        sprite.StateMachine!.SetBoolean("ready", false);
        At(0.21);

        //Assert
        clone.StateMachine.Should().NotBeSameAs(sprite.StateMachine);
        clone.CurrentState.Should().Be("idle");
        sprite.CurrentState.Should().Be("attack");
    }

    private Sprite SaveAndLoad(Sprite sprite, Action? between = null)
    {
        string path = Path.Combine(_folder, "save.json");
        sprite.Nickname = "hero";
        Engine.Instance.State.SaveToFile(path);
        between?.Invoke();
        EngineState.LoadFromFile(path);

        return SpriteManager.Instance.GetSpriteByID("hero")!;
    }

    [Fact]
    public void A_loaded_sprite_goes_on_in_its_state_with_its_inputs_and_the_loaded_images()
    {
        //Arrange
        var sprite = NewSprite();
        sprite.BindStateMachine(AnimationStateMachine.Register(
            new AnimationStateMachine(FighterRules(AnimationParameterKind.Boolean))), "attack");
        sprite.StateMachine!.SetNumber("speed", 2.5);
        sprite.StateMachine!.Trigger("pressed");
        At(0.11);

        //Act
        var loaded = SaveAndLoad(sprite);
        string? state = loaded.CurrentState;
        int frame = loaded.CurrentFrame.XTile;
        var sheet = loaded.CurrentFrame.Tilesheet;
        At(0.32);
        string? held = loaded.CurrentState;
        loaded.StateMachine!.SetBoolean("ready", true);
        At(0.33);
        string? back = loaded.CurrentState;
        At(0.34);

        //Assert
        loaded.Should().NotBeSameAs(sprite);
        state.Should().Be("attack");
        frame.Should().Be(0, "the animation of the state begins again");
        sheet.Should().NotBeSameAs(_sheet).And.BeSameAs(TilesheetRegistry.Instance.GetAll()["states_sheet"]);
        held.Should().Be("attack");
        back.Should().Be("idle");
        loaded.CurrentState.Should().Be("attack", "the trigger was saved");
        loaded.StateMachine!.Capture(false).Inputs!["speed"].Should().Be(2.5);
    }

    [Fact]
    public void A_transition_begins_again_after_loading()
    {
        //Arrange
        var sprite = NewSprite();
        sprite.BindStateMachine(NewLocomotion());
        sprite.SetState("Walk");
        At(0.21);

        //Act
        var loaded = SaveAndLoad(sprite);

        //Assert
        loaded.CurrentState.Should().Be("Walk");
        Playing(loaded).Should().Be("rise");
    }

    [Fact]
    public void An_animation_that_had_ended_does_not_play_again_after_loading()
    {
        //Arrange
        var sprite = NewSprite();
        sprite.BindStateMachine(AnimationStateMachine.Register(
            new AnimationStateMachine(FighterRules(AnimationParameterKind.Boolean))), "attack");
        At(0.21);

        //Act
        var loaded = SaveAndLoad(sprite);
        At(0.22);
        var after = (Playing(loaded), loaded.CurrentFrame.XTile, loaded.CurrentState);
        loaded.StateMachine!.SetBoolean("ready", true);
        At(0.23);

        //Assert
        after.Should().Be(("-", 1, "attack"));
        loaded.CurrentState.Should().Be("idle", "the end of the animation was saved");
    }

    [Fact]
    public void A_save_and_a_changed_or_missing_state_machine_go_together()
    {
        //Arrange
        var sprite = NewSprite();
        sprite.BindStateMachine(NewLocomotion(), "Hurt");

        //Act
        var changed = SaveAndLoad(sprite, () =>
        {
            var rules = LocomotionRules();
            rules.States.RemoveAt(2);
            rules.Transitions.RemoveAt(1);
            AnimationStateMachine.Register(new AnimationStateMachine(rules));
        });
        string? state = changed.CurrentState;
        var missing = SaveAndLoad(changed, () => AnimationStateMachine.Unregister(MachineKey));

        //Assert
        state.Should().Be("Idle");
        missing.StateMachine.Should().BeNull();
    }

    [Fact]
    public void A_sprite_without_state_machine_adds_nothing_to_a_save()
    {
        //Arrange
        var sprite = NewSprite();
        NewCycle("rest", CycleType.Repeating, 3);
        sprite.TileAnimator.StartAnimation("rest");

        //Act
        var loaded = SaveAndLoad(sprite);

        //Assert
        File.ReadAllText(Path.Combine(_folder, "save.json")).Should().NotContain("AnimationState");
        loaded.StateMachine.Should().BeNull();
        loaded.TileAnimator.IsCycling.Should().BeFalse();
    }

    #endregion clones and saves
}
