using System.Collections.Generic;

namespace EffectsDemo.Game.Settings;

/// <summary>The lines of the panel, from top to bottom.</summary>
public static class Panel
{
    private const string View = "View";
    private const string Light = "Light of the hour";
    private const string Fire = "Fire";
    private const string Air = "Smoke and steam";
    private const string Lights = "Lights";
    private const string Weather = "Weather";

    /// <summary>Gets the lines.</summary>
    public static IReadOnlyList<PanelItem> Items { get; } =
    [
        PanelItem.Button(View, "Show me all", DemoAction.Tour, "Start"),
        PanelItem.Choice(View, "Look at", s => s.LookAt, (s, v) => s with { LookAt = v }, "Campfire", "Hot spring", "Cabin"),
        PanelItem.Switch(View, "Camera goes round", s => s.Orbits, (s, v) => s with { Orbits = v }),
        PanelItem.Switch(View, "Sound", s => s.Sound, (s, v) => s with { Sound = v }),

        PanelItem.Choice(Light, "Mood", s => s.Mood, (s, v) => s with { Mood = v }),
        PanelItem.Choice(Light, "Blend to", s => s.BlendTo, (s, v) => s with { BlendTo = v }),
        PanelItem.Range(Light, "Blend", 0f, 1f, s => s.Blend, (s, v) => s with { Blend = v }),

        PanelItem.Switch(Fire, "Campfire", s => s.Fire, (s, v) => s with { Fire = v }),
        PanelItem.Range(Fire, "Strength", 0f, 1f, s => s.FireStrength, (s, v) => s with { FireStrength = v }),
        PanelItem.Range(Fire, "Size", 0.3f, 2f, s => s.FireSize, (s, v) => s with { FireSize = v }),
        PanelItem.Choice(Fire, "Colour", s => s.FireColor, (s, v) => s with { FireColor = v }),
        PanelItem.Button(Fire, "Sparks", DemoAction.Sparks, "Throw"),
        PanelItem.Button(Fire, "Wet log", DemoAction.WetLog, "Lay on"),
        PanelItem.Switch(Fire, "Torches", s => s.Torches, (s, v) => s with { Torches = v }),
        PanelItem.Choice(Fire, "Torch colour", s => s.TorchColor, (s, v) => s with { TorchColor = v }),

        PanelItem.Switch(Air, "Chimney smoke", s => s.Smoke, (s, v) => s with { Smoke = v }),
        PanelItem.Range(Air, "Smoke", 0f, 1f, s => s.SmokeStrength, (s, v) => s with { SmokeStrength = v }),
        PanelItem.Switch(Air, "Hot spring", s => s.Steam, (s, v) => s with { Steam = v }),
        PanelItem.Range(Air, "Steam", 0f, 1f, s => s.SteamStrength, (s, v) => s with { SteamStrength = v }),

        PanelItem.Button(Lights, "Burst", DemoAction.Burst, "Let go"),
        PanelItem.Choice(Lights, "Burst colour", s => s.BurstColor, (s, v) => s with { BurstColor = v }),
        PanelItem.Switch(Lights, "Drifting lights", s => s.Drifting, (s, v) => s with { Drifting = v }),
        PanelItem.Choice(Lights, "Drifting colour", s => s.DriftingColor, (s, v) => s with { DriftingColor = v }),
        PanelItem.Switch(Lights, "Light pillar", s => s.Pillar, (s, v) => s with { Pillar = v }),
        PanelItem.Choice(Lights, "Pillar colour", s => s.PillarColor, (s, v) => s with { PillarColor = v }),

        PanelItem.Switch(Weather, "Rain", s => s.Rain, (s, v) => s with { Rain = v }),
        PanelItem.Range(Weather, "Rain strength", 0f, 1f, s => s.RainStrength, (s, v) => s with { RainStrength = v }),
        PanelItem.Switch(Weather, "Snow", s => s.Snow, (s, v) => s with { Snow = v }),
        PanelItem.Range(Weather, "Snow strength", 0f, 1f, s => s.SnowStrength, (s, v) => s with { SnowStrength = v }),
        PanelItem.Range(Weather, "Wind", 0f, 1f, s => s.Wind, (s, v) => s with { Wind = v }),
    ];
}
