using System;
using System.Collections.Generic;
using System.Drawing;
using System.Numerics;
using CodeBrix.GameEngine.Input.Actions;
using CodeBrix.GameEngine.Input.Gamepad;
using CodeBrix.GameEngine.Input.Keyboard;
using CodeBrix.GameEngine.Input.Mouse;
using CodeBrix.GameEngine.Input.Touch;
using CodeBrix.GameEngine.Input.Touch.Gestures;
using CodeBrix.GameEngine.Timers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests;

/// <summary>
/// Actions bound to the mouse, to taps and swipes, to buttons on the screen and to diagonals. The devices are simulated.
/// </summary>
public class InputActionMapScreenAndMouseTests : IDisposable
{
    private const double Step = 1.0 / 60;

    private readonly FakeMouse _mouse = new();
    private readonly FakeTouchInput _touch = new();
    private readonly SimulatedGamepad _pad = new();
    private readonly SimulatedGamepadManager _pads;
    private readonly VirtualControls _controls;
    private readonly InputActionMap _map;

    public InputActionMapScreenAndMouseTests()
    {
        _pads = new SimulatedGamepadManager(_pad);
        _controls = new VirtualControls(() => _touch) { Margin = 0f, Visibility = VirtualControlsVisibility.Always };
        _controls.SetSize(1000f, 600f);
        var profile = new InputBindingProfile("All")
            .Bind("Click", InputBinding.MouseButton(MouseButton.Left))
            .Bind("Jump", InputBinding.Tap())
            .Bind("Dash", InputBinding.Swipe(SwipeDirection.Right))
            .Bind("Bomb", InputBinding.VirtualButton("bomb"), InputBinding.GamepadButton(GamepadButtons.B))
            .Bind("Fire", InputBinding.VirtualButton("fire"))
            .Bind("UpLeft", InputBinding.StickPush(GamepadStick.Left, StickDirection.Up | StickDirection.Left))
            .Bind("PadUpLeft", InputBinding.DPad(StickDirection.Up | StickDirection.Left));
        _map = new InputActionMap(profile, () => null, () => _pads.ConnectedAdapters, () => _mouse, () => _touch);
        _map.Update(0);
    }

    public void Dispose()
    {
        _map.Detach();
        _controls.Dispose();
        TouchEventPoller.Reset();
        MouseEventPoller.Reset();
        GC.SuppressFinalize(this);
    }

    private static long Ticks(double seconds) => (long)(seconds * HighResTimer.TicksPerSecond);

    private void Tap(int id = 1)
    {
        _touch.Begin(id, new Point(500, 100), Ticks(1));
        _touch.End(id, new Point(500, 100), Ticks(1.1));
    }

    private (bool Held, bool Pressed, bool Released) Next(string action)
    {
        _map.Update(Step);
        return (_map.IsHeld(action), _map.WasPressed(action), _map.WasReleased(action));
    }

    [Fact]
    public void A_button_of_the_mouse_is_held_pressed_and_released()
    {
        //Act
        _map.LastDevice = InputDeviceKind.Gamepad;
        _mouse.Press(MouseButton.Left);
        var down = Next("Click");
        var device = _map.LastDevice;
        var held = Next("Click");
        _mouse.Release(MouseButton.Left);
        var up = Next("Click");

        //Assert
        down.Should().Be((true, true, false));
        held.Should().Be((true, false, false));
        up.Should().Be((false, false, true));
        device.Should().Be(InputDeviceKind.KeyboardMouse);
        _map.GetActionLabel("Click").Should().Be("Left mouse button");
    }

    [Fact]
    public void A_click_between_two_steps_is_not_lost_and_another_button_or_a_finger_is_not_one()
    {
        //Act
        _mouse.Press(MouseButton.Left);
        _mouse.Release(MouseButton.Left);
        var quick = Next("Click");
        Next("Click");
        _mouse.Press(MouseButton.Right);
        var other = Next("Click");
        _mouse.IsTouch = true;
        _mouse.PressedButtons.Add(MouseButton.Left);
        var finger = Next("Click");

        //Assert
        quick.Pressed.Should().BeTrue();
        other.Should().Be((false, false, false));
        finger.Should().Be((false, false, false));
    }

    [Fact]
    public void A_button_held_when_the_map_starts_waits_for_its_release()
    {
        //Arrange
        _mouse.Press(MouseButton.Left);
        var map = new InputActionMap(_map.Profile, () => null, () => null, () => _mouse, () => null);

        //Act
        map.Update(0);
        map.Update(Step);

        //Assert
        map.IsHeld("Click").Should().BeFalse();
        map.WasPressed("Click").Should().BeFalse();
    }

