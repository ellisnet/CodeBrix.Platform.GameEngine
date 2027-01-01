using System.Collections.Generic;
using CodeBrix.GameEngine.Input.Gamepad;

namespace CodeBrix.GameEngine.Tests;

/// <summary>A gamepad as somebody wrote it before labels and rumble existed.</summary>
internal sealed class PlainGamepad(string gamepadId) : IGamepadAdapter
{
    public string GamepadId { get; } = gamepadId;

    public IReadOnlyCollection<string> PressedButtons => [];

    public GamepadStickState? LeftStick => null;

    public GamepadStickState? RightStick => null;

    public float LeftTrigger => 0f;

    public float RightTrigger => 0f;
}
