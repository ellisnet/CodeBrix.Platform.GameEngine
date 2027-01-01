using System;
using System.Drawing;
using System.Linq;
using CodeBrix.Platform.GameEngine.Drawing.Sprites;
using CodeBrix.Platform.GameEngine.Scenes;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Platform.GameEngine.Tests; //CodeBrix (not from Gondwana)

/// <summary>
/// The depth of a layer decides the drawing order at any time, and properties of layers, tiles and sprites
/// report and redraw only when their value changes.
/// </summary>
public class UnchangedValueTests : IDisposable
{
    private readonly Scene _scene = new();

    /// <summary>Makes this thread the engine thread, which collects what has to be drawn again.</summary>
    public UnchangedValueTests() => Engine.Instance.EngineDispatcher.BindToCurrentThread();

    /// <summary>Clears the global registries.</summary>
    public void Dispose()
    {
        SpriteManager.Instance.ClearImmediate();
        Scene.ClearAllScenes();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void VisibleSceneLayers_follows_a_depth_that_changes_after_the_order_was_asked_for()
    {
        //Arrange
        var back = _scene.AddLayer(2, 2, zOrder: 1);
        var front = _scene.AddLayer(2, 2, zOrder: 2);
        var before = _scene.VisibleSceneLayers.ToArray();
        _scene.FullRefreshNeeded = false;

        //Act
        back.ZOrder = 3;

        //Assert
        before.Should().Equal(back, front);
        _scene.VisibleSceneLayers.Should().Equal(front, back);
        _scene.FullRefreshNeeded.Should().BeTrue();
    }

    [Fact]
    public void A_layer_reports_a_change_once_and_an_unchanged_value_never()
    {
        //Arrange
        var layer = _scene.AddLayer(2, 2);
        int events = 0;
        layer.ZOrderChanged += _ => events++;
        layer.ParallaxChanged += _ => events++;
        layer.VisibleChanged += _ => events++;
        layer.SceneLayerTileSizeChanged += _ => events++;
        layer.WrappingChanged += _ => events++;
        layer.ShowGridLinesChanged += _ => events++;
        layer.ShowCollisionBoxesChanged += _ => events++;
        var changes = new Action[]
        {
            () => layer.ZOrder = 5,
            () => layer.Parallax = 0.5f,
            () => layer.Visible = false,
            () => layer.TileWidth = 48,
            () => layer.TileHeight = 24,
            () => layer.SetTileSize(50, 24),
            () => layer.WrapHorizontally = true,
            () => layer.WrapVertically = true,
            () => layer.ShowGridLines = true,
            () => layer.ShowCollisionBoxes = true
        };

        foreach (var change in changes)
        {
            //Act
            events = 0;
            _scene.FullRefreshNeeded = false;
            change();
            var (first, firstRefresh) = (events, _scene.FullRefreshNeeded);
            _scene.FullRefreshNeeded = false;
            change();

            //Assert
            first.Should().Be(1);
            firstRefresh.Should().BeTrue();
            events.Should().Be(1);
            _scene.FullRefreshNeeded.Should().BeFalse();
        }
    }

    [Fact]
    public void A_tile_is_drawn_again_only_for_a_new_value()
    {
        //Arrange
        var layer = _scene.AddLayer(2, 2);
        var tile = layer[1, 1]!;

        //Act and Assert
        AssertDrawnOnce(layer, () => tile.Visible = false);
        AssertDrawnOnce(layer, () => tile.EnableFog = true);
    }

    [Fact]
    public void A_sprite_is_drawn_again_and_reports_only_for_a_new_value()
    {
        //Arrange
        var layer = _scene.AddLayer(4, 4);
        var sprite = SpriteManager.Instance.CreateSprite(layer, default);
        sprite.RenderSize = new Size(16, 16);
        int events = 0;
        sprite.VisualBoundsChanged += _ => events++;
        var changes = new (Action Change, int Events)[]
        {
            (() => sprite.HorizAlign = HorizontalAlignment.Left, 1),
            (() => sprite.VertAlign = VerticalAlignment.Top, 1),
            (() => sprite.NudgeX = 3, 1),
            (() => sprite.NudgeY = 4, 1),
            (() => sprite.RenderSize = new Size(20, 20), 1),
            (() => sprite.ZOrder = 7, 0),
            (() => sprite.Visible = true, 0)
        };

        foreach (var (change, expected) in changes)
        {
            //Act and Assert
            events = 0;
            AssertDrawnOnce(layer, change, "change " + Array.IndexOf(changes, (change, expected)));
            events.Should().Be(expected);
        }
    }

    [Fact]
    public void A_depth_below_the_lowest_one_of_a_sprite_changes_nothing()
    {
        //Arrange
        var layer = _scene.AddLayer(4, 4);
        var sprite = SpriteManager.Instance.CreateSprite(layer, default);
        sprite.RenderSize = new Size(16, 16);
        sprite.ZOrder = 1;
        layer.RefreshQueue.ClearRefreshQueue();

        //Act
        sprite.ZOrder = -5;

        //Assert
        sprite.ZOrder.Should().Be(1);
        layer.RefreshQueue.IsDirty.Should().BeFalse();
    }

    private static void AssertDrawnOnce(SceneLayer layer, Action change, string described = "the value is new")
    {
        layer.RefreshQueue.ClearRefreshQueue();
        change();
        layer.RefreshQueue.IsDirty.Should().BeTrue(described);
        layer.RefreshQueue.ClearRefreshQueue();
        change();
        layer.RefreshQueue.IsDirty.Should().BeFalse();
    }
}
