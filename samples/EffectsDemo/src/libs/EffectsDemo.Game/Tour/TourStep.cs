using System;
using EffectsDemo.Game.Play;
using EffectsDemo.Game.Settings;

namespace EffectsDemo.Game.Tour;

/// <summary>One picture of the tour.</summary>
/// <param name="Title">What it is called on the screen.</param>
/// <param name="Text">What to look at.</param>
/// <param name="Seconds">How long it stays.</param>
/// <param name="View">From where the camera looks.</param>
/// <param name="Settings">What is on.</param>
public sealed record TourStep(string Title, string Text, float Seconds, CameraView View, DemoSettings Settings)
{
    /// <summary>Gets the <see cref="DemoSettings.Blend"/> at the end; the light goes there slowly.</summary>
    public float LastBlend { get; init; } = Settings.Blend;

    /// <summary>Gets the time between two handfuls of sparks, in seconds; 0 for none.</summary>
    public float SparksEvery { get; init; }

    /// <summary>Gets the time between two bursts, in seconds; 0 for none.</summary>
    public float BurstsEvery { get; init; }

    /// <summary>Gets when a wet log is laid on the fire, in seconds after the picture began; 0 for never.</summary>
    public float WetLogAt { get; init; }

    /// <summary>Gets how much higher the camera looks when the log has gone off: it follows the sparks.</summary>
    /// <param name="seconds">The time since the picture began.</param>
    /// <returns>The height, in metres.</returns>
    public float LooksUp(float seconds) => WetLogAt > 0f && seconds > WetLogAt + WetLog.Seconds + 0.8f ? 1.8f : 0f;

    /// <summary>Gets the settings after some time.</summary>
    /// <param name="seconds">The time since the picture began.</param>
    /// <returns>The settings.</returns>
    public DemoSettings SettingsAt(float seconds)
    {
        if (LastBlend == Settings.Blend)
            return Settings;

        // The light rests a moment at both ends.
        float amount = Math.Clamp(((seconds / Seconds) - 0.1f) / 0.75f, 0f, 1f);
        return Settings with { Blend = float.Lerp(Settings.Blend, LastBlend, amount) };
    }
}
