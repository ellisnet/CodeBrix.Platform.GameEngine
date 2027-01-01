using System;
using System.Numerics;
using CodeBrix.GameEngine.Graphics3D.Effects;
using CodeBrix.GraphicsCore.Graphics3D;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests.Graphics3D.Effects;

/// <summary>Validates smoke, bursts, drifting lights, pillars and the lights of the sky. Needs a graphics device; skipped without one.</summary>
public class OtherEffectsTests
{
    [Fact]
    public void steam_is_as_bright_as_the_light_of_the_scene()
    {
        //Arrange
        using var stage = new EffectStage();
        stage.Lighting.LightIntensity = 0f;
        SmokeEffect steam = SmokeEffect.Steam(new Vector3(0f, 0.2f, 0f));
        steam.Load(stage.Graphics);

        //Act
        stage.Lighting.AmbientColor = new Color4(1f, 1f, 1f);
        float bright = stage.Draw(steam, 60).Light();
        stage.Lighting.AmbientColor = new Color4(0.1f, 0.1f, 0.1f);
        float dark = stage.Draw(steam, 1, 0f).Light();

        //Assert
        bright.Should().BeGreaterThan(5f);
        (dark / bright).Should().BeApproximately(0.1f, 0.01f);
        steam.Unload();
    }

    [Fact]
    public void dark_smoke_covers_what_is_behind_it_and_drifts_with_the_wind()
    {
        //Arrange
        using var stage = new EffectStage { Background = new Color4(1f, 1f, 1f) };
        var smoke = new SmokeEffect(new Vector3(0f, 0.2f, 0f)) { Wind = new Vector3(6f, 0f, 0f) };
        smoke.Load(stage.Graphics);

        //Act
        stage.Draw(smoke, 120);

        //Assert
        float left = stage.Mean(0, 0, EffectStage.Size / 2, EffectStage.Size).X;
        float right = stage.Mean(EffectStage.Size / 2, 0, EffectStage.Size / 2, EffectStage.Size).X;
        right.Should().BeLessThan(-0.01f);
        right.Should().BeLessThan(left * 3f);
        smoke.Unload();
    }

    [Fact]
    public void smoke_of_strength_0_is_gone_when_the_last_puff_is()
    {
        //Arrange
        using var stage = new EffectStage();
        SmokeEffect steam = SmokeEffect.Steam(Vector3.Zero);
        steam.Load(stage.Graphics);
        stage.Draw(steam, 30).Light().Should().BeGreaterThan(0.5f);

        //Act
        steam.Strength = 0f;
        stage.Draw(steam, 200);

        //Assert
        stage.Light().Should().Be(0f);
        steam.Unload();
    }

    [Fact]
    public void several_bursts_show_at_once_with_their_flashes_and_are_soon_over()
    {
        //Arrange
        using var stage = new EffectStage();
        var burst = new BurstEffect();
        burst.Load(stage.Graphics);
        float before = stage.Draw(burst, 2).Light();

        //Act
        burst.Burst(new Vector3(-1.8f, 1f, 0f));
        burst.Burst(new Vector3(1.8f, 1f, 0f));
        stage.Draw(burst, 4);

        //Assert
        before.Should().Be(0f);
        burst.Lights.Count.Should().Be(2);
        stage.MeanAt(new Vector3(-1.8f, 1f, 0f)).X.Should().BeGreaterThan(0.5f);
        stage.MeanAt(new Vector3(1.8f, 1f, 0f)).X.Should().BeGreaterThan(0.5f);
        stage.MeanAt(new Vector3(0f, 1f, 0f), 2).X.Should().BeLessThan(0.1f);
        stage.Draw(burst, 90).Light().Should().Be(0f);
        burst.Lights.Count.Should().Be(0);
        burst.Unload();
    }

    [Fact]
    public void a_burst_waits_while_the_game_stands_still_and_many_are_no_harm()
    {
        //Arrange
        using var stage = new EffectStage();
        var burst = new BurstEffect();
        burst.Load(stage.Graphics);

        //Act
        burst.Burst(Vector3.UnitY);
        float still = stage.Draw(burst, 3, 0f).Light();
        float moving = stage.Draw(burst, 3).Light();
        for (int index = 0; index < 100; index++)
            burst.Burst(new Vector3(index % 5, 1f, 0f));
        stage.Draw(burst, 3);

        //Assert
        still.Should().Be(0f);
        moving.Should().BeGreaterThan(1f);
        burst.Lights.Count.Should().Be(32);
        burst.Unload();
    }

