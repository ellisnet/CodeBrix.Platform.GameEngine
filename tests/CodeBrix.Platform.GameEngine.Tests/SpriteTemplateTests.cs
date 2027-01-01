using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.Platform.GameEngine.Drawing;
using CodeBrix.Platform.GameEngine.Drawing.Animation;
using CodeBrix.Platform.GameEngine.Drawing.Sprites;
using CodeBrix.Platform.GameEngine.Drawing.Tilesheets;
using CodeBrix.Platform.GameEngine.Navigation;
using CodeBrix.Platform.GameEngine.Physics.Collisions;
using CodeBrix.Platform.GameEngine.Scenes;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Platform.GameEngine.Tests; //was previously: Gondwana.Tests.Drawing.Sprites;

/// <summary>
/// A sprite made from a template has the values of the template and is independent of it, and a template that
/// cannot be used leaves nothing behind.
/// </summary>
public class SpriteTemplateTests : IDisposable
{
    private readonly Tilesheet _sheet;
    private readonly Scene _scene = new();
    private readonly SceneLayer _layer;

    /// <summary>Creates a sheet of two frames and a layer.</summary>
    public SpriteTemplateTests()
    {
        _sheet = TilesheetRegistry.Instance.LoadFromBitmap($"template-{Guid.NewGuid():N}", new GfxBitmap(32, 16));
        _sheet.DefaultRegion.TileSize = new Size(16, 16);
        _layer = _scene.AddLayer(8, 8, 32, 24);
    }

    /// <summary>Clears the global registries.</summary>
    public void Dispose()
    {
        SpriteManager.Instance.ClearImmediate();
        Tile.TilesAnimating.Clear();
        Cycle.ClearAllAnimationCycles();
        Scene.ClearAllScenes();
        TilesheetRegistry.Instance.Clear();
        GC.SuppressFinalize(this);
    }

    private Cycle NewCycle(string key) => new(
        new FrameSequence([new Frame(_sheet, 1, 0), new Frame(_sheet, 0, 0)]) { SequenceCycleType = CycleType.Repeating }, 0.1, key);

