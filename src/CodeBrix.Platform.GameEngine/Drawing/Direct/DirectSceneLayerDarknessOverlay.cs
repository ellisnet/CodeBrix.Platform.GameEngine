using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using CodeBrix.Platform.GameEngine.Rendering;
using CodeBrix.Platform.GameEngine.Rendering.Backbuffers;
using CodeBrix.Platform.GameEngine.Scenes;
using CodeBrix.Platform.GameEngine.Skia;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.Platform.GameEngine.Drawing.Direct; //was previously: Gondwana.Drawing.Direct;

/// <summary>
/// Renders a world-bounded darkness/fog overlay as a scene-layer direct drawing.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="DirectSceneLayerDarknessOverlay"/> is the SceneLayer-bound sibling of
/// <see cref="DirectDarknessOverlay"/>. Use it for darkness, mist, smoke, or fog that
/// physically belongs to a specific <see cref="SceneLayer"/> instead of to a player/view.
/// </para>
/// <para>
/// The overlay darkens only its own <see cref="DirectDrawingBase.WorldBounds"/> and only participates
/// in the render pass of its own <see cref="DirectDrawingBase.SceneLayer"/>. It can track
/// <see cref="DirectRadialLight"/> instances from that same layer, but it intentionally refuses lights
/// from other layers. That keeps this helper modular and avoids introducing cross-layer light spill
/// or bouncing. Walls limit the cleared area when the light has <see cref="DirectRadialLight.Blockers"/>.
/// </para>
/// <para>
/// This class is useful for world effects such as swamp fog, dust clouds, magical darkness regions,
/// poison haze, room-local darkness, and other atmosphere that should be visible to every view that
/// can see that part of the layer.
/// </para>
/// </remarks>
public sealed class DirectSceneLayerDarknessOverlay : DirectDrawingBase
{
    private readonly List<RevealSource> _revealSources = [];
    private readonly List<TrackedLightReveal> _trackedLightReveals = [];
    private readonly List<TrackedLightLayerReveal> _trackedLightLayers = [];

    private readonly GfxPaint _darknessPaint = new()
    {
        IsAntialias = true,
        BlendMode = GfxBlendMode.SrcOver,
        Style = GfxPaintStyle.Fill
    };

    private Color _darknessColor = Color.Black;
    private byte _darknessOpacity = 190;
    private float _innerClearRadiusRatio = 0.20f;
    private float _midpointRadiusRatio = 0.62f;
    private float _midpointStrength = 0.45f;

    /// <summary>
    /// Initializes a new scene-layer darkness/fog overlay.
    /// </summary>
    /// <param name="renderSurfaceHost">The render surface host that owns the drawing.</param>
    /// <param name="sceneLayer">The layer this darkness/fog belongs to.</param>
    /// <param name="worldBounds">The world-space region affected by the darkness/fog.</param>
    /// <param name="nickname">Optional friendly name for debugging and lookup.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="renderSurfaceHost"/> is <see langword="null"/>.
    /// </exception>
    /// <exception cref="ArgumentException"><paramref name="sceneLayer"/> is <see langword="null"/>.</exception>
    public DirectSceneLayerDarknessOverlay(RenderSurfaceHostBase renderSurfaceHost,
                                           SceneLayer sceneLayer,
                                           Rectangle worldBounds,
                                           string? nickname = null)
        : base(renderSurfaceHost,
               DirectDrawingMode.SceneLayer,
               sceneLayer,
               view: null,
               screenBounds: null,
               worldBounds: worldBounds,
               nickname: nickname)
    {
        ZOrder = 20_000;
        RebuildDarknessPaint();
    }

    /// <summary>
    /// Gets a live, ordered list of reveal sources used by this overlay.
    /// </summary>
    /// <value>The reveal sources, in the order they were added.</value>
    public IReadOnlyList<RevealSource> RevealSources => _revealSources;

