using System.Collections.Generic;
using System.Numerics;

namespace Campfire.Brix.Rendering;

/// <summary>The triangles of a shape that is built in code.</summary>
internal sealed class SceneGeometry
{
    /// <summary>Gets the corners.</summary>
    public List<Vector3> Positions { get; } = [];

    /// <summary>Gets the normals, one for each corner.</summary>
    public List<Vector3> Normals { get; } = [];

    /// <summary>Gets the linear colours, one for each corner.</summary>
    public List<Vector4> Colors { get; } = [];

    /// <summary>Gets the triangles, three corners each.</summary>
    public List<int> Indices { get; } = [];

    /// <summary>Adds a flat four-cornered face; the corners go round it anticlockwise, seen from outside.</summary>
    /// <param name="a">The first corner.</param>
    /// <param name="b">The second corner.</param>
    /// <param name="c">The third corner.</param>
    /// <param name="d">The fourth corner.</param>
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
    /// <param name="sides">The number of its sides.</param>
    /// <param name="color">The linear colour.</param>
    public void AddPost(float bottom, float top, float bottomRadius, float topRadius, int sides, Vector3 color)
    {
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

    private static Vector3 Around(int side, int sides)
    {
        float angle = side * System.MathF.Tau / sides;
        return new Vector3(System.MathF.Sin(angle), 0f, System.MathF.Cos(angle));
    }
}
