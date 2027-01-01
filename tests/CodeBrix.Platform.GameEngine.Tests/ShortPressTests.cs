using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using CodeBrix.Platform.GameEngine.Input;
using CodeBrix.Platform.GameEngine.Input.Actions;
using CodeBrix.Platform.GameEngine.Input.Gamepad;
using CodeBrix.Platform.GameEngine.Input.Keyboard;
using CodeBrix.Platform.GameEngine.Input.Mouse;
using CodeBrix.Platform.GameEngine.Timers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Platform.GameEngine.Tests;

/// <summary>
/// Buttons and keys that go down and come up between two polls: every press reaches the game once, as a
/// press and then a release, and nothing from the time of a pause arrives afterwards.
/// </summary>
public class ShortPressTests : IDisposable
{
    private const int Key = 0x20;

    private static readonly long Poll = HighResTimer.TicksPerSecond / 60;

    private readonly PretendMouse _mouse = new();
    private readonly PretendKeyboard _keyboard = new();
    private readonly List<string> _events = new();
    private long _tick = HighResTimer.TicksPerSecond;

    /// <summary>Clears the global pollers.</summary>
    public void Dispose()
    {
        MouseEventPoller.Reset();
        KeyboardEventPoller.ResetForTests();
        GC.SuppressFinalize(this);
    }

    private MouseEventPoller StartMouse(double secondsBetweenEvents = 0)
    {
        MouseEventPoller.Initialize(_mouse, new MouseEventConfiguration(trackMouseMovement: false, secondsBetweenEvents));
        var poller = MouseEventPoller.Instance!;
        poller.MouseEvent += e =>
        {
            foreach (var (button, state) in e.ButtonStates)
            {
                if (state.JustPressed)
                    _events.Add($"{button} down {e.CurrentPosition.X},{e.CurrentPosition.Y}");

                if (state.JustReleased)
                    _events.Add($"{button} up {e.CurrentPosition.X},{e.CurrentPosition.Y}");
            }
        };
        PollMouse();

        return poller;
    }

    private void PollMouse(int times = 1)
    {
        for (int i = 0; i < times; i++)
            MouseEventPoller.Instance!.PollForEvents(_tick += Poll);
    }

    private KeyboardEventPoller StartKeyboard()
    {
        KeyboardEventPoller.Initialize(_keyboard);
        var poller = KeyboardEventPoller.Instance!;
        poller.KeyDown += e => _events.Add(e.KeyAction.ToString());
        poller.StartMonitoringKey(Key, "Space", timeBetweenEvents: 1000);
        PollKeyboard();

        return poller;
    }

    private void PollKeyboard(int times = 1)
    {
        for (int i = 0; i < times; i++)
            KeyboardEventPoller.Instance!.PollForEvents(_tick += Poll);
    }

    [Fact]
    public void A_click_between_two_polls_gives_a_press_and_then_a_release()
    {
        //Arrange
        StartMouse();
        _mouse.CurrentPosition = new Point(5, 6);
        _mouse.Press(MouseButton.Left);
        _mouse.CurrentPosition = new Point(7, 8);
        _mouse.Release(MouseButton.Left);
        _mouse.CurrentPosition = new Point(90, 90);

        //Act
        PollMouse();
        var first = _events.ToArray();
        PollMouse(3);

        //Assert
        first.Should().Equal("Left down 5,6");
        _events.Should().Equal("Left down 5,6", "Left up 7,8");
    }

    [Fact]
    public void Three_clicks_between_two_polls_are_three_clicks()
    {
        //Arrange
        StartMouse();
        for (int i = 0; i < 3; i++)
        {
            _mouse.Press(MouseButton.Left);
            _mouse.Release(MouseButton.Left);
        }

        //Act
        PollMouse(12);

        //Assert
        _events.Count.Should().Be(6);
        _events.Count(text => text.StartsWith("Left down", StringComparison.Ordinal)).Should().Be(3);
        _events.Where((_, index) => index % 2 == 0).Should().OnlyContain(text => text.Contains("down"));
    }

