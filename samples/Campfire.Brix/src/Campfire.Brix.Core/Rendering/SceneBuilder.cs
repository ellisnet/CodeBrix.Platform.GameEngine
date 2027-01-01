using Campfire.Brix.Game.Forest;
using CodeBrix.GraphicsCore.Graphics3D;
using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Gltf = CodeBrix.Graphics3D.Gltf2.Schema2;

namespace Campfire.Brix.Rendering;

/// <summary>Builds the models that no kit has - the ground, a torch, a lantern - and places models on the ground.</summary>
internal static class SceneBuilder
{
    private const float GroundSize = 150f;
    private const int GroundCells = 170;

    /// <summary>Turns a place on the ground into a point of the scene.</summary>
    /// <param name="place">The place.</param>
    /// <param name="height">The height above the ground.</param>
    /// <returns>The point.</returns>
    public static Vector3 At(Vector2 place, float height = 0f) => new(place.X, height, place.Y);

    /// <summary>Gets the matrix that stands a model on the ground.</summary>
    /// <param name="model">The model.</param>
    /// <param name="place">Where it stands.</param>
    /// <param name="height">How high it is.</param>
    /// <param name="heading">Where it looks.</param>
    /// <param name="above">How high above the ground it stands.</param>
    /// <returns>The matrix.</returns>
    public static Matrix4x4 Standing(Model model, Vector2 place, float height, float heading, float above = 0f)
    {
        float scale = height / MathF.Max(model.BoundsMax.Y - model.BoundsMin.Y, 1e-3f);
        return Matrix4x4.CreateTranslation(0f, -model.BoundsMin.Y, 0f)
            * Matrix4x4.CreateScale(scale)
            * Matrix4x4.CreateRotationY(heading)
            * Matrix4x4.CreateTranslation(At(place, above));
    }

    /// <summary>Builds the ground of a forest: grass, the trodden camp and the paths.</summary>
    /// <param name="graphics">The context.</param>
    /// <param name="forest">The forest.</param>
    /// <returns>The model; the caller disposes it.</returns>
    public static Model CreateGround(GraphicsContext graphics, ForestLayout forest)
    {
        Vector3 grass = new(0.13f, 0.23f, 0.10f);
        Vector3 moss = new(0.08f, 0.17f, 0.09f);
        Vector3 earth = new(0.30f, 0.20f, 0.12f);
        var geometry = new SceneGeometry();
        float cell = GroundSize / GroundCells;
        for (int row = 0; row <= GroundCells; row++)
        {
            for (int column = 0; column <= GroundCells; column++)
            {
                Vector2 place = new((column * cell) - (GroundSize / 2f), (row * cell) - (GroundSize / 2f));
                float noise = Noise(place * 0.35f);
                float trodden = MathF.Max(
                    1f - SmoothStep(6f, 8.5f, place.Length() + (noise * 1.6f)),
                    0.85f * (1f - SmoothStep(0.7f, 1.7f, DistanceToPath(forest, place) + (noise * 0.5f))));
                Vector3 color = Vector3.Lerp(Vector3.Lerp(grass, moss, Noise(place * 0.11f)), earth, trodden);
                color = Vector3.Lerp(new Vector3(0.05f, 0.04f, 0.035f), color, SmoothStep(0.9f, 2.4f, place.Length() + (noise * 0.5f)));
                geometry.Positions.Add(At(place));
                geometry.Normals.Add(Vector3.UnitY);
                geometry.Colors.Add(new Vector4(color * (0.8f + (0.4f * Noise(place * 1.7f))), 1f));
            }
        }

        int line = GroundCells + 1;
        for (int row = 0; row < GroundCells; row++)
        {
            for (int column = 0; column < GroundCells; column++)
            {
                int corner = (row * line) + column;
                geometry.Indices.AddRange([corner, corner + line, corner + 1, corner + 1, corner + line, corner + line + 1]);
            }
        }

        return Build(graphics, "ground", geometry, Vector3.Zero);
    }

