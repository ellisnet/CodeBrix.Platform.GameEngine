using CodeBrix.GameEngine.Input.Gamepad;
using System.Collections.Generic;

namespace CodeBrix.GameEngine.Host.Input.Gamepad;

/// <summary>
/// The button names reported by <see cref="SdlGamepadAdapter"/>.
/// </summary>
/// <remarks>
/// <para>
/// The engine's gamepad seam identifies buttons by string, so these constants exist to keep games
/// from hard-coding string literals that a typo would silently break: a misspelled button name
/// registered with the event poller simply never fires.
/// </para>
/// <para>
/// The names follow the SDL standard gamepad layout, which is Xbox-style. On a controller with
/// different face-button labels the physical positions still map through SDL's controller
/// database, so <see cref="A"/> is always the bottom face button regardless of what is printed on it.
/// </para>
/// <para>
/// They are the same as <see cref="GamepadButtons"/>, which a game that also runs on other systems uses instead.
/// </para>
/// </remarks>
public static class SdlGamepadButtons
{
    /// <summary>The bottom face button. Labelled A on an Xbox controller.</summary>
    public const string A = GamepadButtons.A;

    /// <summary>The right face button. Labelled B on an Xbox controller.</summary>
    public const string B = GamepadButtons.B;

    /// <summary>The left face button. Labelled X on an Xbox controller.</summary>
    public const string X = GamepadButtons.X;

    /// <summary>The top face button. Labelled Y on an Xbox controller.</summary>
    public const string Y = GamepadButtons.Y;

    /// <summary>The Back / View / Select button.</summary>
    public const string Back = GamepadButtons.Back;

    /// <summary>The Guide button - the illuminated logo button in the centre.</summary>
    public const string Guide = GamepadButtons.Guide;

    /// <summary>The Start / Menu button.</summary>
    public const string Start = GamepadButtons.Start;

    /// <summary>The left thumbstick pressed inward.</summary>
    public const string LeftStick = GamepadButtons.LeftStick;

    /// <summary>The right thumbstick pressed inward.</summary>
    public const string RightStick = GamepadButtons.RightStick;

    /// <summary>The left shoulder bumper.</summary>
    public const string LeftShoulder = GamepadButtons.LeftShoulder;

    /// <summary>The right shoulder bumper.</summary>
    public const string RightShoulder = GamepadButtons.RightShoulder;

    /// <summary>Directional pad up.</summary>
    public const string DPadUp = GamepadButtons.DPadUp;

    /// <summary>Directional pad down.</summary>
    public const string DPadDown = GamepadButtons.DPadDown;

    /// <summary>Directional pad left.</summary>
    public const string DPadLeft = GamepadButtons.DPadLeft;

    /// <summary>Directional pad right.</summary>
    public const string DPadRight = GamepadButtons.DPadRight;

    /// <summary>
    /// Gets every button name a gamepad can report here, in SDL button order.
    /// </summary>
    public static IReadOnlyList<string> All => GamepadButtons.All;
}
