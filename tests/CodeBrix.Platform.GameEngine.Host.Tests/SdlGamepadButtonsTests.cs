using CodeBrix.Platform.GameEngine.Host.Input.Gamepad;
using CodeBrix.Sdl3;
using SilverAssertions;
using System;
using System.Linq;
using Xunit;

namespace CodeBrix.Platform.GameEngine.Host.Tests;

/// <summary>
/// Validates the button name table used to report pressed buttons.
/// </summary>
/// <remarks>
/// The adapter reads buttons by looping over SDL's button indices and using each index to look up
/// a name in <see cref="SdlGamepadButtons.All"/>. That makes the ORDER of that list load-bearing:
/// were an entry inserted or moved, every button would silently report under a neighbour's name
/// rather than fail outright. These tests pin the ordering to the SDL enum.
/// </remarks>
public class SdlGamepadButtonsTests
{
    [Fact]
    public void All_is_ordered_to_match_the_sdl_button_enum()
    {
        //Arrange
        var expected = new[]
        {
            (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_SOUTH, SdlGamepadButtons.A),
            (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_EAST, SdlGamepadButtons.B),
            (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_WEST, SdlGamepadButtons.X),
            (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_NORTH, SdlGamepadButtons.Y),
            (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_BACK, SdlGamepadButtons.Back),
            (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_GUIDE, SdlGamepadButtons.Guide),
            (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_START, SdlGamepadButtons.Start),
            (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_LEFT_STICK, SdlGamepadButtons.LeftStick),
            (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_RIGHT_STICK, SdlGamepadButtons.RightStick),
            (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_LEFT_SHOULDER, SdlGamepadButtons.LeftShoulder),
            (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_RIGHT_SHOULDER, SdlGamepadButtons.RightShoulder),
            (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_UP, SdlGamepadButtons.DPadUp),
            (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_DOWN, SdlGamepadButtons.DPadDown),
            (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_LEFT, SdlGamepadButtons.DPadLeft),
            (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_RIGHT, SdlGamepadButtons.DPadRight),
        };

        //Act & Assert
        foreach ((SDL_GamepadButton button, string name) in expected)
        {
            SdlGamepadButtons.All[(int)button].Should().Be(name);
        }
    }

    [Fact]
    public void All_ends_with_the_last_button_of_the_standard_layout()
        => SdlGamepadButtons.All.Count.Should().Be((int)SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_RIGHT + 1);

    [Fact]
    public void All_contains_no_duplicate_names()
        => SdlGamepadButtons.All.Distinct(StringComparer.Ordinal).Count()
            .Should().Be(SdlGamepadButtons.All.Count);

    [Fact]
    public void All_contains_no_blank_names()
        => SdlGamepadButtons.All.Any(string.IsNullOrWhiteSpace).Should().BeFalse();
}
