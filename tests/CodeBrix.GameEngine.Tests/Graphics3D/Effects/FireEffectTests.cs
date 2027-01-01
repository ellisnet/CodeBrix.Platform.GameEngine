using System;
using System.Numerics;
using CodeBrix.GameEngine.Graphics3D.Effects;
using CodeBrix.GraphicsCore.Graphics3D;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests.Graphics3D.Effects;

/// <summary>Validates <see cref="FireEffect"/>. Needs a graphics device; skipped without one.</summary>
public class FireEffectTests
{
    [Fact]
    public void a_fire_burns_orange_where_it_is_and_lights_its_surroundings()
    {
        //Arrange
        using var stage = new EffectStage();
        var fire = new FireEffect(Vector3.Zero);
        fire.Load(stage.Graphics);

        //Act
        stage.Draw(fire, 60);

        //Assert
        Vector3 flames = stage.MeanAt(new Vector3(0f, 0.6f, 0f));
        flames.X.Should().BeGreaterThan(0.5f);
        flames.X.Should().BeGreaterThan(flames.Y);
        flames.Y.Should().BeGreaterThan(flames.Z * 1.5f);
        stage.Mean(0, 0, 8, 8).Length().Should().BeLessThan(0.01f);
        fire.Lights.Count.Should().Be(1);
        fire.Lights[0].Intensity.Should().BeGreaterThan(14f);
        fire.Lights[0].Range.Should().BeApproximately(24f, 0.01f);
        fire.Unload();
    }

    [Fact]
    public void a_fire_goes_out_softly_and_then_shows_nothing_and_has_no_light()
    {
        //Arrange
        using var stage = new EffectStage();
        var fire = new FireEffect(Vector3.Zero);
        fire.Load(stage.Graphics);
        stage.Draw(fire, 40);

        //Act
        fire.Strength = 0f;
        stage.Draw(fire, 6);
        float soonAfter = fire.CurrentStrength;
        stage.Draw(fire, 400);

        //Assert
        soonAfter.Should().BeGreaterThan(0.5f);
        soonAfter.Should().BeLessThan(1f);
        fire.CurrentStrength.Should().Be(0f);
        fire.Lights.Count.Should().Be(0);
        stage.Light().Should().Be(0f);
        fire.Unload();
    }

    [Fact]
    public void the_smoke_of_a_fire_is_in_front_of_its_glow_and_still_there_when_the_fire_is_out()
    {
        //Arrange
        using var stage = new EffectStage { Background = new Color4(1f, 1f, 1f) };
        var bare = new FireEffect(Vector3.Zero) { Strength = 0.05f };
        var smoking = new FireEffect(Vector3.Zero)
        {
            Strength = 0.05f,
            Smoke = new SmokeEffect(new Vector3(0f, 0.9f, 0f)) { PuffsPerSecond = 40f, Opacity = 1f, Wind = Vector3.Zero },
        };
        bare.Load(stage.Graphics);
        smoking.Load(stage.Graphics);

        //Act
        float glow = stage.Draw(bare, 120).MeanAt(new Vector3(0f, 1.3f, 0f)).X;
        float covered = stage.Draw(smoking, 120).MeanAt(new Vector3(0f, 1.3f, 0f)).X;
        smoking.Strength = 0f;
        smoking.StrengthSpeed = float.PositiveInfinity;
        float afterwards = stage.Draw(smoking, 10).MeanAt(new Vector3(0f, 1.3f, 0f)).X;

        //Assert
        glow.Should().BeGreaterThan(0f);
        covered.Should().BeLessThan(-0.3f);
        afterwards.Should().BeLessThan(-0.3f);
        smoking.Smoke!.IsLoaded.Should().BeTrue();
        smoking.Unload();
        smoking.Smoke.IsLoaded.Should().BeFalse();
        bare.Unload();
    }

    [Fact]
    public void a_fire_starts_with_its_strength_and_follows_at_once_when_asked_to()
    {
        //Arrange
        using var stage = new EffectStage();
        var fire = new FireEffect(Vector3.Zero) { Strength = 0.25f, StrengthSpeed = float.PositiveInfinity };
        fire.Load(stage.Graphics);

        //Act
        stage.Draw(fire);
        float first = fire.CurrentStrength;
        fire.Strength = 0.75f;
        stage.Draw(fire);

        //Assert
        first.Should().Be(0.25f);
        fire.CurrentStrength.Should().Be(0.75f);
        fire.Unload();
    }

