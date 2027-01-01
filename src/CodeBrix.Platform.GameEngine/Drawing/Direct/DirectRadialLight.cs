using System;
using System.Drawing;
using CodeBrix.Platform.GameEngine.Rendering;
using CodeBrix.Platform.GameEngine.Rendering.Backbuffers;
using CodeBrix.Platform.GameEngine.Scenes;
using CodeBrix.Platform.GameEngine.Timers;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.Platform.GameEngine.Drawing.Direct; //was previously: Gondwana.Drawing.Direct;

/// <summary>
/// Draws a bounded, radial light effect as a scene-layer direct drawing.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="DirectRadialLight"/> is intended for localized draw-time lighting effects such as
/// torches, lamps, spell glows, and other finite-radius light sources. It is deliberately modeled
/// as a normal <see cref="DirectDrawingBase"/> instead of a post-process effect so it participates
/// in the engine's existing dirty-rectangle selection path.
/// </para>
/// <para>
/// The important contract is its bounds: <see cref="DirectDrawingBase.WorldBounds"/> is the full
/// world-space area that may be affected by the light. When a light moves or changes radius, both the
/// old and new bounds are marked dirty by the inherited <see cref="DirectDrawingBase.WorldBounds"/> setter.
/// </para>
/// <para>
/// Rendering uses a Skia radial-gradient <see cref="GfxShader"/> on an <see cref="GfxPaint"/>. This keeps
/// the first lighting primitive compatible with both bitmap and GPU-backed backbuffers while still
/// exercising the same "shader during draw" idea that a later SkSL-backed implementation would use.
/// </para>
/// <para>
/// The light shines through walls unless <see cref="Blockers"/> says what stops it.
/// </para>
/// </remarks>
public sealed class DirectRadialLight : DirectDrawingBase, ILitAreaOwner
{
    private PointF _centerWorldPx;
    private float _radiusWorldPx;
    private Color _lightColor;
    private float _intensity = 1f;
    private float _hotspotRadiusRatio = 0.06f;
    private float _midpointRadiusRatio = 0.55f;
    private float _midpointIntensityRatio = 0.35f;
    private bool _isAntialias = true;
    private GfxBlendMode _blendMode = GfxBlendMode.Screen;

    private bool _flickerEnabled;
    private float _flickerAmount = 0.08f;
    private int _flickerRefreshHz = 12;
    private float _flickerPhaseSec;
    private float _flickerMultiplier = 1f;
    private long _lastFlickerRefreshTick;

    private LitArea? _litArea;      // null as long as no blockers were set
    private float? _sourceSizePx;

    /// <summary>
    /// Occurs when this light changes in a way tracked darkness overlays care about.
    /// </summary>
    /// <remarks>
    /// This event is primarily a synchronization hook for <see cref="DirectDarknessOverlay"/>
    /// and <see cref="DirectSceneLayerDarknessOverlay"/>. It is raised when the light's center,
    /// radius, blockers, base intensity, or effective flicker intensity changes. It is not intended to be a
    /// complete "any paint setting changed" notification for every cosmetic property.
    /// </remarks>
    public event Action<DirectRadialLight>? Changed;

    /// <summary>
    /// Initializes a new scene-layer radial light.
    /// </summary>
    /// <param name="lightColor">The color and base alpha of the light.</param>
    /// <param name="renderSurfaceHost">The render surface host that owns the drawing.</param>
    /// <param name="sceneLayer">The scene layer where the light is positioned.</param>
    /// <param name="centerWorldPx">The center of the light in world pixels.</param>
    /// <param name="radiusWorldPx">The light radius in world pixels.</param>
    /// <param name="nickname">Optional name used by <see cref="DirectDrawingManager"/>.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="renderSurfaceHost"/> is <see langword="null"/>.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="sceneLayer"/> is <see langword="null"/>.
    /// </exception>
    public DirectRadialLight(
        Color lightColor,
        RenderSurfaceHostBase renderSurfaceHost,
        SceneLayer sceneLayer,
        PointF centerWorldPx,
        float radiusWorldPx,
        string? nickname = null)
        : base(
            renderSurfaceHost,
            DirectDrawingMode.SceneLayer,
            sceneLayer,
            view: null,
            screenBounds: null,
            worldBounds: BoundsFromCenter(centerWorldPx, radiusWorldPx),
            nickname)
    {
        _lightColor = lightColor;
        _centerWorldPx = centerWorldPx;
        _radiusWorldPx = Math.Max(1f, radiusWorldPx);
    }