    [Fact]
    public void A_held_button_is_pressed_once_and_released_once()
    {
        //Arrange
        var poller = StartMouse();
        int events = 0;
        poller.MouseEvent += _ => events++;

        //Act
        _mouse.Press(MouseButton.Left);
        PollMouse(4);
        var isDown = poller.ButtonStates[MouseButton.Left].IsDown;
        _mouse.Release(MouseButton.Left);
        PollMouse(4);

        //Assert
        isDown.Should().BeTrue();
        _events.Should().Equal("Left down 0,0", "Left up 0,0");
        events.Should().Be(5, "every poll reports a held button, and one more its release");
    }

    [Fact]
    public void A_button_released_and_pressed_again_between_two_polls_gives_both()
    {
        //Arrange
        var poller = StartMouse();
        _mouse.Press(MouseButton.Left);
        PollMouse();
        _events.Clear();

        //Act
        _mouse.Release(MouseButton.Left);
        _mouse.Press(MouseButton.Left);
        PollMouse(4);

        //Assert
        _events.Should().Equal("Left up 0,0", "Left down 0,0");
        poller.ButtonStates[MouseButton.Left].IsDown.Should().BeTrue();
    }

    [Fact]
    public void Two_buttons_pressed_at_one_place_arrive_in_one_event()
    {
        //Arrange
        var poller = StartMouse();
        int events = 0;
        poller.MouseEvent += _ => events++;

        //Act
        _mouse.Press(MouseButton.Left);
        _mouse.Press(MouseButton.Right);
        PollMouse();

        //Assert
        events.Should().Be(1);
        _events.Should().Equal("Left down 0,0", "Right down 0,0");
    }

    [Fact]
    public void A_click_waits_for_the_time_between_two_events()
    {
        //Arrange - room for one event in three polls.
        StartMouse(secondsBetweenEvents: 0.05);
        _mouse.Press(MouseButton.Right);
        _mouse.Release(MouseButton.Right);

        //Act
        PollMouse();
        var first = _events.Count;
        PollMouse();
        var second = _events.Count;
        PollMouse(6);

        //Assert
        first.Should().Be(1);
        second.Should().Be(1);
        _events.Should().Equal("Right down 0,0", "Right up 0,0");
    }

    [Fact]
    public void A_press_taken_away_before_it_was_reported_is_forgotten()
    {
        //Arrange
        StartMouse();
        _mouse.Press(MouseButton.Left);
        _mouse.Release(MouseButton.Left);
        _mouse.Press(MouseButton.Left);

        //Act
        _mouse.Cancel(MouseButton.Left);
        PollMouse(6);

        //Assert - the click before it stays.
        _events.Should().Equal("Left down 0,0", "Left up 0,0");
    }

    [Fact]
    public void A_press_taken_away_after_it_was_reported_ends_as_released()
    {
        //Arrange
        StartMouse();
        _mouse.Press(MouseButton.Left);
        PollMouse();

        //Act
        _mouse.Cancel(MouseButton.Left);
        PollMouse(3);

        //Assert
        _events.Should().Equal("Left down 0,0", "Left up 0,0");
    }

    [Theory]
    [InlineData(0)] // the poller is paused
    [InlineData(1)] // the engine is paused
    [InlineData(2)] // nothing polls for a while
    public void Clicks_from_the_time_of_a_pause_do_not_arrive_afterwards(int pause)
    {
        //Arrange
        var poller = StartMouse();

        //Act
        if (pause == 0)
            poller.Configuration!.IsPaused = true;

        _mouse.Press(MouseButton.Left);
        _mouse.Release(MouseButton.Left);

        if (pause == 0)
        {
            PollMouse();
            poller.Configuration!.IsPaused = false;
        }
        else if (pause == 1)
        {
            MissedInput.NotePauseEnded();
        }
        else
        {
            _tick += HighResTimer.TicksPerSecond;
        }

        PollMouse(4);
        var missed = _events.Count;
        _mouse.Press(MouseButton.Left);
        _mouse.Release(MouseButton.Left);
        PollMouse(4);

        //Assert
        missed.Should().Be(0);
        _events.Should().Equal("Left down 0,0", "Left up 0,0");
    }

