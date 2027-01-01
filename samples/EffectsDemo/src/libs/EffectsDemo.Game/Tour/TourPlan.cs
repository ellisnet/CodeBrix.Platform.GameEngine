using System.Collections.Generic;
using EffectsDemo.Game.Settings;

namespace EffectsDemo.Game.Tour;

/// <summary>The pictures of "Show me all", in their order.</summary>
public static class TourPlan
{
    /// <summary>Gets the pictures.</summary>
    public static IReadOnlyList<TourStep> Steps { get; } =
    [
        new("Night at the campfire", "Fire, torches, sparks, drifting lights, moon and stars", 14f, new CameraView(-0.45f, 0.2f, 9.5f),
            new DemoSettings { Mood = HourOfDay.Night, FireSize = 1.1f }) { SparksEvery = 4f },

        new("A pillar of light in the forest", "Light pillar, torches and drifting lights", 12f, new CameraView(0.1f, 0.12f, 11f),
            new DemoSettings { Mood = HourOfDay.Night, Pillar = true, FireStrength = 0.6f }),

        new("Bursts over the camp", "Bursts, each with its own light", 12f, new CameraView(0.9f, 0.14f, 12f),
            new DemoSettings { Mood = HourOfDay.Night, FireStrength = 0.5f, Drifting = false }) { BurstsEvery = 0.9f },

        new("A wet log", "It hisses on the fire for a while, and then: a spark explosion", 18f, new CameraView(2.85f, 0.05f, 9.5f),
            new DemoSettings { Mood = HourOfDay.Night, Drifting = false, Wind = 0.1f }) { WetLogAt = 2.5f },

        new("A magic fire", "The same fire and torches in other colours, with bursts", 12f, new CameraView(2.2f, 0.22f, 10f),
            new DemoSettings { Mood = HourOfDay.Night, FireColor = EffectColor.Blue, FireSize = 1.3f, TorchColor = EffectColor.Violet, BurstColor = EffectColor.Blue, DriftingColor = EffectColor.Violet })
            { SparksEvery = 3f, BurstsEvery = 4f },

        new("Rain at night", "Rain with splashes, wind, and a fire that fights it", 12f, new CameraView(3f, 0.2f, 9f),
            new DemoSettings { Mood = HourOfDay.Night, Rain = true, RainStrength = 1f, Wind = 0.55f, FireStrength = 0.45f, Drifting = false }),

        new("The morning comes", "The light goes from overcast to day", 15f, new CameraView(5.2f, 0.16f, 10.5f),
            new DemoSettings { Mood = HourOfDay.Overcast, BlendTo = HourOfDay.Day, FireStrength = 0.2f, Torches = false, Drifting = false, SmokeStrength = 0.9f }) { LastBlend = 1f },

        new("The hot spring", "Steam and chimney smoke on a clear day", 12f, new CameraView(-0.35f, 0.2f, 7.5f),
            new DemoSettings { Mood = HourOfDay.Day, LookAt = LookAt.HotSpring, FireStrength = 0.35f, Torches = false, Drifting = false, SteamStrength = 1f, Wind = 0.15f }),

        new("Snow under a grey sky", "Snow, chimney smoke and the campfire", 12f, new CameraView(-0.7f, 0.18f, 10f),
            new DemoSettings { Mood = HourOfDay.Overcast, LookAt = LookAt.Campfire, Snow = true, SnowStrength = 0.9f, SmokeStrength = 1f, Drifting = false, Wind = 0.25f }),

        new("The evening comes", "The light goes from sunset to night", 18f, new CameraView(1.9f, 0.1f, 10.5f),
            new DemoSettings { Mood = HourOfDay.Sunset, BlendTo = HourOfDay.Night }) { LastBlend = 1f },

        new("Snow at night", "Snow in the light of fire and torches", 12f, new CameraView(-0.2f, 0.18f, 8.5f),
            new DemoSettings { Mood = HourOfDay.Night, Snow = true, SnowStrength = 1f, Drifting = false, Wind = 0.1f }),
    ];
}