    [Fact]
    public void drifting_lights_have_their_colour_and_fade_with_the_distance()
    {
        //Arrange
        using var stage = new EffectStage();
        var lights = new DriftingLightsEffect(Vector3.Zero) { Color = new Vector3(0.2f, 0.4f, 1f), LightsPerPlace = 12 };
        lights.Load(stage.Graphics);

        //Act
        float near = stage.Draw(lights).Light();
        Vector3 color = stage.Mean(0, 0, EffectStage.Size, EffectStage.Size);
        lights.VisibleDistance = 6.5f;
        float fading = stage.Draw(lights, 1, 0f).Light();
        lights.VisibleDistance = 5f;
        float gone = stage.Draw(lights, 1, 0f).Light();

        //Assert
        near.Should().BeGreaterThan(1f);
        (color.X / color.Z).Should().BeApproximately(0.2f, 0.02f);
        fading.Should().BeLessThan(near * 0.8f);
        fading.Should().BeGreaterThan(0f);
        gone.Should().Be(0f);
        lights.Unload();
    }

    [Fact]
    public void one_steady_glow_can_be_made_of_a_drifting_light()
    {
        //Arrange
        using var stage = new EffectStage();
        var lamp = new DriftingLightsEffect(new Vector3(0f, 1f, 0f))
        {
            LightsPerPlace = 1, Radius = 0f, Height = 0f, HeightRange = 0f, BlinkDepth = 0f, GroundGlowStrength = 0f, Size = 1f, Strength = 1f, Color = Vector3.One,
        };
        lamp.Load(stage.Graphics);

        //Act
        stage.Draw(lamp, 20);

        //Assert
        stage.MeanAt(new Vector3(0f, 1f, 0f), 0).X.Should().BeApproximately(1f, 0.1f);
        lamp.Unload();
    }

    [Fact]
    public void a_pillar_is_hidden_near_its_place_and_shines_from_far_away()
    {
        //Arrange
        using var stage = new EffectStage();
        var pillar = new LightPillarEffect(Vector3.Zero) { HiddenWithin = 11f, FullFrom = 23f, GroundGlowStrength = 0f };
        pillar.Load(stage.Graphics);

        //Act
        float near = stage.Draw(pillar).Light();
        stage.Camera.Position = new Vector3(0f, 1f, 17f);
        float half = stage.Draw(pillar).MeanAt(new Vector3(0f, 6f, 0f), 0).Z;
        stage.Camera.Position = new Vector3(0f, 1f, 30f);
        float full = stage.Draw(pillar).MeanAt(new Vector3(0f, 9f, 0f), 0).Z;

        //Assert
        near.Should().Be(0f);
        half.Should().BeGreaterThan(0.1f);
        full.Should().BeGreaterThan(half);
        full.Should().BeApproximately(0.8f, 0.15f);
        pillar.Unload();
    }

    [Fact]
    public void the_moon_is_where_its_light_comes_from_and_stars_go_with_the_camera()
    {
        //Arrange
        using var stage = new EffectStage();
        var sky = new SkyLightsEffect { Twinkle = 0f, DiscDirection = Vector3.UnitZ, StarStrength = 0f };
        sky.Load(stage.Graphics);

        //Act
        stage.Draw(sky);
        Vector3 moon = stage.Mean((EffectStage.Size / 2) - 2, (EffectStage.Size / 2) - 2, 4, 4);
        sky.DiscStrength = 0f;
        sky.StarStrength = 1f;
        stage.Camera.Target = new Vector3(0f, 4f, 0f);
        Half[] here = stage.Draw(sky).Copy();
        stage.Camera.Position += new Vector3(64f, 0f, 32f);
        stage.Camera.Target += new Vector3(64f, 0f, 32f);
        float there = stage.Draw(sky).Light();

        //Assert
        moon.Z.Should().BeGreaterThan(1f);
        moon.Z.Should().BeGreaterThan(moon.X);
        there.Should().BeGreaterThan(0.1f);
        float sum = 0f;
        for (int index = 0; index < here.Length; index += 4)
            sum += (float)here[index] + (float)here[index + 1] + (float)here[index + 2];
        there.Should().BeApproximately(sum, sum * 0.02f);
        sky.Unload();
    }
}