    /// <summary>
    /// Gets or sets the light center in world pixels.
    /// </summary>
    /// <value>The center of the light in world-space pixels.</value>
    public PointF CenterWorldPx
    {
        get => _centerWorldPx;
        set
        {
            if (ApproximatelyEqual(_centerWorldPx, value))
                return;

            _centerWorldPx = value;
            UpdateWorldBounds();
        }
    }

    /// <summary>
    /// Gets or sets the light radius in world pixels.
    /// </summary>
    /// <value>The light radius in world-space pixels; values below 1 are clamped to 1.</value>
    /// <remarks>
    /// Changing the radius changes <see cref="DirectDrawingBase.WorldBounds"/>, which dirties the old
    /// and new light areas.
    /// </remarks>
    public float RadiusWorldPx
    {
        get => _radiusWorldPx;
        set
        {
            var clamped = Math.Max(1f, value);
            if (Math.Abs(_radiusWorldPx - clamped) < 0.001f)
                return;

            _radiusWorldPx = clamped;
            UpdateWorldBounds();
        }
    }

    /// <summary>
    /// Gets or sets the color and base alpha of the light.
    /// </summary>
    /// <value>The light color; its alpha channel scales the gradient's peak opacity.</value>
    public Color LightColor
    {
        get => _lightColor;
        set
        {
            if (_lightColor.ToArgb() == value.ToArgb())
                return;

            _lightColor = value;
            ForceRefresh();
            OnChanged();
        }
    }

    /// <summary>
    /// Gets or sets the overall intensity multiplier from 0 to 1.
    /// </summary>
    /// <value>The base intensity, clamped to the range 0 to 1.</value>
    public float Intensity
    {
        get => _intensity;
        set
        {
            var clamped = Clamp01(value);
            if (Math.Abs(_intensity - clamped) < 0.001f)
                return;

            _intensity = clamped;
            ForceRefresh();
            OnChanged();
        }
    }

    /// <summary>
    /// Gets the current intensity after flicker has been applied.
    /// </summary>
    /// <value>The effective intensity, clamped to the range 0 to 1.</value>
    public float EffectiveIntensity => Clamp01(_intensity * _flickerMultiplier);

    /// <summary>
    /// Gets or sets the blend mode used when compositing the light over scene content.
    /// </summary>
    /// <value>The Skia blend mode; the default is <see cref="GfxBlendMode.Screen"/>.</value>
    public GfxBlendMode BlendMode
    {
        get => _blendMode;
        set
        {
            if (_blendMode == value)
                return;

            _blendMode = value;
            ForceRefresh();
        }
    }

    /// <summary>
    /// Gets or sets the radius ratio for the hottest inner portion of the gradient.
    /// </summary>
    /// <value>The hotspot radius ratio, clamped to the range 0 to 1.</value>
    public float HotspotRadiusRatio
    {
        get => _hotspotRadiusRatio;
        set
        {
            var clamped = Clamp01(value);
            if (Math.Abs(_hotspotRadiusRatio - clamped) < 0.001f)
                return;

            _hotspotRadiusRatio = clamped;
            ForceRefresh();
        }
    }

    /// <summary>
    /// Gets or sets the radius ratio for the middle gradient stop.
    /// </summary>
    /// <value>The midpoint radius ratio, clamped to the range 0 to 1.</value>
    public float MidpointRadiusRatio
    {
        get => _midpointRadiusRatio;
        set
        {
            var clamped = Clamp01(value);
            if (Math.Abs(_midpointRadiusRatio - clamped) < 0.001f)
                return;

            _midpointRadiusRatio = clamped;
            ForceRefresh();
        }
    }

