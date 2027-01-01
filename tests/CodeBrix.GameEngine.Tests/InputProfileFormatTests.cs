using System;
using System.IO;
using System.Linq;
using System.Text;
using CodeBrix.GameEngine.Input.Actions;
using CodeBrix.GameEngine.Input.Gamepad;
using CodeBrix.GameEngine.Input.Keyboard;
using CodeBrix.GameEngine.Input.Mouse;
using CodeBrix.GameEngine.Input.Touch.Gestures;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests;

/// <summary>
/// Control profiles as JSON. The texts that are read here are those of the web engine, which has the same format.
/// </summary>
public class InputProfileFormatTests
{
    private const string WebSample = """
        { "format": "codebrix-input-profile", "version": 1, "name": "Classic",
          "actions": {
            "MoveLeft": [ { "key": "Left" }, { "key": "A" }, { "dpad": "Left" } ],
            "Fire":     [ { "key": "Space", "display": "Space" }, { "button": "A" } ],
            "MenuUp":   [ { "key": "Up" }, { "dpad": "Up" }, { "stick": "Left", "direction": "Up" } ],
            "Click":    [ { "mouse": "Left" } ],
            "Bomb":     [ { "touch": "bomb" } ],
            "Dash":     [ { "stick": "Left", "direction": "Up|Right" }, { "gesture": "Swipe", "direction": "Right" } ],
            "Jump":     [ { "gesture": "Tap" } ] } }
        """;

    // A profile with one binding of every kind, in the exact layout the web engine writes.
    private const string EveryKind = """
        {
          "format": "codebrix-input-profile",
          "version": 1,
          "name": "Every kind",
          "actions": {
            "Keys": [
              {
                "key": "Space",
                "display": "Räum"
              },
              {
                "key": "Minus"
              }
            ],
            "Pad": [
              {
                "button": "RightShoulder"
              },
              {
                "dpad": "Left"
              },
              {
                "dpad": "Up|Left"
              },
              {
                "stick": "Right",
                "direction": "Down|Right"
              }
            ],
            "Screen": [
              {
                "mouse": "Back"
              },
              {
                "touch": "bomb"
              },
              {
                "gesture": "Tap"
              },
              {
                "gesture": "Swipe",
                "direction": "Left"
              }
            ],
            "Empty": []
          }
        }
        """;

    private static InputBindingProfile CreateEveryKind() => new InputBindingProfile("Every kind")
        .Bind("Keys", InputBinding.Key(0x20, "Räum"), InputBinding.Key(0xBD))
        .Bind("Pad", InputBinding.GamepadButton(GamepadButtons.RightShoulder), InputBinding.DPad(StickDirection.Left),
            InputBinding.DPad(StickDirection.Up | StickDirection.Left),
            InputBinding.StickPush(GamepadStick.Right, StickDirection.Down | StickDirection.Right))
        .Bind("Screen", InputBinding.MouseButton(MouseButton.Back), InputBinding.VirtualButton("bomb"), InputBinding.Tap(),
            InputBinding.Swipe(SwipeDirection.Left))
        .Bind("Empty");

    private static void ShouldBeEqual(InputBindingProfile actual, InputBindingProfile expected)
    {
        actual.Name.Should().Be(expected.Name);
        actual.Actions.Should().Equal(expected.Actions);
        foreach (string action in expected.Actions)
        {
            actual.GetBindings(action).Should().Equal(expected.GetBindings(action));
            actual.GetBindings(action).Select(binding => binding.DisplayName)
                .Should().Equal(expected.GetBindings(action).Select(binding => binding.DisplayName));
        }
    }

    [Fact]
    public void A_profile_of_the_web_engine_is_read()
    {
        //Act
        var profile = InputProfileFormat.FromJson(WebSample);

        //Assert
        ShouldBeEqual(profile, new InputBindingProfile("Classic")
            .Bind("MoveLeft", InputBinding.Key(0x25), InputBinding.Key('A'), InputBinding.DPad(StickDirection.Left))
            .Bind("Fire", InputBinding.Key(0x20, "Space"), InputBinding.GamepadButton(GamepadButtons.A))
            .Bind("MenuUp", InputBinding.Key(0x26), InputBinding.DPad(StickDirection.Up),
                InputBinding.StickPush(GamepadStick.Left, StickDirection.Up))
            .Bind("Click", InputBinding.MouseButton(MouseButton.Left))
            .Bind("Bomb", InputBinding.VirtualButton("bomb"))
            .Bind("Dash", InputBinding.StickPush(GamepadStick.Left, StickDirection.Up | StickDirection.Right),
                InputBinding.Swipe(SwipeDirection.Right))
            .Bind("Jump", InputBinding.Tap()));
    }

