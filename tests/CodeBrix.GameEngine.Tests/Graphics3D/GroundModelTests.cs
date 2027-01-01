using System;
using System.Numerics;
using CodeBrix.GameEngine.Graphics3D;
using CodeBrix.GraphicsCore.Graphics3D;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests.Graphics3D;

/// <summary>Validates <see cref="GroundModel"/>.</summary>
public class GroundModelTests
{
    private static Picture FromAbove(TestGraphics gpu, ModelSource ground, out Model model)
    {
        var scene = new TestScene { ToneMapping = ToneMapOperator.Clamp };
        scene.Lighting.LightDirection = -Vector3.UnitY;
        scene.Lighting.LightIntensity = 1f;
        scene.Camera.Position = new Vector3(0f, 20f, 0f);
        scene.Camera.Target = Vector3.Zero;
        scene.Camera.Up = Vector3.UnitZ;
        scene.Objects.Add(new SceneObject(ground) { IsBackground = true });
        scene.Load(gpu.Context);
        Picture picture = gpu.Draw(scene);
        model = scene.Models.Get(ground);
        Vector3 size = model.BoundsMax - model.BoundsMin;
        size.Y.Should().Be(0f);
        scene.Unload(gpu.Context);
        return picture;
    }

    // Red where X is above 0, green where it is below; seen from above with +Z up, +X is on the left.
    private static Vector3 Halves(Vector2 place) => place.X > 0f ? Vector3.UnitX : Vector3.UnitY;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void a_ground_is_seen_from_above_in_the_colours_of_its_places(bool isRound)
    {
        //Arrange
        using var gpu = new TestGraphics();
        ModelSource ground = isRound ? GroundModel.Disc(8f, 8, Halves) : GroundModel.Rectangle(new Vector2(16f, 16f), 16, Halves);

        //Act
        Picture picture = FromAbove(gpu, ground, out _);

        //Assert - the sun also gives every colour a faint white shine.
        picture[16, 32].R.Should().BeGreaterThan(100);
        picture[16, 32].G.Should().BeLessThan(40);
        picture[48, 32].G.Should().BeGreaterThan(100);
        picture[48, 32].R.Should().BeLessThan(40);
        (picture[10, 10].R > 20).Should().Be(!isRound);
    }

    [Fact]
    public void a_long_ground_has_square_cells()
    {
        //Arrange
        using var gpu = new TestGraphics();

        //Act
        FromAbove(gpu, GroundModel.Rectangle(new Vector2(20f, 5f), 20, _ => Vector3.One), out Model model);

        //Assert
        model.VertexCount.Should().Be(21 * 6);
        model.TriangleCount.Should().Be(20 * 5 * 2);
        model.BoundsMax.Should().Be(new Vector3(10f, 0f, 2.5f));
    }

    [Fact]
    public void noise_is_smooth_always_the_same_and_from_zero_to_one()
    {
        //Arrange
        float lowest = 1f;
        float highest = 0f;
        float steepest = 0f;

        //Act
        for (float x = -50f; x < 50f; x += 0.05f)
        {
            float here = GroundModel.Noise(new Vector2(x, 3.3f));
            lowest = MathF.Min(lowest, here);
            highest = MathF.Max(highest, here);
            steepest = MathF.Max(steepest, MathF.Abs(GroundModel.Noise(new Vector2(x + 0.05f, 3.3f)) - here));
        }

        //Assert
        lowest.Should().BeInRange(0f, 0.2f);
        highest.Should().BeInRange(0.8f, 1f);
        steepest.Should().BeLessThan(0.1f);
    }

    [Fact]
    public void a_ground_without_a_size_is_refused()
    {
        //Act
        Action flat = () => GroundModel.Rectangle(new Vector2(0f, 1f), 4, Halves);
        Action small = () => GroundModel.Disc(float.NaN, 4, Halves);
        Action empty = () => GroundModel.Disc(1f, 0, Halves);

        //Assert
        flat.Should().Throw<ArgumentOutOfRangeException>();
        small.Should().Throw<ArgumentOutOfRangeException>();
        empty.Should().Throw<ArgumentOutOfRangeException>();
    }
}
