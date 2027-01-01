using System;
using System.Drawing;
using System.Numerics;
using CodeBrix.Platform.GameEngine.Physics.Movement;
using CodeBrix.Platform.GameEngine.Rendering.Views;
using CodeBrix.Platform.GameEngine.Scenes;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Platform.GameEngine.Tests;

/// <summary>
/// Covers the camera methods that keep a followed target at a chosen place of the view, and that the
/// methods which center it are the same as an anchor of one half.
/// </summary>
public class CameraFollowAnchorTests : IDisposable
{
    private readonly Scene _scene = new();
    private readonly SceneLayer _layer;

    /// <summary>Creates the layer the followed object stands on.</summary>
    public CameraFollowAnchorTests() => _layer = _scene.AddLayer(4, 4);

    /// <summary>Clears the global scene registry this fixture populated.</summary>
    public void Dispose()
    {
        _scene.Dispose();
        Scene.ClearAllScenes();
        GC.SuppressFinalize(this);
    }

    private Camera CreateCamera(float width = 200, float height = 100) =>
        new(_scene) { GetVisibleWorldSizePx = () => new SizeF(width, height) };

    private TestMovable CreateTarget(float x = 400, float y = 300) => new(_layer, new Vector2(x, y));

    [Fact]
    public void FollowAt_keeps_the_target_at_the_requested_place()
    {
        //Arrange
        var camera = CreateCamera();

        //Act
        camera.FollowAt(CreateTarget(), new PointF(0.2f, 0.75f), hard: true);
        camera.Update(1f);

        //Assert
        camera.PositionPx.Should().Be(new PointF(360, 225));
    }

    [Fact]
    public void FollowCentered_after_FollowAt_centers_again()
    {
        //Arrange
        var camera = CreateCamera();
        camera.FollowAt(CreateTarget(), new PointF(0f, 1f), hard: true);
        camera.Update(1f);

        //Act
        camera.FollowCentered(CreateTarget(), hard: true);
        camera.Update(1f);

        //Assert
        camera.PositionPx.Should().Be(new PointF(300, 250));
    }

    [Fact]
    public void FollowAtX_leaves_the_vertical_position_alone()
    {
        //Arrange
        var camera = CreateCamera();
        camera.SnapTo(new PointF(100, 70));

        //Act
        camera.FollowAtX(CreateTarget(), horizontalAnchor: 0.2f, hard: true);
        camera.Update(1f);

        //Assert
        camera.PositionPx.Should().Be(new PointF(360, 70));
    }

    [Fact]
    public void FollowAtY_leaves_the_horizontal_position_alone()
    {
        //Arrange
        var camera = CreateCamera();
        camera.SnapTo(new PointF(80, 40));

        //Act
        camera.FollowAtY(CreateTarget(), verticalAnchor: 0.85f, hard: true);
        camera.Update(1f);

        //Assert
        camera.PositionPx.X.Should().Be(80);
        camera.PositionPx.Y.Should().BeApproximately(215, 0.01f);
    }

    [Fact]
    public void FollowAt_takes_a_new_speed_and_moves_smoothly_toward_the_place()
    {
        //Arrange
        var camera = CreateCamera();

        //Act
        camera.FollowAt(CreateTarget(), new PointF(0f, 0f), speed: 3f);
        camera.Update(0.1f);

        //Assert
        camera.FollowLerpPerSecond.Should().Be(3f);
        camera.PositionPx.X.Should().BeGreaterThan(0).And.BeLessThan(400);
    }

    [Theory]
    [InlineData(-0.01f, 0.5f)]
    [InlineData(1.01f, 0.5f)]
    [InlineData(0.5f, -0.01f)]
    [InlineData(0.5f, float.NaN)]
    public void FollowAt_rejects_a_place_outside_the_view_and_keeps_the_present_target(float x, float y)
    {
        //Arrange
        var camera = CreateCamera();
        camera.FollowCentered(CreateTarget(), hard: true);

        //Act
        Action act = () => camera.FollowAt(() => PointF.Empty, new PointF(x, y));

        //Assert
        act.Should().Throw<ArgumentOutOfRangeException>();
        camera.Update(1f);
        camera.PositionPx.Should().Be(new PointF(300, 250));
    }

    [Fact]
    public void FollowAt_measures_the_nearest_image_of_a_wrapped_world_from_the_requested_place()
    {
        //Arrange
        _layer.WrapHorizontally = true;
        var camera = CreateCamera(64, 64);
        camera.SnapTo(new PointF(40, 0));

        //Act
        camera.FollowAt(() => new PointF(1, 32), new PointF(0f, 0.5f), hardFollow: true);
        camera.Update(1f);

        //Assert
        camera.PositionPx.Should().Be(new PointF(1, 0));
    }

    private sealed class TestMovable(SceneLayer sceneLayer, Vector2 position) : IMovableOnSceneLayer
    {
        private Vector2 _position = position;

        public MovementSpace PositionSpace => MovementSpace.Pixel;

        public SceneLayer SceneLayer { get; } = sceneLayer;

        public Vector2 GetPosition() => _position;

        public void SetPosition(Vector2 pos) => _position = pos;
    }
}
