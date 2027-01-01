using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Threading;
using CodeBrix.GameEngine.Drawing.Direct.Particles;
using CodeBrix.GameEngine.Rendering;
using CodeBrix.GameEngine.Rendering.Backbuffers;
using CodeBrix.GameEngine.Timers;
using SilverAssertions;
using CodeBrix.GraphicsCore.Skia;
using Xunit;

namespace CodeBrix.GameEngine.Tests;

/// <summary>
/// Covers the particle tint defect fixed upstream after the vendored baseline: the tint maths
/// assumed every particle's base colour was fully opaque, so a particle created with a translucent
/// colour rendered opaque.
/// </summary>
public class ParticleSurfaceTests : IDisposable
{
    private readonly FakeRenderSurfaceAdapter _adapter = new();
    private readonly RenderSurfaceHost<BitmapBackbuffer> _host;
    private readonly ParticleSurface _surface;

    /// <summary>Builds the minimal host a view-mode particle surface needs.</summary>
    public ParticleSurfaceTests()
    {
        _host = new RenderSurfaceHost<BitmapBackbuffer>(_adapter);
        _host.ViewManager.ConfigureSingleFullView();
        _surface = new ParticleSurface(_host, _host.ViewManager.Views[0], new Rectangle(0, 0, 64, 64));
    }

    /// <summary>Disposes the particle surface and its host so nothing survives into a later test.</summary>
    public void Dispose()
    {
        _surface.Dispose();
        _host.Dispose();
        _adapter.Dispose();
        GC.SuppressFinalize(this);
    }

    private GfxColor ApplyTint(GfxColor color, byte lifeAlpha, GfxColor tint)
    {
        var method = typeof(ParticleSurface).GetMethod(
            "ApplyTint",
            BindingFlags.Instance | BindingFlags.NonPublic)!;

        return (GfxColor)method.Invoke(_surface, new object[] { color, lifeAlpha, tint })!;
    }

    [Fact]
    public void ApplyTint_carries_the_particle_base_alpha_into_the_result()
    {
        //Arrange - a half-transparent particle colour, no life fade, an opaque white tint.
        var particleColor = new GfxColor(200, 100, 50, 128);
        var tint = new GfxColor(255, 255, 255, 255);

        //Act
        var result = ApplyTint(particleColor, lifeAlpha: 255, tint);

        //Assert - the base alpha used to be ignored, producing 255 here.
        result.Alpha.Should().Be(128);
        result.Red.Should().Be(200);
        result.Green.Should().Be(100);
        result.Blue.Should().Be(50);
    }

    [Fact]
    public void ApplyTint_keeps_an_opaque_particle_opaque()
    {
        //Arrange
        var particleColor = new GfxColor(10, 20, 30, 255);
        var tint = new GfxColor(255, 255, 255, 255);

        //Act
        var result = ApplyTint(particleColor, lifeAlpha: 255, tint);

        //Assert
        result.Alpha.Should().Be(255);
    }

    [Fact]
    public void ApplyTint_multiplies_the_base_alpha_by_the_life_fade_and_the_tint_alpha()
    {
        //Arrange - 128 base * 128 life * 128 tint, all over 255*255.
        var particleColor = new GfxColor(255, 255, 255, 128);
        var tint = new GfxColor(255, 255, 255, 128);

        //Act
        var result = ApplyTint(particleColor, lifeAlpha: 128, tint);

        //Assert
        result.Alpha.Should().Be((byte)((128 * 128 * 128) / (255 * 255)));
    }

    [Fact]
    public void both_tiers_paint_the_live_particles()
    {
        //Arrange - one still, long-lived particle in the top-left quarter
        _surface.Burst(StillEmitter(16, 16), 1);
        using var gpu = new GpuBackbuffer(64, 64);
        using var cpu = new BitmapBackbuffer(64, 64);

        //Act - painting runs on the engine thread on both tiers, so a burst shows without another update
        var gpuFirstFrame = AlphaAt(gpu, 16, 16);
        var cpuFirstFrame = AlphaAt(cpu, 16, 16);
        _surface.Burst(StillEmitter(48, 48), 1);
        var gpuNewBurst = AlphaAt(gpu, 48, 48);
        var cpuNewBurst = AlphaAt(cpu, 48, 48);

        //Assert
        gpuFirstFrame.Should().BeGreaterThan(0);
        cpuFirstFrame.Should().Be(gpuFirstFrame);
        gpuNewBurst.Should().BeGreaterThan(0);
        cpuNewBurst.Should().Be(gpuNewBurst);
    }

    private List<Particle> Play(ulong seed, int steps)
    {
        _surface.UpdatesItself = false;
        _surface.Emitters.Clear();
        _surface.Emitters.Add(new ParticleEmitter
        {
            Position = new PointF(32, 32),
            EmitRate = 90f,
            JitterX = 5f,
            JitterY = 5f,
            SpawnDistribution = ParticleSpawnDistribution.Gaussian,
            OnSpawn = (ref Particle p) => p.Size += _surface.Random!.NextSingle()
        });
        _surface.Restart(seed);

        for (int i = 0; i < steps; i++)
            _surface.Advance(1f / 60f);

        return [.. _surface.Particles];
    }

    [Fact]
    public void the_same_seed_and_steps_give_the_same_particles()
    {
        //Arrange
        var first = Play(seed: 7, steps: 20);

        //Act
        var again = Play(seed: 7, steps: 20);
        var other = Play(seed: 8, steps: 20);

        //Assert
        first.Count.Should().BeGreaterThan(5);
        again.Should().Equal(first);
        other.Should().NotEqual(first);
    }

    [Fact]
    public void a_surface_that_does_not_update_itself_waits_for_the_game()
    {
        //Arrange
        _surface.UpdatesItself = false;
        _surface.Burst(StillEmitter(16, 16), 1);
        float life = _surface.Particles[0].Life;
        long tick = HighResTimer.GetCurrentTick() + HighResTimer.TicksPerSecond;

        //Act
        _surface.Update(tick);
        _surface.Update(tick + HighResTimer.TicksPerSecond);
        float afterTheEngine = _surface.Particles[0].Life;
        _surface.Advance(0.5f);

        //Assert
        afterTheEngine.Should().Be(life);
        _surface.Particles[0].Life.Should().Be(life - 0.5f);
    }

    private static ParticleEmitter StillEmitter(float x, float y) => new()
    {
        Position = new PointF(x, y),
        LifeRange = (100f, 100f),
        VelocityRangeX = (0f, 0f),
        VelocityRangeY = (0f, 0f),
        SizeRange = (4f, 4f),
        GravityX = 0f,
        GravityY = 0f,
        Color = GfxColors.Red
    };

    private byte AlphaAt(BackbufferBase backbuffer, int x, int y)
    {
        backbuffer.Canvas.Clear(GfxColors.Transparent);
        _surface.Draw(backbuffer, new RectangleF(0, 0, 64, 64));
        backbuffer.EndFrame();

        using var snapshot = backbuffer.Snapshot();
        using var bitmap = GfxBitmap.FromImage(snapshot);
        return bitmap.GetPixel(x, y).Alpha;
    }

    /// <summary>A render-surface adapter that presents nowhere.</summary>
    private sealed class FakeRenderSurfaceAdapter : RenderSurfaceAdapterBase, IDisposable
    {
        public FakeRenderSurfaceAdapter() : base(64, 64) { }

        public override void Present(GfxImage bufferImage, GfxRectI bufferRect, GfxRect destRect)
        {
        }

        public void Dispose()
        {
        }
    }
}