    [Fact]
    public void A_button_held_through_a_pause_is_released_when_it_came_up()
    {
        //Arrange
        var poller = StartMouse();
        _mouse.Press(MouseButton.Left);
        PollMouse();

        //Act
        poller.Configuration!.IsPaused = true;
        _mouse.Release(MouseButton.Left);
        PollMouse();
        poller.Configuration!.IsPaused = false;
        PollMouse(3);

        //Assert
        _events.Should().Equal("Left down 0,0", "Left up 0,0");
    }

    [Fact]
    public void An_adapter_without_changes_works_as_before()
    {
        //Arrange
        var plain = new PlainMouse();
        MouseEventPoller.Initialize(plain, new MouseEventConfiguration(trackMouseMovement: false));
        var states = new List<(bool Pressed, bool Released)>();
        MouseEventPoller.Instance!.MouseEvent += e =>
            states.Add((e.ButtonStates[MouseButton.Left].JustPressed, e.ButtonStates[MouseButton.Left].JustReleased));

        //Act
        plain.PressedButtons.Add(MouseButton.Left);
        PollMouse(2);
        plain.PressedButtons.Remove(MouseButton.Left);
        PollMouse(2);

        //Assert
        states.Should().Equal((true, false), (false, false), (false, true));
    }

    [Fact]
    public void Random_clicks_and_polls_give_every_press_and_release_in_order()
    {
        //Arrange
        var poller = StartMouse();
        var random = new Random(20261231);
        var expected = new List<string>();
        var down = new HashSet<MouseButton>();
        MouseButton[] buttons = [MouseButton.Left, MouseButton.Right, MouseButton.Middle];

        //Act
        for (int i = 0; i < 4000; i++)
        {
            if (random.Next(3) == 0)
            {
                PollMouse();
                continue;
            }

            var button = buttons[random.Next(3)];
            _mouse.CurrentPosition = new Point(random.Next(3), 0);
            string position = $"{_mouse.CurrentPosition.X},0";

            if (down.Add(button))
            {
                _mouse.Press(button);
                expected.Add($"{button} down {position}");
            }
            else
            {
                down.Remove(button);
                _mouse.Release(button);
                expected.Add($"{button} up {position}");
            }
        }

        PollMouse(8000);

        //Assert
        foreach (var button in buttons)
        {
            _events.Where(text => text.StartsWith(button.ToString(), StringComparison.Ordinal))
                .Should().Equal(expected.Where(text => text.StartsWith(button.ToString(), StringComparison.Ordinal)));
            poller.ButtonStates[button].IsDown.Should().Be(down.Contains(button));
        }
    }

    [Fact]
    public void A_key_pressed_and_released_between_two_polls_gives_both_events()
    {
        //Arrange
        StartKeyboard();
        _keyboard.Press(Key);
        _keyboard.Release(Key);

        //Act
        PollKeyboard();
        var first = _events.ToArray();
        PollKeyboard(3);

        //Assert
        first.Should().Equal("Pressed");
        _events.Should().Equal("Pressed", "Released");
    }

    [Fact]
    public void A_key_pressed_twice_and_then_held_gives_two_presses()
    {
        //Arrange
        StartKeyboard();
        _keyboard.Press(Key);
        _keyboard.Release(Key);
        _keyboard.Press(Key);

        //Act
        PollKeyboard(5);

        //Assert
        _events.Should().Equal("Pressed", "Released", "Pressed");
    }

    [Theory]
    [InlineData(0)] // the poller is paused
    [InlineData(1)] // the engine is paused
    [InlineData(2)] // nothing polls for a while
    public void Keys_from_the_time_of_a_pause_do_not_arrive_afterwards(int pause)
    {
        //Arrange
        var poller = StartKeyboard();

        //Act
        poller.PauseAllKeyEvents = pause == 0;
        _keyboard.Press(Key);
        _keyboard.Release(Key);

        if (pause == 0)
        {
            PollKeyboard();
            poller.PauseAllKeyEvents = false;
        }
        else if (pause == 1)
        {
            MissedInput.NotePauseEnded();
        }
        else
        {
            _tick += HighResTimer.TicksPerSecond;
        }

        PollKeyboard(3);
        var missed = _events.Count;
        _keyboard.Press(Key);
        PollKeyboard(3);

        //Assert
        missed.Should().Be(0);
        _events.Should().Equal("Pressed");
    }

