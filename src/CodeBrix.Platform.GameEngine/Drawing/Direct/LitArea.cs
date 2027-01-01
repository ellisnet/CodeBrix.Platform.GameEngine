using System;
using System.Collections.Generic;
using System.Drawing;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.Platform.GameEngine.Rendering.Backbuffers;
using CodeBrix.Platform.GameEngine.Scenes;

namespace CodeBrix.Platform.GameEngine.Drawing.Direct; //CodeBrix (not from Gondwana)

/// <summary>
/// A light or a reveal source whose <see cref="LitArea"/> is bounded by blockers.
/// </summary>
internal interface ILitAreaOwner
{
    PointF CenterWorldPx { get; }

    float RadiusWorldPx { get; }

    /// <summary>Gets the radius of the light itself, or null for that of the blockers.</summary>
    float? SourceSizePx { get; }

    /// <summary>Called when a blocker near the light has changed: the light must be drawn again.</summary>
    void OnLitAreaChanged();
}

/// <summary>
/// The area one light reaches between its blockers, kept as a path until the light or a blocker near it changes.
/// </summary>
internal sealed class LitArea(ILitAreaOwner owner) : IDisposable
{
    private DirectLightBlockers? _blockers;
    private SceneLayer? _lightLayer;

    private GfxPath? _path;             // null: no blocker is near, the light shines freely
    private bool _isStale = true;
    private PointF _center;
    private float _radius;
    private int _layerStamp;

    // With soft edges, instead of the path. It is shared with the overlays that follow the light.
    private SoftLitArea? _soft;
    private bool _isSoftStale = true;
    private PointF _softCenter;
    private float _softRadius;
    private float _softSourceSize;
    private int _softLayerStamp;

    // On the CPU tier the light and its shadows in one image. Each source has its own, as each fades differently.
    private GfxShader? _glow;
    private SoftLitArea? _glowArea;
    private RadialFalloff _glowFalloff;

    private LitArea? _leader;           // the area of the light this source follows
    private readonly List<LitArea> _followers = [];

    /// <summary>Gets the blockers, or null when light passes everything.</summary>
    internal DirectLightBlockers? Blockers => _blockers;

    /// <summary>Gets how often the area has been computed.</summary>
    internal int ComputeCount { get; private set; }

    /// <summary>Gets the world rectangle outside of which no blocker matters to the light.</summary>
    internal RectangleF Bounds
    {
        get
        {
            float reach = LitAreaBuilder.Reach(owner.RadiusWorldPx);
            var center = owner.CenterWorldPx;
            return new RectangleF(center.X - reach, center.Y - reach, reach * 2f, reach * 2f);
        }
    }

