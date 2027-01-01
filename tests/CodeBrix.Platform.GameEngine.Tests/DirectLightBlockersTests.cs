using System;
using System.Drawing;
using System.Linq;
using System.Threading;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.Platform.GameEngine.Drawing.Coordinates;
using CodeBrix.Platform.GameEngine.Drawing.Direct;
using CodeBrix.Platform.GameEngine.Rendering;
using CodeBrix.Platform.GameEngine.Rendering.Backbuffers;
using CodeBrix.Platform.GameEngine.Rendering.Views;
using CodeBrix.Platform.GameEngine.Scenes;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Platform.GameEngine.Tests;

/// <summary>
/// Covers walls that block light: the picture of a light and of both darkness overlays between
/// <see cref="DirectLightBlockers"/>, and what is drawn again when a light, a wall or the rule changes. The
/// outline itself is covered by <see cref="LitAreaBuilderTests"/>.
/// </summary>
public class DirectLightBlockersTests : IDisposable
{
    private const int Tile = 32;

    // Two rooms with a doorway, a pillar in the left one, and two walls that touch only at a corner on the right.
    private static readonly string[] Map =
    [
        "##########",
        "#....#...#",
        "#....#...#",
        "#..#...#.#",
        "#....##..#",
        "#....#...#",
        "##########"
    ];

    private static readonly Size MapSize = new(10 * Tile, 7 * Tile);
    private static readonly PointF LeftRoom = new(76, 80);

    /// <summary>Makes this thread the engine thread, so that dirty regions are queued at once.</summary>
    public DirectLightBlockersTests()
    {
        Engine.Instance.EngineDispatcher.BindToCurrentThread();
        Engine.Instance.EngineDispatcher.Drain();
    }

