using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.Platform.GameEngine.Drawing;
using CodeBrix.Platform.GameEngine.Drawing.Animation;
using CodeBrix.Platform.GameEngine.Drawing.Sprites;
using CodeBrix.Platform.GameEngine.Scenes;
using CodeBrix.Platform.GameEngine.Timers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Platform.GameEngine.Tests;

/// <summary>
/// Covers <see cref="Animator"/> frame cycling: a cycle whose throttle is not positive stops instead
/// of spinning the engine thread forever, a cycle that ends with no follow-on cycle does not throw,
/// a frame that carries its own duration holds for that long instead of the cycle's throttle, a start
/// always begins at the first frame and at the present, and event handlers may stop, replace or remove
/// what is playing.
/// </summary>
public class AnimatorTests : IDisposable
{
    private const int HangTimeoutMilliseconds = 5000;

    private readonly Scene _scene = new();

    /// <summary>Clears the process-global registries this fixture populated.</summary>
    public void Dispose()
    {
        SpriteManager.Instance.ClearImmediate();
        Tile.TilesAnimating.Clear();
        Cycle.ClearAllAnimationCycles();
        Scene.ClearAllScenes();
        GC.SuppressFinalize(this);
    }

    private Sprite CreateAnimatingSprite(double throttleTime, string cycleKey)
    {
        var layer = _scene.AddLayer(columnCount: 4, rowCount: 4, width: 16, height: 16, zOrder: 0);
        var sprite = SpriteManager.Instance.CreateSprite(layer, default);
        sprite.Visible = true;
        var sequence = new FrameSequence(new List<Frame> { default, default, default })
        {
            SequenceCycleType = CycleType.Repeating
        };

        sprite.TileAnimator.CurrentCycle = new Cycle(sequence, throttleTime, cycleKey);
        sprite.TileAnimator.StartAnimation();

        return sprite;
    }

    private static bool CompletesInTime(Action action) =>
        Task.Run(action, TestContext.Current.CancellationToken)
            .Wait(HangTimeoutMilliseconds, TestContext.Current.CancellationToken);

    [Fact]
    public void CycleAnimation_stops_a_cycle_whose_throttle_is_negative()
    {
        //Arrange
        var sprite = CreateAnimatingSprite(throttleTime: -0.1, cycleKey: "negative_throttle");
        var animator = sprite.TileAnimator;

        //Act
        var completed = CompletesInTime(() => animator.CycleAnimation(EngineSimulationClock.GetCurrentTick()));

        //Assert
        completed.Should().BeTrue();
        animator.IsCycling.Should().BeFalse();
    }

    [Fact]
    public void CycleAnimation_stops_when_a_Cycled_handler_makes_the_throttle_negative()
    {
        //Arrange - a positive throttle and a tick far enough ahead for several frame steps.
        var sprite = CreateAnimatingSprite(throttleTime: 0.01, cycleKey: "turns_negative");
        var animator = sprite.TileAnimator;
        animator.Cycled += args => animator.CurrentCycle.ThrottleTime = -0.01;
        var farAhead = EngineSimulationClock.GetCurrentTick() + HighResTimer.TicksPerSecond;

        //Act
        var completed = CompletesInTime(() => animator.CycleAnimation(farAhead));

        //Assert
        completed.Should().BeTrue();
        animator.IsCycling.Should().BeFalse();
    }

    [Fact]
    public void CycleAnimation_still_stops_a_cycle_whose_throttle_is_zero()
    {
        //Arrange
        var sprite = CreateAnimatingSprite(throttleTime: 0, cycleKey: "zero_throttle");
        var animator = sprite.TileAnimator;

        //Act
        animator.CycleAnimation(EngineSimulationClock.GetCurrentTick());

        //Assert
        animator.IsCycling.Should().BeFalse();
    }

