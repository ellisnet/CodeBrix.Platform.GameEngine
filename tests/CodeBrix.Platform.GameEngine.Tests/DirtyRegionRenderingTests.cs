using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;
using System.Threading;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.Platform.GameEngine.Drawing.Direct;
using CodeBrix.Platform.GameEngine.Drawing.Direct.Particles;
using CodeBrix.Platform.GameEngine.Drawing.Sprites;
using CodeBrix.Platform.GameEngine.Drawing.Tilesheets;
using CodeBrix.Platform.GameEngine.Effects;
using CodeBrix.Platform.GameEngine.Rendering;
using CodeBrix.Platform.GameEngine.Rendering.Backbuffers;
using CodeBrix.Platform.GameEngine.Scenes;
using CodeBrix.Platform.GameEngine.Timers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Platform.GameEngine.Tests;

/// <summary>
/// Redrawing the changed areas of a scene must give the picture that a full refresh of the same scene gives:
/// no pixel drawn twice, which half-transparent content would show, and none left out.
/// </summary>
public class DirtyRegionRenderingTests : IDisposable
{
    private const int Width = 160;
    private const int Height = 120;

    private readonly List<IDisposable> _created = new();
    private readonly Scene _scene = new();
    private readonly RenderSurfaceHost<BitmapBackbuffer> _host;

    /// <summary>Makes an empty scene on a surface.</summary>
    public DirtyRegionRenderingTests()
    {
        Engine.Instance.EngineDispatcher.BindToCurrentThread();
        Engine.Instance.EngineDispatcher.Drain();
        _host = new RenderSurfaceHost<BitmapBackbuffer>(new SilentAdapter(Width, Height));
    }

    /// <summary>Clears everything that registered itself globally.</summary>
    public void Dispose()
    {
        SpriteManager.Instance.ClearImmediate();

        for (int i = _created.Count - 1; i >= 0; i--)
            _created[i].Dispose();

        _host.Dispose();
        _scene.Dispose();
        Scene.ClearAllScenes();
        GC.SuppressFinalize(this);
    }

    private DirectRectangle AddRectangle(SceneLayer layer, Color color, Rectangle bounds, int zOrder = 0)
    {
        var rectangle = new DirectRectangle(color, _host, layer, bounds) { ZOrder = zOrder };
        rectangle.SetFilled(true).SetStrokeWidth(0f); // half of a border lies outside the bounds
        _created.Add(rectangle);

        return rectangle;
    }

    private Tilesheet AddTilesheet()
    {
        var bitmap = new GfxBitmap(new GfxImageInfo(16, 16, GfxColorType.Rgba8888, GfxAlphaType.Premul));
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
                bitmap.SetPixel(x, y, new GfxColor((byte)(x * 16), (byte)(y * 16), 200, (byte)(80 + (x * 8))));

        var tilesheet = TilesheetFactory.FromBitmap("dirty-regions", bitmap);
        tilesheet.DefaultRegion.TileSize = new Size(16, 16);
        _created.Add(tilesheet);

        return tilesheet;
    }

    private GfxColor[] Render()
    {
        _host.RenderToBackbuffer(tick: 0);
        _host.Backbuffer.EndFrame();
        using var image = _host.Backbuffer.Snapshot();
        using var bitmap = GfxBitmap.FromImage(image);
        _host.Backbuffer.BeginFrame();

        return bitmap.Pixels;
    }

    private GfxColor[] RenderAll()
    {
        _scene.FullRefreshNeeded = true;

        return Render();
    }

    // One step of a colour channel is allowed: the drawing library rounds a blended line differently
    // when a clip cuts it. The sprites are not turned for the same reason: a clip that cuts a smoothed
    // slanted edge can change single pixels of it. Both also happen without the engine.
    private static string FirstDifference(GfxColor[] actual, GfxColor[] expected)
    {
        for (int i = 0; i < expected.Length; i++)
        {
            if (Math.Abs(actual[i].Red - expected[i].Red) > 1
                || Math.Abs(actual[i].Green - expected[i].Green) > 1
                || Math.Abs(actual[i].Blue - expected[i].Blue) > 1)
                return $"{i % Width},{i / Width}: {actual[i]} instead of {expected[i]}";
        }

        return "none";
    }

