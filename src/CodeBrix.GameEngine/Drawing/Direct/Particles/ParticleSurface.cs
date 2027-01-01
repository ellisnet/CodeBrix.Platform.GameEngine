using System.Buffers;
using System.Drawing;
using System.Runtime.CompilerServices;
using CodeBrix.GameEngine.Rendering;
using CodeBrix.GameEngine.Rendering.Backbuffers;
using CodeBrix.GameEngine.Rendering.Views;
using CodeBrix.GameEngine.Scenes;
using CodeBrix.GameEngine.Timers;
using CodeBrix.GraphicsCore.Skia;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.GameEngine.Drawing.Direct.Particles; //was previously: Gondwana.Drawing.Direct.Particles;
/// <summary>
/// A flexible particle system for effects like smoke, sparks, fire, or snow,
/// implemented as a <see cref="DirectDrawingBase"/>.
/// </summary>
///
/// <remarks>
/// <para>
/// The particle system maintains a pool of particles that are updated and rendered
/// each frame. Particles have a position, velocity, life span, size, and color.
/// The system uses Skia to draw either simple circles or textured sprites.
/// </para>
/// <para>
/// Emission is controlled through one or more <see cref="ParticleEmitter"/> instances.
/// Each emitter defines its own position, rate, life range, velocity ranges,
/// size range, and base color. This allows you to layer effects (e.g., smoke plus sparks)
/// within a single particle system.
/// </para>
/// <para>
/// Internally, the particle pool is compacted each update to avoid GC churn.
/// Rendering uses Skia's <see cref="GfxBlendMode.Plus"/> for additive blending,
/// making it suitable for "glowy" effects such as fire, sparks, and magical auras.
/// </para>
/// </remarks>
///
/// <example>
/// The following demonstrates how to create a particle system with two emitters:
///
/// <code>
/// // Create a particle system covering the whole viewport
/// var particles = new DirectParticles(renderHost,
///     new Rectangle(0, 0, viewportW, viewportH));
///
/// // Create a sparks emitter
/// var sparks = new ParticleEmitter
/// {
///     Position = new PointF(400, 550),
///     EmitRate = 400,
///     LifeRange = (0.5f, 1.0f),
///     VelocityRangeX = (-150f, 150f),
///     VelocityRangeY = (-300f, -200f),
///     SizeRange = (2f, 4f),
///     Color = GfxColors.OrangeRed
/// };
///
/// // Create a smoke emitter
/// var smoke = new ParticleEmitter
/// {
///     Position = new PointF(400, 540),
///     EmitRate = 120,
///     LifeRange = (2.5f, 4.0f),
///     VelocityRangeX = (-40f, 40f),
///     VelocityRangeY = (-120f, -60f),
///     SizeRange = (8f, 16f),
///     Color = new GfxColor(80, 80, 80, 200)
/// };
///
/// // Register emitters
/// particles.Emitters.Add(sparks);
/// particles.Emitters.Add(smoke);
///
/// </code>
/// </example>
public sealed partial class ParticleSurface : DirectDrawingMovableBase
{
    private readonly Particle[] _particles;
    private readonly System.Random _rng = new();
    private readonly GfxPaint _paint = new() { IsAntialias = true };
    private int _alive;

    // Everything the particles cover after the last update, in the coordinates of the bounds.
    private RectangleF _particleBounds;
    private long _particlesLastTick = 0;

    // If you want textured particles, supply a tilesheet frame and draw bitmap quads instead of circles.
    private readonly GfxBitmap? _particleSprite;

    /// <summary>
    /// Collection of particle emitters this system updates and renders.
    /// Add multiple emitters (e.g., sparks + smoke) to layer effects.
    /// </summary>
    public readonly List<ParticleEmitter> Emitters = new();

    /// <summary>
    /// Gets the current number of active (alive) particles being simulated.
    /// </summary>
    public int ActiveParticleCount => _alive;

