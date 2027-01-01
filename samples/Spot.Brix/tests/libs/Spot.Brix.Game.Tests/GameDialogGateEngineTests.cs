using System;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.Platform.GameEngine;
using CodeBrix.Platform.GameEngine.Timers;
using SilverAssertions;
using Xunit;
using EngineTimer = CodeBrix.Platform.GameEngine.Timers.Timer;

namespace Spot.Brix.Game.Tests;

/// <summary>
/// Tests for <see cref="GameDialogGate"/> with the engine running on its own thread, wired as the main
/// view model wires it.
/// </summary>
[Collection("Engine")] //There is one engine for all tests, so these do not run side by side.
public sealed class GameDialogGateEngineTests : IDisposable
{
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(10);

    private readonly GameDialogGate _gate = new(
        () => Engine.Instance.IsRunning,
        () => Engine.Instance.IsPaused,
        () => Engine.Instance.Pause(),
        () => Engine.Instance.Resume());

    /// <summary>Starts the engine.</summary>
    public GameDialogGateEngineTests()
    {
        Engine.Instance.Resumed += _gate.OnGameResumed;
        Engine.Instance.Start(new SynchronizationContext());
    }

    /// <summary>Stops the engine and removes what a test may have left.</summary>
    public void Dispose()
    {
        Engine.Instance.Resumed -= _gate.OnGameResumed;
        Engine.Instance.StopAndWait();
        Engine.Instance.Resume();
        EngineTimer.ClearAll();
    }

    [Fact]
    public async Task A_request_posted_from_an_open_dialog_runs_when_the_dialog_has_closed()
    {
        //Arrange
        var token = TestContext.Current.CancellationToken;
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        bool startedWhileOpen = true;

        //Act - as New Game does: the request is posted before the dialog is finished
        await _gate.ShowAsync(async () =>
        {
            Engine.Instance.EngineDispatcher.Post(() => started.SetResult());
            await Task.Delay(200, token);
            startedWhileOpen = started.Task.IsCompleted;
        });

        //Assert
        startedWhileOpen.Should().BeFalse();
        await started.Task.WaitAsync(_patience, token);
        Engine.Instance.IsPaused.Should().BeFalse();
    }

    [Fact]
    public async Task A_new_game_takes_over_before_a_move_of_the_last_game_can_run()
    {
        //Arrange - the timer of a computer player's move is running
        var token = TestContext.Current.CancellationToken;
        bool lastGameMoved = false;
        var replaced = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var move = EngineTimer.Add(TimerType.PostCycle, TimerCycles.Once, 0.3);
        move.Tick += () => lastGameMoved = true;

        //Act - the dialog stays open for longer than the timer, and then starts a new game
        await _gate.ShowAsync(async () =>
        {
            await Task.Delay(600, token);
            Engine.Instance.EngineDispatcher.Post(() =>
            {
                move.Dispose();
                replaced.SetResult();
            });
        });

        //Assert
        await replaced.Task.WaitAsync(_patience, token);
        await Task.Delay(500, token);
        lastGameMoved.Should().BeFalse();
    }

    [Fact]
    public async Task A_computer_move_that_was_under_way_goes_on_after_the_dialog()
    {
        //Arrange
        var token = TestContext.Current.CancellationToken;
        var moved = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var move = EngineTimer.Add(TimerType.PostCycle, TimerCycles.Once, 0.3);
        move.Tick += () => moved.TrySetResult();
        bool movedWhileOpen = true;

        //Act
        await _gate.ShowAsync(async () =>
        {
            await Task.Delay(700, token);
            movedWhileOpen = moved.Task.IsCompleted;
        });

        //Assert
        movedWhileOpen.Should().BeFalse();
        await moved.Task.WaitAsync(_patience, token);
    }

    [Fact]
    public async Task A_game_that_is_resumed_behind_an_open_dialog_stays_paused()
    {
        //Arrange
        var token = TestContext.Current.CancellationToken;
        Engine.Instance.Pause();
        bool pausedBehindDialog = false;

        //Act
        await _gate.ShowAsync(async () =>
        {
            Engine.Instance.Resume();
            await Task.Delay(100, token);
            pausedBehindDialog = Engine.Instance.IsPaused;
        });

        //Assert
        pausedBehindDialog.Should().BeTrue();
        Engine.Instance.IsPaused.Should().BeFalse();
    }
}
