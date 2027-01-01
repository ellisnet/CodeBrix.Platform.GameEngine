using System;
using System.Drawing;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.Platform.GameEngine.Drawing;
using CodeBrix.Platform.GameEngine.Drawing.Sprites;
using CodeBrix.Platform.GameEngine.Drawing.Tilesheets;
using CodeBrix.Platform.GameEngine.Physics.Collisions;
using CodeBrix.Platform.GameEngine.Scenes;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Platform.GameEngine.Tests;

/// <summary>
/// Collision insets are pixels of the picture: the collision area of a tile that is drawn larger or
/// smaller than its frame uses insets that are larger or smaller in the same proportion.
/// </summary>
public class CollisionInsetScaleTests : IDisposable
{
    private readonly Scene _scene = new();
    private readonly Tilesheet _sheet;

    /// <summary>Makes a tilesheet with two frames of 50 x 50 pixels.</summary>
    public CollisionInsetScaleTests()
    {
        _sheet = TilesheetRegistry.Instance.LoadFromBitmap($"insets-{Guid.NewGuid():N}", new GfxBitmap(100, 50));
        _sheet.DefaultRegion.TileSize = new Size(50, 50);
    }

    /// <summary>Clears the global registries this fixture populated.</summary>
    public void Dispose()
    {
        SpriteManager.Instance.ClearImmediate();
        Scene.ClearAllScenes();
        _sheet.Dispose();
        GC.SuppressFinalize(this);
    }

    private SceneLayer AddLayer(int width, int height) =>
        _scene.AddLayer(columnCount: 8, rowCount: 8, width: width, height: height, zOrder: 0);

    private Sprite CreateSprite(Size renderSize)
    {
        var sprite = SpriteManager.Instance.CreateSprite(AddLayer(50, 50), _sheet.GetFrame(0, 0));
        sprite.RenderSize = renderSize;

        return sprite;
    }

    private static Rectangle Inner(Rectangle bounds, int left, int top, int right, int bottom) =>
        Rectangle.FromLTRB(bounds.Left + left, bounds.Top + top, bounds.Right - right, bounds.Bottom - bottom);

    [Theory]
    [InlineData(50, 50, 4, 10, 6, 8)] // the size of the frame
    [InlineData(100, 100, 8, 20, 12, 16)] // enlarged
    [InlineData(25, 25, 2, 5, 3, 4)] // reduced
    [InlineData(100, 25, 8, 5, 12, 4)] // not proportional
    [InlineData(16, 16, 1, 3, 2, 3)] // rounded to the nearest pixel
    public void CollisionArea_of_a_sprite_scales_the_insets_to_the_drawn_size(
        int width, int height, int left, int top, int right, int bottom)
    {
        //Arrange
        var insets = new CollisionAdjust(top: 10, bottom: 8, left: 4, right: 6);
        var sprite = CreateSprite(new Size(width, height));

        //Act
        sprite.AdjustCollisionArea = insets;

        //Assert
        sprite.CollisionArea.Should().Be(Inner(sprite.DrawLocationWorld, left, top, right, bottom));
        sprite.AdjustCollisionArea.Should().Be(insets);
    }

    [Theory]
    [InlineData(10, 16, 3)]
    [InlineData(-10, 16, -3)]
    [InlineData(1, 25, 1)] // a half is rounded away from zero
    [InlineData(-1, 25, -1)]
    [InlineData(25, 29, 15)]
    [InlineData(-25, 29, -15)]
    [InlineData(7, 50, 7)]
    public void Scale_rounds_to_the_nearest_pixel_and_a_half_away_from_zero(int inset, int drawn, int expected)
    {
        //Arrange
        var insets = new CollisionAdjust(inset, inset, inset, inset);

        //Act
        var scaled = insets.Scale(new Size(50, 50), new Size(drawn, drawn));

        //Assert
        scaled.Should().Be(new CollisionAdjust(expected, expected, expected, expected));
    }

    [Fact]
    public void CollisionArea_of_a_tile_without_a_picture_uses_the_insets_as_they_are()
    {
        //Arrange
        var sprite = SpriteManager.Instance.CreateSprite(AddLayer(32, 32), default);

        //Act
        sprite.AdjustCollisionArea = new CollisionAdjust(top: 4, bottom: 3, left: 2, right: 1);

        //Assert
        sprite.CollisionArea.Should().Be(Inner(sprite.DrawLocationWorld, 2, 4, 1, 3));
    }

