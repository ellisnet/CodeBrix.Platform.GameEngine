using System;

namespace CodeBrix.GameEngine.Input.Gamepad;

/// <summary>
/// A request to rumble with every value in its range. An <see cref="IGamepadAdapter"/> makes one from what the game asks
/// for, so that every gamepad on every system treats odd numbers alike.
/// </summary>
public readonly record struct RumbleEffect
{
    /// <summary>The longest time a gamepad rumbles for one request, in seconds.</summary>
    public const double MaximumSeconds = 5.0;

    /// <summary>Creates a request. Values out of range are brought into it; what is not a number becomes 0.</summary>
    /// <param name="low">The strength of the heavy, slow motor, 0 to 1.</param>
    /// <param name="high">The strength of the light, quick motor, 0 to 1.</param>
    /// <param name="seconds">How long, up to <see cref="MaximumSeconds"/>.</param>
    public RumbleEffect(float low, float high, double seconds)
    {
        Low = float.IsNaN(low) ? 0f : Math.Clamp(low, 0f, 1f);
        High = float.IsNaN(high) ? 0f : Math.Clamp(high, 0f, 1f);
        Seconds = double.IsFinite(seconds) ? Math.Clamp(seconds, 0.0, MaximumSeconds) : 0.0;
    }

    /// <summary>Gets the strength of the heavy, slow motor, 0 to 1.</summary>
    public float Low { get; }

    /// <summary>Gets the strength of the light, quick motor, 0 to 1.</summary>
    public float High { get; }

    /// <summary>Gets how long, in seconds.</summary>
    public double Seconds { get; }

    /// <summary>Gets whether this asks a gamepad to stop: no time, or no strength.</summary>
    public bool IsStop => Seconds <= 0.0 || (Low <= 0f && High <= 0f);
}
