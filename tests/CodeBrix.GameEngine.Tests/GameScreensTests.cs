using System;
using System.Collections.Generic;
using CodeBrix.GameEngine.Input.Actions;
using CodeBrix.GameEngine.Input.Gamepad;
using CodeBrix.GameEngine.Input.Keyboard;
using CodeBrix.GameEngine.Screens;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests;

/// <summary>
/// Covers <see cref="GameScreens"/>: which screen is open, when the game is paused, and that one press of the controller
/// or the keyboard never acts twice.
/// </summary>
public class GameScreensTests
{
    private const double Frame = 1.0 / 60;
    private const int Enter = 13;
    private const int Escape = 27;
    private const int Right = 39;
    private const int DownKey = 40;

    private readonly Keyboard _keyboard = new();
    private readonly Pad _pad = new();
    private readonly GameScreens _screens;
    private readonly List<string> _log = [];
    private bool _paused;

    /// <summary>Creates the screens with a pretended game, keyboard and controller.</summary>
    public GameScreensTests() => _screens = new GameScreens(
        () => _paused,
        () => { _paused = true; _log.Add("pause"); },
        () => { _paused = false; _log.Add("resume"); },
        () => { },
        () => new InputActionMap(GameScreens.CreateBindings(), () => _keyboard, () => [_pad]));

    private void Poll(int frames = 1)
    {
        for (int i = 0; i < frames; i++)
            _screens.Poll(Frame);
    }

    private GameScreen Pause() => GameScreen.CreatePause("Game", () => _log.Add("new"));

    [Fact]
    public void Open_pauses_and_the_button_closes_and_resumes()
    {
        //Arrange
        _screens.Open(Pause());
        Poll();

        //Act
        _pad.Pressed.Add("A");
        Poll(3);
        var held = _screens.IsOpen;
        var pressed = _screens.PressedButton;
        _pad.Pressed.Clear();
        Poll(2);

        //Assert
        held.Should().BeTrue();
        pressed!.Text.Should().Be("Go on");
        _screens.IsOpen.Should().BeFalse();
        _log.Should().Equal("pause", "resume");
    }

    [Theory]
    [InlineData("B")]
    [InlineData("Start")]
    public void B_and_Menu_go_back_from_a_pause_screen_whatever_is_selected(string button)
    {
        //Arrange
        var screen = Pause();
        _screens.Open(screen);
        _screens.Select(screen.Buttons[1]);
        Poll();

        //Act
        _pad.Pressed.Add(button);
        Poll();
        _pad.Pressed.Clear();
        Poll();

        //Assert
        _screens.IsOpen.Should().BeFalse();
        _log.Should().Equal("pause", "resume");
    }

    [Fact]
    public void B_does_nothing_without_a_back_button_and_Menu_presses_the_first()
    {
        //Arrange
        _screens.Open(new GameScreen("Intro").AddButton("Start", () => _log.Add("start")));
        Poll();

        //Act
        _pad.Pressed.Add("B");
        Poll();
        _pad.Pressed.Clear();
        Poll();
        var afterB = _screens.IsOpen;
        _pad.Pressed.Add("Start");
        Poll();
        _pad.Pressed.Clear();
        Poll();

        //Assert
        afterB.Should().BeTrue();
        _screens.IsOpen.Should().BeFalse();
        _log.Should().Equal("pause", "start", "resume");
    }

