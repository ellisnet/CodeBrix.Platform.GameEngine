using System;
using System.Numerics;

namespace CodeBrix.GameEngine.Audio;

/// <summary>
/// The ear of a <see cref="SoundStage"/>: where the player listens and which way is ahead. Usually it follows the camera
/// or the figure the player moves.
/// </summary>
/// <remarks>
/// A flat game uses the methods with <see cref="Vector2"/>: its x goes to the right and its y goes down the screen, or
/// over the ground away from "ahead". A value that is not a number is ignored.
/// </remarks>
public sealed class SoundListener
{
    private Vector3 _position;
    private Vector3 _forward = -Vector3.UnitZ;
    private Vector3 _up = Vector3.UnitY;

    /// <summary>Gets or sets where the listener is.</summary>
    public Vector3 Position
    {
        get => _position;
        set
        {
            if (SoundStage.IsFinite(value))
                _position = value;
        }
    }

    /// <summary>
    /// Gets or sets the direction the listener looks in; it does not need the length 1. At first it is -Z, so that +X is
    /// on the right.
    /// </summary>
    public Vector3 Forward
    {
        get => _forward;
        set => SetDirections(value, _up);
    }

    /// <summary>Gets or sets the direction that is up. At first it is +Y.</summary>
    public Vector3 Up
    {
        get => _up;
        set => SetDirections(_forward, value);
    }

    /// <summary>Gets the direction to the right ear, with the length 1.</summary>
    public Vector3 Right { get; private set; } = Vector3.UnitX;

    /// <summary>The direction straight ahead of the head, with the length 1 and at a right angle to <see cref="Right"/>.</summary>
    internal Vector3 Ahead
    {
        get
        {
            // The direction can be anything, also none or straight up.
            Vector3 right = Right;
            Vector3 ahead = WithoutRight(_forward, right);
            if (ahead == Vector3.Zero)
                ahead = Vector3.Cross(WithoutRight(_up, right), right);
            return ahead == Vector3.Zero ? Vector3.Normalize(Vector3.Cross(MathF.Abs(right.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX, right)) : ahead;
        }
    }

    /// <summary>
    /// How the head is turned: what is right, up and behind for somebody who looks along -Z becomes right, up and behind in
    /// the world of the game.
    /// </summary>
    internal Quaternion Orientation
    {
        get
        {
            Vector3 right = Right;
            Vector3 ahead = Ahead;
            Vector3 up = Vector3.Cross(right, ahead);
            return Quaternion.CreateFromRotationMatrix(new Matrix4x4(
                right.X, right.Y, right.Z, 0f,
                up.X, up.Y, up.Z, 0f,
                -ahead.X, -ahead.Y, -ahead.Z, 0f,
                0f, 0f, 0f, 1f));
        }
    }

    /// <summary>Moves the listener of a flat game.</summary>
    /// <param name="position">The position on the screen or on the ground.</param>
    public void MoveTo(Vector2 position) => Position = SoundStage.OnGround(position);

    /// <summary>Turns the listener of a flat game. Without it, up on the screen is ahead.</summary>
    /// <param name="facing">The direction that is ahead.</param>
    public void Face(Vector2 facing) => Forward = SoundStage.OnGround(facing);

    private static Vector3 WithoutRight(Vector3 direction, Vector3 right)
    {
        float size = direction.Length();
        if (!(size > 0f) || !float.IsFinite(size))
            return Vector3.Zero;

        direction /= size;
        direction -= right * Vector3.Dot(direction, right);
        float length = direction.Length();
        return length > 1e-4f ? direction / length : Vector3.Zero;
    }

    // Looking straight up or down says nothing about right and left: they stay where they were.
    private void SetDirections(Vector3 forward, Vector3 up)
    {
        if (!SoundStage.IsFinite(forward) || !SoundStage.IsFinite(up))
            return;

        _forward = forward;
        _up = up;
        Vector3 right = Vector3.Cross(forward, up);
        float length = right.Length();
        if (float.IsFinite(length) && length > 1e-6f)
            Right = right / length;
    }
}
