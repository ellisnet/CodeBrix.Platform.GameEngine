using System;
using System.Collections.Generic;
using CodeBrix.GameEngine.Input.Gamepad;

namespace CodeBrix.GameEngine.Tests;

/// <summary>A gamepad whose buttons, sticks, labels and rumble the test controls.</summary>
internal sealed class SimulatedGamepad(string gamepadId) : IGamepadAdapter
{
    public HashSet<string> Pressed { get; } = new(StringComparer.Ordinal);

    public string GamepadId { get; } = gamepadId;

    public IReadOnlyCollection<string> PressedButtons => Pressed;

    public GamepadStickState? LeftStick { get; set; } = default(GamepadStickState);

    public GamepadStickState? RightStick { get; set; } = default(GamepadStickState);

    public float LeftTrigger { get; set; }

    public float RightTrigger { get; set; }

    public GamepadStyle Style { get; set; }

    public Dictionary<string, string> Labels { get; } = new(StringComparer.Ordinal);

    public bool HasRumble { get; set; } = true;

    public List<RumbleEffect> Rumbles { get; } = [];

    public string? GetButtonLabel(string button) => Labels.GetValueOrDefault(button);

    public RumbleResult Rumble(float low, float high, double seconds)
    {
        Rumbles.Add(new RumbleEffect(low, high, seconds));
        return HasRumble ? RumbleResult.Accepted : RumbleResult.NotSupported;
    }
}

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

/// <summary>Reports the gamepads the test connects.</summary>
internal sealed class SimulatedGamepadManager(params IGamepadAdapter[] gamepads) : IGamepadManager<IGamepadAdapter>
{
    public List<IGamepadAdapter> Connected { get; } = [.. gamepads];

    public IReadOnlyCollection<IGamepadAdapter> ConnectedAdapters => Connected;

    public void Update()
    {
    }
}
