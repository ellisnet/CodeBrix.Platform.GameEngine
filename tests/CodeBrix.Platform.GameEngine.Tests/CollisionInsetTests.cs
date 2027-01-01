using System;
using System.Collections.Generic;
using System.Drawing;
using CodeBrix.Platform.GameEngine.Drawing.Sprites;
using CodeBrix.Platform.GameEngine.Physics.Collisions;
using CodeBrix.Platform.GameEngine.Scenes;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Platform.GameEngine.Tests;

/// <summary>
/// Collision insets that use up a whole tile: the collision area becomes empty instead of negative, and
/// a tile with an empty collision area takes no part in collisions.
/// </summary>
public class CollisionInsetTests : IDisposable
{
    private readonly Scene _scene = new();

    /// <summary>Clears the global sprite and scene registries this fixture populated.</summary>
    public void Dispose()
    {
        SpriteManager.Instance.ClearImmediate();
        Scene.ClearAllScenes();
        GC.SuppressFinalize(this);
    }

    private static Sprite CreateSprite(SceneLayer layer, CollisionAdjust insets)
    {
        var sprite = SpriteManager.Instance.CreateSprite(layer, default);
        sprite.Visible = true;
        sprite.CollisionsEnabled = true;
        sprite.AdjustCollisionArea = insets;

        return sprite;
    }

    [Theory]
    [InlineData(40, 0, 0, 0, 10, 60, 32, 0)]
    [InlineData(0, 0, 20, 20, 30, 20, 0, 32)]
    [InlineData(20, 20, 20, 20, 30, 40, 0, 0)]
    public void ApplyTo_gives_an_empty_rectangle_for_insets_larger_than_the_tile(
        int top, int bottom, int left, int right, int x, int y, int width, int height)
    {
        //Arrange
        var insets = new CollisionAdjust(top, bottom, left, right);

        //Act
        var area = insets.ApplyTo(new Rectangle(10, 20, 32, 32));

        //Assert
        area.Should().Be(new Rectangle(x, y, width, height));
    }

    [Fact]
    public void ApplyTo_still_expands_and_insets_as_before()
    {
        //Arrange
        var insets = new CollisionAdjust(top: -2, bottom: 4, left: 3, right: -5);

        //Act
        var area = insets.ApplyTo(new Rectangle(10, 20, 32, 32));

        //Assert
        area.Should().Be(Rectangle.FromLTRB(13, 18, 47, 48));
    }

    [Fact]
    public void Resolve_ignores_a_sprite_whose_insets_are_larger_than_its_tile()
    {
        //Arrange
        var layer = _scene.AddLayer(columnCount: 4, rowCount: 4, width: 32, height: 32, zOrder: 0);
        var empty = CreateSprite(layer, new CollisionAdjust(top: 20, bottom: 20, left: 20, right: 20));
        var solid = CreateSprite(layer, CollisionAdjust.None);
        var before = (empty.GetPosition(), solid.GetPosition());

        //Act
        Action act = layer.CollisionResolver.Resolve;

        //Assert
        act.Should().NotThrow();
        (empty.GetPosition(), solid.GetPosition()).Should().Be(before);
    }

    [Fact]
    public void QueryAabb_does_not_find_a_tile_with_an_empty_collision_area()
    {
        //Arrange - the empty area is a vertical line in the middle of the searched area.
        var layer = _scene.AddLayer(columnCount: 4, rowCount: 4, width: 32, height: 32, zOrder: 0);
        CreateSprite(layer, new CollisionAdjust(top: 0, bottom: 0, left: 16, right: 16));
        var results = new List<ICollider>();

        //Act
        layer.ColliderRegistry.QueryAabb(new Aabb(0, 0, 32, 32), ~0, ~0, results);

        //Assert
        results.Should().BeEmpty();
    }
}
