using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using CodeBrix.GameEngine.Input.Actions;
using CodeBrix.GameEngine.Input.Gamepad;
using CodeBrix.GameEngine.Input.Keyboard;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests;

/// <summary>The words for keys and buttons, "what does this action say", and the usual bindings.</summary>
public class InputLabelsTests
{
    private const double Step = 1.0 / 60;
    private readonly Keys _keys = new();
    private readonly List<IGamepadAdapter> _pads = [];

    private InputActionMap Map(InputBindingProfile? profile = null)
    {
        var map = new InputActionMap(profile ?? StandardActions.CreateProfile(), () => _keys, () => _pads);
        map.Update(0);
        return map;
    }

    [Fact]
    public void Every_button_has_a_plain_label_in_every_style()
    {
        foreach (GamepadStyle style in Enum.GetValues<GamepadStyle>())
        {
            string[] labels = [.. GamepadButtons.All.Select(button => GamepadLabels.GetLabel(style, button))];

            labels.Should().OnlyHaveUniqueItems();
            labels.All(label => label.Length > 0 && label.All(char.IsAscii)).Should().BeTrue();
        }
    }

    [Theory]
    [InlineData(GamepadStyle.Generic, "A")]
    [InlineData(GamepadStyle.Xbox, "A")]
    [InlineData(GamepadStyle.PlayStation, "Cross")]
    [InlineData(GamepadStyle.Nintendo, "B")]
    public void The_bottom_button_is_called_as_it_is_printed(GamepadStyle style, string expected) =>
        GamepadLabels.GetLabel(style, GamepadButtons.A).Should().Be(expected);

    [Fact]
    public void A_gamepad_that_knows_its_own_label_is_believed()
    {
        //Arrange
        var pad = new SimulatedGamepad("one") { Style = GamepadStyle.PlayStation };
        pad.Labels[GamepadButtons.Back] = "Create";

        //Act & Assert
        GamepadLabels.GetLabel(pad, GamepadButtons.Back).Should().Be("Create");
        GamepadLabels.GetLabel(pad, GamepadButtons.B).Should().Be("Circle");
        GamepadLabels.GetLabel(null, GamepadButtons.B).Should().Be("B");
        GamepadLabels.GetLabel(pad, "Jump").Should().Be("Jump");
    }

    [Theory]
    [InlineData(0x45, "E")]
    [InlineData(0x37, "7")]
    [InlineData(0x20, "Space bar")]
    [InlineData(0x25, "Left arrow")]
    [InlineData(0x7B, "F12")]
    [InlineData(0x63, "Number pad 3")]
    [InlineData(0x3FF, "Key 1023")]
    public void Keys_have_plain_names(int keyCode, string expected) => KeyNames.GetName(keyCode).Should().Be(expected);

    [Fact]
    public void The_label_of_an_action_follows_the_device_used_last()
    {
        //Arrange
        var xbox = new SimulatedGamepad("one") { Style = GamepadStyle.Xbox };
        var playStation = new SimulatedGamepad("two") { Style = GamepadStyle.PlayStation };
        _pads.AddRange([xbox, playStation]);
        var map = Map();

        //Act
        string atFirst = map.GetActionLabel(StandardActions.Action1);
        playStation.Pressed.Add(GamepadButtons.Y);
        map.Update(Step);
        string second = map.GetActionLabel(StandardActions.Action1);
        xbox.Pressed.Add(GamepadButtons.X);
        map.Update(Step);
        string first = map.GetActionLabel(StandardActions.Action1);
        _keys.Down.Add('E');
        map.Update(Step);
        string keys = map.GetActionLabel(StandardActions.Action2);

        //Assert
        (atFirst, second, first, keys).Should().Be(("Space bar", "Cross", "A", "E"));
        map.GetActionLabel(StandardActions.Action2, InputDeviceKind.Gamepad).Should().Be("X");
    }

    [Fact]
    public void An_action_without_a_binding_for_the_device_names_another_one_and_an_unknown_action_nothing()
    {
        //Arrange
        var map = Map(new InputBindingProfile("Some")
            .Bind("Map", InputBinding.Key(0x4D, "The M key"))
            .Bind("Up", InputBinding.StickPush(GamepadStick.Left, StickDirection.Up)));

        //Act & Assert
        map.GetActionLabel("Map", InputDeviceKind.Gamepad).Should().Be("The M key");
        map.GetActionLabel("Up").Should().Be("Left stick up");
        map.GetActionLabel("Nothing").Should().Be(string.Empty);
    }

    [Fact]
    public void A_stick_counts_as_use_only_when_it_is_asked_for()
    {
        //Arrange
        var pad = new SimulatedGamepad("one");
        _pads.Add(pad);
        var map = Map(new InputBindingProfile("Keys").Bind("Go", InputBinding.Key('W')));

        //Act
        pad.LeftStick = new GamepadStickState(0f, 1f);
        map.Update(Step);
        var usual = map.LastDevice;
        pad.LeftStick = default(GamepadStickState);
        map.Update(Step);
        map.CountStickAsUse = true;
        pad.LeftStick = new GamepadStickState(0f, 1f);
        map.Update(Step);

        //Assert
        usual.Should().Be(InputDeviceKind.KeyboardMouse);
        map.LastDevice.Should().Be(InputDeviceKind.Gamepad);
    }

    [Fact]
    public void The_usual_controls_walk_and_look_with_keys_and_sticks()
    {
        //Arrange
        var pad = new SimulatedGamepad("one");
        _pads.Add(pad);
        var map = Map();

        //Act
        _keys.Down.UnionWith(['W', 'D', 0x25]);
        map.Update(Step);
        Vector2 keyMove = map.GetMove();
        Vector2 keyLook = map.GetLook();
        _keys.Down.Clear();
        pad.LeftStick = new GamepadStickState(-0.5f, 0f);
        pad.RightStick = new GamepadStickState(0f, 1f);
        map.Update(Step);

        //Assert
        keyMove.Length().Should().BeApproximately(1f, 1e-5f);
        keyMove.X.Should().BeApproximately(keyMove.Y, 1e-5f);
        keyLook.Should().Be(new Vector2(-1f, 0f));
        map.GetMove().Should().Be(new Vector2(-0.5f, 0f));
        map.GetLook().Should().Be(new Vector2(0f, 1f));
    }

    [Fact]
    public void A_profile_of_the_usual_controls_belongs_to_the_game()
    {
        //Arrange
        var mine = StandardActions.CreateProfile("Mine");

        //Act
        mine.Rebind(StandardActions.Action1, InputBinding.Key('J')).Bind("Run", InputBinding.Key(0x10));

        //Assert
        mine.GetBindings(StandardActions.Action1).Should().ContainSingle();
        StandardActions.CreateProfile().GetBindings(StandardActions.Action1).Count.Should().Be(2);
        StandardActions.CreateProfile().Actions.Should().NotContain("Run");
    }

    private sealed class Keys : IKeyboardAdapter
    {
        public HashSet<int> Down { get; } = [];

        public KeyboardModifierState CurrentKeyboardModifiers => KeyboardModifierState.None;

        public bool IsDown(int keyCode) => Down.Contains(keyCode);
    }
}