    /// <summary>
    /// Gets or sets the world-space region affected by the darkness/fog.
    /// </summary>
    /// <value>The darkness region in world pixels.</value>
    public Rectangle DarknessWorldBounds
    {
        get => WorldBounds;
        set => WorldBounds = value;
    }

    /// <summary>
    /// Gets or sets the tint color of the overlay.
    /// </summary>
    /// <value>The darkness tint; the default is <see cref="Color.Black"/>.</value>
    public Color DarknessColor
    {
        get => _darknessColor;
        set
        {
            if (_darknessColor == value)
                return;

            _darknessColor = value;
            RebuildDarknessPaint();
            ForceRefresh();
        }
    }

    /// <summary>
    /// Gets or sets the opacity of the darkness overlay.
    /// </summary>
    /// <value>The darkness alpha from 0 to 255; the default is 190.</value>
    public byte DarknessOpacity
    {
        get => _darknessOpacity;
        set
        {
            if (_darknessOpacity == value)
                return;

            _darknessOpacity = value;
            RebuildDarknessPaint();
            ForceRefresh();
        }
    }

    /// <summary>
    /// Gets or sets the radius ratio that remains fully revealed before falloff begins.
    /// </summary>
    /// <value>The inner clear radius ratio, clamped to the range 0 to 1.</value>
    public float InnerClearRadiusRatio
    {
        get => _innerClearRadiusRatio;
        set
        {
            float clamped = Math.Clamp(value, 0f, 1f);
            if (Math.Abs(_innerClearRadiusRatio - clamped) < 0.0001f)
                return;

            _innerClearRadiusRatio = clamped;
            if (_midpointRadiusRatio < _innerClearRadiusRatio)
                _midpointRadiusRatio = _innerClearRadiusRatio;

            ForceRefresh();
        }
    }

    /// <summary>
    /// Gets or sets the radius ratio of the midpoint alpha stop used for reveal falloff.
    /// </summary>
    /// <value>
    /// The midpoint radius ratio, clamped to the range 0 to 1 and never below
    /// <see cref="InnerClearRadiusRatio"/>.
    /// </value>
    public float MidpointRadiusRatio
    {
        get => _midpointRadiusRatio;
        set
        {
            float clamped = Math.Clamp(value, 0f, 1f);
            clamped = Math.Max(clamped, _innerClearRadiusRatio);

            if (Math.Abs(_midpointRadiusRatio - clamped) < 0.0001f)
                return;

            _midpointRadiusRatio = clamped;
            ForceRefresh();
        }
    }

    /// <summary>
    /// Gets or sets the removal strength at the midpoint stop.
    /// </summary>
    /// <value>The midpoint strength, clamped to the range 0 to 1.</value>
    public float MidpointStrength
    {
        get => _midpointStrength;
        set
        {
            float clamped = Math.Clamp(value, 0f, 1f);
            if (Math.Abs(_midpointStrength - clamped) < 0.0001f)
                return;

            _midpointStrength = clamped;
            ForceRefresh();
        }
    }

    /// <summary>
    /// Adds a new manually controlled reveal source in world-space.
    /// </summary>
    /// <param name="centerWorldPx">The reveal center in world pixels.</param>
    /// <param name="radiusWorldPx">The reveal radius in world pixels.</param>
    /// <param name="nickname">Optional friendly name for the reveal source.</param>
    /// <returns>The newly added reveal source.</returns>
    public RevealSource AddRevealSource(PointF centerWorldPx, float radiusWorldPx, string? nickname = null)
    {
        var source = new RevealSource(this, centerWorldPx, radiusWorldPx, nickname);
        _revealSources.Add(source);
        ForceRefresh();
        return source;
    }

