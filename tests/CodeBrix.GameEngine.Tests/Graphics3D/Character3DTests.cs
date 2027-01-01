using System;
using System.Numerics;
using CodeBrix.GameEngine.Graphics3D;
using CodeBrix.GraphicsCore.Graphics3D;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests.Graphics3D;

/// <summary>Validates <see cref="Character3D"/>, <see cref="CharacterMoves"/> and <see cref="SceneObject"/>.</summary>
public class Character3DTests
{
    private static (TestScene Scene, Character3D Character) SceneWith(TestGraphics gpu, params string[] clips)
    {
        var scene = new TestScene();
        var character = new Character3D(TestGraphics.Dancer(clips));
        scene.Objects.Add(character);
        scene.Load(gpu.Context);
        return (scene, character);
    }

    private static void Draw(TestGraphics gpu, TestScene scene, int pictures)
    {
        for (int picture = 0; picture < pictures; picture++)
            gpu.Draw(scene, 0.05f);
    }

    private static float Lift(Character3D character) => character.Instance!.GetLocalTransform(0).Translation.Y;

    [Theory]
    [InlineData(0f, null, 0)]
    [InlineData(float.NaN, null, 0)]
    [InlineData(2f, null, 1)]
    [InlineData(4f, null, 2)]
    [InlineData(4f, false, 1)]
    [InlineData(2f, true, 2)]
    [InlineData(0.1f, true, 0)]
    public void the_move_follows_from_the_speed(float speed, bool? isRunning, int expected)
    {
        //Act
        int move = new CharacterMoves().MoveAt(speed, isRunning);

        //Assert
        move.Should().Be(expected);
    }

    [Fact]
    public void the_pace_of_the_feet_follows_from_the_speed_but_is_never_slow_motion()
    {
        //Arrange
        var moves = new CharacterMoves { WalkStride = 2f, SlowestWalk = 0.5f };

        //Act //Assert
        moves.PaceOf(0, 9f).Should().Be(1f);
        moves.PaceOf(1, 3f).Should().Be(1.5f);
        moves.PaceOf(1, 0.4f).Should().Be(0.5f);
        moves.PaceOf(2, 8.8f).Should().Be(2f);
    }

    [Fact]
    public void a_character_changes_its_clip_softly_with_its_speed()
    {
        //Arrange
        using var gpu = new TestGraphics();
        (TestScene scene, Character3D character) = SceneWith(gpu, "idle", "walk");
        Draw(gpu, scene, 1);
        string? standing = character.PlayingClip;

        //Act
        character.Speed = 2f;
        Draw(gpu, scene, 2);
        float half = Lift(character);
        Draw(gpu, scene, 6);

        //Assert
        standing.Should().Be("idle");
        character.PlayingClip.Should().Be("walk");
        half.Should().BeInRange(0.2f, 0.9f);
        Lift(character).Should().BeApproximately(1f, 1e-3f);
        character.Instance!.Animation.StateCount.Should().Be(1);
        scene.Unload(gpu.Context);
    }

    [Fact]
    public void a_character_that_stops_and_goes_on_at_once_comes_back_to_its_clip()
    {
        //Arrange
        using var gpu = new TestGraphics();
        (TestScene scene, Character3D character) = SceneWith(gpu, "idle", "walk");
        character.Speed = 2f;
        Draw(gpu, scene, 6);

        //Act
        float lowest = 1f;
        for (int turn = 0; turn < 20; turn++)
        {
            character.Speed = turn % 2 == 0 ? 0f : 2f;
            Draw(gpu, scene, 1);
            lowest = MathF.Min(lowest, Lift(character));
        }

        Draw(gpu, scene, 6);

        //Assert
        lowest.Should().BeGreaterThan(0.2f);
        Lift(character).Should().BeApproximately(1f, 1e-3f);
        scene.Unload(gpu.Context);
    }

    [Fact]
    public void a_clip_that_is_missing_is_no_error()
    {
        //Arrange
        using var gpu = new TestGraphics();
        (TestScene scene, Character3D character) = SceneWith(gpu, "idle", "walk");
        (TestScene stiffScene, Character3D stiff) = SceneWith(gpu);

        //Act
        character.Speed = 9f;
        character.Clip = "dance";
        character.PlayOnce("fly");
        stiff.Speed = 2f;
        Draw(gpu, scene, 8);
        Draw(gpu, stiffScene, 2);

        //Assert
        character.PlayingClip.Should().Be("walk");
        character.IsPlayingOnce.Should().BeFalse();
        stiff.PlayingClip.Should().BeNull();
        scene.Unload(gpu.Context);
        stiffScene.Unload(gpu.Context);
    }

    [Fact]
    public void a_clip_of_the_game_comes_before_the_moves()
    {
        //Arrange
        using var gpu = new TestGraphics();
        (TestScene scene, Character3D character) = SceneWith(gpu, "idle", "walk", "jump");

        //Act
        character.Clip = "jump";
        character.ClipPace = 2f;
        Draw(gpu, scene, 6);
        string? with = character.PlayingClip;
        float pace = character.Instance!.Animation.FindState(2).Speed;
        character.Clip = null;
        Draw(gpu, scene, 6);

        //Assert
        with.Should().Be("jump");
        pace.Should().Be(2f);
        character.PlayingClip.Should().Be("idle");
        scene.Unload(gpu.Context);
    }

