using System;
using System.Numerics;
using CodeBrix.GraphicsCore.Graphics3D;

namespace CodeBrix.GameEngine.Graphics3D;

/// <summary>Makes a flat ground whose colour changes from place to place, as the game says.</summary>
public static class GroundModel
{
    /// <summary>Makes a rectangular ground around the middle of the scene.</summary>
    /// <param name="size">How long it is along X and along Z, in metres.</param>
    /// <param name="cells">How many cells it has along its longer side: between their corners the colours run into each other.</param>
    /// <param name="color">Gets the linear colour of a place, from 0 to 1.</param>
    /// <returns>Where the model comes from. Keep it, and release it with <see cref="ModelStore.Release"/> when it is no longer needed.</returns>
    public static ModelSource Rectangle(Vector2 size, int cells, Func<Vector2, Vector3> color)
    {
        ArgumentNullException.ThrowIfNull(color);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cells);
        if (!(size.X > 0f && size.Y > 0f))
            throw new ArgumentOutOfRangeException(nameof(size), size, "A ground has a size.");

        float longer = MathF.Max(size.X, size.Y);
        int columns = Math.Max(1, (int)MathF.Round(cells * size.X / longer));
        int rows = Math.Max(1, (int)MathF.Round(cells * size.Y / longer));
        return ModelSource.Create("ground", graphics =>
        {
            var geometry = new ModelGeometry();
            for (int row = 0; row <= rows; row++)
            {
                for (int column = 0; column <= columns; column++)
                    AddCorner(geometry, new Vector2(((float)column / columns) - 0.5f, ((float)row / rows) - 0.5f) * size, color);
            }

            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    int corner = (row * (columns + 1)) + column;
                    int below = corner + columns + 1;
                    geometry.Indices.AddRange([corner, below, corner + 1, corner + 1, below, below + 1]);
                }
            }

            return geometry.ToModel(graphics, "ground");
        });
    }

    /// <summary>Makes a round ground around the middle of the scene.</summary>
    /// <param name="radius">How far it goes, in metres.</param>
    /// <param name="rings">How many rings of cells it has.</param>
    /// <param name="color">Gets the linear colour of a place, from 0 to 1.</param>
    /// <returns>Where the model comes from. Keep it, and release it with <see cref="ModelStore.Release"/> when it is no longer needed.</returns>
    public static ModelSource Disc(float radius, int rings, Func<Vector2, Vector3> color)
    {
        ArgumentNullException.ThrowIfNull(color);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rings);
        if (!(radius > 0f))
            throw new ArgumentOutOfRangeException(nameof(radius), radius, "A ground has a size.");

        // About as many steps round the edge as make its cells square.
        int sides = Math.Max(12, (int)(MathF.Tau * rings));
        return ModelSource.Create("ground", graphics =>
        {
            var geometry = new ModelGeometry();
            AddCorner(geometry, Vector2.Zero, color);
            for (int ring = 1; ring <= rings; ring++)
            {
                for (int side = 0; side < sides; side++)
                    AddCorner(geometry, Headings.Direction(side * MathF.Tau / sides) * (radius * ring / rings), color);
            }

            for (int side = 0; side < sides; side++)
            {
                int next = (side + 1) % sides;
                geometry.Indices.AddRange([0, 1 + side, 1 + next]);
                for (int ring = 1; ring < rings; ring++)
                {
                    int inner = 1 + ((ring - 1) * sides);
                    int outer = inner + sides;
                    geometry.Indices.AddRange([inner + side, outer + side, inner + next, inner + next, outer + side, outer + next]);
                }
            }

            return geometry.ToModel(graphics, "ground");
        });
    }

    /// <summary>Gets a smooth random value for a place, always the same one: for patches of colour.</summary>
    /// <param name="place">The place. The value changes over about one unit: multiply by 0.1 for patches of ten metres.</param>
    /// <returns>A value from 0 to 1.</returns>
    public static float Noise(Vector2 place)
    {
        float column = MathF.Floor(place.X);
        float row = MathF.Floor(place.Y);
        float across = SmoothStep(0f, 1f, place.X - column);
        float along = SmoothStep(0f, 1f, place.Y - row);
        float near = float.Lerp(Random(column, row), Random(column + 1f, row), across);
        float far = float.Lerp(Random(column, row + 1f), Random(column + 1f, row + 1f), across);
        return float.Lerp(near, far, along);
    }

    /// <summary>Gets how far a value is on a soft way from one border to another: for the edge of a path.</summary>
    /// <param name="from">The value up to which the result is 0.</param>
    /// <param name="to">The value from which the result is 1.</param>
    /// <param name="value">The value.</param>
    /// <returns>A value from 0 to 1.</returns>
    public static float SmoothStep(float from, float to, float value)
    {
        float amount = Math.Clamp((value - from) / (to - from), 0f, 1f);
        return amount * amount * (3f - (2f * amount));
    }

    private static void AddCorner(ModelGeometry geometry, Vector2 place, Func<Vector2, Vector3> color)
    {
        geometry.Positions.Add(Headings.At(place));
        geometry.Normals.Add(Vector3.UnitY);
        geometry.Colors.Add(new Vector4(Vector3.Clamp(color(place), Vector3.Zero, Vector3.One), 1f));
    }

    private static float Random(float column, float row)
    {
        uint bits = unchecked(((uint)(int)column * 374761393u) + ((uint)(int)row * 668265263u));
        bits = unchecked((bits ^ (bits >> 13)) * 1274126177u);
        return (bits ^ (bits >> 16)) / (float)uint.MaxValue;
    }
}
