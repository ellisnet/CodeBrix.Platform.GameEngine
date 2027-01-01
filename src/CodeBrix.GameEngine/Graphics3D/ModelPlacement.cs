using System;
using System.Numerics;
using CodeBrix.GraphicsCore.Graphics3D;

namespace CodeBrix.GameEngine.Graphics3D;

/// <summary>Makes the matrices that stand a model on the ground in a wanted size.</summary>
public static class ModelPlacement
{
    /// <summary>Gets the matrix that stands a model on the ground.</summary>
    /// <param name="model">The model.</param>
    /// <param name="place">Where it stands.</param>
    /// <param name="height">How high it is.</param>
    /// <param name="heading">Where it looks.</param>
    /// <param name="above">How high above the ground it stands.</param>
    /// <returns>The matrix.</returns>
    public static Matrix4x4 Standing(Model model, Vector2 place, float height, float heading, float above = 0f) =>
        Standing(model, Headings.At(place, above), ScaleForHeight(model, height), heading);

    /// <summary>Gets the matrix that stands a model on a point.</summary>
    /// <param name="model">The model.</param>
    /// <param name="foot">The point under the middle of the model.</param>
    /// <param name="scale">How many times larger than in its file it is.</param>
    /// <param name="heading">Where it looks.</param>
    /// <returns>The matrix.</returns>
    public static Matrix4x4 Standing(Model model, Vector3 foot, float scale, float heading)
    {
        ArgumentNullException.ThrowIfNull(model);
        return Matrix4x4.CreateTranslation(0f, -model.BoundsMin.Y, 0f)
            * Matrix4x4.CreateScale(scale)
            * Matrix4x4.CreateRotationY(heading)
            * Matrix4x4.CreateTranslation(foot);
    }

    /// <summary>Gets the scale that gives a model a height.</summary>
    /// <param name="model">The model.</param>
    /// <param name="height">The wanted height.</param>
    /// <returns>The scale.</returns>
    public static float ScaleForHeight(Model model, float height)
    {
        ArgumentNullException.ThrowIfNull(model);
        return height / MathF.Max(model.BoundsMax.Y - model.BoundsMin.Y, 1e-3f);
    }

    /// <summary>Gets the scale that gives the longest side of a model - its width, height or depth - a length.</summary>
    /// <param name="model">The model.</param>
    /// <param name="size">The wanted length.</param>
    /// <returns>The scale.</returns>
    public static float ScaleForSize(Model model, float size)
    {
        ArgumentNullException.ThrowIfNull(model);
        Vector3 sides = model.BoundsMax - model.BoundsMin;
        return size / MathF.Max(MathF.Max(sides.X, sides.Y), MathF.Max(sides.Z, 1e-3f));
    }
}