    [Fact]
    public void a_clip_that_is_played_once_ends_and_can_be_played_again()
    {
        //Arrange
        using var gpu = new TestGraphics();
        (TestScene scene, Character3D character) = SceneWith(gpu, "idle", "walk", "jump");
        Draw(gpu, scene, 2);

        for (int time = 0; time < 2; time++)
        {
            //Act
            character.PlayOnce("jump");
            Draw(gpu, scene, 6);
            bool isPlaying = character.IsPlayingOnce;
            float high = Lift(character);
            Draw(gpu, scene, 12);

            //Assert
            isPlaying.Should().BeTrue();
            high.Should().BeGreaterThan(1.9f);
            character.IsPlayingOnce.Should().BeFalse();
            character.PlayingClip.Should().Be("idle");
            Lift(character).Should().BeApproximately(0f, 1e-3f);
        }

        scene.Unload(gpu.Context);
    }

    [Fact]
    public void a_clip_played_once_goes_on_when_it_is_also_the_next_one()
    {
        //Arrange
        using var gpu = new TestGraphics();
        (TestScene scene, Character3D character) = SceneWith(gpu, "idle", "walk", "jump");
        character.Clip = "jump";
        character.PlayOnce("jump");

        //Act
        Draw(gpu, scene, 18);
        bool isPlayingOnce = character.IsPlayingOnce;
        float time = character.Instance!.Animation.FindState(2).Time;
        Draw(gpu, scene, 1);

        //Assert
        isPlayingOnce.Should().BeFalse();
        character.PlayingClip.Should().Be("jump");
        character.Instance!.Animation.FindState(2).Time.Should().NotBe(time);
        scene.Unload(gpu.Context);
    }

    [Fact]
    public void carried_things_go_and_turn_and_disappear_with_the_character()
    {
        //Arrange
        using var gpu = new TestGraphics();
        (TestScene scene, Character3D character) = SceneWith(gpu, "idle");
        var lamp = new SceneObject(TestGraphics.Box(Vector3.One));
        CarriedThing carried = character.Carry(lamp, new Vector3(1f, 0.5f, 2f), 0.25f);

        //Act
        character.MoveTo(new GroundPose(new Vector2(10f, 20f), MathF.PI / 2f, 0f, 3f));
        Draw(gpu, scene, 1);
        int drawn = scene.ModelsDrawn;
        character.IsVisible = false;
        Draw(gpu, scene, 1);

        //Assert - it looks along +X, so its right is +Z.
        Vector3.Distance(lamp.Position, new Vector3(12f, 3.5f, 21f)).Should().BeLessThan(1e-4f);
        lamp.Heading.Should().BeApproximately((MathF.PI / 2f) + 0.25f, 1e-6f);
        lamp.Instance.Should().NotBeNull();
        drawn.Should().BeLessThanOrEqualTo(2);
        scene.ModelsDrawn.Should().Be(0);
        character.Carried.Should().ContainSingle().Which.Should().BeSameAs(carried);
        character.PutDown(lamp).Should().BeTrue();
        character.PutDown(lamp).Should().BeFalse();
        scene.Unload(gpu.Context);
    }

    [Fact]
    public void nobody_carries_itself()
    {
        //Arrange
        var character = new Character3D();

        //Act
        Action carry = () => character.Carry(character, Vector3.Zero);

        //Assert
        carry.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void a_character_goes_smoothly_between_two_steps()
    {
        //Arrange
        var character = new Character3D();

        //Act
        character.MoveBetween(new GroundPose(Vector2.Zero, 0f), new GroundPose(new Vector2(4f, 2f), 1f, 3f), 0.25f);

        //Assert
        character.Position.Should().Be(new Vector3(1f, 0f, 0.5f));
        character.Heading.Should().Be(0.25f);
        character.Speed.Should().Be(3f);
    }

    [Fact]
    public void a_thing_stands_on_its_foot_in_the_wanted_size()
    {
        //Arrange
        using var gpu = new TestGraphics();
        var scene = new TestScene();
        ModelSource post = ModelSource.Create("post", graphics =>
        {
            var geometry = new ModelGeometry();
            geometry.AddPost(-1f, 1f, 3f, 3f, 4, Vector3.One);
            return geometry.ToModel(graphics, "post");
        });
        var high = new SceneObject(post) { Height = 4f, Position = new Vector3(1f, 2f, 3f) };
        var wide = new SceneObject(post) { Size = 3f, Scale = 2f };
        var placed = new SceneObject(post) { Transform = Matrix4x4.CreateTranslation(0f, 7f, 0f) };
        scene.Objects.AddRange([high, wide, placed]);
        scene.Load(gpu.Context);

        //Act
        gpu.Draw(scene);
        Vector3 foot = Vector3.Transform(new Vector3(0f, -1f, 0f), high.Instance!.World);
        Vector3 top = Vector3.Transform(new Vector3(0f, 1f, 0f), high.Instance.World);
        Vector3 side = Vector3.Transform(new Vector3(3f, -1f, 0f), wide.Instance!.World);

        //Assert
        Vector3.Distance(foot, new Vector3(1f, 2f, 3f)).Should().BeLessThan(1e-4f);
        Vector3.Distance(top, new Vector3(1f, 6f, 3f)).Should().BeLessThan(1e-4f);
        side.X.Should().BeApproximately(3f, 1e-4f);
        placed.Instance!.World.Translation.Y.Should().Be(7f);
        scene.Unload(gpu.Context);
    }
}
