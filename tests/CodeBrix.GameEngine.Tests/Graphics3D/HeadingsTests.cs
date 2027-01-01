using System;
using System.Numerics;
using CodeBrix.GameEngine.Graphics3D;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests.Graphics3D;

/// <summary>Validates <see cref="Headings"/> and <see cref="GroundPose"/>.</summary>
public class HeadingsTests
{
    [Fact]
    public void a_heading_points_along_z_at_zero_and_along_x_after_a_quarter_turn()
    {
        //Act
        Vector2 ahead = Headings.Direction(0f);
        Vector2 quarter = Headings.Direction(MathF.PI / 2f);

        //Assert
        Vector2.Distance(ahead, Vector2.UnitY).Should().BeLessThan(1e-6f);
        Vector2.Distance(quarter, Vector2.UnitX).Should().BeLessThan(1e-6f);
        Headings.Of(quarter).Should().BeApproximately(MathF.PI / 2f, 1e-6f);
        Headings.Of(Vector2.Zero).Should().Be(0f);
    }

    [Fact]
    public void a_heading_between_two_others_takes_the_shorter_way_over_the_end_of_the_circle()
    {
        //Act
        float between = Headings.Between(MathF.Tau - 0.2f, 0.2f, 0.5f);

        //Assert
        Headings.Turn(0f, between).Should().BeApproximately(0f, 1e-5f);
    }

    [Fact]
    public void a_pose_between_two_steps_is_half_way_and_has_the_new_speed()
    {
        //Act
        GroundPose pose = GroundPose.Between(new GroundPose(Vector2.Zero, 0f, 1f), new GroundPose(new Vector2(2f, 4f), 1f, 3f, 2f), 0.5f);

        //Assert
        pose.Should().Be(new GroundPose(new Vector2(1f, 2f), 0.5f, 3f, 1f));
    }

    [Fact]
    public void a_pose_that_jumped_farther_than_allowed_is_the_new_one_at_once()
    {
        //Arrange
        var to = new GroundPose(new Vector2(30f, 0f), 1f);

        //Act
        GroundPose pose = GroundPose.Between(default, to, 0.1f, 5f);

        //Assert
        pose.Should().Be(to);
    }
}
