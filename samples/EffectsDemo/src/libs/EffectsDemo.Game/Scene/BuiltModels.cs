using System;
using System.Numerics;
using CodeBrix.GameEngine.Graphics3D;

namespace EffectsDemo.Game.Scene;

/// <summary>Builds what the kit does not have: the cabin with its lit windows, a torch and the water of the hot spring.</summary>
internal static class BuiltModels
{
    private const float Width = 2.3f;
    private const float Depth = 1.8f;
    private const float WallHeight = 2.2f;
    private const float RoofHeight = 3.9f;
    private const float GroundRadius = 85f;

    /// <summary>Gets the top of the chimney, seen from the foot of the cabin.</summary>
    public static Vector3 ChimneyTop { get; } = new(1.25f, 4.5f, -0.5f);

    /// <summary>Gets the cabin. Its front looks along +Z.</summary>
    public static ModelSource Cabin { get; } = ModelSource.Create("cabin", graphics =>
    {
        var geometry = new ModelGeometry();

        // Seven logs, one on the other; every second one is a little longer.
        const int logs = 7;
        for (int log = 0; log < logs; log++)
        {
            float bottom = WallHeight * log / logs;
            float top = WallHeight * (log + 0.94f) / logs;
            float more = log % 2 == 0 ? 0.14f : 0f;
            Vector3 wood = new Vector3(0.30f, 0.17f, 0.09f) * (0.85f + (0.1f * (log % 3)));
            AddBox(geometry, new Vector3(-Width - more, bottom, -Depth), new Vector3(Width + more, top, Depth), wood);
            AddBox(geometry, new Vector3(-Width, bottom, -Depth - 0.14f + more), new Vector3(Width, top, Depth + 0.14f - more), wood * 0.92f);
        }

        // The gables and the roof, which reaches over the walls.
        Vector3 gable = new(0.24f, 0.13f, 0.07f);
        foreach (float side in (float[])[1f, -1f])
        {
            Vector3 left = new(side * Width, WallHeight, side * Depth);
            Vector3 right = new(side * Width, WallHeight, -side * Depth);
            Vector3 peak = new(side * Width, RoofHeight, 0f);
            geometry.AddFace(left, right, peak, peak, gable);
        }

        const float over = 0.45f;
        const float slope = (RoofHeight - WallHeight) / Depth;
        Vector3 shingles = new(0.20f, 0.075f, 0.055f);
        foreach (float side in (float[])[1f, -1f])
        {
            const int rows = 5;
            for (int row = 0; row < rows; row++)
            {
                float from = (Depth + over) * (rows - row) / rows;
                float to = (Depth + over) * (rows - row - 1) / rows;
                Vector3 a = new(-side * (Width + over), RoofHeight - (from * slope) + 0.13f, side * from);
                Vector3 b = new(side * (Width + over), RoofHeight - (from * slope) + 0.13f, side * from);
                Vector3 c = new(side * (Width + over), RoofHeight - (to * slope) + 0.05f, side * to);
                Vector3 d = new(-side * (Width + over), RoofHeight - (to * slope) + 0.05f, side * to);
                geometry.AddFace(a, b, c, d, shingles * (0.85f + (0.15f * (row % 2))));
                Vector3 thick = new(0f, 0.13f, 0f);
                geometry.AddFace(a - thick, b - thick, b, a, shingles * 0.7f);
                geometry.AddFace(b - thick, a - thick, d - thick, c - thick, shingles * 0.5f);
            }
        }

        // The chimney, the door and the step before it.
        Vector3 stone = new(0.26f, 0.25f, 0.24f);
        AddBox(geometry, new Vector3(ChimneyTop.X - 0.32f, 2.4f, ChimneyTop.Z - 0.32f), new Vector3(ChimneyTop.X + 0.32f, ChimneyTop.Y - 0.15f, ChimneyTop.Z + 0.32f), stone);
        AddBox(geometry, new Vector3(ChimneyTop.X - 0.4f, ChimneyTop.Y - 0.2f, ChimneyTop.Z - 0.4f), new Vector3(ChimneyTop.X + 0.4f, ChimneyTop.Y, ChimneyTop.Z + 0.4f), stone * 0.8f);
        AddBox(geometry, new Vector3(-0.5f, 0f, Depth), new Vector3(0.4f, 1.75f, Depth + 0.19f), new Vector3(0.13f, 0.07f, 0.04f));
        AddBox(geometry, new Vector3(-0.75f, 0f, Depth), new Vector3(0.65f, 0.14f, Depth + 0.8f), stone * 0.9f);
        foreach (float middle in (float[])[-1.4f, 1.3f])
            AddBox(geometry, new Vector3(middle - 0.45f, 0.85f, Depth), new Vector3(middle + 0.45f, 1.65f, Depth + 0.17f), new Vector3(0.12f, 0.065f, 0.035f));

        return geometry.ToModel(graphics, "cabin");
    });