    [Fact]
    public void StopAnimation_with_no_next_cycle_does_not_throw()
    {
        //Arrange
        var sprite = CreateAnimatingSprite(throttleTime: 0.1, cycleKey: "no_next_cycle");
        var animator = sprite.TileAnimator;
        animator.CurrentCycle.NextCycle = null!;

        //Act
        var act = () => animator.StopAnimation();

        //Assert
        act.Should().NotThrow();
        animator.IsCycling.Should().BeFalse();
        sprite.Visible.Should().BeTrue();
    }

    [Fact]
    public void StopAnimation_with_no_next_cycle_hides_the_tile_when_the_cycle_asks_for_it()
    {
        //Arrange
        var layer = _scene.AddLayer(columnCount: 4, rowCount: 4, width: 16, height: 16, zOrder: 0);
        var sprite = SpriteManager.Instance.CreateSprite(layer, default);
        var sequence = new FrameSequence(new List<Frame> { default, default });
        var cycle = new Cycle(sequence, 0.1, "hide_at_end", hideTileOnCycleEnd: true) { NextCycle = null! };
        sprite.Visible = true;
        sprite.TileAnimator.CurrentCycle = cycle;
        sprite.TileAnimator.StartAnimation();

        //Act
        sprite.TileAnimator.StopAnimation();

        //Assert
        sprite.Visible.Should().BeFalse();
    }

    [Fact]
    public void CycleAnimation_holds_a_frame_for_its_own_duration()
    {
        //Arrange - a fast cycle whose first frame is timed to hold for a long while.
        var sprite = CreateAnimatingSprite(throttleTime: 0.01, cycleKey: "held_first_frame");
        var animator = sprite.TileAnimator;
        animator.CurrentCycle.Sequence.SetDurationSeconds(0, 60);
        var oneSecondAhead = EngineSimulationClock.GetCurrentTick() + HighResTimer.TicksPerSecond;

        //Act
        animator.CycleAnimation(oneSecondAhead);

        //Assert
        animator.CurrentCycle.Sequence.CurrentFrameIdx.Should().Be(0);
        animator.IsCycling.Should().BeTrue();
    }

    [Fact]
    public void CycleAnimation_moves_on_from_a_short_frame_and_holds_on_a_long_one()
    {
        //Arrange - frame 0 on the fast default, frame 1 held for a long while.
        var sprite = CreateAnimatingSprite(throttleTime: 0.01, cycleKey: "held_second_frame");
        var animator = sprite.TileAnimator;
        animator.CurrentCycle.Sequence.SetDurationSeconds(1, 60);
        var oneSecondAhead = EngineSimulationClock.GetCurrentTick() + HighResTimer.TicksPerSecond;

        //Act
        animator.CycleAnimation(oneSecondAhead);

        //Assert
        animator.CurrentCycle.Sequence.CurrentFrameIdx.Should().Be(1);
        animator.IsCycling.Should().BeTrue();
    }

    [Fact]
    public void CycleAnimation_without_durations_still_advances_on_the_throttle()
    {
        //Arrange - 0.3 s throttle, 3 frames, 1 s later: three advances wrap back to frame 0.
        var sprite = CreateAnimatingSprite(throttleTime: 0.3, cycleKey: "plain_throttle");
        var animator = sprite.TileAnimator;
        var cycledCount = 0;
        animator.Cycled += _ => cycledCount++;
        var oneSecondAhead = EngineSimulationClock.GetCurrentTick() + HighResTimer.TicksPerSecond;

        //Act
        animator.CycleAnimation(oneSecondAhead);

        //Assert
        cycledCount.Should().Be(3);
        animator.CurrentCycle.Sequence.CurrentFrameIdx.Should().Be(0);
    }

    // Three frames that can be told apart; no tilesheet is needed for that.
    private static readonly Frame[] Frames = [new(null!, 0, 0), new(null!, 1, 0), new(null!, 2, 0)];

