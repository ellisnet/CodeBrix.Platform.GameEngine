using Campfire.Brix.Game.Forest;
using Campfire.Brix.Game.Play;
using Campfire.Brix.Game.Texts;
using CodeBrix.GameEngine;
using CodeBrix.GameEngine.Assets.Providers;
using CodeBrix.GameEngine.Files;
using CodeBrix.GameEngine.Graphics3D;
using CodeBrix.GameEngine.KenneyAssets;
using System;
using System.Collections.Generic;
using System.Numerics;

namespace Campfire.Brix.Rendering;

/// <summary>Names the models of the kits, and builds those that no kit has: the ground, a torch and a lantern.</summary>
internal static class GameModels
{
    // The kit as Kenney packed it.
    private static readonly Lazy<GameAssetProviderRegistry> Kit = new(() =>
    {
        const string file = "kenney_survival-kit.zip";
        Engine.Instance.UseKenneyAssets(GameFiles.OpenRead("Assets/survival-kit/" + file), file);
        return Engine.Instance.Managers.AssetProviders;
    });

    private static readonly Dictionary<string, ModelSource> Props = [];

    /// <summary>Gets a torch: a post with a head that the flame sits on.</summary>
    public static ModelSource Torch { get; } = ModelSource.Create("torch", graphics =>
    {
        var geometry = new ModelGeometry();
        geometry.AddPost(0f, 1.3f, 0.08f, 0.06f, 7, new Vector3(0.28f, 0.15f, 0.08f));
        geometry.AddPost(1.22f, 1.5f, 0.09f, 0.16f, 7, new Vector3(0.12f, 0.08f, 0.07f));
        return geometry.ToModel(graphics, "torch");
    });

    /// <summary>Gets the lantern of the fox: a small lamp that glows by itself.</summary>
    public static ModelSource Lantern { get; } = ModelSource.Create("lantern", graphics =>
    {
        var geometry = new ModelGeometry();
        geometry.AddPost(0f, 0.2f, 0.09f, 0.09f, 6, new Vector3(1f, 0.8f, 0.45f));
        geometry.AddPost(0.2f, 0.3f, 0.12f, 0.03f, 6, new Vector3(0.5f, 0.3f, 0.1f));
        return geometry.ToModel(graphics, "lantern", new Vector3(1.6f, 0.95f, 0.35f));
    });

    /// <summary>Gets a thing of the survival kit.</summary>
    /// <param name="name">Its name in the kit.</param>
    /// <returns>The model, the same one for the same name.</returns>
    public static ModelSource Prop(string name) =>
        Props.TryGetValue(name, out ModelSource prop) ? prop : Props[name] = ModelSource.FromStream(name, () => Kit.Value.OpenModelAsGlb($"kenney:survival-kit/Models/GLB format/{name}"));

    /// <summary>Gets an animal.</summary>
    /// <param name="name">Its name.</param>
    /// <returns>The model.</returns>
    public static ModelSource Animal(string name) => $"Assets/cube-pets/animal-{name}.glb";

    /// <summary>Gets a friend.</summary>
    /// <param name="kind">Which one.</param>
    /// <returns>The model.</returns>
    public static ModelSource Friend(AnimalKind kind) => Animal(GameTexts.Name(kind));

    /// <summary>Gets what an obstacle looks like.</summary>
    /// <param name="kind">The obstacle.</param>
    /// <returns>The model.</returns>
    public static ModelSource Obstacle(ObstacleKind kind) => kind switch
    {
        ObstacleKind.Tree => Prop("tree"),
        ObstacleKind.TallTree => Prop("tree-tall"),
        ObstacleKind.AutumnTree => Prop("tree-autumn"),
        ObstacleKind.Rock => Prop("rock-c"),
        ObstacleKind.RockHeap => Prop("rock-b"),
        ObstacleKind.Campfire => Prop("campfire-pit"),
        ObstacleKind.Tent => Prop("tent-canvas"),
        _ => Torch,
    };

    /// <summary>Gets the ground of a forest: grass, the trodden camp and the paths.</summary>
    /// <param name="forest">The forest.</param>
    /// <returns>The model.</returns>
    public static ModelSource Ground(ForestLayout forest) => GroundModel.Rectangle(new Vector2(150f), 170, place =>
    {
        float noise = GroundModel.Noise(place * 0.35f);
        float trodden = MathF.Max(
            1f - GroundModel.SmoothStep(6f, 8.5f, place.Length() + (noise * 1.6f)),
            0.85f * (1f - GroundModel.SmoothStep(0.7f, 1.7f, DistanceToPath(forest, place) + (noise * 0.5f))));
        Vector3 green = Vector3.Lerp(new(0.13f, 0.23f, 0.10f), new(0.08f, 0.17f, 0.09f), GroundModel.Noise(place * 0.11f));
        Vector3 color = Vector3.Lerp(green, new(0.30f, 0.20f, 0.12f), trodden);
        color = Vector3.Lerp(new(0.05f, 0.04f, 0.035f), color, GroundModel.SmoothStep(0.9f, 2.4f, place.Length() + (noise * 0.5f)));
        return color * (0.8f + (0.4f * GroundModel.Noise(place * 1.7f)));
    });

    private static float DistanceToPath(ForestLayout forest, Vector2 place)
    {
        float nearest = float.MaxValue;
        foreach (IReadOnlyList<Vector2> path in forest.Paths)
        {
            foreach (Vector2 point in path)
                nearest = MathF.Min(nearest, Vector2.DistanceSquared(point, place));
        }

        return MathF.Sqrt(nearest);
    }
}