    /// <summary>
    /// Gets or sets the middle stop intensity multiplier from 0 to 1.
    /// </summary>
    /// <value>The midpoint intensity ratio, clamped to the range 0 to 1.</value>
    public float MidpointIntensityRatio
    {
        get => _midpointIntensityRatio;
        set
        {
            var clamped = Clamp01(value);
            if (Math.Abs(_midpointIntensityRatio - clamped) < 0.001f)
                return;

            _midpointIntensityRatio = clamped;
            ForceRefresh();
        }
    }

    /// <summary>
    /// Gets or sets whether Skia antialiasing is enabled for the light draw.
    /// </summary>
    /// <value><see langword="true"/> to draw the light antialiased; the default is <see langword="true"/>.</value>
    public bool IsAntialias
    {
        get => _isAntialias;
        set
        {
            if (_isAntialias == value)
                return;

            _isAntialias = value;
            ForceRefresh();
        }
    }

    /// <summary>
    /// Gets or sets whether the light should periodically vary its intensity.
    /// </summary>
    /// <value><see langword="true"/> to animate the light's intensity; the default is <see langword="false"/>.</value>
    /// <remarks>
    /// Flicker marks the light's full bounds dirty at <see cref="FlickerRefreshHz"/>. If a
    /// <see cref="DirectDarknessOverlay"/> reveal source is tracking this light with intensity tracking
    /// enabled, the overlay will also refresh at this cadence.
    /// </remarks>
    public bool FlickerEnabled
    {
        get => _flickerEnabled;
        set
        {
            if (_flickerEnabled == value)
                return;

            _flickerEnabled = value;
            _flickerMultiplier = 1f;
            _lastFlickerRefreshTick = 0;
            ForceRefresh();
            OnChanged();
        }
    }

    /// <summary>
    /// Gets or sets how much flicker may alter the base intensity. Recommended range: 0 to 0.25.
    /// </summary>
    /// <value>The flicker amount, clamped to the range 0 to 1.</value>
    public float FlickerAmount
    {
        get => _flickerAmount;
        set
        {
            var clamped = Math.Clamp(value, 0f, 1f);
            if (Math.Abs(_flickerAmount - clamped) < 0.001f)
                return;

            _flickerAmount = clamped;
            ForceRefresh();
            OnChanged();
        }
    }

    /// <summary>
    /// Gets or sets how often flicker is recomputed and dirtied.
    /// </summary>
    /// <value>The flicker refresh rate in hertz; values below 1 are clamped to 1.</value>
    public int FlickerRefreshHz
    {
        get => _flickerRefreshHz;
        set => _flickerRefreshHz = Math.Max(1, value);
    }

    /// <summary>
    /// Gets or sets what blocks this light.
    /// </summary>
    /// <value>The blockers, or <see langword="null"/>, the default, when the light passes through everything.</value>
    /// <remarks>
    /// The glow is drawn only where the light reaches: up to the nearest blockers and a little into them, so that
    /// the walls are seen (<see cref="DirectLightBlockers.FaceDepthPx"/>). Darkness overlays that track the light
    /// clear the same area.
    /// </remarks>
    /// <exception cref="ArgumentException">
    /// The layer of the blockers has another <see cref="Scenes.SceneLayer.Parallax"/> than the layer of the light.
    /// </exception>
    public DirectLightBlockers? Blockers
    {
        get => _litArea?.Blockers;
        set
        {
            LitArea.EnsureUsable(value, SceneLayer!);

            if (value is null && _litArea is null)
                return;

            _litArea ??= new LitArea(this);

            if (!_litArea.SetBlockers(value, SceneLayer!))
                return;

            ForceRefresh();
            OnChanged();
        }
    }

    /// <summary>
    /// Gets or sets the size of the light itself, which makes the edges of its shadows soft.
    /// </summary>
    /// <value>
    /// The radius of the flame or lamp in world pixels, 0 for sharp edges, or <see langword="null"/>, the default, for
    /// the value of its blockers (<see cref="DirectLightBlockers.SourceSizePx"/>).
    /// </value>
    /// <remarks>
    /// It matters only when the light has <see cref="Blockers"/>, and it does not change how far the light reaches.
    /// Darkness overlays that track the light clear an area with the same soft edges.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative, infinite or not a number.</exception>
    public float? SourceSizePx
    {
        get => _sourceSizePx;
        set
        {
            LitArea.CheckSourceSize(value);

            if (_sourceSizePx == value)
                return;

            _sourceSizePx = value;

            if (Blockers is null)
                return;

            ForceRefresh();
            OnChanged();
        }
    }