    private Sprite CreateIdleSprite()
    {
        var layer = _scene.AddLayer(columnCount: 4, rowCount: 4, width: 16, height: 16, zOrder: 0);
        var sprite = SpriteManager.Instance.CreateSprite(layer, default);
        sprite.Visible = true;

        return sprite;
    }

    private static Cycle CreateCycle(string key, CycleType type, double throttleTime = 0.1, bool hideAtEnd = false) =>
        new(new FrameSequence([.. Frames]) { SequenceCycleType = type }, throttleTime, key, hideAtEnd);

    private static long Ticks(double seconds) => (long)(seconds * HighResTimer.TicksPerSecond);

    [Fact]
    public void StartAnimation_long_after_the_sprite_was_made_does_not_skip_frames()
    {
        //Arrange
        var sprite = CreateIdleSprite();
        var animator = sprite.TileAnimator;
        CreateCycle("attack", CycleType.Simple);
        var cycled = 0;
        animator.Cycled += _ => cycled++;
        Thread.Sleep(350);

        //Act
        animator.StartAnimation("attack");
        animator.CycleAnimation(EngineSimulationClock.GetCurrentTick());

        //Assert
        cycled.Should().Be(0);
        animator.IsCycling.Should().BeTrue();
        animator.CurrentCycle.Sequence.CurrentFrameIdx.Should().Be(0);
    }

    [Fact]
    public void StartAnimation_shows_the_first_frame_at_once()
    {
        //Arrange
        var sprite = CreateIdleSprite();
        sprite.CurrentFrame = Frames[2];
        CreateCycle("walk", CycleType.Repeating);

        //Act
        sprite.TileAnimator.StartAnimation("walk");

        //Assert
        sprite.CurrentFrame.Should().Be(Frames[0]);
    }

    [Fact]
    public void StartAnimation_plays_a_finished_one_shot_cycle_again_from_the_start()
    {
        //Arrange
        var sprite = CreateIdleSprite();
        var animator = sprite.TileAnimator;
        animator.CurrentCycle = CreateCycle("door", CycleType.Simple);
        animator.StartAnimation();
        animator.CycleAnimation(EngineSimulationClock.GetCurrentTick() + Ticks(1));
        var endedFirst = !animator.IsCycling;

        //Act
        animator.StartAnimation();
        animator.CycleAnimation(EngineSimulationClock.GetCurrentTick() + Ticks(0.15));

        //Assert
        endedFirst.Should().BeTrue();
        animator.IsCycling.Should().BeTrue();
        animator.CurrentCycle.Sequence.CurrentFrameIdx.Should().Be(1);
    }

    [Fact]
    public void CycleAnimation_hides_the_tile_when_a_cycle_started_by_key_ends_and_asks_for_it()
    {
        //Arrange
        var sprite = CreateIdleSprite();
        CreateCycle("explosion", CycleType.Simple, hideAtEnd: true);
        sprite.TileAnimator.StartAnimation("explosion");

        //Act
        sprite.TileAnimator.CycleAnimation(EngineSimulationClock.GetCurrentTick() + Ticks(1));

        //Assert
        sprite.TileAnimator.IsCycling.Should().BeFalse();
        sprite.Visible.Should().BeFalse();
    }

    [Fact]
    public void StopAnimation_leaves_the_tile_visible_when_the_cycle_is_its_own_next_cycle()
    {
        //Arrange
        var sprite = CreateIdleSprite();
        CreateCycle("interrupted", CycleType.Simple, hideAtEnd: true);
        sprite.TileAnimator.StartAnimation("interrupted");

        //Act
        sprite.TileAnimator.StopAnimation();

        //Assert
        sprite.Visible.Should().BeTrue();
    }