    /// <summary>Gets the lit windows of the cabin.</summary>
    public static ModelSource Windows { get; } = ModelSource.Create("windows", graphics =>
    {
        var geometry = new ModelGeometry();
        Vector3 pane = new(0.9f, 0.55f, 0.2f);
        foreach (float middle in (float[])[-1.4f, 1.3f])
        {
            foreach (float half in (float[])[-0.2f, 0.2f])
            {
                foreach (float height in (float[])[1.07f, 1.43f])
                    AddBox(geometry, new Vector3(middle + half - 0.16f, height - 0.14f, Depth + 0.1f), new Vector3(middle + half + 0.16f, height + 0.14f, Depth + 0.19f), pane);
            }
        }

        return geometry.ToModel(graphics, "windows", new Vector3(1.5f, 0.75f, 0.24f));
    });

    /// <summary>
    /// Gets the ground, a round one. Its cells are small in the clearing and grow with the distance: with the same small
    /// cells everywhere the far triangles are smaller than a pixel, and they cost more time than all the rest of the picture.
    /// </summary>
    public static ModelSource Ground { get; } = ModelSource.Create("ground", graphics =>
    {
        // A grid of squares that is stretched outwards.
        const int half = 34;
        const int corners = (2 * half) + 1;
        var geometry = new ModelGeometry();
        for (int row = -half; row <= half; row++)
        {
            for (int column = -half; column <= half; column++)
            {
                var step = new Vector2(column, row);
                float steps = step.Length();
                Vector2 place = steps > 0f ? step / steps * GroundDistance(steps) : Vector2.Zero;
                geometry.Positions.Add(Headings.At(place));
                geometry.Normals.Add(Vector3.UnitY);
                geometry.Colors.Add(new Vector4(Vector3.Clamp(DemoPlace.GroundColor(place), Vector3.Zero, Vector3.One), 1f));
                if (row == half || column == half || Vector2.Min(Vector2.Abs(step), Vector2.Abs(step + Vector2.One)).Length() >= half)
                    continue;

                int corner = geometry.Positions.Count - 1;
                geometry.Indices.AddRange([corner, corner + corners, corner + 1, corner + 1, corner + corners, corner + corners + 1]);
            }
        }

        return geometry.ToModel(graphics, "ground");

        // Two thirds of a metre for each step in the clearing, then more and more.
        static float GroundDistance(float steps)
        {
            const float near = 21f;
            const float cell = 0.65f;
            float far = steps <= near ? steps * cell : near * cell * MathF.Exp((steps - near) * 0.145f);
            return MathF.Min(far, GroundRadius);
        }
    });

    /// <summary>Gets a torch: a post with a head the flame sits on.</summary>
    public static ModelSource Torch { get; } = ModelSource.Create("torch", graphics =>
    {
        var geometry = new ModelGeometry();
        geometry.AddPost(0f, 1.3f, 0.08f, 0.06f, 7, new Vector3(0.28f, 0.15f, 0.08f));
        geometry.AddPost(1.22f, 1.5f, 0.09f, 0.16f, 7, new Vector3(0.12f, 0.08f, 0.07f));
        return geometry.ToModel(graphics, "torch");
    });

    /// <summary>Gets the water of the hot spring. It is smooth, so the sky shines in it.</summary>
    public static ModelSource Water { get; } = ModelSource.Create("water", graphics =>
    {
        // Rings of corners whose colours run into each other, from the deep middle to the shore.
        var geometry = new ModelGeometry();
        const int sides = 40;
        const int rings = 6;
        Vector3 deep = new(0.01f, 0.13f, 0.17f);
        Vector3 shallow = new(0.10f, 0.34f, 0.31f);
        for (int ring = 0; ring <= rings; ring++)
        {
            float far = (float)ring / rings;
            for (int side = 0; side < sides; side++)
            {
                geometry.Positions.Add(Headings.At(Headings.Direction(side * float.Tau / sides) * (DemoPlace.SpringRadius * far)));
                geometry.Normals.Add(Vector3.UnitY);
                geometry.Colors.Add(new Vector4(Vector3.Lerp(deep, shallow, far * far), 1f));
                if (ring == rings)
                    continue;
                int corner = (ring * sides) + side;
                int next = (ring * sides) + ((side + 1) % sides);
                geometry.Indices.AddRange([corner, corner + sides, next + sides, corner, next + sides, next]);
            }
        }

        return geometry.ToModel(graphics, "water", new Vector3(0f, 0.012f, 0.014f), 0.12f);
    });

    private static void AddBox(ModelGeometry geometry, Vector3 low, Vector3 high, Vector3 color)
    {
        Vector3 a = new(low.X, low.Y, high.Z);
        Vector3 b = new(high.X, low.Y, high.Z);
        Vector3 c = new(high.X, low.Y, low.Z);
        Vector3 d = new(low.X, low.Y, low.Z);
        Vector3 up = new(0f, high.Y - low.Y, 0f);
        geometry.AddFace(a, b, b + up, a + up, color);
        geometry.AddFace(b, c, c + up, b + up, color * 0.95f);
        geometry.AddFace(c, d, d + up, c + up, color);
        geometry.AddFace(d, a, a + up, d + up, color * 0.95f);
        geometry.AddFace(a + up, b + up, c + up, d + up, color);
    }
}
