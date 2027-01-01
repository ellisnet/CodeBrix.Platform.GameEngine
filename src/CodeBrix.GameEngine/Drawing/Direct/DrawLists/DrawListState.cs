using System;
using System.Collections.Generic;
using System.Numerics;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.GameEngine.Drawing.Direct.DrawLists; //CodeBrix (not from Gondwana)

/// <summary>
/// The transforms and clips pushed at one moment of a list, or of one render target in it. Transforms and clips are two
/// stacks that do not depend on each other. The list being built uses it for its hit regions, the painter for drawing, so
/// that both always agree.
/// </summary>
internal sealed class DrawListState
{
    private readonly List<Matrix3x2> _transforms = new();
    private readonly List<GfxRect> _clips = new();

    /// <summary>Gets all pushed transforms in one.</summary>
    public Matrix3x2 Transform => _transforms.Count == 0 ? Matrix3x2.Identity : _transforms[^1];

    public bool HasTransform => _transforms.Count > 0;

    public bool HasClip => _clips.Count > 0;

    /// <summary>Gets what all pushed clips leave, outside every transform; empty when that is nothing.</summary>
    public GfxRect Clip => _clips.Count == 0 ? GfxRect.Empty : _clips[^1];

    /// <summary>Gets whether the clips leave nothing at all to draw on.</summary>
    public bool ShowsNothing => HasClip && IsNothing(Clip);

    public void Reset()
    {
        _transforms.Clear();
        _clips.Clear();
    }

    /// <summary>Carries a push or pop command out; returns false for every other command.</summary>
    public bool Apply(in DrawCommand command)
    {
        switch (command.Kind)
        {
            case DrawCommandKind.PushTransform:
                _transforms.Add(command.Transform * Transform);
                return true;
            case DrawCommandKind.PopTransform:
                if (_transforms.Count > 0)
                    _transforms.RemoveAt(_transforms.Count - 1);
                return true;
            case DrawCommandKind.PushClip:
                _clips.Add(CutToClip(BoundsOf(command.Clip)));
                return true;
            case DrawCommandKind.PopClip:
                if (_clips.Count > 0)
                    _clips.RemoveAt(_clips.Count - 1);
                return true;
            default:
                return false;
        }
    }

    /// <summary>Gets the upright box around a rectangle that is drawn through the pushed transforms.</summary>
    public GfxRect BoundsOf(GfxRect rect)
    {
        if (!HasTransform)
            return rect;

        var transform = Transform;
        var a = Vector2.Transform(new Vector2(rect.Left, rect.Top), transform);
        var b = Vector2.Transform(new Vector2(rect.Right, rect.Top), transform);
        var c = Vector2.Transform(new Vector2(rect.Right, rect.Bottom), transform);
        var d = Vector2.Transform(new Vector2(rect.Left, rect.Bottom), transform);
        var min = Vector2.Min(Vector2.Min(a, b), Vector2.Min(c, d));
        var max = Vector2.Max(Vector2.Max(a, b), Vector2.Max(c, d));
        return new GfxRect(min.X, min.Y, max.X, max.Y);
    }

    /// <summary>Gets the part of a rectangle that the clips leave; empty when that is nothing.</summary>
    public GfxRect CutToClip(GfxRect rect)
    {
        if (!HasClip)
            return IsNothing(rect) ? GfxRect.Empty : rect;

        var clip = Clip;
        var cut = new GfxRect(Math.Max(rect.Left, clip.Left), Math.Max(rect.Top, clip.Top),
            Math.Min(rect.Right, clip.Right), Math.Min(rect.Bottom, clip.Bottom));
        return IsNothing(cut) ? GfxRect.Empty : cut;
    }

    //Written so that a number that is none counts as nothing
    public static bool IsNothing(GfxRect rect) => !(rect.Right > rect.Left && rect.Bottom > rect.Top);
}
