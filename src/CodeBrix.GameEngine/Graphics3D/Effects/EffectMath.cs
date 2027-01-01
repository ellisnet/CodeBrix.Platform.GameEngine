using System;
using System.Numerics;
using CodeBrix.GraphicsCore.Graphics3D;

namespace CodeBrix.GameEngine.Graphics3D.Effects;

/// <summary>Small helpers of the effects. They turn settings that make no sense into ones that draw nothing.</summary>
internal static class EffectMath
{
    private const float LongestStep = 0.1f;
    private const float Largest = 1e6f;
    private const float Farthest = 1e9f;

    /// <summary>The time of a picture as the effects use it: never negative, and short after a long pause.</summary>
    public static float Seconds(float seconds) => seconds > 0f ? MathF.Min(seconds, LongestStep) : 0f;

    /// <summary>A value from 0 up; anything else, NaN too, is 0.</summary>
    public static float Positive(float value) => value > 0f ? MathF.Min(value, Largest) : 0f;

    /// <summary>A value from 0 to 1; NaN is 0.</summary>
    public static float Unit(float value) => value > 0f ? MathF.Min(value, 1f) : 0f;

    /// <summary>A finite value; anything else is 0.</summary>
    public static float Finite(float value) => float.IsFinite(value) ? Math.Clamp(value, -Largest, Largest) : 0f;

    /// <summary>A finite vector; each part that is not finite is 0.</summary>
    public static Vector3 Finite(Vector3 value) => new(Finite(value.X), Finite(value.Y), Finite(value.Z));

    /// <summary>A colour without negative parts.</summary>
    public static Vector3 Color(Vector3 value) => new(Positive(value.X), Positive(value.Y), Positive(value.Z));

    /// <summary>A colour for a light.</summary>
    public static Color4 ToColor4(Vector3 value)
    {
        value = Color(value);
        return new Color4(value.X, value.Y, value.Z);
    }

    /// <summary>Tells whether something can be at a place.</summary>
    public static bool IsPlace(Vector3 value) => MathF.Abs(value.X) < Farthest && MathF.Abs(value.Y) < Farthest && MathF.Abs(value.Z) < Farthest;

    /// <summary>The direction of a vector, or another one when it has none.</summary>
    public static Vector3 Direction(Vector3 value, Vector3 otherwise)
    {
        float length = value.Length();
        return length > 1e-6f && float.IsFinite(length) ? value / length : otherwise;
    }

    /// <summary>A soft step from 0 to 1.</summary>
    public static float SmoothStep(float from, float to, float value)
    {
        float amount = Unit((value - from) / MathF.Max(to - from, 1e-6f));
        return amount * amount * (3f - (2f * amount));
    }

    /// <summary>An unsteady value around 0, from about -1 to 1, as the light of a flame has it.</summary>
    public static float Flicker(double time, float offset) => (float)(
        (Math.Sin((time * 11.3) + offset) * 0.5) + (Math.Sin((time * 7.1) + (offset * 1.7)) * 0.3) + (Math.Sin((time * 23.7) + (offset * 0.6)) * 0.2));

    /// <summary>The direction to the right of the camera, level with the ground.</summary>
    public static Vector3 Across(Camera camera)
    {
        Vector3 view = camera.Target - camera.Position;
        return Direction(new Vector3(-view.Z, 0f, view.X), Vector3.UnitX);
    }
}