    /// <summary>Checks the size of a light.</summary>
    /// <exception cref="ArgumentOutOfRangeException">It is negative, infinite or not a number.</exception>
    internal static void CheckSourceSize(float? value)
    {
        if (value is { } size && !(size >= 0f && float.IsFinite(size)))
            throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>Checks that blockers can be used by a light of another layer.</summary>
    /// <exception cref="ArgumentException">The two layers move against each other.</exception>
    internal static void EnsureUsable(DirectLightBlockers? blockers, SceneLayer lightLayer)
    {
        if (blockers is not null && !IsSameWorld(blockers.SceneLayer, lightLayer))
            throw new ArgumentException("The scene layer of the blockers must have the same Parallax as the scene layer of the light.", nameof(blockers));
    }

    /// <summary>Sets the blockers.</summary>
    /// <returns>True if that was a change.</returns>
    internal bool SetBlockers(DirectLightBlockers? blockers, SceneLayer lightLayer)
    {
        if (ReferenceEquals(_blockers, blockers) && ReferenceEquals(_lightLayer, lightLayer))
            return false;

        _blockers?.Detach(this);
        _blockers = blockers;
        _lightLayer = lightLayer;
        ReleasePath();
        ReleaseSoft();
        ReleaseGlow();
        _blockers?.Attach(this);
        return true;
    }

    internal void OnBlockersChanged()
    {
        _isStale = true;
        _isSoftStale = true;
        owner.OnLitAreaChanged();
    }

    /// <summary>
    /// Makes this area use the soft edges of the light it follows, as long as both are at the same place.
    /// </summary>
    internal void Follow(LitArea? leader)
    {
        if (ReferenceEquals(_leader, leader))
            return;

        _leader?._followers.Remove(this);
        _leader = leader;
        _leader?._followers.Add(this);
    }

    /// <summary>
    /// Computes the lit area if anything has changed.
    /// </summary>
    /// <returns>True when the area must be drawn with <see cref="Draw"/>; false when nothing near the light blocks it.</returns>
    internal bool Update()
    {
        if (_blockers is null || !IsSameWorld(_blockers.SceneLayer, _lightLayer!))
            return false;

        if (!(SourceSize > 0f))
            return GetPath() is not null;

        // It may have been computed for an overlay that reaches farther than the light.
        return GetSoft() is { } area && area.FirstBlock < owner.RadiusWorldPx;
    }

    /// <summary>
    /// Draws the area. The canvas and the shader of the paint are in world pixels around the center of the light.
    /// </summary>
    /// <param name="backbuffer">The backbuffer to draw into.</param>
    /// <param name="paint">The paint with the gradient of the light.</param>
    /// <param name="falloff">The same gradient.</param>
    internal void Draw(BackbufferBase backbuffer, GfxPaint paint, in RadialFalloff falloff)
    {
        var canvas = backbuffer.Canvas;

        if (!(SourceSize > 0f))
        {
            canvas.DrawPath(GetPath()!, paint);
            return;
        }

        var area = GetSoft()!;

        if (backbuffer is GpuBackbuffer)
        {
            // The mask stays in the memory of the GPU while the light flickers.
            using var shader = GfxShader.CreateBlend(GfxBlendMode.DstIn, paint.Shader, area.Mask);
            paint.Shader = shader;
            canvas.DrawPath(area.Outline, paint);
            return;
        }

        if (_glow is null || !ReferenceEquals(_glowArea, area) || _glowFalloff != falloff)
        {
            _glow?.Dispose();
            _glow = area.MakeGlow(falloff);
            _glowArea = area;
            _glowFalloff = falloff;
        }

        paint.Shader = _glow;
        canvas.DrawPath(area.Outline, paint);
    }

    private float SourceSize => owner.SourceSizePx ?? _blockers!.SourceSizePx;

    private GfxPath? GetPath()
    {
        var center = owner.CenterWorldPx;
        float radius = owner.RadiusWorldPx;
        int layerStamp = _blockers!.LayerStamp;

        if (_isStale || center != _center || radius != _radius || layerStamp != _layerStamp)
        {
            // A frame that is still to be played keeps its own copy of the old path.
            _path?.Dispose();
            _path = LitAreaBuilder.Shared.Build(_blockers, center, radius);
            _center = center;
            _radius = radius;
            _layerStamp = layerStamp;
            _isStale = false;
            ReleaseSoft();
            ReleaseGlow();
            ComputeCount++;
        }

        return _path;
    }

    private SoftLitArea? GetSoft()
    {
        if (_leader is { } leader && ReferenceEquals(leader._blockers, _blockers) &&
            leader.CenterWorldPx == CenterWorldPx && leader.SourceSize == SourceSize)
        {
            ReleaseSoft();
            return leader.GetSoft();
        }

        var center = owner.CenterWorldPx;
        float sourceSize = SourceSize;
        int layerStamp = _blockers!.LayerStamp;

        // What arrives at a place does not depend on how far the light shines, so one area serves all who follow.
        float radius = owner.RadiusWorldPx;

        foreach (var follower in _followers)
            radius = Math.Max(radius, follower.RadiusWorldPx);

        if (_isSoftStale || center != _softCenter || radius > _softRadius || radius < _softRadius * 0.75f ||
            sourceSize != _softSourceSize || layerStamp != _softLayerStamp)
        {
            // A frame that is still to be played keeps its own copy of the old area.
            _soft?.Dispose();
            _soft = LitAreaBuilder.Shared.BuildSoft(_blockers, center, radius, sourceSize);
            _softCenter = center;
            _softRadius = radius;
            _softSourceSize = sourceSize;
            _softLayerStamp = layerStamp;
            _isSoftStale = false;
            ReleasePath();
            ComputeCount++;
        }

        return _soft;
    }

    private PointF CenterWorldPx => owner.CenterWorldPx;

    private float RadiusWorldPx => owner.RadiusWorldPx;

    private void ReleasePath()
    {
        _path?.Dispose();
        _path = null;
        _isStale = true;
    }

    private void ReleaseGlow()
    {
        _glow?.Dispose();
        _glow = null;
        _glowArea = null;
    }

    private void ReleaseSoft()
    {
        _soft?.Dispose();
        _soft = null;
        _isSoftStale = true;
    }

    public void Dispose()
    {
        Follow(null);
        _blockers?.Detach(this);
        _blockers = null;
        ReleasePath();
        ReleaseSoft();
        ReleaseGlow();
    }

    // Layers with the same parallax share their world pixels; otherwise a wall moves past the light with the camera.
    private static bool IsSameWorld(SceneLayer a, SceneLayer b)
        => ReferenceEquals(a, b) || a.Parallax == b.Parallax;
}