    [Fact]
    public void Every_kind_is_written_as_the_web_engine_writes_it_and_read_back()
    {
        //Act
        string json = InputProfileFormat.ToJson(CreateEveryKind());

        //Assert
        json.Should().Be(EveryKind.ReplaceLineEndings("\n"));
        ShouldBeEqual(InputProfileFormat.FromJson(json), CreateEveryKind());
    }

    [Fact]
    public void Both_forms_of_a_key_and_the_keys_that_are_there_twice_are_understood()
    {
        //Arrange
        const string text = """{ "name": "X", "actions": { "Bomb": [ { "key": "Shift" }, { "key": "ShiftLeft" }, { "key": "KeyW" } ], "Extra": [], "future": [ { "key": "A", "newMember": 1 } ] }, "notes": "ignored" }""";

        //Act
        var profile = InputProfileFormat.FromJson(text);

        //Assert
        profile.GetBindings("Bomb").Should().Equal(InputBinding.Key(0xA0), InputBinding.Key(0xA1), InputBinding.Key('W'));
        profile.Actions.Should().Equal("Bomb", "Extra", "future");
        profile.GetBindings("future").Should().Equal(InputBinding.Key('A'));
    }

    [Fact]
    public void Several_profiles_go_through_a_stream_that_stays_open()
    {
        //Arrange
        var other = CreateEveryKind().Copy("Other").Rebind("Keys", InputBinding.Key(0x0D));
        using var stream = new MemoryStream();

        //Act
        InputProfileFormat.Write([CreateEveryKind(), other], stream);
        stream.Position = 0;
        var all = InputProfileFormat.ReadAll(stream);
        stream.Position = 0;
        var first = InputProfileFormat.Read(stream);

        //Assert
        all.Count.Should().Be(2);
        ShouldBeEqual(all[1], other);
        ShouldBeEqual(first, CreateEveryKind());
        stream.ToArray()[0].Should().Be((byte)'{');
    }

    [Theory]
    [InlineData("[1]", "must be a JSON object")]
    [InlineData("{", "could not be read")]
    [InlineData("""{"actions":{}}""", "needs a \"name\"")]
    [InlineData("""{"name":"x"}""", "needs an \"actions\" object")]
    [InlineData("""{"name":"x","actions":{"a":{}}}""", "action \"a\" must be an array")]
    [InlineData("""{"name":"x","actions":{"a":[{"key":"Banana"}]}}""", "action \"a\": no key is named \"Banana\"")]
    [InlineData("""{"name":"x","actions":{"a":[{"button":"Z"}]}}""", "no gamepad button")]
    [InlineData("""{"name":"x","actions":{"a":[{"dpad":"None"}]}}""", "not a direction")]
    [InlineData("""{"name":"x","actions":{"a":[{"stick":"Middle","direction":"Up"}]}}""", "no stick")]
    [InlineData("""{"name":"x","actions":{"a":[{"stick":"Left","direction":"Up|Down"}]}}""", "one direction or a diagonal")]
    [InlineData("""{"name":"x","actions":{"a":[{"stick":"Left","direction":"None"}]}}""", "one direction or a diagonal")]
    [InlineData("""{"name":"x","actions":{"a":[{"stick":"Left"}]}}""", "\"direction\" must be a string")]
    [InlineData("""{"name":"x","actions":{"a":[{"dpad":"Left|Right"}]}}""", "not a direction")]
    [InlineData("""{"name":"x","actions":{"a":[{"gesture":"Wave"}]}}""", "no gesture is named")]
    [InlineData("""{"name":"x","actions":{"a":[{"gesture":"Swipe","direction":"Up|Left"}]}}""", "a swipe goes")]
    [InlineData("""{"name":"x","actions":{"a":[{"mouse":"Huge"}]}}""", "no mouse button")]
    [InlineData("""{"name":"x","actions":{"a":[{"wheel":1}]}}""", "needs one of")]
    [InlineData("""{"name":"x","actions":{"a":[7]}}""", "needs one of")]
    [InlineData("""{"name":"x","actions":{"a":[{"key":3}]}}""", "must be a string")]
    [InlineData("""{"name":"x","actions":{"a":[{"touch":""}]}}""", "must not be empty")]
    [InlineData("""{"format":"other","name":"x","actions":{}}""", "\"format\" is \"other\"")]
    [InlineData("""{"version":2,"name":"x","actions":{}}""", "version 2 is not supported")]
    [InlineData("""{"version":"1","name":"x","actions":{}}""", "whole number")]
    [InlineData("""{"profiles":{}}""", "must be an array")]
    [InlineData("""{"profiles":[]}""", "no profile")]
    public void A_bad_document_is_refused_in_plain_words(string json, string expected)
    {
        //Act
        var read = () => InputProfileFormat.FromJson(json);

        //Assert
        read.Should().Throw<FormatException>().Which.Message.Should().Contain(expected);
    }

