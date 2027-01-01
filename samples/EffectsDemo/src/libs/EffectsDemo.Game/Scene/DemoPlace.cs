using System;
using System.Collections.Generic;
using System.Numerics;
using CodeBrix.GameEngine.Graphics3D;
using EffectsDemo.Game.Settings;

namespace EffectsDemo.Game.Scene;

/// <summary>Where everything stands: a clearing with a campfire, a cabin and a hot spring in a forest. Y is up, in metres.</summary>
public static class DemoPlace
{
    /// <summary>The height of the flame of a torch.</summary>
    public const float TorchHeight = 1.55f;

    /// <summary>The radius of the water of the hot spring.</summary>
    public const float SpringRadius = 2.3f;

    /// <summary>Gets the middle of the hot spring.</summary>
    public static Vector2 Spring { get; } = new(11f, 7.5f);

    /// <summary>Gets the middle of the cabin.</summary>
    public static Vector2 Cabin { get; } = new(-9.8f, 9.4f);

    /// <summary>Gets where the front of the cabin looks: at the campfire.</summary>
    public static float CabinHeading { get; } = Headings.Of(-Cabin) + 0.25f;

    /// <summary>Gets the top of the chimney.</summary>
    public static Vector3 Chimney { get; } = Headings.At(Cabin) + Vector3.Transform(BuiltModels.ChimneyTop, Matrix4x4.CreateRotationY(CabinHeading));

    /// <summary>Gets where the pillar of light stands.</summary>
    public static Vector3 Pillar { get; } = new(1.2f, 0f, 19f);

    /// <summary>Gets the flames of the torches.</summary>
    public static IReadOnlyList<Vector3> Torches { get; } =
    [
        new(-3.4f, TorchHeight, 4.4f), new(4.3f, TorchHeight, 3.2f), new(-4.2f, TorchHeight, -3f), new(3.3f, TorchHeight, -4.2f),
    ];

    /// <summary>Gets where the drifting lights are.</summary>
    public static IReadOnlyList<Vector3> DriftingLights { get; } =
    [
        new(9f, 0f, 10.6f), new(13.8f, 0f, 9.1f), new(13f, 0f, 4.4f), new(7.9f, 0f, 7.9f), new(-4.6f, 0f, 8.8f),
        new(-8.6f, 0f, 2.6f), new(0.8f, 0f, 10.4f), new(-9.5f, 0f, -5.4f), new(-2.8f, 0f, -9.4f), new(8.8f, 0f, -5.8f),
    ];

    /// <summary>Gets where the wet log lies on the campfire.</summary>
    public static Vector3 WetLog { get; } = new(0f, 0.54f, 0f);

    /// <summary>Gets where the bursts go off, one after the other.</summary>
    public static IReadOnlyList<Vector3> Bursts { get; } =
    [
        new(-2.6f, 3.9f, 3f), new(3.2f, 4.6f, 1.6f), new(0.2f, 5.6f, 4.4f), new(4.6f, 3.4f, 5.4f), new(-4.4f, 5f, 0.4f), new(1f, 4f, -2.6f),
    ];

    /// <summary>Gets the point the camera looks at.</summary>
    /// <param name="what">What it shall look at.</param>
    /// <returns>The point.</returns>
    public static Vector3 Of(LookAt what) => what switch
    {
        LookAt.HotSpring => Headings.At(Spring, 0.9f),
        LookAt.Cabin => Headings.At(Cabin, 2.4f),
        _ => new Vector3(0f, 1.5f, 0f),
    };

