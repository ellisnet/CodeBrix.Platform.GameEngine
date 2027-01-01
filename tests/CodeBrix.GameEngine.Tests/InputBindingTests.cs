using System;
using CodeBrix.GameEngine.Input.Actions;
using CodeBrix.GameEngine.Input.Gamepad;
using CodeBrix.GameEngine.Input.Mouse;
using CodeBrix.GameEngine.Input.Touch.Gestures;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests;

/// <summary>Tests for <see cref="InputBinding"/>: the factories, equality and log names.</summary>
public class InputBindingTests
{
    [Fact]
    public void equality_ignores_the_display_name() => InputBinding.Key(13, "Enter").Should().Be(InputBinding.Key(13));

    [Fact]
    public void different_inputs_are_not_equal()
    {
        //Arrange
        var up = InputBinding.StickPush(GamepadStick.Left, StickDirection.Up);

        //Act
        var others = new[] { InputBinding.StickPush(GamepadStick.Right, StickDirection.Up), InputBinding.StickPush(GamepadStick.Left, StickDirection.Down), InputBinding.DPad(StickDirection.Up) };

        //Assert
        foreach (var other in others)
            (up != other).Should().BeTrue();
    }

    [Theory]
    [InlineData(StickDirection.Up, "DPadUp")]
    [InlineData(StickDirection.Down, "DPadDown")]
    [InlineData(StickDirection.Left, "DPadLeft")]
    [InlineData(StickDirection.Right, "DPadRight")]
    public void DPad_is_the_matching_gamepad_button(StickDirection direction, string button)
    {
        //Arrange + Act
        var binding = InputBinding.DPad(direction);

        //Assert
        binding.Kind.Should().Be(InputBindingKind.GamepadButton);
        binding.Button.Should().Be(button);
        binding.Device.Should().Be(InputDeviceKind.Gamepad);
    }

    [Theory]
    [InlineData(StickDirection.None)]
    [InlineData(StickDirection.Up | StickDirection.Down)]
    [InlineData(StickDirection.Left | StickDirection.Right)]
    [InlineData(StickDirection.Up | StickDirection.Left | StickDirection.Right)]
    public void a_stick_or_dpad_binding_needs_one_direction_or_a_diagonal(StickDirection direction)
    {
        //Arrange + Act
        var stick = () => InputBinding.StickPush(GamepadStick.Left, direction);
        var dpad = () => InputBinding.DPad(direction);

        //Assert
        stick.Should().Throw<ArgumentOutOfRangeException>();
        dpad.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void an_empty_button_name_is_rejected() => ((Func<InputBinding>)(() => InputBinding.GamepadButton(""))).Should().Throw<ArgumentException>();

    [Fact]
    public void ToString_names_the_input_for_logs()
    {
        //Arrange + Act
        var names = new[]
        {
            InputBinding.Key(13, "Enter").ToString(),
            InputBinding.Key(32).ToString(),
            InputBinding.GamepadButton("A").ToString(),
            InputBinding.StickPush(GamepadStick.Right, StickDirection.Down).ToString(),
        };

        //Assert
        names.Should().Equal("key Enter", "key 32", "button A", "stick Right Down");
        InputBinding.Key(32).Device.Should().Be(InputDeviceKind.KeyboardMouse);
    }

    [Fact]
    public void the_mouse_the_screen_and_diagonals_have_names_and_devices()
    {
        //Arrange
        (InputBinding Binding, string Name, InputDeviceKind Device)[] expected =
        [
            (InputBinding.MouseButton(MouseButton.Left), "mouse Left", InputDeviceKind.KeyboardMouse),
            (InputBinding.VirtualButton("bomb"), "touch bomb", InputDeviceKind.Touch),
            (InputBinding.Tap(), "gesture Tap", InputDeviceKind.Touch),
            (InputBinding.Swipe(SwipeDirection.Left), "gesture Swipe Left", InputDeviceKind.Touch),
            (InputBinding.DPad(StickDirection.Left | StickDirection.Up), "dpad Up|Left", InputDeviceKind.Gamepad),
            (InputBinding.StickPush(GamepadStick.Left, StickDirection.Left | StickDirection.Up), "stick Left Up|Left", InputDeviceKind.Gamepad),
        ];

        //Act & Assert
        foreach (var (binding, name, device) in expected)
        {
            binding.ToString().Should().Be(name);
            binding.Device.Should().Be(device);
        }
    }

    [Fact]
    public void bindings_of_the_screen_and_the_mouse_differ_by_what_they_read()
    {
        (InputBinding.Swipe(SwipeDirection.Right) == InputBinding.Tap()).Should().BeFalse();
        (InputBinding.Swipe(SwipeDirection.Right) == InputBinding.Swipe(SwipeDirection.Left)).Should().BeFalse();
        (InputBinding.MouseButton(MouseButton.Left) == InputBinding.MouseButton(MouseButton.Right)).Should().BeFalse();
        (InputBinding.VirtualButton("A") == InputBinding.GamepadButton("A")).Should().BeFalse();
        (InputBinding.Tap() == InputBinding.Tap()).Should().BeTrue();
    }

    [Theory]
    [InlineData(MouseButton.None)]
    [InlineData(MouseButton.Left | MouseButton.Right)]
    public void a_mouse_binding_needs_one_button(MouseButton button) =>
        ((Func<InputBinding>)(() => InputBinding.MouseButton(button))).Should().Throw<ArgumentOutOfRangeException>();
}