    [Fact]
    public void the_colour_of_the_whole_fire_can_be_changed()
    {
        //Arrange
        using var stage = new EffectStage();
        var fire = new FireEffect(Vector3.Zero);
        fire.SetColor(new Vector3(0.1f, 0.4f, 1f));
        fire.Load(stage.Graphics);

        //Act
        stage.Draw(fire, 60);

        //Assert
        Vector3 flames = stage.MeanAt(new Vector3(0f, 0.6f, 0f));
        flames.Z.Should().BeGreaterThan(flames.X * 1.5f);
        fire.Lights[0].Color.B.Should().BeGreaterThan(fire.Lights[0].Color.R);
        fire.Unload();
    }

    [Fact]
    public void thrown_sparks_fly_above_the_flames()
    {
        //Arrange
        using var stage = new EffectStage();
        float[] light = new float[2];

        //Act
        for (int round = 0; round < 2; round++)
        {
            var fire = new FireEffect(Vector3.Zero);
            fire.FullLook.FlamesPerSecond = 0f;
            fire.FullLook.GlowStrength = 0f;
            fire.FullLook.SparksPerSecond = 0f;
            fire.Load(stage.Graphics);
            if (round == 1)
                fire.ThrowSparks();
            light[round] = stage.Draw(fire, 20).Light();
            fire.Unload();
        }

        //Assert
        light[0].Should().Be(0f);
        light[1].Should().BeGreaterThan(1f);
    }

    [Fact]
    public void torches_burn_at_every_place_and_only_the_nearest_have_a_light()
    {
        //Arrange
        using var stage = new EffectStage();
        var places = new Vector3[40];
        for (int index = 0; index < places.Length; index++)
            places[index] = new Vector3(index % 2 == 0 ? -1.5f : 1.5f, 1f, -index * 2f);
        FireEffect torches = FireEffect.Torches(places);
        torches.MostLights = 5;
        torches.Load(stage.Graphics);

        //Act
        stage.Draw(torches, 40);

        //Assert
        stage.MeanAt(places[0] + new Vector3(0f, 0.15f, 0f), 2).X.Should().BeGreaterThan(0.3f);
        stage.MeanAt(places[1] + new Vector3(0f, 0.15f, 0f), 2).X.Should().BeGreaterThan(0.3f);
        torches.Lights.Count.Should().Be(5);
        foreach (var light in torches.Lights)
            light.Position.Z.Should().BeGreaterThan(-9f);
        torches.Lights[4].Intensity.Should().BeLessThan(torches.Lights[0].Intensity);
        torches.Unload();
    }

    [Fact]
    public void a_fire_that_is_put_somewhere_else_leaves_no_trail()
    {
        //Arrange
        using var stage = new EffectStage();
        var fire = FireEffect.Torches(new Vector3(-2.5f, 1f, 0f));
        fire.FullLook.GlowStrength = 0f;
        fire.Load(stage.Graphics);
        stage.Draw(fire, 30);

        //Act
        fire.Places[0] = new Vector3(2.5f, 1f, 0f);
        stage.Draw(fire, 2);

        //Assert
        stage.MeanAt(new Vector3(0f, 1f, 0f), 12).Length().Should().BeLessThan(0.001f);
        fire.Unload();
    }

    [Fact]
    public void a_place_that_is_not_a_number_is_passed_over_and_the_others_burn_on()
    {
        //Arrange
        using var stage = new EffectStage();
        FireEffect torches = FireEffect.Torches(new Vector3(float.NaN), new Vector3(0f, 1f, 0f));
        torches.Load(stage.Graphics);

        //Act
        stage.Draw(torches, 30);

        //Assert
        stage.MeanAt(new Vector3(0f, 1.15f, 0f), 2).X.Should().BeGreaterThan(0.3f);
        torches.Lights.Count.Should().Be(1);
        torches.Unload();
    }

    [Fact]
    public void places_can_be_changed_while_the_fire_burns()
    {
        //Arrange
        using var stage = new EffectStage();
        FireEffect torches = FireEffect.Torches();
        torches.Load(stage.Graphics);

        //Act + Assert
        foreach (int count in new[] { 0, 3, 1, 300, 2, 0 })
        {
            torches.Places.Clear();
            for (int index = 0; index < count; index++)
                torches.Places.Add(new Vector3(index % 7, 1f, -index));
            stage.Draw(torches, 3);
            torches.Lights.Count.Should().Be(Math.Min(count, torches.MostLights));
        }

        torches.Unload();
    }
}