    [Theory]
    [InlineData(0x7C)]
    [InlineData(0x01)]
    [InlineData(999)]
    public void A_key_without_a_name_is_refused_when_written_and_nothing_reaches_the_stream(int keyCode)
    {
        //Arrange
        var profile = new InputBindingProfile("x").Bind("Good", InputBinding.Key('A')).Bind("Odd", InputBinding.Key(keyCode));
        using var stream = new MemoryStream();

        //Act
        var write = () => InputProfileFormat.Write(profile, stream);

        //Assert
        write.Should().Throw<InvalidOperationException>().Which.Message.Should().Contain("action \"Odd\"").And.Contain(keyCode.ToString());
        stream.Length.Should().Be(0);
    }

    [Fact]
    public void A_gamepad_button_of_the_game_itself_is_refused_when_written()
    {
        var write = () => InputProfileFormat.ToJson(new InputBindingProfile("x").Bind("Bomb", InputBinding.GamepadButton("bomb")));

        write.Should().Throw<InvalidOperationException>().Which.Message.Should().Contain("VirtualButton");
    }

    [Fact]
    public void Every_key_with_a_name_in_a_profile_finds_its_way_back()
    {
        //Arrange
        int[] pairs = [0x10, 0x11, 0x12];
        int[] named = [.. Enumerable.Range(0, 512).Where(code => KeyNames.GetProfileName(code) is not null)];

        //Act & Assert
        foreach (int code in named.Except(pairs))
            KeyNames.GetKeyCodes(KeyNames.GetProfileName(code)!).Should().Equal(code);

        named.Select(KeyNames.GetProfileName).Should().OnlyHaveUniqueItems();
        KeyNames.GetKeyCodes("Control").Should().Equal(0xA2, 0xA3);
        KeyNames.GetKeyCodes("Menu").Should().Equal(0xA4, 0xA5);
        KeyNames.GetKeyCodes("left").Should().BeEmpty();
    }

    // The physical names of the web engine, all of them.
    [Theory]
    [InlineData("KeyA KeyZ Digit0 Digit9 F1 F12 ArrowLeft ArrowRight ArrowUp ArrowDown Space Enter Escape Tab Backspace")]
    [InlineData("ShiftLeft ShiftRight ControlLeft ControlRight AltLeft AltRight MetaLeft MetaRight CapsLock")]
    [InlineData("Insert Delete Home End PageUp PageDown Numpad0 Numpad9 NumpadAdd NumpadSubtract NumpadMultiply")]
    [InlineData("NumpadDivide NumpadDecimal NumpadEnter Minus Equal BracketLeft BracketRight Backslash Semicolon Quote")]
    [InlineData("Backquote Comma Period Slash IntlBackslash ContextMenu PrintScreen ScrollLock Pause NumLock")]
    public void The_names_of_the_web_are_read(string names)
    {
        foreach (string name in names.Split(' '))
            KeyNames.GetKeyCodes(name).Count.Should().Be(1, name);
    }

    [Fact]
    public void A_file_with_a_byte_order_mark_is_read()
    {
        using var stream = new MemoryStream([.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(WebSample)]);

        InputProfileFormat.Read(stream).Name.Should().Be("Classic");
    }
}
