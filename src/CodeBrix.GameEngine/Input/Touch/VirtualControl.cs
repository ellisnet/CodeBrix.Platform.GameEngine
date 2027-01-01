using System;
using System.Numerics;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.GameEngine.Input.Touch;

/// <summary>
/// A round control on the screen: a <see cref="VirtualStick"/> or a <see cref="VirtualButton"/>. Its sizes are shares of
/// the shorter side of the screen, so it looks the same on every one (see <see cref="VirtualControls"/>).
/// </summary>
public abstract class VirtualControl
{
    private protected VirtualControl(ScreenCorner corner, Vector2 offset, float radius)
    {
        if (!float.IsFinite(offset.X) || !float.IsFinite(offset.Y))
            throw new ArgumentOutOfRangeException(nameof(offset), offset, "The offset must be a number.");
        if (!(radius > 0f) || !float.IsFinite(radius))
            throw new ArgumentOutOfRangeException(nameof(radius), radius, "The radius must be above zero.");

        Corner = corner;
        Offset = offset;
        Radius = radius;
    }

    /// <summary>Gets the corner of the screen it belongs to.</summary>
    public ScreenCorner Corner { get; }

    /// <summary>Gets how far its middle is from the corner, inwards, without the margin: a share of the shorter side of the screen.</summary>
    public Vector2 Offset { get; }

    /// <summary>Gets its radius: a share of the shorter side of the screen.</summary>
    public float Radius { get; }

    /// <summary>Gets its middle on the screen, in the units it is drawn in. It is known once the size of the screen is.</summary>
    public Vector2 Center { get; private set; }

    /// <summary>Gets its radius on the screen, in the units it is drawn in.</summary>
    public float ScreenRadius { get; private set; }

    /// <summary>Gets the id of the finger that holds it, or <see langword="null"/>.</summary>
    public int? TouchId { get; private protected set; }

    /// <summary>Gets the circle that is painted, with the knob of a stick.</summary>
    internal virtual GfxRect PaintedBounds => CircleBounds(Center, ScreenRadius);

    internal virtual void Place(GfxRect area, float unit, float margin)
    {
        float x = (Offset.X * unit) + margin;
        float y = (Offset.Y * unit) + margin;
        bool isLeft = Corner is ScreenCorner.BottomLeft or ScreenCorner.TopLeft;
        bool isTop = Corner is ScreenCorner.TopLeft or ScreenCorner.TopRight;
        Center = new Vector2(isLeft ? area.Left + x : area.Right - x, isTop ? area.Top + y : area.Bottom - y);
        ScreenRadius = Radius * unit;
    }

    internal virtual bool IsHit(Vector2 position) => Vector2.Distance(position, Center) <= ScreenRadius;

    internal abstract void Hold(int touchId, Vector2 position);

    internal abstract void Move(Vector2 position);

    internal abstract void Release();

    private protected static GfxRect CircleBounds(Vector2 center, float radius) =>
        new(center.X - radius, center.Y - radius, center.X + radius, center.Y + radius);
}