    /// <summary>
    /// Adds a reveal source that automatically tracks a <see cref="DirectRadialLight"/> on this same SceneLayer.
    /// </summary>
    /// <param name="light">The light whose center/radius/intensity should drive the reveal.</param>
    /// <param name="radiusScale">Multiplier applied to the light radius when calculating reveal radius.</param>
    /// <param name="intensityScale">Multiplier applied to the light intensity when calculating reveal intensity.</param>
    /// <param name="trackIntensity">
    /// When true, the reveal intensity follows <see cref="DirectRadialLight.EffectiveIntensity"/>.
    /// When false, the reveal uses <paramref name="intensityScale"/> as a constant intensity.
    /// </param>
    /// <param name="nickname">Optional friendly name for the reveal source.</param>
    /// <returns>The reveal source bound to <paramref name="light"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="light"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="light"/> belongs to a different <see cref="SceneLayer"/> than this overlay.
    /// </exception>
    /// <remarks>
    /// Tracking is idempotent per light. If this overlay already tracks <paramref name="light"/>,
    /// this method returns the existing <see cref="RevealSource"/> and leaves the existing tracking
    /// options unchanged. To change those options, call <see cref="UntrackLight"/> and then call
    /// <see cref="TrackLight"/> again.
    /// </remarks>
    public RevealSource TrackLight(DirectRadialLight light,
                                   float radiusScale = 1f,
                                   float intensityScale = 1f,
                                   bool trackIntensity = true,
                                   string? nickname = null)
    {
        if (light is null)
            throw new ArgumentNullException(nameof(light));

        EnsureSameSceneLayer(light);

        if (_trackedLightReveals.Any(t => ReferenceEquals(t.Light, light)))
            return _trackedLightReveals.First(t => ReferenceEquals(t.Light, light)).Source;

        var source = new RevealSource(this, light.CenterWorldPx, light.RadiusWorldPx * Math.Max(0f, radiusScale), nickname ?? light.Nickname);
        _revealSources.Add(source);

        var tracked = new TrackedLightReveal(light, source, Math.Max(0f, radiusScale), Math.Max(0f, intensityScale), trackIntensity);
        _trackedLightReveals.Add(tracked);

        light.Changed += OnTrackedLightChanged;
        light.Disposing += OnTrackedLightDisposing;

        SyncTrackedLight(tracked);
        ForceRefresh();
        return source;
    }

    /// <summary>
    /// Tracks every current and future light in a <see cref="DirectLightLayer"/> attached to this same SceneLayer.
    /// </summary>
    /// <param name="lightLayer">The light owner whose lights should drive reveal sources.</param>
    /// <param name="radiusScale">Multiplier applied to each light radius when calculating reveal radius.</param>
    /// <param name="intensityScale">Multiplier applied to each light intensity when calculating reveal intensity.</param>
    /// <param name="trackIntensity">
    /// When true, each reveal intensity follows its light's <see cref="DirectRadialLight.EffectiveIntensity"/>.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="lightLayer"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="lightLayer"/> is attached to a different <see cref="SceneLayer"/> than this overlay.
    /// </exception>
    /// <remarks>
    /// Tracking is idempotent per light layer. Calling this method again for the same layer leaves
    /// the original tracking options in place.
    /// </remarks>
    public void TrackLightLayer(DirectLightLayer lightLayer,
                                float radiusScale = 1f,
                                float intensityScale = 1f,
                                bool trackIntensity = true)
    {
        if (lightLayer is null)
            throw new ArgumentNullException(nameof(lightLayer));

        if (!ReferenceEquals(lightLayer.SceneLayer, SceneLayer))
            throw new ArgumentException("SceneLayer-bound darkness can only track a DirectLightLayer attached to the same SceneLayer.", nameof(lightLayer));

        if (_trackedLightLayers.Any(t => ReferenceEquals(t.LightLayer, lightLayer)))
            return;

        var trackedLayer = new TrackedLightLayerReveal(
            lightLayer,
            Math.Max(0f, radiusScale),
            Math.Max(0f, intensityScale),
            trackIntensity);

        _trackedLightLayers.Add(trackedLayer);

        foreach (var light in lightLayer.Lights)
            TrackLight(light, trackedLayer.RadiusScale, trackedLayer.IntensityScale, trackedLayer.TrackIntensity);

        lightLayer.LightAdded += OnTrackedLayerLightAdded;
        lightLayer.LightRemoving += OnTrackedLayerLightRemoving;
    }