    [Fact]
    public void A_tap_presses_for_one_step_and_is_released_in_the_next()
    {
        //Act
        Tap();
        Tap();
        var first = Next("Jump");
        var device = _map.LastDevice;
        var second = Next("Jump");
        var third = Next("Jump");

        //Assert
        first.Should().Be((true, true, false));
        second.Should().Be((false, false, true));
        third.Should().Be((false, false, false));
        device.Should().Be(InputDeviceKind.Touch);
        _map.GetActionLabel("Jump").Should().Be("Tap");
        _map.GetActionLabel("Dash").Should().Be("Swipe right");
    }

    [Fact]
    public void Taps_in_steps_one_after_the_other_are_two_presses()
    {
        //Act
        Tap();
        var first = Next("Jump");
        Tap();
        var second = Next("Jump");
        var third = Next("Jump");

        //Assert
        first.Pressed.Should().BeTrue();
        second.Should().Be((false, false, true));
        third.Should().Be((true, true, false));
    }

    [Fact]
    public void A_swipe_acts_in_its_direction_only_and_is_no_tap()
    {
        //Act
        _touch.Begin(1, new Point(100, 100), Ticks(1));
        _touch.Move(1, new Point(200, 100), Ticks(1.05));
        _touch.End(1, new Point(300, 110), Ticks(1.1));
        var right = Next("Dash");
        Next("Dash");
        _touch.Begin(1, new Point(300, 100), Ticks(2));
        _touch.End(1, new Point(100, 100), Ticks(2.1));
        var left = Next("Dash");

        //Assert
        right.Should().Be((true, true, false));
        left.Should().Be((false, false, false));
        _map.WasPressed("Jump").Should().BeFalse();
    }

    [Fact]
    public void A_tap_from_a_long_stall_is_dropped()
    {
        //Act
        Tap();
        _map.Update(2.0);

        //Assert
        _map.WasPressed("Jump").Should().BeFalse();
    }

    [Fact]
    public void A_button_on_the_screen_is_found_by_its_name_and_its_finger_is_no_gesture()
    {
        //Arrange
        _controls.Add(new VirtualButton("bomb", "Boom", ScreenCorner.BottomRight, new Vector2(0.2f, 0.2f), 0.1f));
        _controls.Add(new VirtualButton(GamepadButtons.A, "", ScreenCorner.BottomLeft, new Vector2(0.2f, 0.2f), 0.1f) { Name = "fire" });
        _map.VirtualControls = _controls;
        _map.Update(Step);

        //Act
        _touch.Begin(1, new Point(880, 480), Ticks(1));
        var bomb = Next("Bomb");
        var label = _map.GetActionLabel("Bomb");
        _touch.Begin(2, new Point(120, 480), Ticks(1));
        var fire = Next("Fire");
        _touch.End(1, new Point(880, 480), Ticks(1.1));
        _touch.End(2, new Point(120, 480), Ticks(1.1));
        var released = Next("Bomb");
        bool tapped = _map.WasPressed("Jump");
        Tap(3);
        var beside = Next("Jump");

        //Assert
        bomb.Should().Be((true, true, false));
        (label, _map.LastDevice).Should().Be(("Boom", InputDeviceKind.Touch));
        fire.Should().Be((true, true, false));
        released.Should().Be((false, false, true));
        tapped.Should().BeFalse();
        beside.Should().Be((true, true, false));
    }

    [Fact]
    public void A_tap_counts_while_another_finger_holds_a_stick()
    {
        //Arrange
        _controls.Add(new VirtualStick(GamepadStick.Left, ScreenCorner.BottomLeft, new Vector2(0.25f, 0.25f)));
        _map.VirtualControls = _controls;
        _map.Update(Step);

        //Act
        _touch.Begin(1, new Point(150, 450), Ticks(1));
        Tap(2);

        //Assert
        Next("Jump").Pressed.Should().BeTrue();
    }

    [Fact]
    public void A_real_gamepad_does_not_press_a_button_of_the_screen()
    {
        //Act
        _pad.Press("fire", GamepadButtons.B);
        var fire = Next("Fire");

        //Assert
        fire.Pressed.Should().BeFalse();
        _map.WasPressed("Bomb").Should().BeTrue();
        _map.GetActionLabel("Bomb", InputDeviceKind.Gamepad).Should().Be("B");
        _map.GetActionLabel("Bomb", InputDeviceKind.Touch).Should().Be("bomb");
    }

