using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using CodeBrix.GameEngine.Input.Gamepad;
using System;
using System.Linq;
using System.Threading;
using CodeBrix.GameEngine.Host.Input.Gamepad;
using CodeBrix.Sdl3;
using SilverAssertions;
using Xunit;
using static CodeBrix.Sdl3.SDL3;

namespace CodeBrix.GameEngine.Host.Tests;

/// <summary>
/// The tests that start SDL. It has one state for the whole process, so they do not run side by side.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public class SdlCollection
{
    /// <summary>The name of the collection.</summary>
    public const string Name = "SDL";
}

/// <summary>
/// Validates what <see cref="SdlGamepadManager"/> reports, with a gamepad that SDL simulates and, for the
/// keyboard focus, a window of SDL's dummy video driver, which has it while it is shown.
/// </summary>
[Collection(SdlCollection.Name)]
public sealed unsafe class SdlGamepadInputTests : IDisposable
{
    private readonly SdlGamepadManager _manager;

    public SdlGamepadInputTests()
    {
        Engine.Instance.Configuration.AllowGamepadInputWithoutFocus = false;
        SdlGamepadManager.TryStart(out _manager).Should().BeTrue();
    }

    public void Dispose()
    {
        _manager.Dispose();
        Engine.Instance.Configuration.AllowGamepadInputWithoutFocus = false;
    }

    [Fact]
    public void a_gamepad_that_is_connected_and_disconnected_later_is_noticed()
    {
        //Arrange
        int before = _manager.ConnectedAdapters.Count;

        //Act
        var pad = new VirtualPad();
        _manager.Update();
        int connected = _manager.ConnectedAdapters.Count;
        string name = _manager.ConnectedAdapters.Last().Name;
        pad.Dispose();
        _manager.Update();

        //Assert
        connected.Should().Be(before + 1);
        name.Should().Be("Test pad");
        _manager.ConnectedAdapters.Count.Should().Be(before);
    }

    [Fact]
    public void buttons_sticks_and_triggers_are_reported()
    {
        //Arrange
        using var pad = new VirtualPad();
        var adapter = ConnectedPad(pad);

        //Act
        pad.Press(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_SOUTH);
        pad.Press(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_LEFT);
        pad.Move(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTX, short.MaxValue);
        pad.Move(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHTY, short.MinValue);
        pad.Move(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHT_TRIGGER, short.MaxValue);
        _manager.Update();

        //Assert
        adapter.PressedButtons.Should().BeEquivalentTo([SdlGamepadButtons.A, SdlGamepadButtons.DPadLeft]);
        adapter.LeftStick!.Value.X.Should().Be(1f);
        adapter.RightStick!.Value.Y.Should().Be(1f);
        adapter.RightTrigger.Should().Be(1f);
        adapter.LeftTrigger.Should().Be(0f);

        //Act
        pad.Release(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_SOUTH);
        _manager.Update();

        //Assert
        adapter.PressedButtons.Should().BeEquivalentTo([SdlGamepadButtons.DPadLeft]);
    }

    [Fact]
    public void sticks_at_their_ends_count_as_centered_until_the_gamepad_has_sent_something()
    {
        //Arrange - what a Bluetooth controller reads before its first report.
        using var pad = new VirtualPad();
        pad.Move(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTX, short.MinValue);
        pad.Move(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTY, short.MinValue);
        pad.Move(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHTX, short.MinValue);
        pad.Move(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHTY, short.MinValue);
        var adapter = ConnectedPad(pad);

        //Act
        for (int i = 0; i < 200; i++) { _manager.Update(); }

        //Assert - SDL itself reports the full deflection.
        pad.SdlReports(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTX).Should().Be(short.MinValue);
        adapter.LeftStick!.Value.Magnitude.Should().Be(0f);
        adapter.RightStick!.Value.Magnitude.Should().Be(0f);

        //Act - one axis gets its first report, the others are still waiting.
        pad.Move(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTX, 0);
        _manager.Update();

        //Assert
        adapter.LeftStick!.Value.Magnitude.Should().Be(0f);
        adapter.RightStick!.Value.Magnitude.Should().Be(0f);

        //Act - from now on the end of that axis is real.
        pad.Move(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTX, short.MinValue);
        _manager.Update();

        //Assert
        adapter.LeftStick!.Value.X.Should().Be(-1f);
        adapter.LeftStick!.Value.Y.Should().Be(0f);
    }