    [Fact]
    public void An_action_is_pressed_once_for_a_key_pressed_between_two_polls()
    {
        //Arrange
        var profile = new InputBindingProfile("Keys").Bind("Fire", InputBinding.Key(Key));
        var map = new InputActionMap(profile, () => _keyboard, () => Array.Empty<IGamepadAdapter>());
        const double step = 1d / 60;
        map.Update(step);
        var pressed = new List<bool>();
        var released = new List<bool>();

        //Act
        _keyboard.Press(Key);
        _keyboard.Release(Key);

        for (int i = 0; i < 4; i++)
        {
            map.Update(step);
            pressed.Add(map.WasPressed("Fire"));
            released.Add(map.WasReleased("Fire"));
        }

        //Assert
        pressed.Should().Equal(true, false, false, false);
        released.Should().Equal(false, true, false, false);
    }

    [Fact]
    public void An_action_goes_on_with_another_keyboard_whose_count_starts_anew()
    {
        //Arrange
        IKeyboardAdapter keyboard = _keyboard;
        var profile = new InputBindingProfile("Keys").Bind("Fire", InputBinding.Key(Key));
        var map = new InputActionMap(profile, () => keyboard, () => Array.Empty<IGamepadAdapter>());
        map.Update(0.01);
        for (int i = 0; i < 5; i++)
        {
            _keyboard.Press(Key);
            map.Update(0.01);
            _keyboard.Release(Key);
            map.Update(0.01);
        }

        //Act
        keyboard = new PretendKeyboard();
        int presses = 0;
        for (int i = 0; i < 10; i++)
        {
            map.Update(0.01);
            presses += map.WasPressed("Fire") ? 1 : 0;
        }

        //Assert
        presses.Should().Be(0);
        map.IsHeld("Fire").Should().BeFalse();
    }

    private sealed class PretendMouse : IMouseAdapter
    {
        private readonly List<MouseButtonChange> _changes = new();
        private readonly HashSet<MouseButton> _pressed = new();

        public Point CurrentPosition { get; set; }

        public HashSet<MouseButton> PressedButtons => new(_pressed);

        public KeyboardModifierState CurrentKeyboardModifiers => KeyboardModifierState.None;

        public int ScrollDelta => 0;

        public IReadOnlyList<MouseButtonChange> ConsumeButtonChanges()
        {
            var changes = _changes.ToArray();
            _changes.Clear();
            return changes;
        }

        public void Press(MouseButton button) => Change(button, MouseButtonChangeKind.Pressed);

        public void Release(MouseButton button) => Change(button, MouseButtonChangeKind.Released);

        public void Cancel(MouseButton button) => Change(button, MouseButtonChangeKind.Canceled);

        private void Change(MouseButton button, MouseButtonChangeKind kind)
        {
            _changes.Add(new MouseButtonChange(button, kind, CurrentPosition, KeyboardModifierState.None));

            if (kind == MouseButtonChangeKind.Pressed)
                _pressed.Add(button);
            else
                _pressed.Remove(button);
        }
    }

    private sealed class PlainMouse : IMouseAdapter
    {
        public Point CurrentPosition => default;

        public HashSet<MouseButton> PressedButtons { get; } = new();

        public KeyboardModifierState CurrentKeyboardModifiers => KeyboardModifierState.None;

        public int ScrollDelta => 0;
    }

    private sealed class PretendKeyboard : IKeyboardAdapter
    {
        private readonly HashSet<int> _down = new();
        private int _presses;

        public KeyboardModifierState CurrentKeyboardModifiers => KeyboardModifierState.None;

        public bool IsDown(int keyCode) => _down.Contains(keyCode);

        public int GetPressCount(int keyCode) => keyCode == Key ? _presses : 0;

        public void Press(int keyCode)
        {
            if (_down.Add(keyCode))
                _presses++;
        }

        public void Release(int keyCode) => _down.Remove(keyCode);
    }
}
