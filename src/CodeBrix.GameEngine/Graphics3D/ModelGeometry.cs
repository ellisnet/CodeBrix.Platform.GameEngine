using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using CodeBrix.GraphicsCore.Graphics3D;
using Gltf = CodeBrix.Graphics3D.Gltf2.Schema2;

namespace CodeBrix.GameEngine.Graphics3D;

/// <summary>
/// Corners and triangles with colours, from which a game makes a simple model that no kit has: a post, a lamp, the ground.
/// </summary>
public sealed class ModelGeometry
{
    /// <summary>Gets the corners.</summary>
    public List<Vector3> Positions { get; } = [];

    /// <summary>Gets the normals, one for each corner.</summary>
    public List<Vector3> Normals { get; } = [];

    /// <summary>Gets the linear colours, one for each corner.</summary>
    public List<Vector4> Colors { get; } = [];

    /// <summary>Gets the triangles, three corners each, anticlockwise seen from outside.</summary>
    public List<int> Indices { get; } = [];

    /// <summary>Adds a flat four-cornered face; the corners go round it anticlockwise, seen from outside.</summary>
    /// <param name="a">The first corner.</param>
    /// <param name="b">The second corner.</param>
    /// <param name="c">The third corner. The first three are not on one line.</param>
    /// <param name="d">The fourth corner; the same as the third for a triangle.</param>
    /// <param name="color">The linear colour.</param>
    public void AddFace(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 color)
    {
        Vector3 normal = Vector3.Normalize(Vector3.Cross(b - a, c - a));
        int first = Positions.Count;
        Positions.AddRange([a, b, c, d]);
        Normals.AddRange([normal, normal, normal, normal]);
        for (int corner = 0; corner < 4; corner++)
            Colors.Add(new Vector4(color, 1f));
        Indices.AddRange([first, first + 1, first + 2, first, first + 2, first + 3]);
    }

    /// <summary>Adds an upright post with a lid that may be wider or narrower than its foot.</summary>
    /// <param name="bottom">The height of its foot.</param>
    /// <param name="top">The height of its lid.</param>
    /// <param name="bottomRadius">The radius of its foot.</param>
    /// <param name="topRadius">The radius of its lid.</param>
    /// <param name="sides">The number of its sides, at least 3.</param>
    /// <param name="color">The linear colour; the lid is a little darker.</param>
    public void AddPost(float bottom, float top, float bottomRadius, float topRadius, int sides, Vector3 color)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sides, 3);
        Vector3 lid = new(0f, top, 0f);
        for (int side = 0; side < sides; side++)
        {
            Vector3 from = Around(side, sides);
            Vector3 to = Around(side + 1, sides);
            Vector3 a = (from * bottomRadius) + new Vector3(0f, bottom, 0f);
            Vector3 b = (to * bottomRadius) + new Vector3(0f, bottom, 0f);
            Vector3 c = (to * topRadius) + lid;
            Vector3 d = (from * topRadius) + lid;
            AddFace(a, b, c, d, color);
            AddFace(d, c, lid, lid, color * 0.8f);
        }
    }

    /// <summary>Makes a model of the geometry. Call it from <see cref="ModelSource.Create"/>.</summary>
    /// <param name="graphics">The context.</param>
    /// <param name="name">The name of the model.</param>
    /// <param name="glow">The light the model gives by itself, linear; above 1 it gets a shine from the bloom.</param>
    /// <param name="roughness">How dull it is, from 0 to 1.</param>
    /// <returns>The model; the caller disposes it.</returns>
    public Model ToModel(GraphicsContext graphics, string name, Vector3 glow = default, float roughness = 0.95f)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        if (Indices.Count == 0)
            throw new InvalidOperationException($"The model \"{name}\" has no triangle.");

        Gltf.ModelRoot root = Gltf.ModelRoot.CreateModel();
        Gltf.Material material = Gltf.Toolkit.WithPBRMetallicRoughness(root.CreateMaterial(name));
        Gltf.Toolkit.WithChannelColor(material, "BaseColor", Vector4.One);
        Gltf.Toolkit.WithChannelFactor(material, "MetallicRoughness", "MetallicFactor", 0f);
        Gltf.Toolkit.WithChannelFactor(material, "MetallicRoughness", "RoughnessFactor", roughness);
        Gltf.MeshPrimitive primitive = root.CreateMesh(name).CreatePrimitive();
        Gltf.Toolkit.WithVertexAccessor(primitive, "POSITION", Positions);
        Gltf.Toolkit.WithVertexAccessor(primitive, "NORMAL", Normals);
        Gltf.Toolkit.WithVertexAccessor(primitive, "COLOR_0", Colors);
        Gltf.Toolkit.WithIndicesAccessor(primitive, Gltf.PrimitiveType.TRIANGLES, Indices);
        Gltf.Toolkit.WithMaterial(primitive, material);
        root.UseScene(0).CreateNode(name).Mesh = root.LogicalMeshes[0];
        using var file = new MemoryStream(root.WriteGLB().ToArray());
        Model model = graphics.LoadModel(file, null, new ModelLoadOptions { Label = name });
        model.Materials[0].EmissiveFactor = glow;
        return model;
    }

    private static Vector3 Around(int side, int sides)
    {
        float angle = side * MathF.Tau / sides;
        return new Vector3(MathF.Sin(angle), 0f, MathF.Cos(angle));
    }
}