    /// <summary>
    /// Stops tracking a specific light and removes its reveal source.
    /// </summary>
    /// <param name="light">The light to stop tracking.</param>
    /// <returns>
    /// <see langword="true"/> if the light was being tracked and has been untracked;
    /// otherwise <see langword="false"/>.
    /// </returns>
    public bool UntrackLight(DirectRadialLight light)
    {
        var tracked = _trackedLightReveals.FirstOrDefault(t => ReferenceEquals(t.Light, light));
        if (tracked is null)
            return false;

        UntrackLight(tracked, removeRevealSource: true);
        return true;
    }

    /// <summary>
    /// Removes a reveal source from this overlay.
    /// </summary>
    /// <param name="source">The reveal source to remove.</param>
    /// <returns>
    /// <see langword="true"/> if the reveal source belonged to this overlay and has been removed;
    /// otherwise <see langword="false"/>.
    /// </returns>
    public bool RemoveRevealSource(RevealSource source)
    {
        if (source is null)
            return false;

        var tracked = _trackedLightReveals.FirstOrDefault(t => ReferenceEquals(t.Source, source));
        if (tracked is not null)
            UntrackLight(tracked, removeRevealSource: false);

        bool removed = _revealSources.Remove(source);
        if (removed)
        {
            source.ReleaseLitArea();
            ForceRefresh();
        }

        return removed;
    }

    /// <summary>
    /// Removes all reveal sources and stops all automatic tracking.
    /// </summary>
    public void ClearRevealSources()
    {
        if (_revealSources.Count == 0 && _trackedLightReveals.Count == 0 && _trackedLightLayers.Count == 0)
            return;

        foreach (var trackedLayer in _trackedLightLayers.ToArray())
        {
            trackedLayer.LightLayer.LightAdded -= OnTrackedLayerLightAdded;
            trackedLayer.LightLayer.LightRemoving -= OnTrackedLayerLightRemoving;
        }

        _trackedLightLayers.Clear();

        foreach (var tracked in _trackedLightReveals.ToArray())
            UntrackLight(tracked, removeRevealSource: false);

        foreach (var source in _revealSources)
            source.ReleaseLitArea();

        _revealSources.Clear();
        ForceRefresh();
    }

    /// <summary>
    /// Fluent helper to set the darkness/fog world bounds.
    /// </summary>
    /// <param name="worldBounds">The new world-space region affected by the darkness/fog.</param>
    /// <returns>This <see cref="DirectSceneLayerDarknessOverlay"/> instance.</returns>
    public DirectSceneLayerDarknessOverlay SetDarknessWorldBounds(Rectangle worldBounds)
    {
        DarknessWorldBounds = worldBounds;
        return this;
    }

    /// <summary>
    /// Fluent helper to set the darkness tint.
    /// </summary>
    /// <param name="color">The new darkness tint.</param>
    /// <returns>This <see cref="DirectSceneLayerDarknessOverlay"/> instance.</returns>
    public DirectSceneLayerDarknessOverlay SetDarknessColor(Color color)
    {
        DarknessColor = color;
        return this;
    }

    /// <summary>
    /// Fluent helper to set the darkness opacity.
    /// </summary>
    /// <param name="opacity">The new darkness alpha, from 0 to 255.</param>
    /// <returns>This <see cref="DirectSceneLayerDarknessOverlay"/> instance.</returns>
    public DirectSceneLayerDarknessOverlay SetDarknessOpacity(byte opacity)
    {
        DarknessOpacity = opacity;
        return this;
    }