    private static AnimationStateMachine NewStateMachine(string cycleKey) => new(new()
    {
        Key = "template",
        DefaultState = "idle",
        States = [new() { Name = "idle" }, new() { Name = "walk", AnimationKey = cycleKey }]
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_empty_template_makes_a_sprite_like_any_other(bool sizeToLayer)
    {
        //Arrange
        bool before = SpriteManager.Instance.SizeNewSpritesToSceneLayer;
        SpriteManager.Instance.SizeNewSpritesToSceneLayer = sizeToLayer;
        var frame = new Frame(_sheet, 0, 0);
        frame.CollisionType = TileCollisionType.Trigger;
        frame.CollisionAdjust = new CollisionAdjust(1, 2, 3, 4);

        try
        {
            //Act
            var expected = SpriteManager.Instance.CreateSprite(_layer, frame);
            var sprite = SpriteManager.Instance.CreateSprite(new SpriteTemplate { Frame = frame }, _layer, Vector2.Zero);

            //Assert
            Values(sprite).Should().Be(Values(expected));
            sprite.CollisionType.Should().Be(TileCollisionType.Trigger);
        }
        finally
        {
            SpriteManager.Instance.SizeNewSpritesToSceneLayer = before;
        }
    }

    private static string Values(Sprite sprite) => string.Join("; ",
        sprite.CurrentFrame.XTile, sprite.GetPosition(), sprite.RenderSize, sprite.Visible, sprite.ZOrder, sprite.Rotation,
        sprite.HorizAlign, sprite.VertAlign, sprite.NudgeX, sprite.NudgeY, sprite.EnableFog, sprite.CollisionProfileName,
        sprite.NavigationProfileName, sprite.CollisionType, sprite.CollisionTypeByFrame, sprite.AdjustCollisionArea,
        sprite.AdjustCollisionAreaByFrame, sprite.CollisionsEnabled, sprite.TileAnimator.IsCycling, sprite.CurrentState);

    [Fact]
    public void The_sprite_has_all_values_of_the_template_and_stays_independent_of_it()
    {
        //Arrange
        _scene.NavigationProfiles.Define("walker", new NavigationProfile());
        var template = new SpriteTemplate
        {
            Frame = new Frame(_sheet, 1, 0),
            RenderSize = new Size(23, 45),
            Visible = true,
            ZOrder = 3,
            Rotation = -90,
            HorizAlign = HorizontalAlignment.Right,
            VertAlign = VerticalAlignment.Middle,
            NudgeX = 2,
            NudgeY = -3,
            EnableFog = true,
            CollisionProfileName = CollisionProfileNames.Projectile,
            NavigationProfileName = "walker",
            CollisionType = TileCollisionType.Trigger,
            AdjustCollisionArea = new CollisionAdjust(1, 2, 3, 4)
        };

        //Act
        var sprite = SpriteManager.Instance.CreateSprite(template, _layer, new Vector2(2.5f, 3), "guard");
        var larger = SpriteManager.Instance.CreateSprite(template with { RenderSize = new Size(60, 70) }, _layer, Vector2.Zero);
        template.RenderSize = new Size(1, 1);
        template.Visible = false;
        larger.Rotation = 45;

        //Assert
        (sprite.Nickname, sprite.SceneLayer, sprite.GetPosition()).Should().Be(("guard", _layer, new Vector2(2.5f, 3)));
        (sprite.CurrentFrame.XTile, sprite.RenderSize, sprite.Visible, sprite.ZOrder, sprite.Rotation)
            .Should().Be((1, new Size(23, 45), true, 3, 270f));
        (sprite.HorizAlign, sprite.VertAlign, sprite.NudgeX, sprite.NudgeY, sprite.EnableFog)
            .Should().Be((HorizontalAlignment.Right, VerticalAlignment.Middle, 2, -3, true));
        (sprite.CollisionProfileName, sprite.NavigationProfileName).Should().Be((CollisionProfileNames.Projectile, "walker"));
        (sprite.CollisionType, sprite.CollisionsEnabled, sprite.AdjustCollisionArea)
            .Should().Be((TileCollisionType.Trigger, true, new CollisionAdjust(1, 2, 3, 4)));
        _layer.ColliderRegistry.DynamicColliders.Should().Contain(sprite.Collider!);
        larger.RenderSize.Should().Be(new Size(60, 70));
    }

    [Fact]
    public void A_collision_type_of_None_switches_off_that_of_the_frame()
    {
        //Arrange
        var frame = new Frame(_sheet, 0, 0);
        frame.CollisionType = TileCollisionType.Blocking;

        //Act
        var sprite = SpriteManager.Instance.CreateSprite(
            new SpriteTemplate { Frame = frame, CollisionType = TileCollisionType.None }, _layer, Vector2.Zero);

        //Assert
        sprite.CollisionsEnabled.Should().BeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Each_sprite_plays_its_own_copy_of_the_cycle(bool start)
    {
        //Arrange
        var cycle = NewCycle("template.walk");
        var template = new SpriteTemplate { Frame = new Frame(_sheet, 0, 0), AnimationKey = "template.walk", StartAnimation = start };

        //Act
        var first = SpriteManager.Instance.CreateSprite(template, _layer, Vector2.Zero);
        var second = SpriteManager.Instance.CreateSprite(template, _layer, Vector2.Zero);

        //Assert
        first.TileAnimator.IsCycling.Should().Be(start);
        first.CurrentFrame.XTile.Should().Be(start ? 1 : 0);
        first.TileAnimator.CurrentCycle.CycleKey.Should().Be("template.walk");
        first.TileAnimator.CurrentCycle.Should().NotBeSameAs(cycle).And.NotBeSameAs(second.TileAnimator.CurrentCycle);
    }

    [Theory]
    [InlineData(null, "idle", false)]
    [InlineData("WALK", "walk", true)]
    public void A_template_can_bind_a_state_machine(string? initialState, string state, bool playing)
    {
        //Arrange
        NewCycle("template.walk");
        var template = new SpriteTemplate { StateMachine = NewStateMachine("template.walk"), InitialState = initialState };

        //Act
        var sprite = SpriteManager.Instance.CreateSprite(template, _layer, Vector2.Zero);

        //Assert
        (sprite.CurrentState, sprite.TileAnimator.IsCycling).Should().Be((state, playing));
    }

    [Fact]
    public void SpriteCreated_sees_the_finished_sprite_and_can_refuse_it()
    {
        //Arrange
        NewCycle("template.walk");
        var template = new SpriteTemplate
        {
            Frame = new Frame(_sheet, 0, 0), AnimationKey = "template.walk", Visible = true, CollisionType = TileCollisionType.Blocking
        };
        var seen = new List<(bool, bool, Vector2, string?)>();
        void See(Sprite sprite) => seen.Add((sprite.Visible, sprite.TileAnimator.IsCycling, sprite.GetPosition(), sprite.Nickname));
        void Refuse(Sprite sprite) => throw new InvalidOperationException("refused");
        SpriteManager.Instance.SpriteCreated += See;
        SpriteManager.Instance.SpriteCreated += Refuse;

        try
        {
            //Act
            Action act = () => SpriteManager.Instance.CreateSprite(template, _layer, new Vector2(2, 3), "guard");

            //Assert
            act.Should().Throw<InvalidOperationException>();
            seen.Should().Equal((true, true, new Vector2(2, 3), "guard"));
            NothingIsLeft();
        }
        finally
        {
            SpriteManager.Instance.SpriteCreated -= See;
            SpriteManager.Instance.SpriteCreated -= Refuse;
        }
    }

    private void NothingIsLeft()
    {
        SpriteManager.Instance.AllSprites.Should().BeEmpty();
        Tile.TilesAnimating.Should().BeEmpty();
        _layer.ColliderRegistry.DynamicColliders.Should().BeEmpty();
    }

    [Fact]
    public void A_template_that_cannot_be_used_leaves_nothing_behind()
    {
        //Arrange
        NewCycle("template.walk");
        var machine = NewStateMachine("template.walk");
        var good = new SpriteTemplate { Frame = new Frame(_sheet, 0, 0), CollisionType = TileCollisionType.Blocking };
        (SpriteTemplate Template, Type Error)[] cases =
        [
            (good with { AnimationKey = "missing" }, typeof(ArgumentException)),
            (good with { AnimationKey = "template.walk", StateMachine = machine }, typeof(ArgumentException)),
            (good with { StateMachine = machine, InitialState = "missing" }, typeof(ArgumentException)),
            (good with { Rotation = float.NaN }, typeof(ArgumentOutOfRangeException)),
            (good with { CollisionProfileName = "missing" }, typeof(KeyNotFoundException)),
            (good with { NavigationProfileName = "missing" }, typeof(KeyNotFoundException))
        ];

        //Act
        var errors = cases.Select(item =>
            Record.Exception(() => SpriteManager.Instance.CreateSprite(item.Template, _layer, Vector2.Zero))?.GetType()).ToArray();
        var position = Record.Exception(() => SpriteManager.Instance.CreateSprite(good, _layer, new Vector2(float.NaN, 0)));

        //Assert
        errors.Should().Equal(cases.Select(item => (Type?)item.Error));
        position.Should().BeOfType<ArgumentOutOfRangeException>();
        NothingIsLeft();
    }
}
