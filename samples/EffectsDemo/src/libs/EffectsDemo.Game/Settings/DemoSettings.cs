namespace EffectsDemo.Game.Settings;

/// <summary>Everything that can be switched and adjusted. It never changes; a change makes a new one.</summary>
public sealed record DemoSettings
{
    /// <summary>Gets the mood of the light.</summary>
    public HourOfDay Mood { get; init; } = HourOfDay.Night;

    /// <summary>Gets the mood that <see cref="Blend"/> leads to.</summary>
    public HourOfDay BlendTo { get; init; } = HourOfDay.Day;

    /// <summary>Gets how far the light has gone from the one mood to the other, from 0 to 1.</summary>
    public float Blend { get; init; }

    /// <summary>Gets what the camera looks at.</summary>
    public LookAt LookAt { get; init; } = LookAt.Campfire;

    /// <summary>Gets whether the camera goes slowly round.</summary>
    public bool Orbits { get; init; } = true;

    /// <summary>Gets whether the wet log is heard. The tour leaves it as it is.</summary>
    public bool Sound { get; init; } = true;

    /// <summary>Gets whether the campfire burns.</summary>
    public bool Fire { get; init; } = true;

    /// <summary>Gets how strongly it burns, from 0 to 1.</summary>
    public float FireStrength { get; init; } = 1f;

    /// <summary>Gets how large it is; 1 is a campfire.</summary>
    public float FireSize { get; init; } = 1f;

    /// <summary>Gets its colour.</summary>
    public EffectColor FireColor { get; init; }

    /// <summary>Gets whether the torches burn.</summary>
    public bool Torches { get; init; } = true;

    /// <summary>Gets their colour.</summary>
    public EffectColor TorchColor { get; init; }

    /// <summary>Gets whether the chimney smokes.</summary>
    public bool Smoke { get; init; } = true;

    /// <summary>Gets how much smoke there is, from 0 to 1.</summary>
    public float SmokeStrength { get; init; } = 0.7f;

    /// <summary>Gets whether the hot spring steams.</summary>
    public bool Steam { get; init; } = true;

    /// <summary>Gets how much steam there is, from 0 to 1.</summary>
    public float SteamStrength { get; init; } = 0.7f;

    /// <summary>Gets the colour of the bursts.</summary>
    public EffectColor BurstColor { get; init; }

    /// <summary>Gets whether the drifting lights are out.</summary>
    public bool Drifting { get; init; } = true;

    /// <summary>Gets their colour.</summary>
    public EffectColor DriftingColor { get; init; }

    /// <summary>Gets whether the pillar of light stands in the forest.</summary>
    public bool Pillar { get; init; }

    /// <summary>Gets its colour.</summary>
    public EffectColor PillarColor { get; init; }

    /// <summary>Gets whether it rains.</summary>
    public bool Rain { get; init; }

    /// <summary>Gets how hard it rains, from 0 to 1.</summary>
    public float RainStrength { get; init; } = 0.7f;

    /// <summary>Gets whether it snows.</summary>
    public bool Snow { get; init; }

    /// <summary>Gets how much snow falls, from 0 to 1.</summary>
    public float SnowStrength { get; init; } = 0.7f;

    /// <summary>Gets how strong the wind is, from 0 to 1. It moves flames, smoke, steam, rain and snow.</summary>
    public float Wind { get; init; } = 0.2f;
}
