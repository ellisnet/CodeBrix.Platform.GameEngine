using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Numerics;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.Platform.GameEngine.Drawing;
using CodeBrix.Platform.GameEngine.Drawing.Direct;
using CodeBrix.Platform.GameEngine.Drawing.Sprites;
using CodeBrix.Platform.GameEngine.Rendering.Backbuffers;
using CodeBrix.Platform.GameEngine.Rendering.Views;
using CodeBrix.Platform.GameEngine.Scenes;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Platform.GameEngine.Tests;

/// <summary>
/// Covers the order in which things with the same z-order are drawn: tiles and sprites first, then direct
/// drawings, each in the order of creation. Every test makes many pairs, because the order used to follow a
/// random identifier and one pair is right by chance half the time.
/// </summary>
public class DrawOrderTests : IDisposable
{
    private const int Pairs = 50;

    private readonly TestRenderSurfaceHost _host = new();

    /// <summary>Disposes everything this fixture registered with the process-global registries.</summary>
    public void Dispose()
    {
        foreach (var drawing in DirectDrawingManager.Instance.DirectDrawings.Where(d => ReferenceEquals(d.RenderSurfaceHost, _host)))
            drawing.Dispose();

        SpriteManager.Instance.ClearImmediate();
        Scene.ClearAllScenes();
        _host.Dispose();
        GC.SuppressFinalize(this);
    }

    private SceneLayer AddLayer(bool wrapped = false)
    {
        SceneLayer layer = _host.Scene.AddLayer(columnCount: 4, rowCount: 4, width: 32, height: 32);
        layer.WrapHorizontally = wrapped;
        layer.WrapVertically = wrapped;
        return layer;
    }

    private View AddView(int zOrder = 0)
    {
        View[] before = [.. _host.ViewManager.Views];
        _host.ViewManager.AddView(new Rectangle(0, 0, 128, 128), zOrder: zOrder);
        return _host.ViewManager.Views.Single(view => !before.Contains(view));
    }

    private static List<IDrawable> OwnersInDrawOrder(SceneLayer layer, Rectangle worldRect) =>
        [.. layer.GetDrawablesInWorldRect(worldRect).Select(d => d is WrappedDrawable image ? image.Owner : d)];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void the_fill_of_every_health_bar_is_drawn_after_its_background(bool wrapped)
    {
        //Arrange
        SceneLayer layer = AddLayer(wrapped);
        var bars = new List<HealthBar>();
        for (int i = 0; i < Pairs; i++)
        {
            Sprite sprite = SpriteManager.Instance.CreateSprite(layer, default);
            sprite.RenderSize = new Size(16, 16);
            sprite.SetPosition(new Vector2(1, 2));
            bars.Add(new HealthBar(_host, sprite, 100f, new Size(48, 9)));
        }

        //Act
        List<IDrawable> order = OwnersInDrawOrder(layer, new Rectangle(0, 0, 128, 128));

        //Assert
        foreach (HealthBar bar in bars)
        {
            int background = order.IndexOf(bar.Children[0]);
            int fill = order.IndexOf(bar.Children[1]);

            background.Should().BeGreaterThanOrEqualTo(0);
            order.LastIndexOf(bar.Children[0]).Should().BeLessThan(fill);
        }
    }

    [Fact]
    public void a_full_health_bar_shows_its_fill_colour()
    {
        //Arrange
        SceneLayer layer = AddLayer();
        View view = AddView();
        Sprite sprite = SpriteManager.Instance.CreateSprite(layer, default);
        sprite.RenderSize = new Size(16, 16);
        sprite.SetPosition(new Vector2(1, 2));
        using var buffer = new BitmapBackbuffer(128, 128);

        for (int i = 0; i < Pairs; i++)
        {
            using var bar = new HealthBar(_host, sprite, 100f, new Size(48, 9));
            Rectangle bounds = ((DirectDrawingBase)bar.Children[0]).WorldBounds;

            //Act
            buffer.DrawDrawables(view, layer.GetDrawablesInWorldRect(bounds), new Rectangle(0, 0, 128, 128));

            //Assert
            using GfxImage image = buffer.Snapshot();
            using GfxBitmap bitmap = GfxBitmap.FromImage(image);
            GfxColor middle = bitmap.GetPixel(bounds.X + (bounds.Width / 2), bounds.Y + (bounds.Height / 2));
            ((int)middle.Green).Should().BeCloseTo(bar.FillColor.G, 12); // the background lets a little through
        }
    }