    /// <summary>
    /// Fluent helper to set the fully-revealed radius ratio.
    /// </summary>
    /// <param name="ratio">The new inner clear radius ratio, from 0 to 1.</param>
    /// <returns>This <see cref="DirectSceneLayerDarknessOverlay"/> instance.</returns>
    public DirectSceneLayerDarknessOverlay SetInnerClearRadiusRatio(float ratio)
    {
        InnerClearRadiusRatio = ratio;
        return this;
    }

    /// <summary>
    /// Fluent helper to set the midpoint radius ratio.
    /// </summary>
    /// <param name="ratio">The new midpoint radius ratio, from 0 to 1.</param>
    /// <returns>This <see cref="DirectSceneLayerDarknessOverlay"/> instance.</returns>
    public DirectSceneLayerDarknessOverlay SetMidpointRadiusRatio(float ratio)
    {
        MidpointRadiusRatio = ratio;
        return this;
    }

    /// <summary>
    /// Fluent helper to set the midpoint reveal strength.
    /// </summary>
    /// <param name="strength">The new midpoint strength, from 0 to 1.</param>
    /// <returns>This <see cref="DirectSceneLayerDarknessOverlay"/> instance.</returns>
    public DirectSceneLayerDarknessOverlay SetMidpointStrength(float strength)
    {
        MidpointStrength = strength;
        return this;
    }

    /// <inheritdoc />
    protected override void OnDraw(BackbufferBase backbuffer, RectangleF destRectScreen)
    {
        if (destRectScreen.Width <= 0f || destRectScreen.Height <= 0f || WorldBounds.Width <= 0 || WorldBounds.Height <= 0)
            return;

        var canvas = backbuffer.Canvas;
        var destRect = destRectScreen.ToGfxRect();

        // Work in an isolated layer so DstOut reveal holes affect only this overlay,
        // not the already-rendered scene content beneath it.
        canvas.SaveLayer(destRect, null);

        canvas.DrawRect(destRect, _darknessPaint);

        for (int i = 0; i < _revealSources.Count; i++)
        {
            var source = _revealSources[i];
            if (!source.Enabled || source.RadiusWorldPx <= 0.01f || source.Intensity <= 0.001f)
                continue;

            var centerScreen = WorldPointToDrawRect(source.CenterWorldPx, destRectScreen);
            float radiusScreen = WorldRadiusToDrawRadius(source.RadiusWorldPx, destRectScreen);

            if (radiusScreen <= 0.01f)
                continue;

            if (!RevealBounds.TryGet(centerScreen, radiusScreen, destRect, out var revealRect))
                continue;

            // The lit area is in world pixels around the center of the source, and so is its shader.
            bool isLimited = source.UpdateLitArea();

            using var revealShader = !isLimited
                ? BuildRevealShader(centerScreen, radiusScreen, source.Intensity)
                : BuildRevealShader(PointF.Empty, source.RadiusWorldPx, source.Intensity);
            using var revealPaint = new GfxPaint
            {
                IsAntialias = true,
                BlendMode = GfxBlendMode.DstOut,
                Shader = revealShader,
                Style = GfxPaintStyle.Fill
            };

            if (!isLimited)
            {
                canvas.DrawRect(revealRect, revealPaint);
                continue;
            }

            float scale = radiusScreen / source.RadiusWorldPx;
            canvas.Save();
            canvas.Translate(centerScreen.X, centerScreen.Y);
            canvas.Scale(scale, scale);
            source.DrawLitArea(backbuffer, revealPaint, GetRevealFalloff(source.RadiusWorldPx, source.Intensity));
            canvas.Restore();
        }

        canvas.Restore();
    }

    internal void RefreshFromSourceChange()
    {
        ForceRefresh();
    }

    private void OnTrackedLightChanged(DirectRadialLight light)
    {
        foreach (var tracked in _trackedLightReveals.Where(t => ReferenceEquals(t.Light, light)).ToArray())
            SyncTrackedLight(tracked);
    }

    private void OnTrackedLightDisposing(object? sender, IDirectDrawable drawing)
    {
        if (drawing is DirectRadialLight light)
            UntrackLight(light);
    }

