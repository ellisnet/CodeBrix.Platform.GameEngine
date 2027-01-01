using System;
using System.Collections.Generic;
using System.Linq;
using CodeBrix.GameEngine.Input.Actions;
using CodeBrix.GameEngine.Input.Gamepad;
using CodeBrix.GameEngine.Input.Keyboard;

namespace CodeBrix.GameEngine.Screens;

/// <summary>A line of a <see cref="GameControlsTable"/>.</summary>
/// <param name="Action">What the player does, such as "Walk".</param>
/// <param name="Controller">What to press on the controller.</param>
/// <param name="Keyboard">What to press on the keyboard.</param>
public sealed record GameControlsRow(string Action, string Controller, string Keyboard);

/// <summary>
/// A table of the controls for a <see cref="GameScreen"/>: what the player can do, and how with the controller and with
/// the keyboard. <see cref="AddActions(string, InputBindingProfile, string[])"/> takes that from the bindings of the game.
/// </summary>
/// <example>
/// <code>
/// var controls = new GameControlsTable()
///     .AddActions("Walk", map.Profile, "Left", "Right", "Ahead", "Back")
///     .AddActions("Call your friends", map.Profile, "Call")
///     .Add("Look around", "Right stick", "Arrow keys");
/// </code>
/// </example>
public sealed class GameControlsTable : GameScreenPart
{
    private static readonly string[] StickDirections = ["up", "down", "left", "right"];

    /// <summary>Gets or sets the heading of the first column.</summary>
    public string ActionHeading { get; set; } = "Controls";

    /// <summary>Gets or sets the heading of the second column.</summary>
    public string ControllerHeading { get; set; } = "Controller";

    /// <summary>Gets or sets the heading of the third column.</summary>
    public string KeyboardHeading { get; set; } = "Keyboard";

    /// <summary>
    /// Gets or sets what gives a key, a button or a stick its name in the lines that are added from now on. The
    /// default is <see cref="NameOf"/>.
    /// </summary>
    public Func<InputBinding, string> Names { get; set; } = NameOf;

    /// <summary>Gets the lines, from top to bottom.</summary>
    public IList<GameControlsRow> Rows { get; } = new List<GameControlsRow>();

    /// <summary>Adds a line with texts of your own.</summary>
    /// <param name="action">What the player does.</param>
    /// <param name="controller">What to press on the controller.</param>
    /// <param name="keyboard">What to press on the keyboard.</param>
    /// <returns>This table.</returns>
    public GameControlsTable Add(string action, string controller, string keyboard)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(controller);
        ArgumentNullException.ThrowIfNull(keyboard);
        Rows.Add(new GameControlsRow(action, controller, keyboard));
        return this;
    }

    /// <summary>Adds a line with what is bound to one or several actions, such as the four directions of walking.</summary>
    /// <param name="action">What the player does, in words.</param>
    /// <param name="profile">The bindings of the game.</param>
    /// <param name="actionNames">The names of the actions in the profile.</param>
    /// <returns>This table.</returns>
    public GameControlsTable AddActions(string action, InputBindingProfile profile, params string[] actionNames)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(actionNames);
        var bindings = actionNames.SelectMany(name => profile.GetBindings(name)).Distinct().ToList();
        return Add(
            action,
            Describe(bindings.Where(binding => binding.Device == InputDeviceKind.Gamepad)),
            Describe(bindings.Where(binding => binding.Device == InputDeviceKind.KeyboardMouse)));
    }

    /// <summary>
    /// Gives a key, a button or a stick a plain English name. Buttons have the names of an Xbox controller; for another one
    /// use <see cref="NameOf(InputBinding, GamepadStyle)"/>.
    /// </summary>
    /// <param name="binding">The binding.</param>
    /// <returns>Its <see cref="InputBinding.DisplayName"/> if it has one, otherwise a name such as "Space bar" or "D-pad up".</returns>
    public static string NameOf(InputBinding binding) => NameOf(binding, GamepadStyle.Xbox);

    /// <summary>Gives a key, a button or a stick a plain English name.</summary>
    /// <param name="binding">The binding.</param>
    /// <param name="style">The kind of controller, such as <see cref="IGamepadAdapter.Style"/> of the one that is connected.</param>
    /// <returns>Its <see cref="InputBinding.DisplayName"/> if it has one, otherwise a name such as "Space bar" or "Cross".</returns>
    public static string NameOf(InputBinding binding, GamepadStyle style)
    {
        if (!string.IsNullOrEmpty(binding.DisplayName))
            return binding.DisplayName;

        return binding.Kind switch
        {
            InputBindingKind.Key => KeyNames.GetName(binding.KeyCode),
            InputBindingKind.GamepadButton => GamepadLabels.GetLabel(style, binding.Button!),
            _ => $"{GamepadLabels.GetLabel(binding.Stick)} {binding.Direction.ToString().ToLowerInvariant()}",
        };
    }

    // "A", "A or B", "W, A, S and D": several names for one action are a choice, all four directions and both
    // Shift keys belong together.
    private string Describe(IEnumerable<InputBinding> bindings)
    {
        var names = bindings.Select(Names).Distinct().ToList();
        Join(names, "Left stick");
        Join(names, "Right stick");
        Join(names, "D-pad");
        ReplaceAll(names, ["Up arrow", "Down arrow", "Left arrow", "Right arrow"], "Arrow keys");
        ReplaceAll(names, ["W", "A", "S", "D"], "W, A, S and D");
        ReplaceAll(names, ["Left Shift", "Right Shift"], "Shift");
        ReplaceAll(names, ["Left Ctrl", "Right Ctrl"], "Ctrl");
        ReplaceAll(names, ["Left Alt", "Right Alt"], "Alt");
        // The same name can be there twice: as both Shift keys, and as the Shift that stands for either.
        return string.Join(" or ", names.Distinct());
    }

    private static void Join(List<string> names, string device) =>
        ReplaceAll(names, StickDirections.Select(direction => $"{device} {direction}").ToArray(), device);

    private static void ReplaceAll(List<string> names, string[] together, string name)
    {
        if (!together.All(names.Contains))
            return;

        int place = names.FindIndex(together.Contains);
        names.RemoveAll(together.Contains);
        names.Insert(place, name);
    }
}