    /// <summary>
    /// Moves the light center and returns this instance for chaining.
    /// </summary>
    /// <param name="centerWorldPx">The new center of the light in world pixels.</param>
    /// <returns>This <see cref="DirectRadialLight"/> instance.</returns>
    public DirectRadialLight MoveTo(PointF centerWorldPx)
    {
        CenterWorldPx = centerWorldPx;
        return this;
    }

    /// <summary>
    /// Sets the light radius and returns this instance for chaining.
    /// </summary>
    /// <param name="radiusWorldPx">The new light radius in world pixels.</param>
    /// <returns>This <see cref="DirectRadialLight"/> instance.</returns>
    public DirectRadialLight SetRadius(float radiusWorldPx)
    {
        RadiusWorldPx = radiusWorldPx;
        return this;
    }

    /// <summary>
    /// Sets the light intensity and returns this instance for chaining.
    /// </summary>
    /// <param name="intensity">The new base intensity, from 0 to 1.</param>
    /// <returns>This <see cref="DirectRadialLight"/> instance.</returns>
    public DirectRadialLight SetIntensity(float intensity)
    {
        Intensity = intensity;
        return this;
    }

    /// <inheritdoc />
    public override void Update(long tick)
    {
        UpdateFlicker(tick);
        base.Update(tick);
    }

    /// <inheritdoc />
    protected override void OnDraw(BackbufferBase backbuffer, RectangleF destRectScreen)
    {
        if (destRectScreen.Width <= 0f || destRectScreen.Height <= 0f)
            return;

        var canvas = backbuffer.Canvas;
        var worldBounds = WorldBounds;

        if (worldBounds.Width <= 0 || worldBounds.Height <= 0)
            return;

        var rect = new GfxRect(destRectScreen.Left, destRectScreen.Top, destRectScreen.Right, destRectScreen.Bottom);
        float scaleX = destRectScreen.Width / worldBounds.Width;
        float scaleY = destRectScreen.Height / worldBounds.Height;

        // Use the actual world-space center/radius rather than the integer-rounded
        // WorldBounds midpoint. The bounds are intentionally pixel-aligned for dirty
        // rectangles, but the shader geometry should preserve sub-pixel light movement
        // so a moving torch does not pop by ~0.5px as its bounds floor/ceil change.
        var center = new GfxPoint(
            destRectScreen.Left + (_centerWorldPx.X - worldBounds.Left) * scaleX,
            destRectScreen.Top + (_centerWorldPx.Y - worldBounds.Top) * scaleY);

        var radius = Math.Max(Math.Abs(_radiusWorldPx * scaleX), Math.Abs(_radiusWorldPx * scaleY));

        if (radius <= 0f)
            return;

        var hotspot = Math.Clamp(_hotspotRadiusRatio, 0f, 0.95f);
        var midpoint = Math.Clamp(_midpointRadiusRatio, hotspot + 0.001f, 0.999f);
        var effectiveIntensity = EffectiveIntensity;

        var inner = ToGfxColor(_lightColor, effectiveIntensity);
        var middle = ToGfxColor(_lightColor, effectiveIntensity * _midpointIntensityRatio);
        var outer = ToGfxColor(_lightColor, 0f);

        // The lit area is in world pixels around the center of the light, and so is its shader.
        bool isLimited = _litArea?.Update() == true;

        using var shader = GfxShader.CreateRadialGradient(
            !isLimited ? center : new GfxPoint(0f, 0f),
            !isLimited ? radius : _radiusWorldPx,
            new[] { inner, inner, middle, outer },
            new[] { 0f, hotspot, midpoint, 1f },
            GfxShaderTileMode.Clamp);

        using var paint = new GfxPaint
        {
            Shader = shader,
            Style = GfxPaintStyle.Fill,
            BlendMode = _blendMode,
            IsAntialias = _isAntialias
        };

        if (!isLimited)
        {
            canvas.DrawRect(rect, paint);
            return;
        }

        canvas.Save();
        canvas.ClipRect(rect);
        canvas.Translate(center.X, center.Y);
        canvas.Scale(scaleX, scaleY);
        _litArea!.Draw(
            backbuffer, paint, new RadialFalloff(inner, middle, outer, hotspot, midpoint, _radiusWorldPx));
        canvas.Restore();
    }

