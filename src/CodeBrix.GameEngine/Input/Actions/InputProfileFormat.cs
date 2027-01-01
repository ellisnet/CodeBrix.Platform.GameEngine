using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using CodeBrix.GameEngine.Input.Gamepad;
using CodeBrix.GameEngine.Input.Keyboard;
using CodeBrix.GameEngine.Input.Mouse;
using CodeBrix.GameEngine.Input.Touch.Gestures;

namespace CodeBrix.GameEngine.Input.Actions;

/// <summary>
/// Writes an <see cref="InputBindingProfile"/> as JSON and reads it back. The web engine uses the same format, so one file
/// serves a game in both.
/// </summary>
/// <remarks>
/// <para>
/// A document holds one profile, or several in a "profiles" array. Every binding is an object with one of the members
/// "key" (with an optional "display"), "button", "dpad", "stick" (with a "direction"), "mouse", "touch" and "gesture"
/// ("Tap", or "Swipe" with a "direction"). Keys have the names of <see cref="KeyNames.GetProfileName"/>.
/// </para>
/// <para>
/// The engine never keeps a profile by itself: the game puts the text where it keeps its options. Members a reader does
/// not know are skipped; a name it does not know is an error that says which action has it.
/// </para>
/// </remarks>
public static class InputProfileFormat
{
    /// <summary>The value of the "format" member.</summary>
    public const string FormatName = "codebrix-input-profile";

    /// <summary>The version that is written and read.</summary>
    public const int Version = 1;

    private static readonly JsonWriterOptions WriterOptions = new()
    {
        Indented = true,
        IndentSize = 2,
        NewLine = "\n",
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly JsonDocumentOptions ReaderOptions = new() { MaxDepth = 128 };

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>Returns one profile as JSON.</summary>
    /// <param name="profile">The profile.</param>
    /// <returns>The text, indented.</returns>
    /// <exception cref="InvalidOperationException">A binding has no name in the format, such as a key only some keyboards
    /// have. The message names the action.</exception>
    public static string ToJson(InputBindingProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return Write(writer => WriteProfile(writer, profile));
    }

    /// <summary>Returns several profiles as one JSON document.</summary>
    /// <param name="profiles">The profiles.</param>
    /// <returns>The text, indented.</returns>
    /// <exception cref="InvalidOperationException">A binding has no name in the format. The message names the action.</exception>
    public static string ToJson(IEnumerable<InputBindingProfile> profiles)
    {
        ArgumentNullException.ThrowIfNull(profiles);
        return Write(writer =>
        {
            writer.WriteStartObject();
            WriteHeader(writer);
            writer.WriteStartArray("profiles");
            foreach (var profile in profiles)
                WriteProfile(writer, profile);

            writer.WriteEndArray();
            writer.WriteEndObject();
        });
    }

    /// <summary>Writes one profile to a stream as JSON in UTF-8. The stream stays open.</summary>
    /// <param name="profile">The profile.</param>
    /// <param name="stream">The stream.</param>
    /// <exception cref="InvalidOperationException">A binding has no name in the format; nothing was written then.</exception>
    public static void Write(InputBindingProfile profile, Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        stream.Write(Utf8.GetBytes(ToJson(profile)));
    }

    /// <summary>Writes several profiles to a stream as one JSON document in UTF-8. The stream stays open.</summary>
    /// <param name="profiles">The profiles.</param>
    /// <param name="stream">The stream.</param>
    /// <exception cref="InvalidOperationException">A binding has no name in the format; nothing was written then.</exception>
    public static void Write(IEnumerable<InputBindingProfile> profiles, Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        stream.Write(Utf8.GetBytes(ToJson(profiles)));
    }

    /// <summary>Reads one profile; of a document with several the first one.</summary>
    /// <param name="json">The text.</param>
    /// <returns>The profile.</returns>
    /// <exception cref="FormatException">The text is not a profile. The message names the action and what is wrong.</exception>
    public static InputBindingProfile FromJson(string json) =>
        AllFromJson(json).FirstOrDefault() ?? throw Error("the document holds no profile");

    /// <summary>Reads every profile of a document, which holds one or several.</summary>
    /// <param name="json">The text.</param>
    /// <returns>The profiles.</returns>
    /// <exception cref="FormatException">The text is not a set of profiles. The message names the action and what is wrong.</exception>
    public static IReadOnlyList<InputBindingProfile> AllFromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        try
        {
            using var document = JsonDocument.Parse(json, ReaderOptions);
            return ReadDocument(document.RootElement);
        }
        catch (JsonException e)
        {
            throw new FormatException("Input profile: the JSON could not be read: " + e.Message, e);
        }
    }

    /// <summary>Reads one profile from a stream with JSON in UTF-8; see <see cref="FromJson"/>. The stream stays open.</summary>
    /// <param name="stream">The stream, read to its end.</param>
    /// <returns>The profile.</returns>
    /// <exception cref="FormatException">The text is not a profile.</exception>
    public static InputBindingProfile Read(Stream stream) => FromJson(ReadText(stream));