    [Fact]
    public void CollisionArea_follows_a_size_that_changes_while_the_game_runs()
    {
        //Arrange
        var insets = new CollisionAdjust(top: 10, bottom: 10, left: 0, right: 0);
        var sprite = CreateSprite(new Size(50, 50));
        sprite.AdjustCollisionArea = insets;

        //Act
        sprite.ResizeTo(new Size(16, 16), 1f);
        sprite.AdvanceResize(0.5f);
        var halfWay = sprite.CollisionArea.Size;
        sprite.AdvanceResize(0.5f);
        var small = sprite.CollisionArea.Size;
        sprite.PulseTo(new Size(100, 100), 1f, 1f);
        sprite.AdvanceResize(1f);
        var peak = sprite.CollisionArea.Size;
        sprite.AdvanceResize(0.5f);
        var back = sprite.CollisionArea.Size;
        sprite.StopPulse();
        var stopped = sprite.CollisionArea.Size;

        //Assert
        halfWay.Should().Be(new Size(33, 19));
        small.Should().Be(new Size(16, 10));
        peak.Should().Be(new Size(100, 60));
        back.Should().Be(new Size(58, 34));
        stopped.Should().Be(new Size(16, 10));
        sprite.AdjustCollisionArea.Should().Be(insets);
    }

    [Fact]
    public void CollisionArea_scales_the_insets_of_a_region_and_those_of_a_frame()
    {
        //Arrange
        var ofRegion = new CollisionAdjust(top: 5, bottom: 5, left: 5, right: 5);
        var ofFrame = new CollisionAdjust(top: 20, bottom: 0, left: 10, right: 10);
        _sheet.DefaultRegion.CollisionAdjust = ofRegion;
        var frame = _sheet.GetFrame(1, 0);
        frame.CollisionAdjust = ofFrame;
        var layer = AddLayer(100, 100);

        //Act
        var fromRegion = SpriteManager.Instance.CreateSprite(layer, _sheet.GetFrame(0, 0));
        var fromFrame = SpriteManager.Instance.CreateSprite(layer, frame);

        //Assert
        fromRegion.CollisionArea.Should().Be(Inner(fromRegion.DrawLocationWorld, 10, 10, 10, 10));
        fromFrame.CollisionArea.Should().Be(Inner(fromFrame.DrawLocationWorld, 20, 40, 20, 0));
        _sheet.DefaultRegion.CollisionArea.Should().Be(new Rectangle(5, 5, 40, 40));
        frame.CollisionArea.Should().Be(new Rectangle(10, 20, 30, 30));
    }

    [Fact]
    public void CollisionArea_of_the_tiles_of_a_scaled_layer_follows_the_tile_size()
    {
        //Arrange
        var layer = AddLayer(50, 50);
        var tile = layer[2, 1]!;
        tile.CurrentFrame = _sheet.GetFrame(0, 0);
        tile.AdjustCollisionArea = new CollisionAdjust(top: 10, bottom: 8, left: 4, right: 6);

        //Act
        var before = tile.CollisionArea;
        layer.SetTileSize(100, 25);
        var after = tile.CollisionArea;

        //Assert
        before.Should().Be(Rectangle.FromLTRB(104, 60, 144, 92));
        after.Should().Be(Rectangle.FromLTRB(208, 30, 288, 46));
    }

    [Fact]
    public void CollisionArea_keeps_the_insets_of_a_tile_whose_overhang_makes_it_as_large_as_its_frame()
    {
        //Arrange - a frame of 50 x 50 on tiles of 50 x 30, with 20 pixels of it above the tile.
        _sheet.DefaultRegion.Overhang = new Spacing(0, 20, 0, 0);
        var tile = AddLayer(50, 30)[1, 1]!;
        tile.CurrentFrame = _sheet.GetFrame(0, 0);

        //Act
        tile.AdjustCollisionArea = new CollisionAdjust(top: 20, bottom: 2, left: 3, right: 4);

        //Assert
        tile.DrawLocationWorld.Size.Should().Be(new Size(50, 50));
        tile.CollisionArea.Should().Be(Inner(tile.DrawLocationWorld, 3, 20, 4, 2));
    }

    [Fact]
    public void Resolve_leaves_a_sprite_out_while_its_scaled_insets_use_it_up()
    {
        //Arrange - 25 of 50 pixels on each side leave nothing, at any drawn size.
        var sprite = CreateSprite(new Size(29, 29));
        sprite.CollisionsEnabled = true;
        sprite.AdjustCollisionArea = new CollisionAdjust(top: 25, bottom: 25, left: 0, right: 0);

        //Act
        Action act = sprite.SceneLayer.CollisionResolver.Resolve;

        //Assert
        act.Should().NotThrow();
        sprite.CollisionArea.Height.Should().Be(0);
    }
}
