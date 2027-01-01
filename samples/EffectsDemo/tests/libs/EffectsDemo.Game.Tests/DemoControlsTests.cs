using System.Collections.Generic;
using CodeBrix.GameEngine.Input.Gamepad;
using EffectsDemo.Game.Hosting;
using SilverAssertions;
using Xunit;

namespace EffectsDemo.Game.Tests;

/// <summary>Tests for <see cref="DemoControls"/>.</summary>
public class DemoControlsTests
{
    [Fact]
    public void Help_without_a_controller_names_keys_and_plain_buttons()
    {
        //Arrange
        var controls = new DemoControls(() => null, () => null);

        //Act
        var help = controls.Help;

        //Assert
        help.PanelKey.Should().Be("H");
        help.Camera.Should().Contain("Page Up").And.Contain("right stick").And.Contain("RB");
        help.Lines.Should().Contain("Enter presses").And.Contain("D-pad and A.");
        help.Actions.Should().Be("T or Start: tour. F or X: sparks. B: burst. L or Right stick press: wet log. O or Back: go round. H or Y: panel.");
    }

    [Fact]
    public void Help_names_the_buttons_of_the_connected_controller()
    {
        //Arrange
        var pads = new List<IGamepadAdapter>();
        var controls = new DemoControls(() => null, () => pads);
        controls.Read(1d);

        //Act
        pads.Add(new Pad());
        controls.Read(1d);
        controls.Read(1d);

        //Assert
        controls.Help.Lines.Should().Contain("D-pad and Cross.");
        controls.Help.Actions.Should().Be("T or Options: tour. F or Square: sparks. B or Circle: burst. L or R3: wet log. O or Share: go round. H or Triangle: panel.");
    }

    private sealed class Pad : IGamepadAdapter
    {
        public string GamepadId => "test";

        public GamepadStyle Style => GamepadStyle.PlayStation;

        public IReadOnlyCollection<string> PressedButtons { get; } = [];

        public GamepadStickState? LeftStick => null;

        public GamepadStickState? RightStick => null;

        public float LeftTrigger => 0f;

        public float RightTrigger => 0f;
    }
}