    /// <summary>Hands the engine thread's identity to a thread that has ended.</summary>
    public void Dispose()
    {
        var releaser = new Thread(() => Engine.Instance.EngineDispatcher.BindToCurrentThread());
        releaser.Start();
        releaser.Join();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void Draw_lights_the_room_and_its_walls_and_nothing_behind_them()
    {
        //Arrange
        using var host = new TestRenderSurfaceHost();
        var layer = NewLayer(host);
        using var light = NewLight(host, layer, LeftRoom, 220);
        light.Blockers = NewBlockers(layer);

        //Act
        using var picture = Draw(light);

        //Assert
        Brightness(picture, 60, 60).Should().BeGreaterThan(50);         // the room
        Brightness(picture, 5 * Tile + 16, 80).Should().BeGreaterThan(20);  // the wall between the rooms
        Brightness(picture, 60, 6).Should().BeGreaterThan(20);          // the wall above
        Brightness(picture, 6 * Tile + 2, 70).Should().Be(0);           // right behind the wall
        Brightness(picture, 7 * Tile, 70).Should().Be(0);               // the other room
        Brightness(picture, 100, 100).Should().BeGreaterThan(20);       // the pillar
        Brightness(picture, 132, 136).Should().Be(0);                   // behind the pillar
    }

    [Fact]
    public void Draw_lets_no_light_through_where_two_walls_touch_at_a_corner()
    {
        //Arrange - (7, 3) and (6, 4) share the point (224, 128)
        using var host = new TestRenderSurfaceHost();
        var layer = NewLayer(host);
        using var light = NewLight(host, layer, new PointF(208, 112), 200);
        light.Blockers = NewBlockers(layer);

        //Act
        using var picture = Draw(light);

        //Assert
        for (int distance = 1; distance < Tile * 2; distance++)
            Brightness(picture, 224 + distance, 128 + distance).Should().Be(0);

        Brightness(picture, 222, 126).Should().BeGreaterThan(50);
        Brightness(picture, 226, 126).Should().BeGreaterThan(50);
        Brightness(picture, 222, 130).Should().BeGreaterThan(50);
    }

    [Fact]
    public void Draw_has_the_same_brightness_as_a_free_light_wherever_it_reaches()
    {
        //Arrange - so there is no seam between the tiles of a wall or between the floor and a wall
        using var host = new TestRenderSurfaceHost();
        var layer = NewLayer(host);
        using var light = NewLight(host, layer, new PointF(80.3f, 60.7f), 220);
        using var free = Draw(light);
        light.Blockers = NewBlockers(layer);

        //Act
        using var picture = Draw(light);

        //Assert - the walls around the left room above the pillar, and the floor between them
        for (int y = 0; y < 90; y++)
        {
            for (int x = 0; x < 6 * Tile - 1; x++)
                Brightness(picture, x, y).Should().BeInRange(Brightness(free, x, y) - 2, Brightness(free, x, y) + 2);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Draw_makes_the_same_picture_as_before_when_no_blocker_is_near(bool darkness)
    {
        //Arrange
        using var host = new TestRenderSurfaceHost();
        var layer = NewLayer(host);
        using var light = NewLight(host, layer, new PointF(80.3f, 70.7f), 25);
        using var overlay = new DirectSceneLayerDarknessOverlay(host, layer, new Rectangle(Point.Empty, MapSize));
        overlay.TrackLight(light);
        DirectDrawingBase drawing = darkness ? overlay : light;
        using var before = Draw(drawing);

        //Act
        light.Blockers = NewBlockers(layer);
        using var after = Draw(drawing);

        //Assert
        after.GetPixelSpan().SequenceEqual(before.GetPixelSpan()).Should().BeTrue();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Darkness_is_cleared_exactly_where_the_tracked_light_shines(bool sceneLayerOverlay)
    {
        //Arrange - the reveal is larger than the light, so that all of the glow lies in it
        using var host = new TestRenderSurfaceHost();
        var layer = NewLayer(host);
        using var lights = new DirectLightLayer(host, layer);
        using var overlay = NewOverlay(host, layer, sceneLayerOverlay, lights, radiusScale: 1.2f);
        var light = lights.AddTorchLight(LeftRoom, 220);
        lights.Blockers = NewBlockers(layer);

        //Act - glow on black, darkness on white
        using var glow = Draw(light);
        using var darkness = Draw(overlay, GfxColors.White);

        //Assert - a pixel on the edge of a shadow may be dim in one of them
        int dark = darkness.GetPixel(300, 40).Red;
        int litPixels = 0, darkPixels = 0;

        for (int y = 1; y < MapSize.Height - 1; y++)
        {
            for (int x = 1; x < MapSize.Width - 1; x++)
            {
                if (Brightness(glow, x, y) > 6)
                {
                    litPixels++;
                    ((int)darkness.GetPixel(x, y).Red).Should().BeGreaterThan(dark);
                }
                else if (darkness.GetPixel(x, y).Red == dark)
                    darkPixels++;
            }
        }

        litPixels.Should().BeGreaterThan(15_000);
        darkPixels.Should().BeGreaterThan(15_000);
        Brightness(glow, 7 * Tile, 70).Should().Be(0);
        ((int)darkness.GetPixel(7 * Tile, 70).Red).Should().Be(dark);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_reveal_source_without_a_light_can_use_blockers_too(bool sceneLayerOverlay)
    {
        //Arrange
        using var host = new TestRenderSurfaceHost();
        var layer = NewLayer(host);
        using var overlay = NewOverlay(host, layer, sceneLayerOverlay, null);

        if (overlay is DirectDarknessOverlay view)
            view.AddRevealSource(LeftRoom, 220);
        else
            ((DirectSceneLayerDarknessOverlay)overlay).AddRevealSource(LeftRoom, 220);

        using var free = Draw(overlay, GfxColors.White);

        //Act
        if (overlay is DirectDarknessOverlay viewOverlay)
            viewOverlay.RevealSources[0].Blockers = NewBlockers(layer);
        else
            ((DirectSceneLayerDarknessOverlay)overlay).RevealSources[0].Blockers = NewBlockers(layer);

        using var bounded = Draw(overlay, GfxColors.White);

        //Assert - the room stays clear, the room next door is dark now
        bounded.GetPixel(60, 60).Red.Should().Be(free.GetPixel(60, 60).Red);
        ((int)free.GetPixel(7 * Tile, 70).Red).Should().BeGreaterThan(bounded.GetPixel(7 * Tile, 70).Red);
        bounded.GetPixel(7 * Tile, 70).Red.Should().Be(bounded.GetPixel(300, 180).Red);
    }

    [Fact]
    public void Draw_makes_the_edge_of_a_shadow_smooth()
    {
        //Arrange
        using var host = new TestRenderSurfaceHost();
        var layer = NewLayer(host);
        using var light = NewLight(host, layer, new PointF(48, 48), 400);
        using var free = Draw(light);
        light.Blockers = NewBlockers(layer);

        //Act
        using var picture = Draw(light);

        //Assert - below the pillar the edge of the shadow is oblique
        int between = 0;

        for (int y = 130; y < 180; y++)
        {
            for (int x = 40; x < 155; x++)
            {
                int brightness = Brightness(picture, x, y), full = Brightness(free, x, y);

                if (brightness > full / 5 && brightness < full * 4 / 5)
                    between++;
            }
        }

        between.Should().BeGreaterThan(20);
    }

    [Fact]
    public void Walls_of_another_layer_block_light_when_both_layers_move_together()
    {
        //Arrange
        using var host = new TestRenderSurfaceHost();
        var walls = NewLayer(host);
        var floor = host.Scene.AddLayer(5, 4, 64, 64);
        var background = host.Scene.AddLayer(5, 4, 64, 64, parallax: 0.5f);
        using var light = NewLight(host, floor, LeftRoom, 220);
        using var distantLight = NewLight(host, background, LeftRoom, 220);
        var blockers = NewBlockers(walls);

        //Act
        light.Blockers = blockers;
        var useOnTheBackground = () => distantLight.Blockers = blockers;

        //Assert
        using (var picture = Draw(light))
            Brightness(picture, 7 * Tile, 70).Should().Be(0);

        useOnTheBackground.Should().Throw<ArgumentException>();

        // the walls go their own way from now on: they no longer say anything about this light
        walls.Parallax = 2f;
        using (var picture = Draw(light))
            Brightness(picture, 7 * Tile, 70).Should().BeGreaterThan(0);
    }

    [Fact]
    public void On_a_layer_that_is_not_orthogonal_only_rectangles_block_light()
    {
        //Arrange
        using var host = new TestRenderSurfaceHost();
        var layer = host.Scene.AddLayer(10, 7, Tile, Tile, coordinateSystem: CoordinateSystemTypes.HexAxialFlatTop);
        using var light = NewLight(host, layer, LeftRoom, 220);

        //Act
        var useTiles = () => new DirectLightBlockers(layer, _ => true);
        light.Blockers = new DirectLightBlockers(layer);
        light.Blockers.AddRectangle(new RectangleF(160, 0, 32, 224));

        //Assert
        useTiles.Should().Throw<NotSupportedException>();
        using var picture = Draw(light);
        Brightness(picture, 150, 80).Should().BeGreaterThan(0);
        Brightness(picture, 200, 80).Should().Be(0);
    }

    [Fact]
    public void A_light_layer_gives_its_blockers_to_every_light_it_has_and_will_have()
    {
        //Arrange
        using var host = new TestRenderSurfaceHost();
        var layer = NewLayer(host);
        using var lights = new DirectLightLayer(host, layer);
        using var overlay = new DirectSceneLayerDarknessOverlay(host, layer, new Rectangle(Point.Empty, MapSize));
        overlay.TrackLightLayer(lights);
        var early = lights.AddTorchLight(LeftRoom, 100);
        var blockers = NewBlockers(layer);

        //Act
        lights.Blockers = blockers;
        var late = lights.AddTorchLight(LeftRoom, 100);

        //Assert - two lights and their two reveal sources
        early.Blockers.Should().BeSameAs(blockers);
        late.Blockers.Should().BeSameAs(blockers);
        overlay.RevealSources.All(source => source.Blockers == blockers).Should().BeTrue();
        blockers.LitAreaCount.Should().Be(4);

        // nothing keeps a light that is gone
        lights.Remove(early);
        blockers.LitAreaCount.Should().Be(2);
        overlay.ClearRevealSources();
        blockers.LitAreaCount.Should().Be(1);
        late.Blockers = null;
        blockers.LitAreaCount.Should().Be(0);
    }

    [Fact]
    public void A_change_near_a_light_marks_the_light_dirty_and_a_change_far_away_does_not()
    {
        //Arrange
        using var host = new TestRenderSurfaceHost();
        var layer = NewLayer(host);
        bool isDoorOpen = false;
        using var light = NewLight(host, layer, LeftRoom, 60);
        var blockers = new DirectLightBlockers(layer, tile => IsWall(tile) || (!isDoorOpen && tile.GridCoordinatesAbs == new Point(3, 2)));
        light.Blockers = blockers;
        var crate = blockers.AddRectangle(new RectangleF(250, 40, 16, 16));

        bool IsDirtyAfter(Action change)
        {
            layer.RefreshQueue.ClearRefreshQueue();
            change();
            return layer.RefreshQueue.SnapshotWorldRects().Contains(light.WorldBounds);
        }

        //Act and Assert
        IsDirtyAfter(() => crate.WorldBounds = new RectangleF(260, 40, 16, 16)).Should().BeFalse();
        IsDirtyAfter(() => crate.WorldBounds = new RectangleF(100, 40, 16, 16)).Should().BeTrue();
        IsDirtyAfter(() => crate.Enabled = false).Should().BeTrue();
        IsDirtyAfter(() => crate.WorldBounds = new RectangleF(90, 40, 16, 16)).Should().BeFalse();
        IsDirtyAfter(() => crate.Enabled = true).Should().BeTrue();
        IsDirtyAfter(() => crate.WorldBounds = new RectangleF(260, 40, 16, 16)).Should().BeTrue();
        IsDirtyAfter(() => blockers.RemoveRectangle(crate)).Should().BeFalse();
        IsDirtyAfter(() => blockers.AddRectangle(new RectangleF(100, 40, 16, 16))).Should().BeTrue();
        IsDirtyAfter(blockers.RefreshTiles).Should().BeFalse();
        isDoorOpen = true;
        IsDirtyAfter(blockers.RefreshTiles).Should().BeTrue();
        IsDirtyAfter(() => blockers.TileRule = null).Should().BeTrue();
        IsDirtyAfter(() => blockers.FaceDepthPx = 4).Should().BeTrue();
        IsDirtyAfter(() => light.Blockers = null).Should().BeTrue();
        IsDirtyAfter(() => blockers.FaceDepthPx = 8).Should().BeFalse();
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void A_partly_drawn_frame_is_the_same_as_a_complete_one_after_every_change(bool darkness, bool sceneLayerOverlay)
    {
        //Arrange - a host that draws only dirty rectangles
        using var scene = new Scene();
        using var host = new RenderSurfaceHost<BitmapBackbuffer>(new TestAdapter(MapSize.Width, MapSize.Height));
        host.Bind(scene, false);
        host.ViewManager.ConfigureSingleFullView();
        var layer = scene.AddLayer(10, 7, Tile, Tile);
        var walls = Map.Select(row => row.ToCharArray()).ToArray();
        var blockers = new DirectLightBlockers(layer, tile => walls[tile.GridCoordinatesAbs.Y][tile.GridCoordinatesAbs.X] == '#');
        using var lights = new DirectLightLayer(host, layer) { Blockers = blockers };
        using var floor = new DirectRectangle(Color.Gray, host, layer, new Rectangle(Point.Empty, MapSize)).SetFilled(true);
        using var overlay = darkness ? NewOverlay(host, layer, sceneLayerOverlay, lights) : null;
        var left = lights.AddTorchLight(LeftRoom, 90);
        var right = lights.AddTorchLight(new PointF(270, 60), 70);
        right.ZOrder++;
        var crate = blockers.AddRectangle(new RectangleF(40, 100, 20, 20));
        long tick = 0;
        host.RenderToBackbuffer(++tick);
        var before = Picture(host);

        Action[] changes =
        [
            () => left.MoveTo(new PointF(90.5f, 60.25f)),
            () => left.RadiusWorldPx = 120,
            () => crate.WorldBounds = new RectangleF(60, 110, 30, 12),
            () => { walls[2][5] = '.'; blockers.RefreshTiles(); },
            () => { walls[2][5] = '#'; walls[1][8] = '#'; blockers.RefreshTiles(); },
            () => blockers.RemoveRectangle(crate),
            () => right.MoveTo(new PointF(270, 100)),
            () => blockers.FaceDepthPx = 10,
            () => right.Blockers = null
        ];

        foreach (var change in changes)
        {
            //Act
            change();
            host.RenderToBackbuffer(++tick);
            using var partly = Picture(host);
            scene.FullRefreshNeeded = true;
            host.RenderToBackbuffer(++tick);
            var completely = Picture(host);

            //Assert - an antialiased edge may be rounded differently where a dirty rectangle ends
            LargestDifference(partly, completely).Should().BeLessThan(4);
            LargestDifference(completely, before).Should().BeGreaterThan(10);
            before.Dispose();
            before = completely;
        }
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(4f)]
    public void The_lit_area_is_computed_again_only_after_a_change(float sourceSize)
    {
        //Arrange
        using var host = new TestRenderSurfaceHost();
        var layer = NewLayer(host);
        var blockers = NewBlockers(layer);
        var owner = new Owner { CenterWorldPx = LeftRoom, RadiusWorldPx = 60, SourceSizePx = sourceSize };
        using var area = new LitArea(owner);
        area.SetBlockers(blockers, layer);

        //Act and Assert
        area.Update().Should().BeTrue();
        area.Update();
        blockers.AddRectangle(new RectangleF(250, 40, 16, 16));     // far away
        area.Update();
        area.ComputeCount.Should().Be(1);

        owner.CenterWorldPx = new PointF(80, 80);
        area.Update();
        area.ComputeCount.Should().Be(2);

        blockers.AddRectangle(new RectangleF(100, 40, 16, 16));     // near
        area.Update();
        area.ComputeCount.Should().Be(3);
        owner.Changes.Should().Be(1);

        layer.OriginPx = new Point(5, 0);
        area.Update();
        area.Update();
        area.ComputeCount.Should().Be(4);

        owner.SourceSizePx = sourceSize + 1;
        area.Update();
        area.ComputeCount.Should().Be(5);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void A_light_without_a_size_has_sharp_edges(bool darkness, bool sceneLayerOverlay)
    {
        //Arrange
        using var host = new TestRenderSurfaceHost();
        var layer = NewLayer(host);
        using var lights = new DirectLightLayer(host, layer) { Blockers = NewBlockers(layer) };
        var light = lights.AddTorchLight(LeftRoom, 220);
        using var overlay = NewOverlay(host, layer, sceneLayerOverlay, lights);
        DirectDrawingBase drawing = darkness ? overlay : light;
        GfxColor? background = darkness ? GfxColors.White : null;
        using var soft = Draw(drawing, background);

        //Act - for this light, then for all
        light.SourceSizePx = 0;
        using var ownSize = Draw(drawing, background);
        light.SourceSizePx = null;
        lights.Blockers!.SourceSizePx = 0;
        using var sizeOfBlockers = Draw(drawing, background);

        //Assert
        ownSize.GetPixelSpan().SequenceEqual(sizeOfBlockers.GetPixelSpan()).Should().BeTrue();
        LargestDifference(soft, sizeOfBlockers).Should().BeGreaterThan(10);

        //Act
        lights.Blockers.SourceSizePx = DirectLightBlockers.DefaultSourceSizePx;
        using var softAgain = Draw(drawing, background);

        //Assert
        softAgain.GetPixelSpan().SequenceEqual(soft.GetPixelSpan()).Should().BeTrue();
    }

    [Theory]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void SourceSizePx_accepts_no_size_that_a_light_cannot_have(float size)
    {
        //Arrange
        using var host = new TestRenderSurfaceHost();
        var layer = NewLayer(host);
        using var light = NewLight(host, layer, LeftRoom, 60);
        using var overlay = (DirectDarknessOverlay)NewOverlay(host, layer, false, null);
        var source = overlay.AddRevealSource(LeftRoom, 60);
        var blockers = NewBlockers(layer);

        //Act
        Action forBlockers = () => blockers.SourceSizePx = size;
        Action forLight = () => light.SourceSizePx = size;
        Action forSource = () => source.SourceSizePx = size;

        //Assert
        forBlockers.Should().Throw<ArgumentOutOfRangeException>();
        forLight.Should().Throw<ArgumentOutOfRangeException>();
        forSource.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void A_light_and_the_sources_that_follow_it_compute_their_soft_edges_once()
    {
        //Arrange
        using var host = new TestRenderSurfaceHost();
        var layer = NewLayer(host);
        var blockers = NewBlockers(layer);
        var owner = new Owner { CenterWorldPx = LeftRoom, RadiusWorldPx = 60 };
        var follower = new Owner { CenterWorldPx = LeftRoom, RadiusWorldPx = 70 };
        using var area = new LitArea(owner);
        using var following = new LitArea(follower);
        area.SetBlockers(blockers, layer);
        following.SetBlockers(blockers, layer);
        following.Follow(area);

        //Act
        area.Update();
        following.Update();
        owner.RadiusWorldPx = 58;       // both flicker a little
        follower.RadiusWorldPx = 67;
        area.Update();
        following.Update();

        //Assert
        area.ComputeCount.Should().Be(1);
        following.ComputeCount.Should().Be(0);

        //Act - no longer at the same place
        follower.CenterWorldPx = new PointF(LeftRoom.X + 5, LeftRoom.Y);
        area.Update();
        following.Update();

        //Assert
        area.ComputeCount.Should().Be(1);
        following.ComputeCount.Should().Be(1);
    }

    [Fact]
    public void A_recorded_frame_keeps_its_own_lit_area()
    {
        //Arrange - as on the GPU tier: the frame is drawn after the light has moved on
        using var host = new TestRenderSurfaceHost();
        var layer = NewLayer(host);
        using var light = NewLight(host, layer, LeftRoom, 220);
        light.Blockers = NewBlockers(layer);
        using var expected = Draw(light);
        using var backbuffer = new GpuBackbuffer(MapSize.Width, MapSize.Height) { ClearColor = GfxColors.Black };

        //Act
        backbuffer.BeginFrame();
        light.Draw(backbuffer, new RectangleF(light.WorldBounds.X, light.WorldBounds.Y, light.WorldBounds.Width, light.WorldBounds.Height));
        backbuffer.EndFrame();
        light.MoveTo(new PointF(270, 60));
        Draw(light).Dispose();
        light.Dispose();
        using var image = backbuffer.CaptureLastFrame();
        using var picture = GfxBitmap.FromImage(image!);

        //Assert
        for (int y = 0; y < MapSize.Height; y += 3)
            for (int x = 0; x < MapSize.Width; x += 3)
                Brightness(picture, x, y).Should().BeInRange(Brightness(expected, x, y) - 1, Brightness(expected, x, y) + 1);
    }

    private static SceneLayer NewLayer(TestRenderSurfaceHost host) => host.Scene.AddLayer(10, 7, Tile, Tile);

    private static bool IsWall(SceneLayerTile tile) => Map[tile.GridCoordinatesAbs.Y][tile.GridCoordinatesAbs.X] == '#';

    private static DirectLightBlockers NewBlockers(SceneLayer layer) => new(layer, IsWall);

    private static DirectRadialLight NewLight(RenderSurfaceHostBase host, SceneLayer layer, PointF center, float radius)
        => new(Color.White, host, layer, center, radius) { MidpointIntensityRatio = 0.5f };

    private static DirectDrawingBase NewOverlay(
        RenderSurfaceHostBase host,
        SceneLayer layer,
        bool sceneLayerOverlay,
        DirectLightLayer? lights,
        float radiusScale = 1f)
    {
        if (sceneLayerOverlay)
        {
            var overlay = new DirectSceneLayerDarknessOverlay(host, layer, new Rectangle(Point.Empty, MapSize));

            if (lights is not null)
                overlay.TrackLightLayer(lights, radiusScale);

            return overlay;
        }

        if (host.ViewManager.Views.Count == 0)
            host.ViewManager.AddView(new Rectangle(Point.Empty, MapSize), zOrder: 0);

        var viewOverlay = new DirectDarknessOverlay(host, host.ViewManager.Views[0], layer);

        if (lights is not null)
            viewOverlay.TrackLightLayer(lights, radiusScale);

        return viewOverlay;
    }

    private static int LargestDifference(GfxBitmap a, GfxBitmap b)
    {
        int largest = 0;

        for (int y = 0; y < MapSize.Height; y++)
            for (int x = 0; x < MapSize.Width; x++)
                largest = Math.Max(largest, Math.Abs(Brightness(a, x, y) - Brightness(b, x, y)));

        return largest;
    }

    private static GfxBitmap Picture(RenderSurfaceHostBase host)
    {
        using var snapshot = host.Backbuffer.Snapshot();
        return GfxBitmap.FromImage(snapshot);
    }

    // One world pixel is one pixel of the picture.
    private static GfxBitmap Draw(DirectDrawingBase drawing, GfxColor? background = null)
    {
        using var backbuffer = new BitmapBackbuffer(MapSize.Width, MapSize.Height);
        backbuffer.Canvas.Clear(background ?? GfxColors.Black);
        drawing.Draw(backbuffer, drawing.Mode == DirectDrawingMode.View ? drawing.ScreenBounds : drawing.WorldBounds);
        using var snapshot = backbuffer.Snapshot();
        return GfxBitmap.FromImage(snapshot);
    }

    private static int Brightness(GfxBitmap picture, int x, int y) => picture.GetPixel(x, y).Red;

    private sealed class Owner : ILitAreaOwner
    {
        public PointF CenterWorldPx { get; set; }

        public float RadiusWorldPx { get; set; }

        public float? SourceSizePx { get; set; }

        public int Changes { get; private set; }

        public void OnLitAreaChanged() => Changes++;
    }

    private sealed class TestAdapter(int width, int height) : RenderSurfaceAdapterBase(width, height)
    {
        public override void Present(GfxImage bufferImage, GfxRectI bufferRect, GfxRect destRect)
        {
        }
    }
}