    /// <summary>Reads every profile from a stream with JSON in UTF-8; see <see cref="AllFromJson"/>. The stream stays open.</summary>
    /// <param name="stream">The stream, read to its end.</param>
    /// <returns>The profiles.</returns>
    /// <exception cref="FormatException">The text is not a set of profiles.</exception>
    public static IReadOnlyList<InputBindingProfile> ReadAll(Stream stream) => AllFromJson(ReadText(stream));

    private static string ReadText(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var reader = new StreamReader(stream, Utf8, leaveOpen: true);
        return reader.ReadToEnd();
    }

    // ---- Writing ----

    private static string Write(Action<Utf8JsonWriter> write)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, WriterOptions))
            write(writer);

        return Utf8.GetString(buffer.WrittenSpan);
    }

    private static void WriteHeader(Utf8JsonWriter writer)
    {
        writer.WriteString("format", FormatName);
        writer.WriteNumber("version", Version);
    }

    private static void WriteProfile(Utf8JsonWriter writer, InputBindingProfile profile)
    {
        writer.WriteStartObject();
        WriteHeader(writer);
        writer.WriteString("name", profile.Name);
        writer.WriteStartObject("actions");
        foreach (string action in profile.Actions)
        {
            writer.WriteStartArray(action);
            foreach (var binding in profile.GetBindings(action))
                WriteBinding(writer, binding, action);

            writer.WriteEndArray();
        }

        writer.WriteEndObject();
        writer.WriteEndObject();
    }

    private static void WriteBinding(Utf8JsonWriter writer, InputBinding binding, string action)
    {
        writer.WriteStartObject();
        switch (binding.Kind)
        {
            case InputBindingKind.Key:
                writer.WriteString("key", KeyNames.GetProfileName(binding.KeyCode) ?? throw new InvalidOperationException(
                    $"Input profile: action \"{action}\": the key with the code {binding.KeyCode} ({KeyNames.GetName(binding.KeyCode)}) has no name in the profile format."));
                if (binding.DisplayName is { } display)
                    writer.WriteString("display", display);

                break;
            case InputBindingKind.GamepadButton:
                if (GetDPadDirection(binding.Button!) is { } single)
                {
                    writer.WriteString("dpad", StickDirectionNames.GetName(single));
                }
                else if (GamepadButtons.All.Contains(binding.Button!))
                {
                    writer.WriteString("button", binding.Button);
                }
                else
                {
                    throw new InvalidOperationException(
                        $"Input profile: action \"{action}\": no gamepad button is named \"{binding.Button}\". Bind a button on the screen with InputBinding.VirtualButton.");
                }

                break;
            case InputBindingKind.DPadDiagonal:
                writer.WriteString("dpad", StickDirectionNames.GetName(binding.Direction));
                break;
            case InputBindingKind.StickDirection:
                writer.WriteString("stick", binding.Stick.ToString());
                writer.WriteString("direction", StickDirectionNames.GetName(binding.Direction));
                break;
            case InputBindingKind.MouseButton:
                writer.WriteString("mouse", binding.Mouse.ToString());
                break;
            case InputBindingKind.VirtualButton:
                writer.WriteString("touch", binding.Button);
                break;
            case InputBindingKind.Gesture:
                writer.WriteString("gesture", binding.Gesture.ToString());
                if (binding.SwipeDirection is { } swipe)
                    writer.WriteString("direction", swipe.ToString());

                break;
        }

        writer.WriteEndObject();
    }

    private static StickDirection? GetDPadDirection(string button) => button switch
    {
        GamepadButtons.DPadUp => StickDirection.Up,
        GamepadButtons.DPadDown => StickDirection.Down,
        GamepadButtons.DPadLeft => StickDirection.Left,
        GamepadButtons.DPadRight => StickDirection.Right,
        _ => null,
    };

    // ---- Reading ----

    private static FormatException Error(string message) => new("Input profile: " + message + ".");

    private static IReadOnlyList<InputBindingProfile> ReadDocument(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
            throw Error("the document must be a JSON object");

        if (!root.TryGetProperty("profiles", out var list))
            return [ReadProfile(root)];

        CheckHeader(root);
        if (list.ValueKind != JsonValueKind.Array)
            throw Error("\"profiles\" must be an array");

        return list.EnumerateArray().Select(ReadProfile).ToArray();
    }

    private static void CheckHeader(JsonElement element)
    {
        if (GetString(element, "format") is { } format && format != FormatName)
            throw Error($"\"format\" is \"{format}\", not \"{FormatName}\"");

        if (Find(element, "version") is not { } version)
            return;

        if (version.ValueKind != JsonValueKind.Number || !version.TryGetDouble(out double number) || number != Math.Floor(number))
            throw Error("\"version\" must be a whole number");

        if (number != Version)
            throw Error(FormattableString.Invariant($"version {number} is not supported (this engine reads version {Version})"));
    }

    private static InputBindingProfile ReadProfile(JsonElement element)
    {
        CheckHeader(element);
        string name = GetString(element, "name") ?? throw Error("a profile needs a \"name\" string");
        if (name.Length == 0)
            throw Error("the \"name\" of a profile must not be empty");

        if (Find(element, "actions") is not { ValueKind: JsonValueKind.Object } actions)
            throw Error($"profile \"{name}\" needs an \"actions\" object");

        // An action that is there twice: the last one counts, in the place of the first.
        var order = new List<string>();
        var bindings = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var action in actions.EnumerateObject())
        {
            if (action.Name.Length == 0)
                throw Error($"profile \"{name}\" has an action without a name");

            if (!bindings.ContainsKey(action.Name))
                order.Add(action.Name);

            bindings[action.Name] = action.Value;
        }

        var profile = new InputBindingProfile(name);
        foreach (string action in order)
        {
            var list = bindings[action];
            if (list.ValueKind != JsonValueKind.Array)
                throw Error($"action \"{action}\" must be an array of bindings");

            profile.Bind(action, list.EnumerateArray().SelectMany(binding => ReadBinding(binding, action)).ToArray());
        }

        return profile;
    }

    private static InputBinding[] ReadBinding(JsonElement element, string action)
    {
        if (Find(element, "key") is not null)
        {
            string name = GetText(element, "key", action);
            var codes = KeyNames.GetKeyCodes(name);
            if (codes.Count == 0)
                throw ActionError(action, $"no key is named \"{name}\"");

            string? display = GetString(element, "display");
            return codes.Select(code => InputBinding.Key(code, display)).ToArray();
        }

        if (Find(element, "button") is not null)
        {
            string name = GetText(element, "button", action);
            return GamepadButtons.All.Contains(name)
                ? [InputBinding.GamepadButton(name)]
                : throw ActionError(action, $"no gamepad button is named \"{name}\"");
        }

        if (Find(element, "dpad") is not null)
        {
            string name = GetText(element, "dpad", action);
            return [InputBinding.DPad(StickDirectionNames.Parse(name) ?? throw ActionError(action, $"\"{name}\" is not a direction"))];
        }

        if (Find(element, "stick") is not null)
        {
            string stickName = GetText(element, "stick", action);
            var stick = stickName switch
            {
                nameof(GamepadStick.Left) => GamepadStick.Left,
                nameof(GamepadStick.Right) => GamepadStick.Right,
                _ => throw ActionError(action, $"no stick is named \"{stickName}\""),
            };
            string name = GetText(element, "direction", action);
            return [InputBinding.StickPush(stick, StickDirectionNames.Parse(name)
                ?? throw ActionError(action, $"a stick push needs one direction or a diagonal, not \"{name}\""))];
        }

        if (Find(element, "mouse") is not null)
        {
            string name = GetText(element, "mouse", action);
            return [InputBinding.MouseButton(name switch
            {
                nameof(MouseButton.Left) => MouseButton.Left,
                nameof(MouseButton.Right) => MouseButton.Right,
                nameof(MouseButton.Middle) => MouseButton.Middle,
                nameof(MouseButton.Back) => MouseButton.Back,
                nameof(MouseButton.Forward) => MouseButton.Forward,
                nameof(MouseButton.Other) => MouseButton.Other,
                _ => throw ActionError(action, $"no mouse button is named \"{name}\""),
            })];
        }

        if (Find(element, "touch") is not null)
        {
            string name = GetText(element, "touch", action);
            return name.Length > 0
                ? [InputBinding.VirtualButton(name)]
                : throw ActionError(action, "the name in \"touch\" must not be empty");
        }

        if (Find(element, "gesture") is not null)
        {
            string name = GetText(element, "gesture", action);
            return name switch
            {
                nameof(GestureType.Tap) => [InputBinding.Tap()],
                nameof(GestureType.Swipe) => [InputBinding.Swipe(ReadSwipe(GetText(element, "direction", action), action))],
                _ => throw ActionError(action, $"no gesture is named \"{name}\" (\"Tap\" or \"Swipe\")"),
            };
        }

        throw ActionError(action,
            "a binding needs one of \"key\", \"button\", \"dpad\", \"stick\", \"mouse\", \"touch\", \"gesture\"");
    }

    private static SwipeDirection ReadSwipe(string name, string action) => name switch
    {
        nameof(SwipeDirection.Up) => SwipeDirection.Up,
        nameof(SwipeDirection.Down) => SwipeDirection.Down,
        nameof(SwipeDirection.Left) => SwipeDirection.Left,
        nameof(SwipeDirection.Right) => SwipeDirection.Right,
        _ => throw ActionError(action, $"a swipe goes \"Up\", \"Down\", \"Left\" or \"Right\", not \"{name}\""),
    };

    private static FormatException ActionError(string action, string problem) => Error($"action \"{action}\": {problem}");

    private static string GetText(JsonElement element, string member, string action) =>
        GetString(element, member) ?? throw ActionError(action, $"\"{member}\" must be a string");

    private static string? GetString(JsonElement element, string member) =>
        Find(element, member) is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;

    private static JsonElement? Find(JsonElement element, string member) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(member, out var value) ? value : null;
}
