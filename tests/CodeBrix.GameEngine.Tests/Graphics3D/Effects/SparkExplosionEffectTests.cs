using System;
using System.Numerics;
using CodeBrix.GameEngine.Graphics3D.Effects;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests.Graphics3D.Effects;

/// <summary>Tests for <see cref="SparkExplosionEffect"/>. Needs a graphics device; skipped without one.</summary>
public class SparkExplosionEffectTests
{
    private const float Frame = 1f / 60f;

    // Sparks alone, without the fire and the flash that hide them.
    private static SparkExplosionEffect OnlySparks() => new() { Fireball = 0f, FlashSeconds = 0f, Twinkle = 0f, Count = 4000, Reach = 1.6f };

    private static float HeightOfLight(EffectStage stage)
    {
        float sum = 0f;
        float weighted = 0f;
        for (int row = 0; row < EffectStage.Size; row++)
        {
            Vector3 mean = stage.Mean(0, row, EffectStage.Size, 1);
            float light = mean.X + mean.Y + mean.Z;
            sum += light;
            weighted += light * (EffectStage.Size - row);
        }

        return weighted / sum;
    }

    [Fact]
    public void the_sparks_shoot_out_and_float_up_afterwards()
    {
        //Arrange
        using var stage = new EffectStage();
        SparkExplosionEffect effect = OnlySparks();
        effect.FloatingPart = 1f;
        effect.HangSeconds = 0.8f;
        effect.Load(stage.Graphics);
        effect.Explode(Vector3.UnitY);

        //Act
        stage.Draw(effect, 2);
        float beside = stage.MeanAt(new Vector3(1f, 1f, 0f)).X;
        stage.Draw(effect, 40);
        float besideLater = stage.MeanAt(new Vector3(1f, 1f, 0f), 8).X;
        float hanging = HeightOfLight(stage);
        stage.Draw(effect, 110);
        float floating = HeightOfLight(stage);

        //Assert
        beside.Should().Be(0f);
        besideLater.Should().BeGreaterThan(0.01f);
        floating.Should().BeGreaterThan(hanging + 6f);
        effect.Unload();
    }

    [Fact]
    public void sparks_that_do_not_float_are_soon_gone()
    {
        //Arrange
        using var stage = new EffectStage();
        SparkExplosionEffect effect = OnlySparks();
        effect.FloatingPart = 0f;
        effect.Load(stage.Graphics);
        effect.Explode(Vector3.UnitY);

        //Act
        float early = stage.Draw(effect, 20).Light();
        float late = stage.Draw(effect, 90).Light();

        //Assert
        early.Should().BeGreaterThan(1f);
        late.Should().Be(0f);
        effect.Unload();
    }

    [Fact]
    public void the_flash_lights_the_place_and_everything_is_over_in_the_end()
    {
        //Arrange
        using var stage = new EffectStage();
        var effect = new SparkExplosionEffect { LifetimeMin = 1f, LifetimeMax = 3f };
        effect.Load(stage.Graphics);
        effect.Explode(Vector3.UnitY);

        //Act
        stage.Draw(effect, 2);
        float flash = effect.Lights[0].Intensity;
        stage.Draw(effect, 60);
        float embers = effect.Lights[0].Intensity;
        float over = stage.Draw(effect, 130).Light();

        //Assert
        flash.Should().BeGreaterThan(50f);
        embers.Should().BeGreaterThan(0f);
        embers.Should().BeLessThan(flash * 0.1f);
        over.Should().Be(0f);
        effect.Lights.Count.Should().Be(0);
        effect.ActiveCount.Should().Be(0);
        effect.Unload();
    }

    [Fact]
    public void an_explosion_waits_while_the_game_stands_still()
    {
        //Arrange
        using var stage = new EffectStage();
        var effect = new SparkExplosionEffect();
        effect.Load(stage.Graphics);

        //Act
        effect.Explode(Vector3.UnitY);
        float still = stage.Draw(effect, 3, 0f).Light();
        float moving = stage.Draw(effect, 3).Light();

        //Assert
        still.Should().Be(0f);
        moving.Should().BeGreaterThan(1f);
        effect.Unload();
    }