    [Theory]
    [InlineData(DirectDrawingMode.SceneLayer)]
    [InlineData(DirectDrawingMode.View)]
    public void overlapping_parts_of_a_composite_are_drawn_in_order_of_creation(DirectDrawingMode mode)
    {
        //Arrange
        SceneLayer layer = AddLayer();
        View view = AddView();
        var composite = new DirectComposite(_host, mode);
        for (int i = 0; i < Pairs; i++)
        {
            var bounds = new Rectangle(8 + (i % 4), 8, 40, 40);
            composite.Add(mode == DirectDrawingMode.View
                ? new DirectRectangle(Color.Red, _host, view, bounds)
                : new DirectRectangle(Color.Red, _host, layer, bounds));
        }

        composite.SetZOrder(7);

        //Act
        List<IDrawable> order = mode == DirectDrawingMode.View
            ? [.. DirectDrawingManager.Instance.GetDrawingsForView(view)]
            : [.. OwnersInDrawOrder(layer, new Rectangle(0, 0, 64, 64)).OfType<DirectDrawingBase>()];

        //Assert
        order.SequenceEqual(composite.Children).Should().BeTrue();
    }

    [Fact]
    public void nicknames_do_not_change_the_order_of_creation()
    {
        //Arrange
        View view = AddView();
        var first = new DirectRectangle(Color.Red, _host, view, new Rectangle(0, 0, 8, 8), "z-first");
        var second = new DirectRectangle(Color.Red, _host, view, new Rectangle(0, 0, 8, 8), "a-second");

        //Act
        IReadOnlyList<DirectDrawingBase> order = DirectDrawingManager.Instance.GetDrawingsForView(view);

        //Assert
        order.SequenceEqual([first, second]).Should().BeTrue();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void drawings_lie_on_the_tiles_and_sprites_of_the_same_z_order(bool wrapped)
    {
        //Arrange - a tile has the z-order 0 and a new sprite 1; every sprite is newer than one half of the
        //drawings and older than the other half
        SceneLayer layer = AddLayer(wrapped);
        for (int i = 0; i < Pairs; i++)
        {
            _ = new DirectRectangle(Color.Red, _host, layer, new Rectangle(8, 8, 40, 40)) { ZOrder = 0 };
            _ = new DirectRectangle(Color.Red, _host, layer, new Rectangle(8, 8, 40, 40)) { ZOrder = 1 };
            CreateSprite(layer, $"sprite-{i}");
        }

        //Act
        List<IDrawable> order = OwnersInDrawOrder(layer, new Rectangle(0, 0, 128, 128));

        //Assert
        List<string> groups = [];
        foreach (IDrawable drawable in order)
        {
            string group = $"{(drawable is SceneLayerTile ? "tile" : drawable is Sprite ? "sprite" : "drawing")} {drawable.ZOrder}";
            if (groups.LastOrDefault() != group)
                groups.Add(group);
        }

        string.Join(", ", groups).Should().Be("tile 0, drawing 0, sprite 1, drawing 1");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void sprites_at_the_same_place_are_drawn_in_order_of_creation(bool wrapped)
    {
        //Arrange
        SceneLayer layer = AddLayer(wrapped);
        List<Sprite> sprites = CreateSpritesAtOnePlace(layer);

        //Act
        List<IDrawable> order = OwnersInDrawOrder(layer, new Rectangle(32, 32, 32, 32));

        //Assert
        order.OfType<Sprite>().Distinct().SequenceEqual(sprites).Should().BeTrue();
    }

    [Fact]
    public void sprites_at_the_same_place_keep_their_order_when_a_state_is_loaded()
    {
        //Arrange - the registry does not keep the order of creation when a sprite is disposed: the last one
        //takes its place
        SceneLayer layer = AddLayer();
        List<Sprite> sprites = CreateSpritesAtOnePlace(layer);
        SpriteManager.Instance._spriteList.Reverse();
        string[] expected = [.. sprites.Select(sprite => sprite.Nickname!)];
        string path = Path.Combine(Path.GetTempPath(), $"ge_draworder_{Guid.NewGuid():N}.json");

        try
        {
            //Act
            new EngineState().SaveToFile(path);
            EngineState.LoadFromFile(path);
            SceneLayer loaded = SpriteManager.Instance.AllSprites[0].SceneLayer;
            List<IDrawable> order = OwnersInDrawOrder(loaded, new Rectangle(32, 32, 32, 32));

            //Assert
            order.OfType<Sprite>().Select(sprite => sprite.Nickname!).SequenceEqual(expected).Should().BeTrue();
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void views_with_the_same_z_order_keep_the_order_in_which_they_were_added()
    {
        //Arrange
        View back = AddView(zOrder: -1);
        var added = new List<View>();

        //Act
        for (int i = 0; i < Pairs; i++)
            added.Add(AddView());

        View front = AddView(zOrder: 1);

        //Assert
        _host.ViewManager.Views.SequenceEqual([back, .. added, front]).Should().BeTrue();
    }

    private static List<Sprite> CreateSpritesAtOnePlace(SceneLayer layer)
    {
        var sprites = new List<Sprite>();
        for (int i = 0; i < Pairs; i++)
            sprites.Add(CreateSprite(layer, $"sprite-{i}"));

        return sprites;
    }

    private static Sprite CreateSprite(SceneLayer layer, string nickname)
    {
        Sprite sprite = SpriteManager.Instance.CreateSprite(layer, default, nickname);
        sprite.RenderSize = new Size(16, 16);
        sprite.SetPosition(new Vector2(1, 1));
        sprite.Visible = true;
        return sprite;
    }
}