    [Theory]
    [InlineData(20, 20, 60, 60)] // contained in the larger one
    [InlineData(90, 60, 40, 40)] // overlapping
    [InlineData(100, 10, 30, 80)] // touching
    [InlineData(120, 70, 20, 20)] // apart
    public void Two_changed_areas_give_the_picture_of_a_full_refresh(int x, int y, int width, int height)
    {
        //Arrange - the small one is noted first, the large one after it.
        var layer = _scene.AddLayer(1, 1, Width, Height);
        _host.Bind(_scene, limitCameraToWorldBoundPx: false);
        var small = AddRectangle(layer, Color.FromArgb(100, 255, 0, 0), new Rectangle(x, y, width, height), zOrder: 2);
        var large = AddRectangle(layer, Color.FromArgb(128, 255, 255, 255), new Rectangle(0, 0, 100, 100), zOrder: 1);
        Render();

        //Act
        small.ForceRefresh();
        large.ForceRefresh();
        var actual = Render();
        var expected = RenderAll();

        //Assert
        FirstDifference(actual, expected).Should().Be("none");
    }

    [Fact]
    public void A_small_change_does_not_draw_a_half_transparent_neighbour_twice()
    {
        //Arrange
        var layer = _scene.AddLayer(1, 1, Width, Height);
        _host.Bind(_scene, limitCameraToWorldBoundPx: false);
        AddRectangle(layer, Color.FromArgb(128, 255, 255, 255), new Rectangle(0, 0, Width, Height), zOrder: 1);
        var small = AddRectangle(layer, Color.Red, new Rectangle(100, 60, 20, 20), zOrder: 2);
        Render();
        var before = RenderAll();

        //Act
        small.WorldBounds = new Rectangle(105, 60, 20, 20);
        var after = Render();

        //Assert
        after[(70 * Width) + 102].Should().Be(before[0]);
    }

    [Theory]
    [InlineData(1f, 1, "", false)]
    [InlineData(1f, 2, "", false)]
    [InlineData(1.37f, 1, "", false)]
    [InlineData(0.6f, 2, "", false)]
    [InlineData(2.5f, 1, "", false)]
    [InlineData(1f, 1, "fade", false)]
    [InlineData(1.37f, 2, "slide", false)]
    [InlineData(1f, 1, "erase", false)]
    [InlineData(1f, 1, "", true)]
    [InlineData(1.37f, 2, "fade", true)]
    public void Many_moving_things_give_the_picture_of_a_full_refresh(float zoom, int views, string effect, bool wrap)
    {
        //Arrange - half-transparent tiles, sprites and rectangles on three layers of different parallax.
        var random = new Random(20261231);
        var tilesheet = AddTilesheet();
        var layers = new[]
        {
            _scene.AddLayer(24, 20, 16, 16, zOrder: 0, parallax: 0.5f),
            _scene.AddLayer(24, 20, 16, 16, zOrder: 1, parallax: 1f),
            _scene.AddLayer(24, 20, 16, 16, zOrder: 2, parallax: 1.3f),
        };
        layers[1].WrapHorizontally = wrap;

        for (int x = 0; x < 24; x++)
            for (int y = 0; y < 20; y++)
                layers[1][x, y]!.CurrentFrame = tilesheet.GetFrame(0, 0);

        _host.Bind(_scene, limitCameraToWorldBoundPx: false);

        if (views == 2)
            _host.ViewManager.ConfigureVerticalSplit(zoom, zoom * 1.1f);
        else
            _host.ViewManager.Views[0].Viewport.SnapZoom(zoom);

        for (int i = 0; i < views; i++)
            _host.ViewManager.Views[i].Camera.SnapTo(new PointF(7.3f + (i * 11.9f), 4.6f));

        var rectangles = Enumerable.Range(0, 12)
            .Select(i => AddRectangle(layers[i % 3], Color.FromArgb(60 + (i * 12), i * 20, 255 - (i * 20), 128),
                new Rectangle(random.Next(150), random.Next(110), 5 + random.Next(40), 5 + random.Next(40)), i))
            .ToArray();
        var sprites = Enumerable.Range(0, 8)
            .Select(i => SpriteManager.Instance.CreateSprite(layers[i % 3], tilesheet.GetFrame(0, 0)))
            .ToArray();
        var overlay = new DirectRectangle(Color.FromArgb(90, 0, 255, 0), _host, _host.ViewManager.Views[0], new Rectangle(30, 30, 30, 20));
        overlay.SetFilled(true).SetStrokeWidth(0f);
        _created.Add(overlay);

        for (int i = 0; i < sprites.Length; i++)
        {
            sprites[i].RenderSize = new Size(16, 16);
            sprites[i].Visible = true;
        }

        if (effect.Length > 0)
        {
            _host.Effects.Run<DisplayEffect>(layers[1], effect switch
            {
                "fade" => new FadeOutEffect(1f),
                "slide" => new SlideOutEffect(EffectDirection.FromRightToLeft, 1f),
                _ => new EraseEffect(EffectDirection.FromTopToBottom, 1f),
            });
            _host.Effects.Advance(0.4f);
        }

        RenderAll();
        var differences = new List<string>();

        //Act
        for (int frame = 0; frame < 40; frame++)
        {
            foreach (var rectangle in rectangles.Where(_ => random.Next(3) == 0))
                rectangle.WorldBounds = new Rectangle(random.Next(150), random.Next(110), 5 + random.Next(40), 5 + random.Next(40));

            foreach (var sprite in sprites.Where(_ => random.Next(2) == 0))
                sprite.SetPosition(new Vector2(random.NextSingle() * 9f, random.NextSingle() * 7f));

            var actual = Render();
            var difference = FirstDifference(actual, RenderAll());

            if (difference != "none")
                differences.Add($"frame {frame}, {difference}");
        }

        //Assert
        differences.Should().BeEmpty();
    }

