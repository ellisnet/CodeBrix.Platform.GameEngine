using System;
using System.Numerics;
using CodeBrix.GameEngine.Graphics3D.Effects;
using CodeBrix.GraphicsCore.Graphics3D;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests.Graphics3D.Effects;

/// <summary>Validates <see cref="RainEffect"/> and <see cref="SnowEffect"/>. Needs a graphics device; skipped without one.</summary>
public class WeatherEffectTests
{
    [Fact]
    public void it_rains_more_with_more_strength_and_not_at_all_with_none()
    {
        //Arrange
        using var stage = new EffectStage();
        var rain = new RainEffect { GroundHeight = 0f };
        rain.Load(stage.Graphics);

        //Act
        float full = stage.Draw(rain).Light();
        rain.Strength = 0.5f;
        float half = stage.Draw(rain).Light();
        rain.Strength = 0f;
        float none = stage.Draw(rain).Light();

        //Assert
        full.Should().BeGreaterThan(20f);
        (half / full).Should().BeApproximately(0.5f, 0.12f);
        none.Should().Be(0f);
        rain.Unload();
    }

    [Fact]
    public void it_rains_to_every_side_wherever_the_camera_is()
    {
        //Arrange
        using var stage = new EffectStage();
        var rain = new RainEffect();
        rain.Load(stage.Graphics);
        float usual = stage.Draw(rain).Light();

        //Act + Assert
        foreach (Vector3 place in new[] { new Vector3(5000f, 80f, -3000f), new Vector3(-0.01f, 1f, 0f), new Vector3(1e5f, 0f, 1e5f) })
        {
            foreach (Vector3 way in new[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitZ, -Vector3.UnitZ })
            {
                stage.Camera.Position = place;
                stage.Camera.Target = place + way;
                float light = stage.Draw(rain).Light();
                light.Should().BeGreaterThan(usual * 0.6f);
                light.Should().BeLessThan(usual * 1.6f);
            }
        }

        rain.Unload();
    }

    [Fact]
    public void flakes_stay_where_they_are_in_the_scene_when_the_camera_moves()
    {
        //Arrange - one step to the side is less than a flake goes over the picture: most of the picture stays the same.
        using var stage = new EffectStage();
        var snow = new SnowEffect { Size = 0.2f, Count = 2000 };
        snow.Load(stage.Graphics);
        stage.Draw(snow);
        float[] before = Brightness(stage);

        //Act
        stage.Camera.Position += new Vector3(0.004f, 0f, 0f);
        stage.Camera.Target += new Vector3(0.004f, 0f, 0f);
        stage.Draw(snow, 1, 0f);
        float[] after = Brightness(stage);

        //Assert
        float change = 0f;
        float sum = 0f;
        for (int index = 0; index < before.Length; index++)
        {
            change += MathF.Abs(after[index] - before[index]);
            sum += before[index];
        }

        sum.Should().BeGreaterThan(5f);
        change.Should().BeLessThan(sum * 0.1f);
        snow.Unload();
    }

    [Fact]
    public void snow_has_its_colour_in_the_light_of_the_scene_and_shines_near_a_lamp()
    {
        //Arrange
        using var stage = new EffectStage();
        stage.Lighting.LightIntensity = 0f;
        stage.Lighting.AmbientColor = new Color4(0.5f, 0.5f, 0.5f);
        var snow = new SnowEffect { Color = new Vector3(1f, 0.5f, 0.25f) };
        snow.Load(stage.Graphics);

        //Act
        Vector3 plain = stage.Draw(snow).Mean(0, 0, EffectStage.Size, EffectStage.Size);
        var lamps = new LampAndSnow(snow);
        Vector3 withLamp = stage.Draw(lamps, 1, 0f).Mean(0, 0, EffectStage.Size, EffectStage.Size);

        //Assert
        (plain.Y / plain.X).Should().BeApproximately(0.5f, 0.02f);
        (plain.Z / plain.X).Should().BeApproximately(0.25f, 0.02f);
        withLamp.X.Should().BeGreaterThan(plain.X * 1.3f);
        snow.Unload();
    }

    [Fact]
    public void things_hide_the_splashes_and_the_ground_can_be_anywhere()
    {
        //Arrange
        using var stage = new EffectStage();
        var rain = new RainEffect { Count = 40_000, SplashSize = 0.3f, StreakSeconds = 0f, Size = 0f };
        rain.Load(stage.Graphics);

        //Act
        float without = stage.Draw(rain, 3).Light();
        rain.GroundHeight = -0.5f;
        stage.Draw(rain, 3);

        //Assert - only the lower half of the picture shows the ground.
        float above = stage.Mean(0, 0, EffectStage.Size, EffectStage.Size / 3).X;
        float below = stage.Mean(0, EffectStage.Size * 2 / 3, EffectStage.Size, EffectStage.Size / 3).X;
        without.Should().Be(0f);
        above.Should().Be(0f);
        below.Should().BeGreaterThan(0.001f);
        rain.Unload();
    }

    private static float[] Brightness(EffectStage stage)
    {
        Half[] pixels = stage.Copy();
        var brightness = new float[pixels.Length / 4];
        for (int index = 0; index < brightness.Length; index++)
            brightness[index] = (float)pixels[index * 4];
        return brightness;
    }

    private sealed class LampAndSnow(SnowEffect snow) : SceneEffect
    {
        public override System.Collections.Generic.IReadOnlyList<LocalLight> Lights { get; } =
            [new PointLight(new Vector3(0f, 1f, 3f), new Color4(1f, 1f, 1f), 10f, 20f)];

        public override void Update(GraphicsFrame frame, Camera camera, float seconds) => snow.Update(frame, camera, seconds);

        public override void Draw(RenderPass pass, Camera camera, SceneLighting lighting) => snow.Draw(pass, camera, lighting);

        protected override void OnLoad(GraphicsContext graphics)
        {
        }

        protected override void OnUnload()
        {
        }
    }
}
