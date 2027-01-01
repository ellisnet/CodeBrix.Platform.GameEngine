using System;
using System.Numerics;
using CodeBrix.GameEngine.Graphics3D;
using CodeBrix.GraphicsCore.Graphics3D;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests.Graphics3D;

/// <summary>Validates <see cref="FollowCamera"/>. It needs no graphics device.</summary>
public class FollowCameraTests
{
    private const float Frame = 1f / 60f;

    private static SceneObject Tree(float x, float z) => new() { Position = new Vector3(x, 0f, z), Clearance = CameraClearance.Fade };

    [Fact]
    public void the_camera_stands_behind_and_above_its_target_and_looks_over_its_foot()
    {
        //Arrange
        var camera = new Camera();
        var follow = new FollowCamera { Target = new Vector3(3f, 0f, 5f), Heading = 0f, Pitch = MathF.PI / 6f, Distance = 10f, LookAtHeight = 1f };

        //Act
        follow.Update(camera, Frame);

        //Assert
        camera.Target.Should().Be(new Vector3(3f, 1f, 5f));
        Vector3.Distance(camera.Position, new Vector3(3f, 6f, 5f - (10f * MathF.Cos(MathF.PI / 6f)))).Should().BeLessThan(1e-4f);
    }

    [Fact]
    public void pitch_and_distance_stay_in_their_limits()
    {
        //Arrange
        var camera = new Camera();
        var follow = new FollowCamera { Pitch = 9f, HighestPitch = 0.9f, Distance = 500f, FarthestDistance = 20f, LookAtHeight = 0f };

        //Act
        follow.Update(camera, Frame);

        //Assert
        camera.Position.Length().Should().BeApproximately(20f, 1e-3f);
        camera.Position.Y.Should().BeApproximately(MathF.Sin(0.9f) * 20f, 1e-3f);
    }

    [Fact]
    public void a_soft_camera_follows_later_at_the_same_pace_for_every_rate_of_pictures()
    {
        //Arrange
        var few = new Camera();
        var many = new Camera();
        var slow = new FollowCamera { SmoothSeconds = 0.5f, LookAtHeight = 0f };
        var fast = new FollowCamera { SmoothSeconds = 0.5f, LookAtHeight = 0f };
        slow.Update(few, 0.1f);
        fast.Update(many, 0.1f);
        slow.Target = fast.Target = new Vector3(10f, 0f, 0f);

        //Act
        for (int picture = 0; picture < 5; picture++)
            slow.Update(few, 0.1f);
        for (int picture = 0; picture < 50; picture++)
            fast.Update(many, 0.01f);

        //Assert
        few.Target.X.Should().BeApproximately(10f * (1f - MathF.Exp(-1f)), 1e-2f);
        many.Target.X.Should().BeApproximately(few.Target.X, 1e-2f);
    }

    [Fact]
    public void a_soft_camera_jumps_when_it_is_told_to_and_stands_still_in_a_pause()
    {
        //Arrange
        var camera = new Camera();
        var follow = new FollowCamera { SmoothSeconds = 1f, LookAtHeight = 0f };
        follow.Update(camera, Frame);
        follow.Target = new Vector3(10f, 0f, 0f);

        //Act
        follow.Update(camera, 0f);
        float paused = camera.Target.X;
        follow.Jump();
        follow.Update(camera, Frame);

        //Assert
        paused.Should().Be(0f);
        camera.Target.X.Should().Be(10f);
    }

    [Fact]
    public void an_orbiting_camera_goes_round_and_comes_back_to_its_heading()
    {
        //Arrange
        var camera = new Camera();
        var follow = new FollowCamera { IsOrbiting = true, OrbitSpeed = MathF.PI / 2f, Pitch = 0.05f, Distance = 10f };

        //Act
        for (int picture = 0; picture < 10; picture++)
            follow.Update(camera, 0.1f);
        Vector3 after = camera.Position;
        follow.IsOrbiting = false;
        follow.Update(camera, 0.1f);

        //Assert
        after.X.Should().BeLessThan(-9.9f);
        camera.Position.Z.Should().BeLessThan(-9.9f);
    }

    [Fact]
    public void a_number_that_got_lost_keeps_the_last_picture()
    {
        //Arrange
        var camera = new Camera();
        var follow = new FollowCamera { Target = Vector3.One };
        follow.Update(camera, Frame);
        Vector3 before = camera.Position;

        //Act
        follow.Target = new Vector3(float.NaN, 0f, 0f);
        follow.Update(camera, Frame);

        //Assert
        camera.Position.Should().Be(before);
    }

    [Fact]
    public void things_in_the_way_disappear_near_the_camera_and_fade_near_the_target()
    {
        //Arrange
        var camera = new Camera();
        var follow = new FollowCamera { Pitch = 0.2f };
        SceneObject atCamera = Tree(1f, -6f);
        SceneObject inTheWay = Tree(0.5f, -3f);
        SceneObject atTarget = Tree(0.5f, -1f);
        SceneObject beside = Tree(4f, -1f);
        SceneObject behind = Tree(0f, 3f);
        SceneObject unmarked = new() { Position = inTheWay.Position };
        SceneObject grass = new() { Position = camera.Position, Clearance = CameraClearance.HideWhenNear };
        follow.Update(camera, 0f);
        grass.Position = camera.Position + Vector3.UnitX;

        //Act
        follow.ClearView(camera, [atCamera, inTheWay, atTarget, beside, behind, unmarked, grass], 0f);

        //Assert
        atCamera.ClearanceAlpha.Should().Be(0f);
        inTheWay.ClearanceAlpha.Should().Be(0f);
        atTarget.ClearanceAlpha.Should().Be(0.16f);
        beside.ClearanceAlpha.Should().Be(1f);
        behind.ClearanceAlpha.Should().Be(1f);
        unmarked.ClearanceAlpha.Should().Be(1f);
        grass.ClearanceAlpha.Should().Be(0f);
    }

    [Fact]
    public void a_thing_fades_softly_and_comes_back_softly()
    {
        //Arrange
        var camera = new Camera();
        var follow = new FollowCamera { Pitch = 0.2f };
        SceneObject tree = Tree(0.5f, -1f);
        follow.Update(camera, Frame);

        //Act
        follow.ClearView(camera, [tree], Frame);
        float first = tree.ClearanceAlpha;
        for (int picture = 0; picture < 60; picture++)
            follow.ClearView(camera, [tree], Frame);
        float gone = tree.ClearanceAlpha;
        tree.Position = new Vector3(0f, 0f, 10f);
        follow.ClearView(camera, [tree], Frame);
        float back = tree.ClearanceAlpha;
        for (int picture = 0; picture < 60; picture++)
            follow.ClearView(camera, [tree], Frame);

        //Assert
        first.Should().BeInRange(0.8f, 0.95f);
        gone.Should().Be(0.16f);
        back.Should().BeInRange(0.2f, 0.4f);
        tree.ClearanceAlpha.Should().Be(1f);
    }

    [Fact]
    public void a_thing_that_is_no_longer_in_the_way_by_its_settings_is_solid_at_once()
    {
        //Arrange
        SceneObject tree = Tree(0f, 0f);
        tree.ClearanceAlpha = 0.2f;

        //Act
        tree.Clearance = CameraClearance.None;

        //Assert
        tree.ClearanceAlpha.Should().Be(1f);
    }
}