    /// <summary>
    /// Global multiplier applied to all emitter <c>EmitRate</c> values
    /// in this particle system. Acts like a master volume knob for
    /// particle density.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A value of <c>1.0</c> leaves emit rates unchanged.  
    /// Values greater than 1 increase overall particle output,
    /// while values between 0 and 1 reduce it.  
    /// </para>
    /// <para>
    /// Setting this to <c>0</c> effectively pauses emission without
    /// disabling or removing individual emitters.
    /// </para>
    /// </remarks>
    /// <example>
    /// The following demonstrates how to smoothly fade out an effect
    /// by reducing <see cref="GlobalEmitScale"/> over time:
    ///
    /// <code>
    /// // Particle system created and auto-registered by base class
    /// var particles = new DirectParticles(renderHost, viewportBounds);
    ///
    /// // Start at full intensity
    /// particles.GlobalEmitScale = 1.0f;
    ///
    /// // Later, during update (e.g., shutting down effect):
    /// particles.GlobalEmitScale = MathF.Max(0f,
    ///     particles.GlobalEmitScale - 0.5f * deltaTime); // fade out in ~2s
    /// </code>
    /// </example>
    public float GlobalEmitScale { get; set; } = 1f;

    /// <summary>
    /// Global tint color multiplied against every particle's own color
    /// during rendering.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Useful for quickly recoloring or fading an entire particle system
    /// without touching individual emitters.  
    /// </para>
    /// <para>
    /// Defaults to <see cref="GfxColors.White"/>, which leaves particles
    /// unchanged. Setting alpha here provides an additional global fade,
    /// stacked with per-particle fading.
    /// </para>
    /// </remarks>
    /// <example>
    /// The following demonstrates how to apply a global tint:
    ///
    /// <code>
    /// var particles = new DirectParticles(renderHost, viewportBounds);
    ///
    /// // Render all particles with a blue tint
    /// particles.GlobalColorTint = new GfxColor(128, 160, 255, 255);
    ///
    /// // Fade entire system to transparent over time
    /// particles.GlobalColorTint = particles.GlobalColorTint.WithAlpha(
    ///     (byte)MathF.Max(0, particles.GlobalColorTint.Alpha - 200 * deltaTime));
    /// </code>
    /// </example>
    public GfxColor GlobalColorTint { get; set; } = GfxColors.White;

    /// <summary>
    /// Gets or sets the generator the particles are made with, or <see langword="null"/>, the default, for random
    /// numbers that are never the same. With a generator the same seed and the same steps give the same particles.
    /// </summary>
    /// <remarks>
    /// The steps are the same only if the game makes them: see <see cref="UpdatesItself"/>. Use this generator in
    /// <see cref="ParticleEmitter.OnSpawn"/> too.
    /// </remarks>
    public SeededRandom? Random { get; set; }

    /// <summary>
    /// Gets or sets whether the engine moves the particles on with every frame. The default is
    /// <see langword="true"/>. Set it to <see langword="false"/> to move them on with <see cref="Advance"/>, for
    /// example in the fixed steps of the game, because the time between two frames is never the same twice.
    /// </summary>
    public bool UpdatesItself { get; set; } = true;

    /// <summary>
    /// Gets the live particles. The span is valid until the particles are moved on.
    /// </summary>
    public ReadOnlySpan<Particle> Particles => _particles.AsSpan(0, _alive);

    /// <summary>
    /// Gets or sets the horizontal component of gravity, measured in pixels per second squared.
    /// Default is 0 (no horizontal gravity).
    /// </summary>
    public float GravityX { get; set; } = 0f;   // px/s^2

    /// <summary>
    /// Gets or sets the gravitational acceleration along the Y-axis, measured in pixels per second squared.
    /// Default is 400 (downward).
    /// </summary>
    public float GravityY { get; set; } = 400f; // px/s^2

    /// <summary>
    /// Gets or sets the horizontal culling margin, in pixels, beyond the bounds of the viewport to keep elements
    /// active.
    /// </summary>
    public float CullingMarginX { get; set; } = 32f;