    /// <summary>Gets the trees, the rocks, the grass and the things of the camp. They are the same each time.</summary>
    /// <returns>The things.</returns>
    public static IReadOnlyList<PlacedThing> Things()
    {
        var things = new List<PlacedThing>
        {
            new("campfire-pit", Vector2.Zero, 0.6f, 0f, CameraClearance.None),
            new("tent-canvas", new Vector2(5.9f, -2.2f), 2.1f, -1.9f, CameraClearance.Fade),
            new("bedroll", new Vector2(4.2f, -0.3f), 0.22f, 1.2f, CameraClearance.None),
            new("rock-b", new Vector2(-6.9f, -1.4f), 1.3f, 0.8f, CameraClearance.Fade),
            new("rock-c", new Vector2(-1.6f, 7.9f), 0.9f, 2.1f, CameraClearance.None),
            new("rock-b", new Vector2(1.2f, -7.6f), 1.1f, 4f, CameraClearance.Fade),
        };

        // Logs to sit on.
        foreach (float angle in (ReadOnlySpan<float>)[0.7f, 2.5f, 4.4f])
            things.Add(new PlacedThing("tree-log-small", Headings.Direction(angle) * 2.5f, 0.62f, angle + (MathF.PI / 2f), CameraClearance.None));

        // Stones round the hot spring.
        var random = new Random(11);
        for (int index = 0; index < 15; index++)
        {
            float angle = index * MathF.Tau / 15f;
            float height = 0.3f + (random.NextSingle() * 0.45f);
            Vector2 place = Spring + (Headings.Direction(angle) * (SpringRadius + 0.15f + (random.NextSingle() * 0.25f)));
            things.Add(new PlacedThing(index % 3 == 0 ? "rock-b" : "rock-c", place, height, index * 1.7f, CameraClearance.None));
        }

        AddTrees(things, random);
        AddGrass(things, random);
        return things;
    }

    /// <summary>Gets the linear colour of the ground at a place.</summary>
    /// <param name="place">The place.</param>
    /// <returns>The colour.</returns>
    public static Vector3 GroundColor(Vector2 place)
    {
        float noise = GroundModel.Noise(place * 0.35f);
        Vector3 grass = Vector3.Lerp(new Vector3(0.13f, 0.23f, 0.09f), new Vector3(0.08f, 0.17f, 0.08f), GroundModel.Noise(place * 0.11f));
        float way = MathF.Min(DistanceToWay(place, Cabin), DistanceToWay(place, Spring));
        float trodden = MathF.Max(
            1f - GroundModel.SmoothStep(3.2f, 5.4f, place.Length() + (noise * 1.8f)),
            0.85f * (1f - GroundModel.SmoothStep(0.5f, 1.4f, way + (noise * 0.6f))));
        Vector3 color = Vector3.Lerp(grass, new Vector3(0.30f, 0.20f, 0.12f), trodden);
        float shore = GroundModel.SmoothStep(SpringRadius + 0.2f, SpringRadius + 1.5f, Vector2.Distance(place, Spring) + (noise * 0.6f));
        color = Vector3.Lerp(new Vector3(0.22f, 0.20f, 0.16f), color, shore);
        color = Vector3.Lerp(new Vector3(0.05f, 0.04f, 0.035f), color, GroundModel.SmoothStep(0.7f, 1.9f, place.Length() + (noise * 0.4f)));
        return color * (0.8f + (0.4f * GroundModel.Noise(place * 1.7f)));
    }

    private static void AddTrees(List<PlacedThing> things, Random random)
    {
        string[] kinds = ["tree", "tree-tall", "tree", "tree-autumn", "tree-tall"];
        for (int index = 0; index < 150; index++)
        {
            // The golden angle: evenly round, and never in rows.
            float far = 12.5f + (index * 0.24f) + (random.NextSingle() * 2f);
            Vector2 place = Headings.Direction(index * 2.39996f) * far;
            if (Vector2.Distance(place, Cabin) < 5f || Vector2.Distance(place, Spring) < 5f || Vector2.Distance(place, Headings.Under(Pillar)) < 2.6f)
                continue;
            things.Add(new PlacedThing(kinds[index % kinds.Length], place, 5f + (random.NextSingle() * 3f), index, CameraClearance.Fade));
        }
    }

    private static void AddGrass(List<PlacedThing> things, Random random)
    {
        for (int index = 0; index < 170; index++)
        {
            Vector2 place = Headings.Direction(random.NextSingle() * MathF.Tau) * (4.6f + (random.NextSingle() * 12f));
            if (Vector2.Distance(place, Cabin) < 3.4f || Vector2.Distance(place, Spring) < SpringRadius + 0.7f
                || MathF.Min(DistanceToWay(place, Cabin), DistanceToWay(place, Spring)) < 0.9f)
                continue;
            things.Add(new PlacedThing(index % 3 == 0 ? "grass-large" : "grass", place, 0.16f + (random.NextSingle() * 0.16f), index, CameraClearance.HideWhenNear));
        }
    }

    // The ways lead from the fire to the cabin and to the hot spring.
    private static float DistanceToWay(Vector2 place, Vector2 end)
    {
        float along = Math.Clamp(Vector2.Dot(place, end) / end.LengthSquared(), 0f, 1f);
        return Vector2.Distance(place, end * along);
    }
}