    [Fact]
    public void a_bluetooth_controller_is_centered_from_the_connection_to_its_first_report()
    {
        //Arrange - seen with an Xbox One S controller: -32768 on every axis for about three seconds.
        using var pad = new VirtualPad();
        for (var axis = SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTX; axis < SDL_GamepadAxis.SDL_GAMEPAD_AXIS_COUNT; axis++)
        {
            pad.Move(axis, short.MinValue);
        }

        //Act
        float largest = 0f;
        for (int i = 0; i < 200; i++)
        {
            var waiting = ConnectedPad(pad);
            largest = MathF.Max(largest, MathF.Max(waiting.LeftStick!.Value.Magnitude, waiting.RightStick!.Value.Magnitude));
            largest = MathF.Max(largest, MathF.Max(waiting.LeftTrigger, waiting.RightTrigger));
        }

        //Assert
        largest.Should().Be(0f);

        //Act - the first report: the player's thumb is on the left stick.
        pad.Move(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTX, 3277);
        pad.Move(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTY, -4588);
        pad.Move(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHTX, 1311);
        pad.Move(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHTY, 1638);
        var adapter = ConnectedPad(pad);

        //Assert
        adapter.LeftStick!.Value.X.Should().BeInRange(0.09f, 0.11f);
        adapter.LeftStick!.Value.Y.Should().BeInRange(0.13f, 0.15f);
        adapter.RightStick!.Value.X.Should().BeInRange(0.03f, 0.05f);
        adapter.RightStick!.Value.Y.Should().BeInRange(-0.06f, -0.04f);
    }

    [Fact]
    public void triggers_at_rest_and_buttons_are_reported_at_once_before_the_sticks_have_moved()
    {
        //Arrange
        using var pad = new VirtualPad();
        pad.Move(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTX, short.MinValue);
        pad.Press(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_SOUTH);

        //Act
        var adapter = ConnectedPad(pad);

        //Assert
        adapter.PressedButtons.Should().BeEquivalentTo([SdlGamepadButtons.A]);
        adapter.LeftTrigger.Should().Be(0f);
        adapter.RightTrigger.Should().Be(0f);
        adapter.LeftStick!.Value.X.Should().Be(0f);
    }

    [Fact]
    public void a_stick_that_is_not_at_its_end_is_reported_at_once()
    {
        //Arrange
        using var pad = new VirtualPad();
        pad.Move(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTX, 16384);

        //Act
        var adapter = ConnectedPad(pad);

        //Assert
        adapter.LeftStick!.Value.X.Should().BeInRange(0.49f, 0.51f);
    }

    [Fact]
    public void after_a_reconnection_the_sticks_count_as_centered_again()
    {
        //Arrange - a gamepad whose stick was used, and went away.
        using (var first = new VirtualPad())
        {
            var used = ConnectedPad(first);
            first.Move(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTX, short.MinValue);
            _manager.Update();
            used.LeftStick!.Value.X.Should().Be(-1f);
        }

        _manager.Update();

        //Act
        using var second = new VirtualPad();
        second.Move(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTX, short.MinValue);
        var adapter = ConnectedPad(second);
        _manager.Update();

        //Assert
        adapter.LeftStick!.Value.X.Should().Be(0f);
    }

    [Fact]
    public void another_thread_can_do_all_updates()
    {
        //Arrange
        using var pad = new VirtualPad();
        string[] pressed = [];
        var thread = new Thread(() =>
        {
            var adapter = ConnectedPad(pad);
            pad.Press(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_START);
            _manager.Update();
            pressed = adapter.PressedButtons.ToArray();
        });

        //Act
        thread.Start();
        thread.Join();

        //Assert
        pressed.Should().BeEquivalentTo([SdlGamepadButtons.Start]);
    }