    private void OnTrackedLayerLightAdded(DirectRadialLight light)
    {
        if (!ReferenceEquals(light.SceneLayer, SceneLayer))
            return;

        foreach (var trackedLayer in _trackedLightLayers.Where(t => t.LightLayer.Lights.Contains(light)).ToArray())
            TrackLight(light, trackedLayer.RadiusScale, trackedLayer.IntensityScale, trackedLayer.TrackIntensity);
    }

    private void OnTrackedLayerLightRemoving(DirectRadialLight light)
    {
        UntrackLight(light);
    }

    private void SyncTrackedLight(TrackedLightReveal tracked)
    {
        var light = tracked.Light;
        float intensity = tracked.TrackIntensity
            ? light.EffectiveIntensity * tracked.IntensityScale
            : tracked.IntensityScale;

        tracked.Source.SyncFromTrackedLight(
            light.CenterWorldPx,
            light.RadiusWorldPx * tracked.RadiusScale,
            intensity,
            light.Blockers,
            light.SourceSizePx,
            light.LitArea,
            light.SceneLayer!);
    }

    private void UntrackLight(TrackedLightReveal tracked, bool removeRevealSource)
    {
        tracked.Light.Changed -= OnTrackedLightChanged;
        tracked.Light.Disposing -= OnTrackedLightDisposing;
        _trackedLightReveals.Remove(tracked);

        if (removeRevealSource && _revealSources.Remove(tracked.Source))
            tracked.Source.ReleaseLitArea();

        ForceRefresh();
    }

    private void EnsureSameSceneLayer(DirectRadialLight light)
    {
        if (!ReferenceEquals(light.SceneLayer, SceneLayer))
            throw new ArgumentException("SceneLayer-bound darkness can only track lights attached to the same SceneLayer.", nameof(light));
    }

    private PointF WorldPointToDrawRect(PointF worldPx, RectangleF destRectScreen)
    {
        float scaleX = destRectScreen.Width / WorldBounds.Width;
        float scaleY = destRectScreen.Height / WorldBounds.Height;

        return new PointF(
            destRectScreen.Left + (worldPx.X - WorldBounds.Left) * scaleX,
            destRectScreen.Top + (worldPx.Y - WorldBounds.Top) * scaleY);
    }

    private float WorldRadiusToDrawRadius(float radiusWorldPx, RectangleF destRectScreen)
    {
        float scaleX = destRectScreen.Width / WorldBounds.Width;
        float scaleY = destRectScreen.Height / WorldBounds.Height;

        return Math.Max(Math.Abs(radiusWorldPx * scaleX), Math.Abs(radiusWorldPx * scaleY));
    }

    private void RebuildDarknessPaint()
    {
        _darknessPaint.Color = Color.FromArgb(_darknessOpacity, _darknessColor).ToGfxColor();
    }

    private GfxShader BuildRevealShader(PointF centerScreenPx, float radiusScreenPx, float intensity)
    {
        var falloff = GetRevealFalloff(radiusScreenPx, intensity);

        return GfxShader.CreateRadialGradient(
            new GfxPoint(centerScreenPx.X, centerScreenPx.Y),
            radiusScreenPx,
            [
                falloff.Inner,
                falloff.Inner,
                falloff.Middle,
                falloff.Outer
            ],
            [
                0f,
                falloff.Hotspot,
                falloff.Midpoint,
                1f
            ],
            GfxShaderTileMode.Clamp);
    }

    private RadialFalloff GetRevealFalloff(float radius, float intensity)
    {
        byte centerAlpha = (byte)Math.Clamp((int)Math.Round(255f * Math.Clamp(intensity, 0f, 1f)), 0, 255);
        byte midAlpha = (byte)Math.Clamp((int)Math.Round(255f * Math.Clamp(intensity, 0f, 1f) * _midpointStrength), 0, 255);

        return new RadialFalloff(
            new GfxColor(255, 255, 255, centerAlpha),
            new GfxColor(255, 255, 255, midAlpha),
            new GfxColor(255, 255, 255, 0),
            _innerClearRadiusRatio,
            _midpointRadiusRatio,
            radius);
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            ClearRevealSources();
            _darknessPaint.Dispose();
        }