    [Fact]
    public void A_diagonal_needs_both_ways_at_once()
    {
        //Act
        _pad.LeftStick = new GamepadStickState(-0.7f, 0.2f);
        _pad.Press(GamepadButtons.DPadUp);
        var leftOnly = Next("UpLeft");
        bool padUpOnly = _map.IsHeld("PadUpLeft");
        _pad.LeftStick = new GamepadStickState(-0.7f, 0.7f);
        _pad.Press(GamepadButtons.DPadLeft);
        var both = Next("UpLeft");
        bool padBoth = _map.IsHeld("PadUpLeft");
        _pad.LeftStick = new GamepadStickState(-0.7f, 0.4f);
        var stillHeld = Next("UpLeft");
        _pad.LeftStick = new GamepadStickState(-0.7f, 0.1f);
        var over = Next("UpLeft");

        //Assert
        (leftOnly.Held, padUpOnly).Should().Be((false, false));
        both.Should().Be((true, true, false));
        padBoth.Should().BeTrue();
        stillHeld.Held.Should().BeTrue();
        over.Should().Be((false, false, true));
        _map.GetActionLabel("UpLeft", InputDeviceKind.Gamepad).Should().Be("Left stick up left");
        _map.GetActionLabel("PadUpLeft", InputDeviceKind.Gamepad).Should().Be("D-pad up left");
    }

    [Fact]
    public void A_simulated_gamepad_comes_goes_and_keeps_what_it_was_asked_to_rumble()
    {
        //Arrange
        var connected = _pads.ConnectedAdapters;
        var second = new SimulatedGamepad("second") { HasRumble = false };

        //Act
        _pads.Connect(second);
        _pads.Connect(second);
        int count = connected.Count;
        second.Press(GamepadButtons.B);
        var pressed = Next("Bomb");
        foreach (var pad in connected) // as somebody unplugs it
            _pads.Disconnect(pad == second ? second : _pad);
        var gone = Next("Bomb");
        var refused = second.Rumble(2f, 0.5f, 1);

        //Assert
        count.Should().Be(2);
        pressed.Pressed.Should().BeTrue();
        gone.Should().Be((false, false, true));
        connected.Count.Should().Be(0);
        refused.Should().Be(RumbleResult.NotSupported);
        second.RumbleRequests.Should().Equal(new RumbleEffect(1f, 0.5f, 1));
    }

    [Fact]
    public void The_engines_own_mouse_and_fingers_are_read_and_a_pause_forgets_a_finger()
    {
        //Arrange
        var adapter = new FakeTouchAdapter();
        TouchEventPoller.Initialize(adapter, new TouchEventConfiguration());
        MouseEventPoller.Initialize(_mouse, new MouseEventConfiguration(false));
        var poller = TouchEventPoller.Instance!;
        var map = new InputActionMap(_map.Profile);
        map.Update(0);

        //Act: the end of this finger is never told
        adapter.Begin(1, new Point(10, 10));
        poller.PollForEvents(Ticks(1));
        poller.StopMonitoringTouch();
        poller.StartMonitoringTouch(0);
        adapter.End(1, new Point(10, 10));
        poller.PollForEvents(Ticks(2));
        map.Update(Step);
        bool afterPause = map.WasPressed("Jump");
        adapter.Begin(2, new Point(10, 10));
        poller.PollForEvents(Ticks(3));
        adapter.End(2, new Point(10, 10));
        poller.PollForEvents(Ticks(3.1));
        _mouse.Press(MouseButton.Left);
        map.Update(Step);

        //Assert
        afterPause.Should().BeFalse();
        map.WasPressed("Jump").Should().BeTrue();
        map.WasPressed("Click").Should().BeTrue();
        map.Detach();
    }

    [Fact]
    public void Two_quick_touches_of_a_button_on_the_screen_are_two_presses()
    {
        //Arrange
        _controls.Add(new VirtualButton("bomb", "Boom", ScreenCorner.BottomRight, new Vector2(0.2f, 0.2f), 0.1f));
        _map.VirtualControls = _controls;
        _map.Update(Step);

        //Act
        _controls.TouchDown(1, new Vector2(880f, 480f));
        var first = Next("Bomb");
        _controls.TouchUp(1);
        _controls.TouchDown(1, new Vector2(880f, 480f)); // up and down again before the next step
        var up = Next("Bomb");
        var again = Next("Bomb");

        //Assert
        first.Pressed.Should().BeTrue();
        up.Should().Be((false, false, true));
        again.Should().Be((true, true, false));
    }

    private sealed class FakeMouse : IMouseAdapter
    {
        private readonly Dictionary<MouseButton, int> _presses = [];

        public Point CurrentPosition => default;

        public HashSet<MouseButton> PressedButtons { get; } = [];

        public KeyboardModifierState CurrentKeyboardModifiers => KeyboardModifierState.None;

        public int ScrollDelta => 0;

        public bool IsTouch { get; set; }

        public int GetPressCount(MouseButton button) => _presses.GetValueOrDefault(button);

        public void Press(MouseButton button)
        {
            _presses[button] = GetPressCount(button) + 1;
            PressedButtons.Add(button);
        }

        public void Release(MouseButton button) => PressedButtons.Remove(button);
    }
}