    /// <summary>Builds a torch: a post with a head that the flame sits on.</summary>
    /// <param name="graphics">The context.</param>
    /// <returns>The model; the caller disposes it.</returns>
    public static Model CreateTorch(GraphicsContext graphics)
    {
        var geometry = new SceneGeometry();
        geometry.AddPost(0f, 1.3f, 0.08f, 0.06f, 7, new Vector3(0.28f, 0.15f, 0.08f));
        geometry.AddPost(1.22f, 1.5f, 0.09f, 0.16f, 7, new Vector3(0.12f, 0.08f, 0.07f));
        return Build(graphics, "torch", geometry, Vector3.Zero);
    }

    /// <summary>Builds the lantern of the fox: a small lamp that glows by itself.</summary>
    /// <param name="graphics">The context.</param>
    /// <returns>The model; the caller disposes it.</returns>
    public static Model CreateLantern(GraphicsContext graphics)
    {
        var geometry = new SceneGeometry();
        geometry.AddPost(0f, 0.2f, 0.09f, 0.09f, 6, new Vector3(1f, 0.8f, 0.45f));
        geometry.AddPost(0.2f, 0.3f, 0.12f, 0.03f, 6, new Vector3(0.5f, 0.3f, 0.1f));
        return Build(graphics, "lantern", geometry, new Vector3(1.6f, 0.95f, 0.35f));
    }

    private static Model Build(GraphicsContext graphics, string name, SceneGeometry geometry, Vector3 emissive)
    {
        Gltf.ModelRoot root = Gltf.ModelRoot.CreateModel();
        Gltf.Material material = Gltf.Toolkit.WithPBRMetallicRoughness(root.CreateMaterial(name));
        Gltf.Toolkit.WithChannelColor(material, "BaseColor", Vector4.One);
        Gltf.Toolkit.WithChannelFactor(material, "MetallicRoughness", "MetallicFactor", 0f);
        Gltf.Toolkit.WithChannelFactor(material, "MetallicRoughness", "RoughnessFactor", 0.95f);
        Gltf.MeshPrimitive primitive = root.CreateMesh(name).CreatePrimitive();
        Gltf.Toolkit.WithVertexAccessor(primitive, "POSITION", geometry.Positions);
        Gltf.Toolkit.WithVertexAccessor(primitive, "NORMAL", geometry.Normals);
        Gltf.Toolkit.WithVertexAccessor(primitive, "COLOR_0", geometry.Colors);
        Gltf.Toolkit.WithIndicesAccessor(primitive, Gltf.PrimitiveType.TRIANGLES, geometry.Indices);
        Gltf.Toolkit.WithMaterial(primitive, material);
        root.UseScene(0).CreateNode(name).Mesh = root.LogicalMeshes[0];
        using var file = new MemoryStream(root.WriteGLB().ToArray());
        Model model = graphics.LoadModel(file, null, new ModelLoadOptions { Label = name });
        model.Materials[0].EmissiveFactor = emissive;
        return model;
    }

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

    private static float SmoothStep(float from, float to, float value)
    {
        float amount = Math.Clamp((value - from) / (to - from), 0f, 1f);
        return amount * amount * (3f - (2f * amount));
    }

    // Smooth random values from 0 to 1, always the same at the same place.
    private static float Noise(Vector2 place)
    {
        float column = MathF.Floor(place.X);
        float row = MathF.Floor(place.Y);
        float across = SmoothStep(0f, 1f, place.X - column);
        float along = SmoothStep(0f, 1f, place.Y - row);
        float near = float.Lerp(Random(column, row), Random(column + 1f, row), across);
        float far = float.Lerp(Random(column, row + 1f), Random(column + 1f, row + 1f), across);
        return float.Lerp(near, far, along);
    }

    private static float Random(float column, float row)
    {
        uint bits = unchecked(((uint)(int)column * 374761393u) + ((uint)(int)row * 668265263u));
        bits = unchecked((bits ^ (bits >> 13)) * 1274126177u);
        return (bits ^ (bits >> 16)) / (float)uint.MaxValue;
    }
}