    private DirectRectangle AddBordered(bool inView, SceneLayer layer, Rectangle bounds, float zoom)
    {
        var rectangle = inView
            ? new DirectRectangle(Color.Yellow, _host, _host.ViewManager.Views[0], bounds)
            : new DirectRectangle(Color.Yellow, _host, layer,
                new Rectangle((int)(bounds.X / zoom), (int)(bounds.Y / zoom), (int)(bounds.Width / zoom), (int)(bounds.Height / zoom)));
        _created.Add(rectangle);

        return rectangle;
    }

    private static void Move(DirectRectangle rectangle, int x, int y, int width, int height)
    {
        rectangle.WorldBounds = new Rectangle(x, y, width, height);
        rectangle.ScreenBounds = new Rectangle(x, y, width, height);
    }

    [Theory]
    [InlineData(false, 1f)]
    [InlineData(false, 0.4f)]
    [InlineData(false, 2.3f)]
    [InlineData(true, 1f)]
    [InlineData(true, 0.4f)]
    [InlineData(true, 2.3f)]
    public void A_border_outside_the_bounds_leaves_nothing_behind(bool inView, float zoom)
    {
        //Arrange
        var layer = _scene.AddLayer(40, 30, 16, 16);
        _host.Bind(_scene, limitCameraToWorldBoundPx: false);
        _host.ViewManager.Views[0].Viewport.SnapZoom(zoom);
        var rectangle = AddBordered(inView, layer, new Rectangle(40, 40, 50, 30), zoom);
        var changes = new (string Name, Action Change)[]
        {
            ("nothing", () => { }),
            ("move", () => Move(rectangle, 50, 45, 40, 30)),
            ("wider border", () => rectangle.SetStrokeWidth(9f)),
            ("move with it", () => Move(rectangle, 30, 35, 40, 30)),
            ("border outside", () => rectangle.SetStrokeAlign(DirectRectangle.StrokeAlign.Outside)),
            ("resize", () => Move(rectangle, 30, 35, 21, 13)),
            ("border colour", () => rectangle.SetBorderColor(Color.Red)),
            ("round corners", () => rectangle.SetCornerRadius(5f)),
            ("filled", () => rectangle.SetFilled(true)),
            ("fill colour", () => rectangle.SetColor(Color.Blue)),
            ("dashes", () => rectangle.SetDashPattern(4f, 3f)),
            ("no dashes", () => rectangle.ClearDashPattern()),
            ("border inside", () => rectangle.SetStrokeAlign(DirectRectangle.StrokeAlign.Inside)),
            ("border centred", () => rectangle.SetStrokeAlign(DirectRectangle.StrokeAlign.Center)),
            ("thin border", () => rectangle.SetStrokeWidth(1f)),
            ("hidden", () => rectangle.Visible = false),
            ("shown", () => rectangle.Visible = true),
            ("wide again", () => rectangle.SetStrokeWidth(12f)),
            ("removed", () => rectangle.Dispose()),
        };
        RenderAll();
        var differences = new List<string>();

        //Act
        foreach (var (name, change) in changes)
        {
            change();
            var actual = Render();
            var difference = FirstDifference(actual, RenderAll());

            if (difference != "none")
                differences.Add($"{name}: {difference}");
        }

        //Assert
        differences.Should().BeEmpty();
    }

