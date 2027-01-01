using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using SilverAssertions;
using Xunit;

namespace Slider.Game.Tests;

/// <summary>
/// Tests for <see cref="GameDialogGate"/> against a pretend game that only knows whether it runs and
/// whether it is paused.
/// </summary>
public class GameDialogGateTests
{
    private readonly PretendGame _game = new();
    private readonly GameDialogGate _gate;

    /// <summary>Creates the gate for the pretend game.</summary>
    public GameDialogGateTests()
    {
        _gate = new GameDialogGate(() => _game.IsRunning, () => _game.IsPaused, _game.Pause, _game.Resume);
        _game.Resumed += _gate.OnGameResumed;
    }

    [Fact]
    public async Task ShowAsync_pauses_the_game_while_the_dialog_is_open()
    {
        //Arrange
        var dialog = new TaskCompletionSource();

        //Act
        var shown = _gate.ShowAsync(() => dialog.Task);
        bool pausedWhileOpen = _game.IsPaused;
        dialog.SetResult();

        //Assert
        (await shown).Should().BeTrue();
        pausedWhileOpen.Should().BeTrue();
        _game.IsPaused.Should().BeFalse();
        _gate.IsOpen.Should().BeFalse();
    }

    [Fact]
    public async Task ShowAsync_resumes_when_the_dialog_fails_to_open()
    {
        //Arrange
        Func<Task> show = () => throw new InvalidOperationException("no window");

        //Act
        var act = () => _gate.ShowAsync(show);

        //Assert
        await act.Should().ThrowAsync<InvalidOperationException>();
        _game.IsPaused.Should().BeFalse();
        _gate.IsOpen.Should().BeFalse();
    }

    [Fact]
    public async Task ShowAsync_resumes_when_the_dialog_fails_while_it_is_open()
    {
        //Arrange
        var dialog = new TaskCompletionSource();
        var shown = _gate.ShowAsync(() => dialog.Task);

        //Act
        dialog.SetException(new InvalidOperationException("the window went away"));

        //Assert
        var act = () => shown;
        await act.Should().ThrowAsync<InvalidOperationException>();
        _game.IsPaused.Should().BeFalse();
    }

    [Fact]
    public async Task ShowAsync_leaves_a_game_paused_that_was_already_paused()
    {
        //Arrange
        _game.Pause();

        //Act
        await _gate.ShowAsync(() => Task.CompletedTask);

        //Assert
        _game.IsPaused.Should().BeTrue();
        _game.Log.Should().Equal("pause");
    }

    [Fact]
    public async Task ShowAsync_does_not_touch_a_game_that_has_not_started()
    {
        //Arrange
        _game.IsRunning = false;
        bool shown = false;

        //Act
        await _gate.ShowAsync(() =>
        {
            shown = true;
            return Task.CompletedTask;
        });

        //Assert
        shown.Should().BeTrue();
        _game.Log.Should().BeEmpty();
    }

    [Fact]
    public async Task ShowAsync_refuses_a_second_dialog_and_stays_paused_for_the_first()
    {
        //Arrange
        var dialog = new TaskCompletionSource();
        var first = _gate.ShowAsync(() => dialog.Task);
        bool secondShown = false;

        //Act
        bool second = await _gate.ShowAsync(() =>
        {
            secondShown = true;
            return Task.CompletedTask;
        });

        //Assert
        second.Should().BeFalse();
        secondShown.Should().BeFalse();
        _game.IsPaused.Should().BeTrue();

        dialog.SetResult();
        await first;
        _game.Log.Should().Equal("pause", "resume");
    }

    [Fact]
    public async Task ShowAsync_can_be_used_again_after_a_dialog_has_closed()
    {
        //Arrange
        await _gate.ShowAsync(() => Task.CompletedTask);

        //Act
        bool shown = await _gate.ShowAsync(() => Task.CompletedTask);

        //Assert
        shown.Should().BeTrue();
        _game.Log.Should().Equal("pause", "resume", "pause", "resume");
    }

    [Fact]
    public async Task OnGameResumed_keeps_the_game_paused_behind_an_open_dialog()
    {
        //Arrange - the window is minimized, which pauses the game, and then a dialog opens
        _game.Pause();
        var dialog = new TaskCompletionSource();
        var shown = _gate.ShowAsync(() => dialog.Task);

        //Act - the window comes back
        _game.Resume();
        bool pausedBehindDialog = _game.IsPaused;
        dialog.SetResult();
        await shown;

        //Assert
        pausedBehindDialog.Should().BeTrue();
        _game.IsPaused.Should().BeFalse();
    }

    [Fact]
    public async Task ChooseAsync_returns_the_choice_when_the_game_goes_on_again()
    {
        //Arrange
        bool pausedWhileOpen = false;

        //Act
        string choice = await _gate.ChooseAsync(() =>
        {
            pausedWhileOpen = _game.IsPaused;
            return Task.FromResult("puzzle.slider");
        });

        //Assert
        choice.Should().Be("puzzle.slider");
        pausedWhileOpen.Should().BeTrue();
        _game.IsPaused.Should().BeFalse();
    }

    [Fact]
    public async Task ChooseAsync_returns_nothing_when_the_player_cancels()
    {
        //Arrange
        Func<Task<string>> cancel = () => Task.FromResult<string>(null);

        //Act
        string choice = await _gate.ChooseAsync(cancel);

        //Assert
        choice.Should().BeNull();
        _game.Log.Should().Equal("pause", "resume");
    }

    [Fact]
    public async Task ChooseAsync_returns_nothing_while_another_dialog_is_open()
    {
        //Arrange
        var dialog = new TaskCompletionSource();
        var first = _gate.ShowAsync(() => dialog.Task);

        //Act
        string choice = await _gate.ChooseAsync(() => Task.FromResult("puzzle.slider"));

        //Assert
        choice.Should().BeNull();
        _game.IsPaused.Should().BeTrue();

        dialog.SetResult();
        await first;
    }

    [Fact]
    public void OnGameResumed_does_nothing_without_a_dialog()
    {
        //Arrange
        _game.Pause();

        //Act
        _game.Resume();

        //Assert
        _game.IsPaused.Should().BeFalse();
        _game.Log.Should().Equal("pause", "resume");
    }

    private sealed class PretendGame
    {
        public event Action Resumed;

        public bool IsRunning { get; set; } = true;

        public bool IsPaused { get; private set; }

        public List<string> Log { get; } = [];

        public void Pause()
        {
            Log.Add("pause");
            IsPaused = true;
        }

        public void Resume()
        {
            Log.Add("resume");
            IsPaused = false;
            Resumed?.Invoke();
        }
    }
}
