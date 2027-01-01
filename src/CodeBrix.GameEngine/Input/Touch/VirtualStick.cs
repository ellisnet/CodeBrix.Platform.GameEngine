using System;
using System.Numerics;
using CodeBrix.GameEngine.Input.Actions;
using CodeBrix.GameEngine.Input.Gamepad;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.GameEngine.Input.Touch;

/// <summary>A stick on the screen. It acts like the left or the right stick of a gamepad.</summary>
public sealed class VirtualStick : VirtualControl
{
    /// <summary>How large the knob is, as a share of the stick.</summary>
    internal const float KnobShare = 0.42f;

    private Vector2 _origin;

    /// <summary>Creates a stick.</summary>
    /// <param name="stick">The stick of a gamepad it acts as.</param>
    /// <param name="corner">The corner of the screen it belongs to.</param>
    /// <param name="offset">How far its middle is from the corner, inwards: a share of the shorter side of the screen.</param>
    /// <param name="radius">Its radius, a share of the same side: pushed so far, the stick is at its end.</param>
    public VirtualStick(GamepadStick stick, ScreenCorner corner, Vector2 offset, float radius = 0.15f)
        : base(corner, offset, radius)
    {
        Stick = stick;
    }

    /// <summary>Gets the stick of a gamepad it acts as.</summary>
    public GamepadStick Stick { get; }

    /// <summary>
    /// Gets or sets whether the stick moves under the finger that touches it, so that it begins in the middle. At first
    /// <see langword="true"/>, because a player does not look at the thumb. Otherwise it stays in its place.
    /// </summary>
    public bool IsFloating { get; set; } = true;

    /// <summary>
    /// Gets or sets how far around the stick a finger takes it, as a multiple of its radius. At first 1.4; it is never
    /// smaller than the stick.
    /// </summary>
    public float TouchReach { get; set; } = 1.4f;

    /// <summary>Gets or sets the share of the way, from the middle, that does nothing. At first 0.1.</summary>
    public float DeadZone { get; set; } = 0.1f;

    /// <summary>Gets where the stick is pushed: X to the right, Y up, as a gamepad reports it.</summary>
    public GamepadStickState Value { get; private set; }

    /// <summary>Gets where the stick is drawn: its place, or around the point where the finger touched it.</summary>
    internal Vector2 DrawnCenter => TouchId is null ? Center : _origin;

    internal Vector2 KnobCenter => DrawnCenter + (new Vector2(Value.X, -Value.Y) * ScreenRadius);

    internal override GfxRect PaintedBounds => CircleBounds(DrawnCenter, ScreenRadius * (1f + KnobShare));

    internal override bool IsHit(Vector2 position) =>
        Vector2.Distance(position, Center) <= ScreenRadius * (TouchReach > 1f ? TouchReach : 1f);

    internal override void Hold(int touchId, Vector2 position)
    {
        TouchId = touchId;
        _origin = IsFloating ? position : Center;
        Move(position);
    }

    internal override void Move(Vector2 position)
    {
        Vector2 push = (position - _origin) / MathF.Max(ScreenRadius, 1f);
        float length = push.Length();
        if (!float.IsFinite(length))
            return;
        if (length > 1f)
            push /= length;

        Value = length <= DeadZone ? default : new GamepadStickState(push.X, -push.Y);
    }

    internal override void Release()
    {
        TouchId = null;
        Value = default;
    }
}