    [Fact]
    public void The_press_that_opens_a_screen_does_nothing_in_it()
    {
        //Arrange
        _pad.Pressed.Add("Start");

        //Act
        _screens.Open(Pause());
        Poll(20);
        _pad.Pressed.Clear();
        Poll(20);
        var afterRelease = _screens.IsOpen;
        _pad.Pressed.Add("Start");
        Poll();
        _pad.Pressed.Clear();
        Poll();

        //Assert
        afterRelease.Should().BeTrue();
        _screens.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void One_press_does_not_go_through_two_screens()
    {
        //Arrange
        var below = Pause();
        var above = Pause();
        _screens.Open(below);
        _screens.Open(above);
        Poll();

        //Act
        _keyboard.Down.Add(Escape);
        Poll(5);
        _keyboard.Down.Clear();
        Poll(5);

        //Assert
        _screens.Current.Should().BeSameAs(below);
        _paused.Should().BeTrue();
        _log.Should().Equal("pause");
    }

    [Fact]
    public void A_game_that_was_paused_before_stays_paused()
    {
        //Arrange
        _paused = true;

        //Act
        _screens.Open(Pause());
        _screens.Close();

        //Assert
        _paused.Should().BeTrue();
        _log.Should().BeEmpty();
    }

    [Fact]
    public void A_game_that_goes_on_behind_a_screen_is_paused_again_and_goes_on_after_it()
    {
        //Arrange - the window was minimized, which paused the game, before the screen opened.
        _paused = true;
        _screens.Open(Pause());

        //Act
        _paused = false;
        _screens.OnEngineResumed();
        var behind = _paused;
        _screens.Close();

        //Assert
        behind.Should().BeTrue();
        _paused.Should().BeFalse();
    }

    [Fact]
    public void A_screen_that_does_not_pause_leaves_the_game_running()
    {
        //Arrange
        _screens.Open(new GameScreen("Hint") { PausesEngine = false }.AddButton("Close"));

        //Act
        _screens.Close();

        //Assert
        _log.Should().BeEmpty();
    }

    [Fact]
    public void A_held_stick_selects_one_button_then_waits_then_repeats_and_stops_at_the_last()
    {
        //Arrange
        var screen = new GameScreen("Menu").AddButton("1").AddButton("2").AddButton("3").AddButton("4");
        _screens.Open(screen);
        Poll();

        //Act
        _pad.LeftStick = new GamepadStickState(1f, 0f);
        Poll(20);
        var early = _screens.SelectedButton;
        Poll(10);
        var repeated = _screens.SelectedButton;
        Poll(100);

        //Assert
        early.Should().BeSameAs(screen.Buttons[1]);
        repeated.Should().BeSameAs(screen.Buttons[2]);
        _screens.SelectedButton.Should().BeSameAs(screen.Buttons[3]);
    }

    [Fact]
    public void The_keyboard_selects_and_Enter_presses_the_selected_button()
    {
        //Arrange
        _screens.Open(Pause());
        Poll();

        //Act
        _keyboard.Down.Add(Right);
        Poll();
        _keyboard.Down.Clear();
        Poll();
        _keyboard.Down.Add(Enter);
        Poll();
        _keyboard.Down.Clear();
        Poll();

        //Assert
        _log.Should().Equal("pause", "new", "resume");
    }

    [Fact]
    public void Down_scrolls_a_row_of_buttons_and_selects_in_a_column()
    {
        //Arrange
        double scrolled = 0;
        _screens.Scrolled += distance => scrolled += distance;
        var row = Pause();
        var column = Pause();
        column.ButtonsInColumn = true;

        //Act
        _screens.Open(row);
        Poll();
        _keyboard.Down.Add(DownKey);
        Poll(6);
        _keyboard.Down.Clear();
        Poll();
        var inRow = scrolled;
        var selectedInRow = _screens.SelectedButton;
        _screens.Open(column);
        Poll();
        scrolled = 0;
        _keyboard.Down.Add(DownKey);
        Poll(6);

        //Assert
        inRow.Should().BeGreaterThan(50);
        selectedInRow.Should().BeSameAs(row.Buttons[0]);
        scrolled.Should().Be(0);
        _screens.SelectedButton.Should().BeSameAs(column.Buttons[1]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    public void A_poll_without_time_scrolls_nothing(double elapsed)
    {
        //Arrange
        double scrolled = 0;
        _screens.Scrolled += distance => scrolled += distance;
        _screens.Open(Pause());
        Poll();
        _pad.RightStick = new GamepadStickState(0f, -1f);

        //Act
        _screens.Poll(elapsed);

        //Assert
        scrolled.Should().Be(0);
    }

    [Fact]
    public void A_button_can_open_another_screen_over_this_one()
    {
        //Arrange
        var help = new GameScreen("Help").AddButton("Close");
        var screen = Pause();
        screen.Buttons.Add(new GameScreenButton("Help", () => _screens.Open(help)) { KeepsScreenOpen = true });
        _screens.Open(screen);

        //Act
        _screens.Press(screen.Buttons[2]);
        var above = _screens.Current;
        _screens.Press(help.Buttons[0]);

        //Assert
        above.Should().BeSameAs(help);
        _screens.Current.Should().BeSameAs(screen);
        _log.Should().Equal("pause");
    }

    [Fact]
    public void A_button_can_replace_its_screen_by_another_without_letting_the_game_go_on()
    {
        //Arrange
        var next = new GameScreen("Next").AddButton("Close");
        var screen = new GameScreen("First");
        screen.AddButton("Next", () => _screens.Open(next));
        _screens.Open(screen);

        //Act
        _screens.Press(screen.Buttons[0]);

        //Assert
        _screens.Current.Should().BeSameAs(next);
        _log.Should().Equal("pause");
    }

    [Fact]
    public void A_second_click_on_a_button_of_a_closed_screen_does_nothing()
    {
        //Arrange
        var screen = new GameScreen("Intro").AddButton("Start", () => _log.Add("start"));
        _screens.Open(screen);

        //Act
        _screens.Press(screen.Buttons[0]);
        _screens.Press(screen.Buttons[0]);

        //Assert
        _log.Should().Equal("pause", "start", "resume");
    }

    [Fact]
    public void A_button_whose_action_fails_still_closes_the_screen()
    {
        //Arrange
        var screen = new GameScreen("Intro").AddButton("Start", () => throw new InvalidOperationException("no"));
        _screens.Open(screen);

        //Act
        Action act = () => _screens.Press(screen.Buttons[0]);

        //Assert
        act.Should().Throw<InvalidOperationException>();
        _screens.IsOpen.Should().BeFalse();
        _paused.Should().BeFalse();
    }

    [Fact]
    public void The_game_does_not_get_what_was_pressed_in_a_screen()
    {
        //Arrange
        var game = new InputActionMap(
            new InputBindingProfile("Game").Bind("Jump", InputBinding.GamepadButton("A")), () => _keyboard, () => [_pad]);
        game.Update(Frame);
        _screens.GameControls.Add(game);
        _screens.Open(Pause());
        Poll();

        //Act
        _pad.Pressed.Add("A");
        game.Poll(Frame);
        Poll();
        _pad.Pressed.Clear();
        Poll();
        game.Update(Frame);

        //Assert
        _screens.IsOpen.Should().BeFalse();
        game.WasPressed("Jump").Should().BeFalse();
    }

    [Fact]
    public void A_screen_without_buttons_is_closed_by_the_game_only()
    {
        //Arrange
        _screens.Open(new GameScreen("Loading"));
        Poll();

        //Act
        _pad.Pressed.Add("A");
        Poll();
        _pad.Pressed.Clear();
        Poll();
        var open = _screens.IsOpen;
        _screens.CloseAll();

        //Assert
        open.Should().BeTrue();
        _screens.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void The_table_of_the_controls_is_made_from_the_bindings()
    {
        //Arrange
        var profile = new InputBindingProfile("Game")
            .Bind("Left", InputBinding.Key(65), InputBinding.StickPush(GamepadStick.Left, StickDirection.Left))
            .Bind("Right", InputBinding.Key(68), InputBinding.StickPush(GamepadStick.Left, StickDirection.Right))
            .Bind("Ahead", InputBinding.Key(87), InputBinding.StickPush(GamepadStick.Left, StickDirection.Up))
            .Bind("Back", InputBinding.Key(83), InputBinding.StickPush(GamepadStick.Left, StickDirection.Down))
            .Bind("Run", InputBinding.Key(160), InputBinding.Key(161), InputBinding.GamepadButton("B"))
            .Bind("Sneak", InputBinding.Key(16), InputBinding.Key(160), InputBinding.Key(161))
            .Bind("Call", InputBinding.Key(32));

        //Act
        var table = new GameControlsTable()
            .AddActions("Walk", profile, "Left", "Right", "Ahead", "Back")
            .AddActions("Run", profile, "Run")
            .AddActions("Sneak", profile, "Sneak")
            .AddActions("Call", profile, "Call");
        table.Names = binding => $"<{binding.KeyCode}>";
        table.AddActions("Own names", profile, "Call");

        //Assert
        table.Rows.Should().Equal(
            new GameControlsRow("Walk", "Left stick", "W, A, S and D"),
            new GameControlsRow("Run", "B", "Shift"),
            new GameControlsRow("Sneak", "", "Shift"),
            new GameControlsRow("Call", "", "Space bar"),
            new GameControlsRow("Own names", "", "<32>"));
    }

    [Fact]
    public void The_real_engine_is_paused_while_a_screen_is_open_also_when_something_else_resumes_it()
    {
        //Arrange
        var engine = Engine.Instance;
        engine.Resume();
        using var screens = new GameScreens(engine);

        try
        {
            //Act
            screens.Open(Pause());
            var opened = engine.IsPaused;
            engine.Resume();
            var resumedBehind = engine.IsPaused;
            screens.Close();

            //Assert
            opened.Should().BeTrue();
            resumedBehind.Should().BeTrue();
            engine.IsPaused.Should().BeFalse();
        }
        finally
        {
            screens.Dispose();
            engine.Resume();
        }
    }

    [Fact]
    public void GameScreens_need_an_engine()
    {
        //Act
        Action act = () => _ = new GameScreens(null!);

        //Assert
        act.Should().Throw<ArgumentNullException>();
    }

    private sealed class Keyboard : IKeyboardAdapter
    {
        public HashSet<int> Down { get; } = [];

        public KeyboardModifierState CurrentKeyboardModifiers => KeyboardModifierState.None;

        public bool IsDown(int keyCode) => Down.Contains(keyCode);
    }

    private sealed class Pad : IGamepadAdapter
    {
        public HashSet<string> Pressed { get; } = [];

        public string GamepadId => "pad";

        public IReadOnlyCollection<string> PressedButtons => Pressed;

        public GamepadStickState? LeftStick { get; set; }

        public GamepadStickState? RightStick { get; set; }

        public float LeftTrigger => 0f;

        public float RightTrigger => 0f;
    }
}