    [Fact]
    public void an_explosion_keeps_its_settings_and_the_next_one_has_the_new_ones()
    {
        //Arrange
        using var stage = new EffectStage();
        var effect = new SparkExplosionEffect { Fireball = 0f };
        effect.Load(stage.Graphics);
        effect.Explode(Vector3.UnitY);
        stage.Draw(effect, 10);
        Half[] before = stage.Draw(effect, 1, 0f).Copy();

        //Act
        effect.SetColor(new Vector3(0.05f, 0.2f, 1f));
        effect.Size = 3f;
        Half[] after = stage.Draw(effect, 1, 0f).Copy();
        effect.Size = 1f;
        stage.Draw(effect, 600);
        effect.Explode(Vector3.UnitY);
        Vector3 blue = stage.Draw(effect, 40).Mean(0, 0, EffectStage.Size, EffectStage.Size);

        //Assert
        after.AsSpan().SequenceEqual(before).Should().BeTrue();
        blue.Z.Should().BeGreaterThan(blue.X * 1.5f);
        effect.Unload();
    }

    [Fact]
    public void sparks_bounce_on_the_ground_and_the_wind_carries_them()
    {
        //Arrange
        using var stage = new EffectStage();
        SparkExplosionEffect free = OnlySparks();
        SparkExplosionEffect ground = OnlySparks();
        SparkExplosionEffect windy = OnlySparks();
        ground.GroundHeight = 0.7f;
        windy.Wind = new Vector3(2f, 0f, 0f);

        //Act
        float below = Below(stage, free);
        float belowGround = Below(stage, ground);
        Left(stage, free, out float left, out float right);
        Left(stage, windy, out float windyLeft, out float windyRight);

        //Assert
        below.Should().BeGreaterThan(0.1f);
        belowGround.Should().Be(0f);
        (right / left).Should().BeInRange(0.7f, 1.4f);
        (windyRight / windyLeft).Should().BeGreaterThan(2f);
    }

    [Fact]
    public void the_oldest_goes_when_there_are_too_many()
    {
        //Arrange
        using var stage = new EffectStage();
        var effect = new SparkExplosionEffect { Count = 50 };
        effect.Load(stage.Graphics);

        //Act
        for (int index = 0; index < 40; index++)
            effect.Explode(new Vector3((index % 5) - 2f, 1f, 0f));
        stage.Draw(effect, 3);

        //Assert
        effect.ActiveCount.Should().Be(16);
        effect.Lights.Count.Should().Be(16);
        effect.Unload();
    }

    private static float Below(EffectStage stage, SparkExplosionEffect effect)
    {
        effect.Load(stage.Graphics);
        effect.Explode(Vector3.UnitY);
        stage.Draw(effect, 25);
        int row = (int)stage.Camera.WorldToScreen(new Vector3(0f, 0.3f, 0f), EffectStage.Size, EffectStage.Size).Y;
        Vector3 light = stage.Mean(0, row, EffectStage.Size, EffectStage.Size - row) * (EffectStage.Size - row) * EffectStage.Size;
        effect.Unload();
        return light.X;
    }

    private static void Left(EffectStage stage, SparkExplosionEffect effect, out float left, out float right)
    {
        effect.Load(stage.Graphics);
        effect.Explode(Vector3.UnitY);
        for (int picture = 0; picture < 50 || effect.ActiveCount > 1; picture++)
            stage.Draw(effect, 1, Frame);
        left = stage.Mean(0, 0, EffectStage.Size / 2, EffectStage.Size).X;
        right = stage.Mean(EffectStage.Size / 2, 0, EffectStage.Size / 2, EffectStage.Size).X;
        effect.Unload();
    }
}