    /// <summary>Gets the area between the blockers, for the reveal sources that follow this light.</summary>
    internal LitArea? LitArea => _litArea;

    /// <inheritdoc />
    void ILitAreaOwner.OnLitAreaChanged() => ForceRefresh();

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _litArea?.Dispose();

        base.Dispose(disposing);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Port-only addition. The flicker animation keeps its own tick baseline
    /// (<c>_lastFlickerRefreshTick</c>) on top of the base class's update baseline, so it has to be
    /// shifted too. Without this, the first resumed <see cref="Update(long)"/> would see the whole
    /// paused duration as one delta and jump the flicker phase.
    /// </remarks>
    internal override void ShiftTimeBaselineForResume(long pausedTicks, long resumeTick)
    {
        if (_lastFlickerRefreshTick != 0)
            _lastFlickerRefreshTick = HighResTimer.ShiftBaselineForResume(_lastFlickerRefreshTick, pausedTicks, resumeTick);

        base.ShiftTimeBaselineForResume(pausedTicks, resumeTick);
    }

    private void UpdateFlicker(long tick)
    {
        if (!_flickerEnabled)
            return;

        if (_lastFlickerRefreshTick == 0)
        {
            _lastFlickerRefreshTick = tick;
            return;
        }

        if (tick <= _lastFlickerRefreshTick)
            return;

        var dt = HighResTimer.GetDuration(_lastFlickerRefreshTick, tick);
        var refreshIntervalSec = 1f / _flickerRefreshHz;

        if (dt < refreshIntervalSec)
            return;

        _flickerPhaseSec += dt;

        var primary = 0.5f + 0.5f * MathF.Sin(_flickerPhaseSec * MathF.Tau * _flickerRefreshHz);
        var secondary = 0.5f + 0.5f * MathF.Sin(_flickerPhaseSec * MathF.Tau * (_flickerRefreshHz * 0.37f + 0.73f));
        var mixed = primary * 0.65f + secondary * 0.35f;

        _flickerMultiplier = 1f - _flickerAmount + mixed * _flickerAmount * 2f;
        _lastFlickerRefreshTick = tick;

        ForceRefresh();
        OnChanged();
    }

    private void UpdateWorldBounds()
    {
        WorldBounds = BoundsFromCenter(_centerWorldPx, _radiusWorldPx);
        OnChanged();
    }

    private void OnChanged()
    {
        Changed?.Invoke(this);
    }

    private static Rectangle BoundsFromCenter(PointF centerWorldPx, float radiusWorldPx)
    {
        var radius = Math.Max(1f, radiusWorldPx);
        var left = (int)MathF.Floor(centerWorldPx.X - radius);
        var top = (int)MathF.Floor(centerWorldPx.Y - radius);
        var right = (int)MathF.Ceiling(centerWorldPx.X + radius);
        var bottom = (int)MathF.Ceiling(centerWorldPx.Y + radius);

        return Rectangle.FromLTRB(left, top, right, bottom);
    }

    private static GfxColor ToGfxColor(Color color, float intensity)
    {
        var alpha = (byte)Math.Clamp(color.A * Clamp01(intensity), 0f, 255f);
        return new GfxColor(color.R, color.G, color.B, alpha);
    }

    private static float Clamp01(float value) => Math.Clamp(value, 0f, 1f);

    private static bool ApproximatelyEqual(PointF left, PointF right)
    {
        return Math.Abs(left.X - right.X) < 0.001f &&
               Math.Abs(left.Y - right.Y) < 0.001f;
    }
}
