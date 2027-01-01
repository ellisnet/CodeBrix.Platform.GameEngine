using System;
using System.Collections.Generic;
using System.Numerics;
using CodeBrix.GameEngine.Graphics3D.Effects;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests.Graphics3D.Effects;

/// <summary>What is the same for all ready-made effects. Needs a graphics device; skipped without one.</summary>
public class SceneEffectsTests
{
    private static readonly Vector3 Place = new(0f, 1f, 0f);

    public static TheoryData<string> All => ["fire", "torches", "smoke", "burst", "explosion", "fireflies", "pillar", "rain", "snow", "sky"];

    public static TheoryData<string> WithoutParticles => ["explosion", "fireflies", "pillar", "rain", "snow", "sky"];

    [Theory]
    [MemberData(nameof(All))]
    public void an_effect_shows_and_survives_a_new_device_with_its_settings(string name)
    {
        //Arrange
        using var stage = new EffectStage();
        SceneEffect effect = Create(name);
        effect.Load(stage.Graphics);

        //Act
        float before = Show(stage, effect);
        effect.Unload();
        stage.NewDevice();
        effect.Load(stage.Graphics);
        float after = Show(stage, effect);

        //Assert
        before.Should().BeGreaterThan(0.5f);
        after.Should().BeGreaterThan(before * 0.3f);
        after.Should().BeLessThan(before * 3f);
        effect.Unload();
    }

    [Theory]
    [MemberData(nameof(All))]
    public void an_effect_can_be_unloaded_after_its_device_is_gone(string name)
    {
        //Arrange
        using var stage = new EffectStage();
        SceneEffect effect = Create(name);
        effect.Load(stage.Graphics);
        Show(stage, effect);

        //Act
        stage.NewDevice();
        effect.Unload();
        effect.Load(stage.Graphics);

        //Assert
        Show(stage, effect).Should().BeGreaterThan(0.5f);
        effect.Unload();
    }

    [Theory]
    [MemberData(nameof(All))]
    public void nothing_moves_while_the_game_stands_still(string name)
    {
        //Arrange
        using var stage = new EffectStage();
        SceneEffect effect = Create(name);
        effect.Load(stage.Graphics);
        Show(stage, effect);
        Half[] before = stage.Draw(effect, 1, 0f).Copy();

        //Act
        Half[] after = stage.Draw(effect, 5, 0f).Copy();

        //Assert
        after.AsSpan().SequenceEqual(before).Should().BeTrue();
        effect.Unload();
    }

    [Theory]
    [MemberData(nameof(All))]
    public void the_same_effect_gives_the_same_picture_each_time(string name)
    {
        //Arrange
        using var stage = new EffectStage();
        var pictures = new List<Half[]>();

        //Act
        for (int round = 0; round < 2; round++)
        {
            SceneEffect effect = Create(name);
            effect.Load(stage.Graphics);
            Show(stage, effect);
            pictures.Add(stage.Copy());
            effect.Unload();
        }

        //Assert
        pictures[1].AsSpan().SequenceEqual(pictures[0]).Should().BeTrue();
    }

    [Theory]
    [MemberData(nameof(All))]
    public void settings_that_make_no_sense_do_not_break_the_picture(string name)
    {
        //Arrange
        using var stage = new EffectStage();

        foreach (float value in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, -3f, 0f, float.MaxValue })
        {
            SceneEffect effect = Create(name);
            effect.Load(stage.Graphics);
            foreach (var property in effect.GetType().GetProperties())
            {
                if (!property.CanWrite)
                    continue;

                if (property.PropertyType == typeof(float) || property.PropertyType == typeof(float?))
                    property.SetValue(effect, value);
                else if (property.PropertyType == typeof(Vector3))
                    property.SetValue(effect, new Vector3(value));
                else if (property.PropertyType == typeof(int))
                    property.SetValue(effect, -5);
            }

            if (effect is FireEffect fire)
            {
                foreach (var property in typeof(FireLook).GetProperties())
                {
                    property.SetValue(fire.FullLook, value);
                    property.SetValue(fire.WeakLook, value);
                }
            }

            PlacesOf(effect)?.Add(new Vector3(value));
            (effect as BurstEffect)?.Burst(new Vector3(value));
            (effect as SparkExplosionEffect)?.Explode(new Vector3(value));
            (effect as SparkExplosionEffect)?.Explode(Place);

            //Act - reading the picture checks that all of it is finite, and that the device reported nothing.
            stage.Draw(effect, 3);
            stage.Draw(effect, 1, value);

            //Assert
            float.IsFinite(stage.Light()).Should().BeTrue();
            foreach (var light in effect.Lights)
                float.IsFinite(light.Intensity + light.Range + light.Position.Length()).Should().BeTrue();
            effect.Unload();
        }
    }

    [Theory]
    [MemberData(nameof(WithoutParticles))]
    public void an_effect_allocates_nothing_for_a_picture(string name)
    {
        //Arrange
        using var stage = new EffectStage();
        SceneEffect effect = Create(name);
        effect.Load(stage.Graphics);
        Show(stage, effect);
        using var frame = stage.Graphics.BeginFrame();
        using var target = stage.Graphics.CreateHeadlessTarget(32, 32, CodeBrix.GraphicsCore.WebGpu.Native.TextureFormat.RGBA16Float);
        using var pass = frame.BeginRenderPass(target.View, null);
        effect.Update(frame, stage.Camera, 0.01f);
        effect.Draw(pass, stage.Camera, stage.Lighting);

        //Act
        long before = GC.GetAllocatedBytesForCurrentThread();
        effect.Update(frame, stage.Camera, 0.01f);
        effect.Draw(pass, stage.Camera, stage.Lighting);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        //Assert
        allocated.Should().Be(0);
        pass.End();
        frame.Submit();
        effect.Unload();
    }

    internal static SceneEffect Create(string name) => name switch
    {
        "fire" => FireEffect.Campfire(Vector3.Zero),
        "torches" => FireEffect.Torches(Place, new Vector3(-1.5f, 1f, 0f)),
        "smoke" => SmokeEffect.Steam(new Vector3(0f, 0.2f, 0f)),
        "burst" => new BurstEffect(),
        "explosion" => new SparkExplosionEffect(),
        "fireflies" => new DriftingLightsEffect(Vector3.Zero),
        "pillar" => new LightPillarEffect(new Vector3(0f, 0f, -20f)),
        "rain" => new RainEffect { GroundHeight = 0f },
        "snow" => new SnowEffect(),
        "sky" => new SkyLightsEffect { DiscDirection = Vector3.UnitZ },
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    private static float Show(EffectStage stage, SceneEffect effect)
    {
        (effect as BurstEffect)?.Burst(Place);
        (effect as SparkExplosionEffect)?.Explode(Place);
        return stage.Draw(effect, effect is BurstEffect or SparkExplosionEffect ? 6 : 40).Light();
    }

    private static EffectPlaces? PlacesOf(SceneEffect effect) => effect switch
    {
        FireEffect fire => fire.Places,
        SmokeEffect smoke => smoke.Places,
        DriftingLightsEffect lights => lights.Places,
        LightPillarEffect pillar => pillar.Places,
        _ => null,
    };
}