    [Fact]
    public void A_border_looks_the_same_from_the_first_picture_on()
    {
        //Arrange
        var layer = _scene.AddLayer(1, 1, Width, Height);
        _host.Bind(_scene, limitCameraToWorldBoundPx: false);
        AddBordered(false, layer, new Rectangle(40, 40, 60, 40), 1f).SetStrokeWidth(10f);

        //Act
        var first = RenderAll();
        var second = RenderAll();

        //Assert
        FirstDifference(second, first).Should().Be("none");
    }

    [Fact]
    public void Border_widths_set_from_two_threads_are_never_forgotten()
    {
        //Arrange - the wide border is drawn by nobody, but was the state that one thread reported.
        var layer = _scene.AddLayer(1, 1, Width, Height);
        _host.Bind(_scene, limitCameraToWorldBoundPx: false);
        var rectangle = AddBordered(false, layer, new Rectangle(40, 40, 60, 40), 1f);
        RenderAll();

        //Act
        for (int round = 0; round < 200; round++)
        {
            var other = new Thread(() => rectangle.SetStrokeWidth(20f));
            other.Start();
            rectangle.SetStrokeWidth(5f);
            other.Join();
            Engine.Instance.EngineDispatcher.Drain();
            var drawn = Render();
            rectangle.SetStrokeWidth(1f);
            var actual = Render();
            var difference = FirstDifference(actual, RenderAll());

            //Assert
            difference.Should().Be("none", $"round {round}, drawn before: {drawn[(35 * Width) + 60]}");
        }
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(0.5f)]
    public void A_border_is_drawn_again_when_only_the_place_beside_the_bounds_changes(float zoom)
    {
        //Arrange - the small one lies on the border and outside the bounds of the bordered one.
        var layer = _scene.AddLayer(1, 1, 320, 240);
        _host.Bind(_scene, limitCameraToWorldBoundPx: false);
        _host.ViewManager.Views[0].Viewport.SnapZoom(zoom);
        AddBordered(false, layer, new Rectangle(40, 40, 60, 40), zoom).SetStrokeWidth(12f).SetStrokeAlign(DirectRectangle.StrokeAlign.Outside);
        var small = AddRectangle(layer, Color.Red, new Rectangle((int)(104 / zoom), (int)(50 / zoom), 4, 4), zOrder: -1);
        RenderAll();

        //Act
        small.ForceRefresh();
        var actual = Render();
        var expected = RenderAll();

        //Assert
        FirstDifference(actual, expected).Should().Be("none");
        actual[(51 * Width) + 105].Should().Be(GfxColors.Yellow);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_image_larger_than_its_bounds_leaves_nothing_behind(bool inView)
    {
        //Arrange - a wide image that fills a square bounds, and later a quarter turn of it.
        var layer = _scene.AddLayer(40, 30, 16, 16);
        _host.Bind(_scene, limitCameraToWorldBoundPx: false);
        var bitmap = new GfxBitmap(60, 20);
        bitmap.Erase(GfxColors.Orange);
        _created.Add(bitmap);
        var bounds = new Rectangle(60, 50, 20, 20);
        var image = inView
            ? new DirectImage(bitmap, _host, _host.ViewManager.Views[0], bounds)
            : new DirectImage(bitmap, _host, layer, bounds);
        _created.Add(image);
        var changes = new (string Name, Action Change)[]
        {
            ("fill", () => image.SetScaleMode(DirectImage.ScaleMode.Fill)),
            ("quarter turn", () => image.SetRotation(90f)),
            ("move", () => image.WorldBounds = image.ScreenBounds = new Rectangle(70, 45, 20, 20)),
            ("no turn", () => image.SetRotation(0f)),
            ("stretch", () => image.SetScaleMode(DirectImage.ScaleMode.Stretch)),
            ("removed", () => image.Dispose()),
        };
        RenderAll();
        var differences = new List<string>();

        //Act
        foreach (var (name, change) in changes)
        {
            change();
            var actual = Render();
            var difference = FirstDifference(actual, RenderAll());

            if (difference != "none")
                differences.Add($"{name}: {difference}");
        }

        //Assert
        differences.Should().BeEmpty();
    }

    [Theory]
    [InlineData(false, 1f)]
    [InlineData(false, 0.5f)]
    [InlineData(true, 1f)]
    public void Particles_that_leave_the_bounds_leave_nothing_behind(bool inView, float zoom)
    {
        //Arrange - they fly out of a small surface to the right.
        var layer = _scene.AddLayer(40, 30, 16, 16);
        _host.Bind(_scene, limitCameraToWorldBoundPx: false);
        _host.ViewManager.Views[0].Viewport.SnapZoom(zoom);
        var bounds = new Rectangle(40, 40, 20, 20);
        var surface = inView
            ? new ParticleSurface(_host, _host.ViewManager.Views[0], bounds)
            : new ParticleSurface(_host, layer, bounds);
        _created.Add(surface);
        surface.Burst(new ParticleEmitter
        {
            Position = new PointF(50, 50), VelocityRangeX = (40, 60), VelocityRangeY = (-5, 5), LifeRange = (5, 5), SizeRange = (3, 6),
        }, 8);
        RenderAll();
        var differences = new List<string>();
        long tick = HighResTimer.GetCurrentTick();
        int outside = 0;

        //Act
        for (int frame = 0; frame < 30; frame++)
        {
            surface.Update(tick += HighResTimer.TicksPerSecond / 30);
            outside += surface.PaintsOutsideBounds ? 1 : 0;
            var actual = Render();
            var difference = FirstDifference(actual, RenderAll());

            if (difference != "none")
                differences.Add($"frame {frame}: {difference}");
        }

        //Assert
        differences.Should().BeEmpty();
        outside.Should().BeGreaterThan(5);
    }

    [Fact]
    public void Areas_without_overlaps_cover_the_same_pixels_once()
    {
        //Arrange
        var random = new Random(42);

        for (int round = 0; round < 500; round++)
        {
            var rects = Enumerable.Range(0, random.Next(12))
                .Select(_ => new Rectangle(random.Next(40), random.Next(40), 1 + random.Next(20), 1 + random.Next(20)))
                .ToList();
            var covered = new int[60, 60];

            //Act
            var separate = rects.WithoutOverlaps();

            //Assert
            foreach (var rect in separate)
                for (int x = rect.Left; x < rect.Right; x++)
                    for (int y = rect.Top; y < rect.Bottom; y++)
                        covered[x, y]++;

            for (int x = 0; x < 60; x++)
                for (int y = 0; y < 60; y++)
                    if (covered[x, y] != (rects.Any(rect => rect.Contains(x, y)) ? 1 : 0))
                        Assert.Fail($"round {round}: pixel {x},{y} is covered {covered[x, y]} times");
        }
    }

    [Fact]
    public void Areas_that_do_not_overlap_stay_as_they_are()
    {
        //Arrange - touching is not overlapping.
        var rects = new List<Rectangle> { new(0, 0, 10, 10), new(10, 0, 10, 10), new(0, 10, 5, 5) };

        //Act
        var separate = rects.WithoutOverlaps();

        //Assert
        separate.Should().BeSameAs(rects);
    }

    private sealed class SilentAdapter(int width, int height) : RenderSurfaceAdapterBase(width, height)
    {
        public override void Present(GfxImage bufferImage, GfxRectI bufferRect, GfxRect destRect)
        {
        }
    }
}