    /// <summary>
    /// Gets or sets the vertical culling margin, in pixels, beyond the bounds of the viewport to keep elements active.
    /// </summary>
    public float CullingMarginY { get; set; } = 32f;

    private ParticleSurface(RenderSurfaceHostBase renderSurfaceHost,
                           DirectDrawingMode mode,
                           SceneLayer? sceneLayer,
                           View? view,
                           Rectangle? screenBounds,
                           Rectangle? worldBounds,
                           string? nickname = null,
                           int maxParticles = 2000,
                           GfxBitmap? particleSprite = null)
        : base(renderSurfaceHost, mode, sceneLayer, view, screenBounds, worldBounds, nickname)
    {
        _particles = ArrayPool<Particle>.Shared.Rent(maxParticles);
        _particleSprite = particleSprite;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ParticleSurface"/> class for scene layer rendering
    /// with world-space coordinate bounds.
    /// </summary>
    /// <param name="renderSurfaceHost">The render surface host managing this particle system.</param>
    /// <param name="sceneLayer">The scene layer to render particles on.</param>
    /// <param name="worldBounds">The world-space bounds for the particle system, or <c>null</c> for unbounded.</param>
    /// <param name="nickname">An optional friendly name for debugging and identification.</param>
    /// <param name="maxParticles">The maximum number of particles this system can manage simultaneously. Default is 2000.</param>
    /// <param name="particleSprite">An optional bitmap texture to use for particles instead of circles.</param>
    public ParticleSurface(RenderSurfaceHostBase renderSurfaceHost,
                           SceneLayer sceneLayer,
                           Rectangle? worldBounds,
                           string? nickname = null,
                           int maxParticles = 2000,
                           GfxBitmap? particleSprite = null)
        : this(renderSurfaceHost,
               DirectDrawingMode.SceneLayer,
               sceneLayer,
               null,
               null,
               worldBounds,
               nickname,
               maxParticles,
               particleSprite) { }

    /// <summary>
    /// Initializes a new instance of the <see cref="ParticleSurface"/> class for view-based rendering
    /// with screen-space coordinate bounds.
    /// </summary>
    /// <param name="renderSurfaceHost">The render surface host managing this particle system.</param>
    /// <param name="view">The view to render particles on.</param>
    /// <param name="screenBounds">The screen-space bounds for the particle system, or <c>null</c> for unbounded.</param>
    /// <param name="nickname">An optional friendly name for debugging and identification.</param>
    /// <param name="maxParticles">The maximum number of particles this system can manage simultaneously. Default is 2000.</param>
    /// <param name="particleSprite">An optional bitmap texture to use for particles instead of circles.</param>
    public ParticleSurface (RenderSurfaceHostBase renderSurfaceHost,
                            View view,
                            Rectangle? screenBounds,
                            string? nickname = null,
                            int maxParticles = 2000,
                            GfxBitmap? particleSprite = null)
        : this(renderSurfaceHost,
              DirectDrawingMode.View,
              null,
              view,
              screenBounds,
              null,
              nickname,
              maxParticles,
              particleSprite) { }

    /// <summary>
    /// Immediately spawns a fixed number of particles from the given emitter.
    /// Useful for explosions, impacts, or click/tap feedback.
    /// </summary>
    /// <param name="emitter">Configured emitter providing ranges and color.</param>
    /// <param name="count">Number of particles to spawn instantly.</param>
    /// <example>
    /// <code>
    /// // Explosion at point P
    /// var boom = new ParticleEmitter {
    ///     Position = P, EmitRate = 0,
    ///     LifeRange = (0.3f, 0.7f),
    ///     VelocityRangeX = (-600f, 600f),
    ///     VelocityRangeY = (-600f, 600f),
    ///     SizeRange = (3f, 6f), Color = GfxColors.OrangeRed
    /// };
    /// particles.Burst(boom, 150);
    /// </code>
    /// </example>
    public void Burst(ParticleEmitter emitter, int count) => EmitFrom(emitter, count);

    /// <summary>
    /// Removes every live particle. The emitters stay.
    /// </summary>
    public void Clear()
    {
        _alive = 0;
        _particleBounds = RectangleF.Empty;
        ForceRefresh();
    }

    /// <summary>
    /// Begins again from a seed: removes the live particles, forgets the part of a particle each emitter has left
    /// over, and starts <see cref="Random"/> with the seed.
    /// </summary>
    /// <param name="seed">The seed.</param>
    public void Restart(ulong seed)
    {
        Clear();

        foreach (var emitter in Emitters)
            emitter._accumulator = 0f;

        Random = new SeededRandom(seed);
    }

    /// <summary>
    /// Releases the particle array back to the pool and disposes managed resources.
    /// </summary>
    /// <param name="disposing">True if disposing managed resources; false if called from finalizer.</param>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            ArrayPool<Particle>.Shared.Return(_particles, clearArray: true);
            _paint.Dispose();
            _alive = 0;
            _particlesLastTick = 0;
        }
        base.Dispose(disposing);
    }

    /// <inheritdoc />
    internal override void ShiftTimeBaselineForResume(long pausedTicks, long resumeTick)
    {
        if (_particlesLastTick > 0)
            _particlesLastTick = HighResTimer.ShiftBaselineForResume(_particlesLastTick, pausedTicks, resumeTick);
        base.ShiftTimeBaselineForResume(pausedTicks, resumeTick);
    }

    /// <summary>
    /// Tick-driven update override. Computes delta internally and advances simulation.
    /// </summary>
    /// <param name="tick">Current tick from <see cref="HighResTimer"/>.</param>
    public override void Update(long tick)
    {
        if (tick <= _lastTick)
            return;

        // Compute dt from ticks (seconds)
        float dt = 0f;

        // no previous tick assume first frame, so skip dt-based updates
        if (_particlesLastTick > 0)
            dt = HighResTimer.GetDuration(_particlesLastTick, tick);

        _particlesLastTick = tick;

        if (UpdatesItself)
            Simulate(dt);

        base.Update(tick);
    }

    /// <summary>
    /// Moves the particles on by a length of time: moves the emitters, makes new particles, and moves and removes
    /// the live ones. The engine calls it with every frame while <see cref="UpdatesItself"/> is
    /// <see langword="true"/>.
    /// </summary>
    /// <param name="seconds">The time in seconds. Zero or more.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when <paramref name="seconds"/> is negative or not finite.
    /// </exception>
    public void Advance(float seconds)
    {
        if (!float.IsFinite(seconds) || seconds < 0f)
            throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "The time must be finite and not negative.");

        Simulate(seconds);
    }

    private void Simulate(float dt)
    {
        // (A) per-emitter motion
        for (int i = 0; i < Emitters.Count; i++)
            Emitters[i].OnUpdate?.Invoke(Emitters[i], dt);

        // (B) emission
        for (int i = 0; i < Emitters.Count; i++)
        {
            var em = Emitters[i];
            float rate = MathF.Max(0f, em.EmitRate * GlobalEmitScale);
            em._accumulator += rate * dt;

            int toEmit = (int)em._accumulator;
            if (toEmit > 0) { em._accumulator -= toEmit; EmitFrom(em, toEmit); }
        }

        // (C) integrate & compact
        int write = 0;
        for (int i = 0; i < _alive; i++)
        {
            ref var p = ref _particles[i];

            // integrate acceleration (including gravity)
            p.VX += p.AX * dt;
            p.VY += p.AY * dt;

            // clamp max velocity
            if (p.MaxVelocity > 0f)
            {
                // thank you, Pythagoras
                float vx = p.VX, vy = p.VY;
                float velocity2 = (vx * vx) + (vy * vy);
                float max2 = p.MaxVelocity * p.MaxVelocity;

                if (velocity2 > max2)
                {
                    float inv = p.MaxVelocity / MathF.Sqrt(velocity2);
                    p.VX = vx * inv;
                    p.VY = vy * inv;
                }
            }

            // integrate velocity
            p.X += p.VX * dt;
            p.Y += p.VY * dt;

            // to every season...
            p.Rotation += p.AngularVel * dt;
            p.Life -= dt;

            // cull if out of bounds (with margin)
            Rectangle cullBounds = (Mode == DirectDrawingMode.SceneLayer)
                ? WorldBounds
                : ScreenBounds;

            bool isInView = p.X >= cullBounds.Left - CullingMarginX
                         && p.X <= cullBounds.Right + CullingMarginX
                         && p.Y >= cullBounds.Top - CullingMarginY
                         && p.Y <= cullBounds.Bottom + CullingMarginY;

            if (p.Life > 0 && isInView)
                _particles[write++] = p;
        }
        _alive = write;
        _particleBounds = MeasureParticles();

        ForceRefresh();
    }

    /// <summary>
    /// Renders all live particles to the current backbuffer.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Draws each particle as either a Skia circle or a textured quad (if a sprite
    /// is provided). Alpha fades with age. Uses additive blending
    /// (<see cref="CodeBrix.GraphicsCore.Skia.GfxBlendMode.Plus"/>) by default for bright/glowy effects.
    /// </para>
    /// <para>
    /// Do not call this directly. Once the system is registered with
    /// <see cref="DirectDrawingManager"/>, the manager invokes <c>Render()</c>
    /// during the host's render pass.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// // One-time setup
    /// directDrawingManager.AddOrReplace(particles);
    ///
    /// // In your render step (host-driven):
    /// renderSurfaceHost.Render();   // manager calls Render() on each drawable
    ///
    /// // If you must force an extra redraw (e.g., after a burst):
    /// particles.Invalidate();       // mark dirty so the manager re-renders
    /// </code>
    /// </example>
    protected override void OnDraw(BackbufferBase backbuffer, RectangleF destRectScreen)
    {
        var canvas = backbuffer.Canvas;

        // Source bounds in the particle coordinate space
        Rectangle srcBounds = (Mode == DirectDrawingMode.SceneLayer)
            ? WorldBounds
            : ScreenBounds;

        // Guard against divide-by-zero (shouldn't happen, but cheap insurance)
        float sx = (srcBounds.Width > 0) ? (destRectScreen.Width / srcBounds.Width) : 1f;
        float sy = (srcBounds.Height > 0) ? (destRectScreen.Height / srcBounds.Height) : 1f;

        // Usually uniform; if not, pick one (or average) for size scaling
        float sSize = (sx + sy) * 0.5f;

        for (int i = 0; i < _alive; i++)
            DrawParticle(canvas, in _particles[i], srcBounds, destRectScreen, sx, sy, sSize);
    }

    private void DrawParticle(GfxCanvas canvas, in Particle p, Rectangle srcBounds, RectangleF destRectScreen,
                              float sx, float sy, float sSize)
    {
        // blend mode
        _paint.BlendMode = p.BlendMode;

        // life-based fade
        float t = 1f - (p.Life / p.MaxLife);
        byte a = (byte)(255 * (1f - t));

        // choose tint: emitter override if set, otherwise current global
        var tint = p.Tint ?? GlobalColorTint;

        // apply global tint
        _paint.Color = ApplyTint(p.Color, a, tint);

        // Map particle position from srcBounds space -> destRectScreen space
        float x = destRectScreen.Left + (p.X - srcBounds.Left) * sx;
        float y = destRectScreen.Top + (p.Y - srcBounds.Top) * sy;

        if (p.ParticleSprite is null)
        {
            float size = (p.Size * sSize) * (1f + 0.5f * t);
            canvas.DrawCircle(x, y, size, _paint);
        }
        else
        {
            float s = p.Size * sSize;
            var dst = new GfxRect(x - s * 0.5f, y - s * 0.5f,
                                 x + s * 0.5f, y + s * 0.5f);

            canvas.Save();
            canvas.RotateDegrees(p.Rotation, x, y);
            canvas.DrawBitmap(p.ParticleSprite, dst, GfxSamplingOptions.Default, _paint);
            canvas.Restore();
        }
    }

    // The largest extent of a particle, whatever its shape, age and rotation: a circle grows to one and a
    // half times its size.
    private RectangleF MeasureParticles()
    {
        if (_alive == 0)
            return RectangleF.Empty;

        float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;

        for (int i = 0; i < _alive; i++)
        {
            ref readonly var p = ref _particles[i];
            float extent = p.Size * 1.5f;

            left = MathF.Min(left, p.X - extent);
            top = MathF.Min(top, p.Y - extent);
            right = MathF.Max(right, p.X + extent);
            bottom = MathF.Max(bottom, p.Y + extent);
        }

        return RectangleF.FromLTRB(left, top, right, bottom);
    }

    //CodeBrix (not from Gondwana)
    /// <inheritdoc />
    internal override bool PaintsOutsideBounds =>
        !_particleBounds.IsEmpty
        && !((RectangleF)(Mode == DirectDrawingMode.SceneLayer ? WorldBounds : ScreenBounds)).Contains(_particleBounds);

    //CodeBrix (not from Gondwana)
    /// <summary>
    /// Adds the particles that have left the rectangle and are not culled yet.
    /// </summary>
    /// <param name="destRectScreen">The destination rectangle, in screen pixels.</param>
    /// <returns>The rectangle with all particles.</returns>
    internal override RectangleF GetPaintedBounds(RectangleF destRectScreen)
    {
        Rectangle bounds = Mode == DirectDrawingMode.SceneLayer ? WorldBounds : ScreenBounds;

        if (bounds.Width <= 0 || bounds.Height <= 0)
            return destRectScreen;

        float scaleX = destRectScreen.Width / bounds.Width;
        float scaleY = destRectScreen.Height / bounds.Height;

        return RectangleF.Union(
            destRectScreen,
            RectangleF.FromLTRB(
                destRectScreen.Left + ((_particleBounds.Left - bounds.Left) * scaleX) - 1f,
                destRectScreen.Top + ((_particleBounds.Top - bounds.Top) * scaleY) - 1f,
                destRectScreen.Left + ((_particleBounds.Right - bounds.Left) * scaleX) + 1f,
                destRectScreen.Top + ((_particleBounds.Bottom - bounds.Top) * scaleY) + 1f));
    }

    private void EmitFrom(ParticleEmitter em, int count)
    {
        for (int i = 0; i < count && _alive < _particles.Length; i++)
        {
            ref var p = ref _particles[_alive++];

            // Position
            if (em.JitterX == 0f && em.JitterY == 0f)
            {
                p.X = em.Position.X;
                p.Y = em.Position.Y;
            }
            else
            {
                (float dx, float dy) = SampleSpawnOffset(em);
                p.X = em.Position.X + dx;
                p.Y = em.Position.Y + dy;
            }

            // Velocity
            p.VX = NextRange(em.VelocityRangeX.Min, em.VelocityRangeX.Max);
            p.VY = NextRange(em.VelocityRangeY.Min, em.VelocityRangeY.Max);

            // Acceleration (emitter override or surface default)
            p.AX = em.GravityX ?? this.GravityX;
            p.AY = em.GravityY ?? this.GravityY;

            // Life/Size
            p.MaxLife = p.Life = NextRange(em.LifeRange.Min, em.LifeRange.Max);
            p.Size = NextRange(em.SizeRange.Min, em.SizeRange.Max);

            // Color & spin
            p.Color = em.Color;
            p.Rotation = NextRange(0f, 360f);
            p.AngularVel = NextRange(-180f, 180f);

            // choose sprite once; no emitter lookups in hot loop
            p.ParticleSprite = em.ParticleSprite ?? this._particleSprite;

            // tint override
            p.Tint = em.Tint;                          // null means "use global at render"

            // max speed clamp
            p.MaxVelocity = em.MaxVelocity ?? 0f;      // 0 = no clamp

            // blend mode
            p.BlendMode = em.BlendMode;

            // User hook for last-mile per-particle tweaks
            em.OnSpawn?.Invoke(ref p);
        }
    }

    private double NextDouble() => Random is { } random ? random.NextDouble() : _rng.NextDouble();

    private float NextRange(float min, float max) => (float)(NextDouble() * (max - min) + min);

    private (float dx, float dy) SampleSpawnOffset(ParticleEmitter em)
    {
        float jx = MathF.Abs(em.JitterX);
        float jy = MathF.Abs(em.JitterY);

        // Handle "line" cases cleanly (one axis zero)
        if (jx == 0f)
            return (0f, NextRange(-jy, jy));

        if (jy == 0f)
            return (NextRange(-jx, jx), 0f);

        switch (em.SpawnDistribution)
        {
            default:
            case ParticleSpawnDistribution.Rectangle:
                return (NextRange(-jx, jx), NextRange(-jy, jy));

            case ParticleSpawnDistribution.Ellipse:
                {
                    // Uniform over area of ellipse
                    float a = NextRange(0f, MathF.Tau);
                    float r = MathF.Sqrt(NextRange(0f, 1f)); // sqrt => uniform area
                    return (MathF.Cos(a) * r * jx, MathF.Sin(a) * r * jy);
                }

            case ParticleSpawnDistribution.Ring:
                {
                    // Uniform over area of annulus (ellipse-scaled)
                    float inner = Math.Clamp(em.RingInnerRadius01, 0f, 1f);
                    float a = NextRange(0f, MathF.Tau);

                    // area-uniform annulus: r = sqrt(inner^2 + u*(1-inner^2))
                    float u = NextRange(0f, 1f);
                    float r = MathF.Sqrt(inner * inner + u * (1f - inner * inner));

                    return (MathF.Cos(a) * r * jx, MathF.Sin(a) * r * jy);
                }

            case ParticleSpawnDistribution.Gaussian:
                {
                    // Center-weighted, then clamped to ellipse boundary
                    float sd = Math.Clamp(em.GaussianStdDev01, 1e-4f, 10f);

                    float dx = NextGaussian() * (jx * sd);
                    float dy = NextGaussian() * (jy * sd);

                    // Clamp to ellipse: (dx/jx)^2 + (dy/jy)^2 <= 1
                    float nx = dx / jx;
                    float ny = dy / jy;
                    float q = nx * nx + ny * ny;

                    if (q > 1f)
                    {
                        float s = 1f / MathF.Sqrt(q);
                        dx *= s;
                        dy *= s;
                    }

                    return (dx, dy);
                }
        }
    }

    private float NextGaussian()
    {
        // Box–Muller transform (standard normal)
        // Guard u1 from 0 to avoid log(0)
        double u1 = 1.0 - NextDouble();
        double u2 = 1.0 - NextDouble();
        double mag = Math.Sqrt(-2.0 * Math.Log(u1));
        double z0 = mag * Math.Cos(Math.Tau * u2);
        return (float)z0;
    }

    // Fast, branch-free tint (multiplies RGB by tint).
    // Alpha combines the particle's base alpha, life fade, and tint alpha.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private GfxColor ApplyTint(GfxColor c, byte lifeAlpha, GfxColor tint)
    {
        int r = (c.Red * tint.Red) / 255;
        int g = (c.Green * tint.Green) / 255;
        int b = (c.Blue * tint.Blue) / 255;
        int a = (c.Alpha * lifeAlpha * tint.Alpha) / (255 * 255);

        return new GfxColor((byte)r, (byte)g, (byte)b, (byte)a);
    }
}