    [Fact]
    public void nothing_is_put_into_the_event_queue()
    {
        //Arrange
        using var pad = new VirtualPad();
        ConnectedPad(pad);
        SDL_FlushEvents((uint)SDL_EventType.SDL_EVENT_FIRST, (uint)SDL_EventType.SDL_EVENT_LAST);

        //Act
        pad.Press(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_EAST);
        pad.Move(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTX, 20000);
        _manager.Update();

        //Assert
        ((bool)SDL_HasEvents((uint)SDL_EventType.SDL_EVENT_JOYSTICK_AXIS_MOTION, (uint)SDL_EventType.SDL_EVENT_GAMEPAD_LAST))
            .Should().BeFalse();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void the_focus_setting_made_before_the_start_reaches_sdl(bool allowed)
    {
        //Arrange
        _manager.Dispose();
        Engine.Instance.Configuration.AllowGamepadInputWithoutFocus = allowed;

        //Act
        SdlGamepadManager.TryStart(out var manager);

        //Assert
        using (manager)
            AllowsBackgroundInput().Should().Be(allowed);
    }

    [Fact]
    public void the_focus_setting_can_be_changed_while_the_manager_runs()
    {
        //Arrange
        bool atStart = AllowsBackgroundInput();

        //Act
        Engine.Instance.Configuration.AllowGamepadInputWithoutFocus = true;
        _manager.Update();
        bool switchedOn = AllowsBackgroundInput();

        Engine.Instance.Configuration.AllowGamepadInputWithoutFocus = false;
        _manager.Update();
        bool switchedOff = AllowsBackgroundInput();

        //Assert
        atStart.Should().BeFalse();
        switchedOn.Should().BeTrue();
        switchedOff.Should().BeFalse();
    }

    [Fact]
    public void a_button_that_is_held_when_the_focus_goes_away_is_reported_as_released()
    {
        //Arrange
        using var pad = new VirtualPad();
        using var window = new TestWindow();
        window.TakeFocus();
        var adapter = ConnectedPad(pad);
        pad.Press(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_SOUTH);
        pad.Move(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTX, short.MaxValue);
        _manager.Update();
        adapter.PressedButtons.Should().NotBeEmpty();

        //Act
        window.LoseFocus();
        _manager.Update();

        //Assert - SDL itself still has the button and the stick.
        pad.SdlReports(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_SOUTH).Should().BeTrue();
        adapter.IsConnected.Should().BeTrue();
        adapter.PressedButtons.Should().BeEmpty();
        adapter.LeftStick!.Value.X.Should().Be(0f);

        //Act - the player comes back and never let go.
        window.TakeFocus();
        _manager.Update();

        //Assert
        adapter.PressedButtons.Should().BeEquivalentTo([SdlGamepadButtons.A]);
    }

    [Fact]
    public void without_focus_new_input_counts_only_when_the_setting_allows_it()
    {
        //Arrange
        using var pad = new VirtualPad();
        var adapter = ConnectedPad(pad);
        using var window = new TestWindow();

        //Act
        pad.Press(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_NORTH);
        _manager.Update();
        string[] byDefault = adapter.PressedButtons.ToArray();
        pad.Release(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_NORTH);
        _manager.Update();

        Engine.Instance.Configuration.AllowGamepadInputWithoutFocus = true;
        _manager.Update();
        pad.Press(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_NORTH);
        _manager.Update();
        string[] allowed = adapter.PressedButtons.ToArray();

        //Assert
        byDefault.Should().BeEmpty();
        allowed.Should().BeEquivalentTo([SdlGamepadButtons.Y]);
    }

    private static bool AllowsBackgroundInput() => SDL_GetHintBoolean(SDL_HINT_JOYSTICK_ALLOW_BACKGROUND_EVENTS, false);

    [Fact]
    public void a_gamepad_that_can_rumble_gets_what_the_game_asks_for_and_stops_when_it_is_told()
    {
        //Arrange
        using var pad = new VirtualPad(canRumble: true);
        SdlGamepadAdapter adapter = ConnectedPad(pad);

        //Act
        RumbleResult started = adapter.Rumble(1f, 0.5f, 2);
        var sent = VirtualPad.Rumbles[^1];
        RumbleResult stopped = adapter.Rumble(float.NaN, 0f, 2);
        int count = VirtualPad.Rumbles.Count;
        adapter.Rumble(0f, 0f, 0);

        //Assert
        adapter.HasRumble.Should().BeTrue();
        (started, stopped).Should().Be((RumbleResult.Accepted, RumbleResult.Accepted));
        sent.Should().Be(((ushort)65535, (ushort)32768));
        VirtualPad.Rumbles[count - 1].Should().Be(((ushort)0, (ushort)0));
        VirtualPad.Rumbles.Count.Should().Be(count); // nothing to stop: nothing is sent
    }

    [Fact]
    public void a_gamepad_without_motors_says_so_and_a_disconnected_one_is_gone()
    {
        //Arrange
        var pad = new VirtualPad();
        SdlGamepadAdapter adapter = ConnectedPad(pad);

        //Act
        RumbleResult connected = adapter.Rumble(1f, 1f, 1);
        var label = adapter.GetButtonLabel(GamepadButtons.A);
        pad.Dispose();
        _manager.Update();

        //Assert
        adapter.HasRumble.Should().BeFalse();
        connected.Should().Be(RumbleResult.NotSupported);
        adapter.Rumble(1f, 1f, 1).Should().Be(RumbleResult.NoSuchPad);
        adapter.GetButtonLabel(GamepadButtons.A).Should().Be(label); // also without the gamepad
    }

    [Fact]
    public void the_manager_stops_every_rumble()
    {
        //Arrange
        using var pad = new VirtualPad(canRumble: true);
        ConnectedPad(pad).Rumble(1f, 1f, 5);

        //Act
        _manager.StopRumble();

        //Assert
        VirtualPad.Rumbles[^1].Should().Be(((ushort)0, (ushort)0));
    }

    [Fact]
    public void a_rumble_ends_with_the_focus_and_none_starts_without_it()
    {
        //Arrange
        using var pad = new VirtualPad(canRumble: true);
        SdlGamepadAdapter adapter = ConnectedPad(pad);
        using var window = new TestWindow();
        window.TakeFocus();
        _manager.Update();
        adapter.Rumble(1f, 1f, 5);

        //Act
        window.LoseFocus();
        _manager.Update();
        var last = VirtualPad.Rumbles[^1];
        RumbleResult without = adapter.Rumble(1f, 1f, 5);
        Engine.Instance.Configuration.AllowGamepadInputWithoutFocus = true;
        _manager.Update();
        RumbleResult allowed = adapter.Rumble(1f, 1f, 5);

        //Assert
        last.Should().Be(((ushort)0, (ushort)0));
        (without, allowed).Should().Be((RumbleResult.NotStarted, RumbleResult.Accepted));
    }

    [Fact]
    public void the_labels_follow_the_maker_of_the_gamepad()
    {
        //Arrange - the numbers of a DualSense.
        using var pad = new VirtualPad(vendor: 0x054c, product: 0x0ce6);

        //Act
        SdlGamepadAdapter adapter = ConnectedPad(pad);

        //Assert
        adapter.Style.Should().Be(GamepadStyle.PlayStation);
        GamepadLabels.GetLabel(adapter, GamepadButtons.A).Should().Be("Cross");
        GamepadLabels.GetLabel(adapter, GamepadButtons.Back).Should().Be("Create");
        GamepadLabels.GetLabel(adapter, GamepadButtons.LeftShoulder).Should().Be("L1");
    }

    private SdlGamepadAdapter ConnectedPad(VirtualPad pad)
    {
        _manager.Update();
        return _manager.ConnectedAdapters.Single(adapter => adapter.InstanceId == pad.Id);
    }

    /// <summary>A window that is hidden, and without the keyboard focus, at first.</summary>
    private sealed class TestWindow : IDisposable
    {
        private readonly SDL_Window* _window;

        public TestWindow()
        {
            SDL_SetHint(SDL_HINT_VIDEO_DRIVER, "dummy"u8);
            ((bool)SDL_InitSubSystem(SDL_InitFlags.SDL_INIT_VIDEO)).Should().BeTrue();
            _window = SDL_CreateWindow("Test", 64, 64, SDL_WindowFlags.SDL_WINDOW_HIDDEN);
            (_window != null).Should().BeTrue();
            (SDL_GetKeyboardFocus() == null).Should().BeTrue();
        }

        public void TakeFocus()
        {
            SDL_ShowWindow(_window);
            (SDL_GetKeyboardFocus() == _window).Should().BeTrue();
        }

        public void LoseFocus()
        {
            SDL_HideWindow(_window);
            (SDL_GetKeyboardFocus() == null).Should().BeTrue();
        }

        public void Dispose()
        {
            SDL_DestroyWindow(_window);
            SDL_QuitSubSystem(SDL_InitFlags.SDL_INIT_VIDEO);
            SDL_ResetHint(SDL_HINT_VIDEO_DRIVER);
        }
    }

    /// <summary>A gamepad that SDL simulates.</summary>
    private sealed class VirtualPad : IDisposable
    {
        private readonly SDL_JoystickID _id;
        private readonly SDL_Joystick* _joystick;

        // What the gamepad was asked to do, newest last. One test uses one rumbling pad at a time.
        public static readonly List<(ushort Low, ushort High)> Rumbles = [];

        [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
        private static SDLBool OnRumble(IntPtr userData, ushort low, ushort high)
        {
            lock (Rumbles)
                Rumbles.Add((low, high));
            return true;
        }

        public VirtualPad(bool canRumble = false, ushort vendor = 0, ushort product = 0)
        {
            Rumbles.Clear();
            SDL_INIT_INTERFACE(out SDL_VirtualJoystickDesc description);
            description.vendor_id = vendor;
            description.product_id = product;
            if (canRumble)
                description.Rumble = &OnRumble;
            description.type = (ushort)SDL_JoystickType.SDL_JOYSTICK_TYPE_GAMEPAD;
            description.naxes = (ushort)SDL_GamepadAxis.SDL_GAMEPAD_AXIS_COUNT;
            description.nbuttons = (ushort)SdlGamepadButtons.All.Count;

            fixed (byte* name = "Test pad"u8)
            {
                description.name = name;
                _id = SDL_AttachVirtualJoystick(&description);
            }

            _joystick = SDL_OpenJoystick(_id);
            (_joystick != null).Should().BeTrue();
            Move(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFT_TRIGGER, short.MinValue);
            Move(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHT_TRIGGER, short.MinValue);
        }

        public int Id => (int)_id;

        public void Press(SDL_GamepadButton button) => SDL_SetJoystickVirtualButton(_joystick, (int)button, true);

        public void Release(SDL_GamepadButton button) => SDL_SetJoystickVirtualButton(_joystick, (int)button, false);

        public void Move(SDL_GamepadAxis axis, short value) => SDL_SetJoystickVirtualAxis(_joystick, (int)axis, value);

        public bool SdlReports(SDL_GamepadButton button) => SDL_GetGamepadButton(SDL_GetGamepadFromID(_id), button);

        public short SdlReports(SDL_GamepadAxis axis) => SDL_GetGamepadAxis(SDL_GetGamepadFromID(_id), axis);

        public void Dispose()
        {
            SDL_CloseJoystick(_joystick);
            SDL_DetachVirtualJoystick(_id);
        }
    }
}
