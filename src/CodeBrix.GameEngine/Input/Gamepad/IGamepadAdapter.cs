using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.GameEngine.Input.Gamepad; //was previously: Gondwana.Input.Gamepad;
/// <summary>
/// Defines an adapter interface for accessing gamepad input state and information
/// </summary>
public interface IGamepadAdapter
{
    /// <summary>
    /// Gets the unique identifier for the gamepad device
    /// </summary>
    string GamepadId { get; }

    /// <summary>
    /// Gets a read-only collection of button identifiers that are currently pressed on the gamepad
    /// </summary>
    IReadOnlyCollection<string> PressedButtons { get; }

    /// <summary>
    /// Gets the current state of the left analog stick, or null if not available
    /// </summary>
    GamepadStickState? LeftStick { get; }

    /// <summary>
    /// Gets the current state of the right analog stick, or null if not available
    /// </summary>
    GamepadStickState? RightStick { get; }

    /// <summary>
    /// Gets the current pressure value of the left trigger, typically ranging from 0.0 (not pressed) to 1.0 (fully pressed)
    /// </summary>
    public float LeftTrigger { get; }

    /// <summary>
    /// Gets the current pressure value of the right trigger, typically ranging from 0.0 (not pressed) to 1.0 (fully pressed)
    /// </summary>
    public float RightTrigger { get; }

    /// <summary>
    /// Gets whose names are on the buttons, for hints on the screen. An adapter that does not say it is
    /// <see cref="GamepadStyle.Generic"/>.
    /// </summary>
    GamepadStyle Style => GamepadStyle.Generic;

    /// <summary>
    /// Returns what is printed on a button of this very gamepad, or <see langword="null"/> (the default) when only its
    /// <see cref="Style"/> is known. Games use <see cref="GamepadLabels.GetLabel(IGamepadAdapter, string)"/>, which
    /// always has an answer. It can be called from any thread, also after the gamepad was disconnected.
    /// </summary>
    /// <param name="button">The button, one of <see cref="GamepadButtons"/>.</param>
    string? GetButtonLabel(string button) => null;

    /// <summary>
    /// Gets whether the gamepad can rumble. An adapter that does not say it cannot.
    /// </summary>
    bool HasRumble => false;

    /// <summary>
    /// Lets the gamepad rumble. A new request replaces the one before. Whether the player wants it at all is an option of
    /// the game.
    /// </summary>
    /// <param name="low">The strength of the heavy, slow motor, 0 to 1.</param>
    /// <param name="high">The strength of the light, quick motor, 0 to 1.</param>
    /// <param name="seconds">How long, up to <see cref="RumbleEffect.MaximumSeconds"/>. No time, or both strengths 0, stops it.</param>
    /// <returns>What became of it.</returns>
    RumbleResult Rumble(float low, float high, double seconds) => RumbleResult.NotSupported;
}