        base.Dispose(disposing);
    }

    private sealed class TrackedLightReveal(
        DirectRadialLight light,
        RevealSource source,
        float radiusScale,
        float intensityScale,
        bool trackIntensity)
    {
        public DirectRadialLight Light { get; } = light;
        public RevealSource Source { get; } = source;
        public float RadiusScale { get; } = radiusScale;
        public float IntensityScale { get; } = intensityScale;
        public bool TrackIntensity { get; } = trackIntensity;
    }

    private sealed class TrackedLightLayerReveal(
        DirectLightLayer lightLayer,
        float radiusScale,
        float intensityScale,
        bool trackIntensity)
    {
        public DirectLightLayer LightLayer { get; } = lightLayer;
        public float RadiusScale { get; } = radiusScale;
        public float IntensityScale { get; } = intensityScale;
        public bool TrackIntensity { get; } = trackIntensity;
    }

    /// <summary>
    /// Represents a single world-space reveal source used by a <see cref="DirectSceneLayerDarknessOverlay"/>.
    /// </summary>
    public sealed class RevealSource : ILitAreaOwner
    {
        private readonly DirectSceneLayerDarknessOverlay _owner;
        private PointF _centerWorldPx;
        private float _radiusWorldPx;
        private float _intensity = 1f;
        private bool _enabled = true;
        private LitArea? _litArea;      // null as long as no blockers were set
        private float? _sourceSizePx;

        internal RevealSource(DirectSceneLayerDarknessOverlay owner, PointF centerWorldPx, float radiusWorldPx, string? nickname)
        {
            _owner = owner;
            _centerWorldPx = centerWorldPx;
            _radiusWorldPx = Math.Max(0f, radiusWorldPx);
            Nickname = nickname;
        }

        /// <summary>
        /// Gets the optional human-readable name for debugging and lookup.
        /// </summary>
        /// <value>The reveal source's nickname, or <see langword="null"/> if not set.</value>
        public string? Nickname { get; }

        /// <summary>
        /// Gets or sets whether this reveal source is currently active.
        /// </summary>
        /// <value><see langword="true"/> when the source carves darkness; the default is <see langword="true"/>.</value>
        public bool Enabled
        {
            get => _enabled;
            set
            {
                if (_enabled == value)
                    return;

                _enabled = value;
                _owner.RefreshFromSourceChange();
            }
        }

        /// <summary>
        /// Gets or sets the reveal center in world-space pixels.
        /// </summary>
        /// <value>The center of the reveal in world pixels.</value>
        public PointF CenterWorldPx
        {
            get => _centerWorldPx;
            set
            {
                if (_centerWorldPx == value)
                    return;

                _centerWorldPx = value;
                _owner.RefreshFromSourceChange();
            }
        }

        /// <summary>
        /// Gets or sets the reveal radius in world-space pixels.
        /// </summary>
        /// <value>The reveal radius in world pixels; negative values are clamped to 0.</value>
        public float RadiusWorldPx
        {
            get => _radiusWorldPx;
            set
            {
                float clamped = Math.Max(0f, value);
                if (Math.Abs(_radiusWorldPx - clamped) < 0.0001f)
                    return;

                _radiusWorldPx = clamped;
                _owner.RefreshFromSourceChange();
            }
        }

        /// <summary>
        /// Gets or sets the reveal intensity from 0 to 1.
        /// </summary>
        /// <value>The reveal intensity, clamped to the range 0 to 1.</value>
        public float Intensity
        {
            get => _intensity;
            set
            {
                float clamped = Math.Clamp(value, 0f, 1f);
                if (Math.Abs(_intensity - clamped) < 0.0001f)
                    return;

                _intensity = clamped;
                _owner.RefreshFromSourceChange();
            }
        }

        /// <summary>
        /// Gets or sets what blocks the view from this reveal source.
        /// </summary>
        /// <value>
        /// The blockers, or <see langword="null"/>, the default, when the source clears darkness behind walls too.
        /// </value>
        /// <remarks>
        /// Set it for a source that belongs to no light, such as what a player sees. A source that tracks a light
        /// follows <see cref="DirectRadialLight.Blockers"/> of that light.
        /// </remarks>
        /// <exception cref="ArgumentException">
        /// The layer of the blockers has another <see cref="Scenes.SceneLayer.Parallax"/> than the layer of the overlay.
        /// </exception>
        public DirectLightBlockers? Blockers
        {
            get => _litArea?.Blockers;
            set
            {
                var layer = _owner.SceneLayer!;
                LitArea.EnsureUsable(value, layer);

                if (SetBlockers(value, layer))
                    _owner.RefreshFromSourceChange();
            }
        }

        /// <summary>
        /// Gets or sets the size of the source itself, which makes the edges of the cleared area soft behind blockers.
        /// </summary>
        /// <value>
        /// The radius in world pixels, 0 for sharp edges, or <see langword="null"/>, the default, for the value of its
        /// blockers (<see cref="DirectLightBlockers.SourceSizePx"/>).
        /// </value>
        /// <remarks>
        /// A source that tracks a light follows <see cref="DirectRadialLight.SourceSizePx"/> of that light.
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

                if (Blockers is not null)
                    _owner.RefreshFromSourceChange();
            }
        }

        /// <summary>
        /// Moves the reveal source to a new world-space position.
        /// </summary>
        /// <param name="centerWorldPx">The new reveal center in world pixels.</param>
        public void MoveTo(PointF centerWorldPx)
        {
            CenterWorldPx = centerWorldPx;
        }

        /// <summary>
        /// Sets the reveal radius in world-space pixels.
        /// </summary>
        /// <param name="radiusWorldPx">The new reveal radius in world pixels.</param>
        public void SetRadius(float radiusWorldPx)
        {
            RadiusWorldPx = radiusWorldPx;
        }

        void ILitAreaOwner.OnLitAreaChanged() => _owner.RefreshFromSourceChange();

        internal bool UpdateLitArea() => _litArea?.Update() == true;

        internal void DrawLitArea(BackbufferBase backbuffer, GfxPaint paint, in RadialFalloff falloff)
            => _litArea!.Draw(backbuffer, paint, falloff);

        internal void ReleaseLitArea()
        {
            _litArea?.Dispose();
            _litArea = null;
        }

        private bool SetBlockers(DirectLightBlockers? blockers, SceneLayer lightLayer)
        {
            if (blockers is null && _litArea is null)
                return false;

            _litArea ??= new LitArea(this);
            return _litArea.SetBlockers(blockers, lightLayer);
        }

        internal void SyncFromTrackedLight(
            PointF centerWorldPx,
            float radiusWorldPx,
            float intensity,
            DirectLightBlockers? blockers,
            float? sourceSizePx,
            LitArea? litArea,
            SceneLayer lightLayer)
        {
            bool changed = SetBlockers(blockers, lightLayer) |
                (_sourceSizePx != sourceSizePx ||
                _centerWorldPx != centerWorldPx ||
                Math.Abs(_radiusWorldPx - radiusWorldPx) >= 0.0001f ||
                Math.Abs(_intensity - intensity) >= 0.0001f);

            _litArea?.Follow(litArea);

            if (!changed)
                return;

            _centerWorldPx = centerWorldPx;
            _radiusWorldPx = Math.Max(0f, radiusWorldPx);
            _intensity = Math.Clamp(intensity, 0f, 1f);
            _sourceSizePx = sourceSizePx;
            _owner.RefreshFromSourceChange();
        }
    }
}