    [Fact]
    public void A_cycle_started_by_key_goes_on_to_the_next_cycle_of_the_registered_one()
    {
        //Arrange
        var sprite = CreateIdleSprite();
        var idle = CreateCycle("idle", CycleType.Repeating);
        CreateCycle("jump", CycleType.Simple).NextCycle = idle;
        sprite.TileAnimator.StartAnimation("jump");

        //Act
        sprite.TileAnimator.CycleAnimation(EngineSimulationClock.GetCurrentTick() + Ticks(1));

        //Assert - the sprite gets a copy, because other sprites may play the registered cycle.
        sprite.TileAnimator.CurrentCycle.CycleKey.Should().Be("idle");
        sprite.TileAnimator.CurrentCycle.Should().NotBeSameAs(idle);
    }

    [Fact]
    public void CurrentCycle_set_to_null_while_playing_ends_playback()
    {
        //Arrange
        var sprite = CreateAnimatingSprite(throttleTime: 0.1, cycleKey: "taken_away");
        var animator = sprite.TileAnimator;

        //Act
        animator.CurrentCycle.Dispose();
        Action act = animator.StopAnimation;

        //Assert
        act.Should().NotThrow();
        animator.CurrentCycle.Should().BeNull();
        animator.IsCycling.Should().BeFalse();
        Tile.TilesAnimating.Should().NotContain(sprite);
    }

    [Fact]
    public void CycleAnimation_stops_at_once_when_a_Cycled_handler_starts_another_cycle()
    {
        //Arrange
        var sprite = CreateIdleSprite();
        var animator = sprite.TileAnimator;
        CreateCycle("first", CycleType.Repeating);
        CreateCycle("second", CycleType.Repeating);
        animator.StartAnimation("first");
        var cycled = 0;
        animator.Cycled += _ =>
        {
            cycled++;
            animator.StartAnimation("second");
        };

        //Act
        animator.CycleAnimation(EngineSimulationClock.GetCurrentTick() + Ticks(1));

        //Assert
        cycled.Should().Be(1);
        animator.CurrentCycle.CycleKey.Should().Be("second");
        sprite.CurrentFrame.Should().Be(Frames[0]);
    }

    [Fact]
    public void CycleAnimation_stops_at_once_when_a_Cycled_handler_removes_the_sprite()
    {
        //Arrange
        var sprite = CreateAnimatingSprite(throttleTime: 0.1, cycleKey: "removed_sprite");
        var cycled = 0;
        sprite.TileAnimator.Cycled += _ =>
        {
            cycled++;
            sprite.Dispose();
        };

        //Act
        sprite.TileAnimator.CycleAnimation(EngineSimulationClock.GetCurrentTick() + Ticks(1));

        //Assert
        cycled.Should().Be(1);
    }

    [Fact]
    public void StopAnimation_keeps_an_animation_a_Stopped_handler_started()
    {
        //Arrange
        var sprite = CreateIdleSprite();
        var animator = sprite.TileAnimator;
        CreateCycle("hit", CycleType.Simple, hideAtEnd: true);
        CreateCycle("rest", CycleType.Repeating);
        animator.StartAnimation("hit");
        animator.Stopped += _ => animator.StartAnimation("rest");

        //Act
        animator.CycleAnimation(EngineSimulationClock.GetCurrentTick() + Ticks(1));

        //Assert
        animator.IsCycling.Should().BeTrue();
        animator.CurrentCycle.CycleKey.Should().Be("rest");
        sprite.Visible.Should().BeTrue();
    }

    [Fact]
    public void CycleAnimation_limits_the_frames_of_one_update()
    {
        //Arrange - an hour behind at a thousand frames a second.
        var sprite = CreateAnimatingSprite(throttleTime: 0.001, cycleKey: "far_behind");
        var cycled = 0;
        sprite.TileAnimator.Cycled += _ => cycled++;
        var muchLater = EngineSimulationClock.GetCurrentTick() + Ticks(3600);

        //Act
        sprite.TileAnimator.CycleAnimation(muchLater);
        var cycledAtOnce = cycled;
        sprite.TileAnimator.CycleAnimation(muchLater);

        //Assert
        cycledAtOnce.Should().BeLessThanOrEqualTo(256);
        cycled.Should().Be(cycledAtOnce);
    }

    [Fact]
    public void PauseAnimation_does_not_count_the_time_of_the_pause()
    {
        //Arrange
        var sprite = CreateAnimatingSprite(throttleTime: 0.1, cycleKey: "paused");
        var cycled = 0;
        sprite.TileAnimator.Cycled += _ => cycled++;
        sprite.PauseAnimation = true;
        Thread.Sleep(350);

        //Act
        sprite.PauseAnimation = false;
        sprite.TileAnimator.CycleAnimation(EngineSimulationClock.GetCurrentTick());

        //Assert
        cycled.Should().Be(0);
    }

    [Fact]
    public void StartAnimation_while_paused_shows_the_first_frame_when_the_pause_ends()
    {
        //Arrange
        var sprite = CreateIdleSprite();
        sprite.CurrentFrame = Frames[2];
        CreateCycle("waiting", CycleType.Repeating);
        sprite.PauseAnimation = true;
        sprite.TileAnimator.StartAnimation("waiting");
        var shownDuringPause = sprite.CurrentFrame;

        //Act
        sprite.PauseAnimation = false;
        sprite.TileAnimator.CycleAnimation(EngineSimulationClock.GetCurrentTick());

        //Assert
        shownDuringPause.Should().Be(Frames[2]);
        sprite.CurrentFrame.Should().Be(Frames[0]);
    }

    [Fact]
    public void EnableAnimator_switched_off_takes_the_tile_out_of_the_animating_tiles()
    {
        //Arrange
        var layer = _scene.AddLayer(columnCount: 4, rowCount: 4, width: 16, height: 16, zOrder: 0);
        var tile = layer[0, 0]!;
        tile.EnableAnimator = true;
        tile.TileAnimator.CurrentCycle = CreateCycle("water", CycleType.Repeating);
        tile.TileAnimator.StartAnimation();

        //Act
        tile.EnableAnimator = false;

        //Assert
        Tile.TilesAnimating.Should().NotContain(tile);
    }

    [Fact]
    public void Dispose_of_a_cloned_cycle_leaves_the_registered_cycle()
    {
        //Arrange
        var registered = CreateCycle("kept", CycleType.Repeating);
        var clone = Cycle.GetAnimationCycle("kept");

        //Act
        clone.Dispose();

        //Assert
        Cycle.GetAnimationCycles().Should().Contain(registered);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Tiles_that_play_the_same_key_do_not_influence_each_other(bool useSetCurrentCycle)
    {
        //Arrange
        CreateCycle("walk", CycleType.Repeating);
        var first = CreateIdleSprite();
        var second = CreateIdleSprite();
        Play(first);
        Play(second);
        first.TileAnimator.CycleAnimation(EngineSimulationClock.GetCurrentTick() + Ticks(0.15));
        var frameAfterFirstAdvanced = (first.CurrentFrame.XTile, second.CurrentFrame.XTile);
        second.TileAnimator.CycleAnimation(EngineSimulationClock.GetCurrentTick() + Ticks(0.25));

        //Act
        first.TileAnimator.StartAnimation();
        var frameAfterRestart = (first.CurrentFrame.XTile, second.CurrentFrame.XTile);
        Play(first);

        //Assert
        frameAfterFirstAdvanced.Should().Be((1, 0));
        frameAfterRestart.Should().Be((0, 2));
        second.TileAnimator.CurrentCycle.Sequence.CurrentFrameIdx.Should().Be(2);
        second.TileAnimator.IsCycling.Should().BeTrue();
        first.TileAnimator.CurrentCycle.Should().NotBeSameAs(second.TileAnimator.CurrentCycle);

        void Play(Sprite sprite)
        {
            if (useSetCurrentCycle)
            {
                sprite.TileAnimator.SetCurrentCycle("walk");
                sprite.TileAnimator.StartAnimation();
            }
            else
            {
                sprite.TileAnimator.StartAnimation("walk");
            }
        }
    }
}
