using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.Platform.GameEngine.Drawing;
using CodeBrix.Platform.GameEngine.Drawing.Coordinates;
using CodeBrix.Platform.GameEngine.Drawing.Tilesheets;
using CodeBrix.Platform.GameEngine.Physics.Collisions;
using CodeBrix.Platform.GameEngine.Scenes;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Platform.GameEngine.Tests;

/// <summary>
/// Covers the index of the static tiles in <see cref="ColliderRegistry"/>: with it every query gives the
/// same colliders in the same order as a walk through all of them, also after tiles, regions or the layer
/// have changed. Also covers <see cref="SceneLayer.CollisionResolutionEnabled"/>.
/// </summary>
public class StaticTileIndexTests : IDisposable
{
    private readonly Scene _scene = new();
    private readonly List<ColliderInstance> _found = new();

    /// <summary>Clears the global scene registry this fixture populated.</summary>
    public void Dispose()
    {
        Scene.ClearAllScenes();
        GC.SuppressFinalize(this);
    }

    private SceneLayer CreateSolidLayer(int columns = 12, int rows = 8)
    {
        var layer = _scene.AddLayer(columns, rows, 32, 32);
        foreach (var tile in Tiles(layer))
        {
            tile.CollisionsEnabled = true;
            tile.Collider!.CollisionGroup = 1;
            tile.Collider.CollidesWith = 1;
        }

        return layer;
    }

    private static IEnumerable<SceneLayerTile> Tiles(SceneLayer layer)
    {
        for (int y = 0; y < layer.GridRowCount; y++)
            for (int x = 0; x < layer.GridColumnCount; x++)
                yield return layer[x, y]!;
    }

    // Asks three times, because the first query after a change does without the index.
    private void CheckAgainstFullWalk(SceneLayer layer, Aabb area, ICollider? ignore = null)
    {
        var registry = layer.ColliderRegistry;
        var expected = registry.StaticColliders.Concat(registry.DynamicColliders)
            .Where(c => !ReferenceEquals(c, ignore) && (c.CollisionGroup & 1) != 0 && (c.CollidesWith & 1) != 0)
            .Select(c => new ColliderInstance(c, c.BoundsWorldPx))
            .Where(i => i.BoundsWorldPx.Width > 0 && i.BoundsWorldPx.Height > 0 && area.Intersects(i.BoundsWorldPx))
            .ToArray();

        for (int query = 0; query < 3; query++)
        {
            registry.QueryInstances(area, 1, 1, _found, ignore);
            _found.SequenceEqual(expected).Should().BeTrue("the index must not change the result, query {0}", query);
        }

        registry.UseStaticIndex = false;
        registry.QueryInstances(area, 1, 1, _found, ignore);
        registry.UseStaticIndex = true;
        _found.SequenceEqual(expected).Should().BeTrue();
    }

    [Fact]
    public void QueryInstances_finds_static_colliders_of_other_types_after_they_have_moved()
    {
        //Arrange
        var layer = _scene.AddLayer(1, 1);
        var area = new Aabb(0, 0, 64, 64);
        var custom = new Box(new Rectangle(90, 0, 8, 8), isStatic: true);
        layer.ColliderRegistry.Register(custom);
        for (int i = 0; i < 40; i++)
            layer.ColliderRegistry.Register(new Box(new Rectangle(i, 0, 8, 8), isStatic: true));
        CheckAgainstFullWalk(layer, area);

        //Act
        custom.TranslateWorldPx(-90, 0);

        //Assert
        CheckAgainstFullWalk(layer, area);
        _found.Select(i => i.Collider).Should().Contain(custom);
        CheckAgainstFullWalk(layer, area, ignore: custom);
    }

    [Fact]
    public void QueryInstances_follows_insets_registration_and_masks()
    {
        //Arrange
        var layer = CreateSolidLayer();
        var registry = layer.ColliderRegistry;
        var custom = new Box(new Rectangle(-32, -32, 36, 50), isStatic: true);
        var moving = new Box(new Rectangle(12, 12, 64, 64), isStatic: false);
        registry.Register(custom);
        registry.Register(moving);
        CheckAgainstFullWalk(layer, new Aabb(-64, -64, 64, 64));

        //Act + Assert
        layer[0, 0]!.AdjustCollisionArea = new CollisionAdjust(-120, -100, -125, -160);
        CheckAgainstFullWalk(layer, new Aabb(-91, -91, -80, -80));
        _found.Should().ContainSingle();
        CheckAgainstFullWalk(layer, new Aabb(-64, -64, 128, 128));

        layer[4, 2]!.CollisionsEnabled = false;
        CheckAgainstFullWalk(layer, new Aabb(0, 0, 192, 128));
        layer[4, 2]!.CollisionsEnabled = true;
        CheckAgainstFullWalk(layer, new Aabb(0, 0, 192, 128));

        layer[4, 2]!.Collider!.CollidesWith = 2;
        layer[0, 0]!.Collider!.CollisionGroup = 2;
        CheckAgainstFullWalk(layer, new Aabb(0, 0, 192, 128), ignore: moving);

        custom.TranslateWorldPx(290, 30);
        moving.TranslateWorldPx(246, 0);
        CheckAgainstFullWalk(layer, new Aabb(255, 0, 345, 65));
        registry.Unregister(custom);
        CheckAgainstFullWalk(layer, new Aabb(255, 0, 345, 65));
        CheckAgainstFullWalk(layer, new Aabb(-100000, -100000, 100000, 100000));
    }

    [Fact]
    public void QueryInstances_finds_a_registered_collider_of_a_tile_with_collisions_disabled()
    {
        //Arrange - the registry is public, so a game may register the collider of a tile itself.
        var layer = CreateSolidLayer();
        var tile = layer[0, 0]!;
        tile.CollisionsEnabled = false;
        layer.ColliderRegistry.Register(tile.Collider!);
        CheckAgainstFullWalk(layer, new Aabb(0, 0, 20, 20));

        //Act
        tile.AdjustCollisionArea = new CollisionAdjust(0, 0, -200, 0);

        //Assert
        CheckAgainstFullWalk(layer, new Aabb(-190, 4, -180, 8));
        _found.Should().ContainSingle();
    }

    [Fact]
    public void QueryInstances_follows_frames_regions_origin_and_tile_size()
    {
        //Arrange
        using var bitmap = new GfxBitmap(64, 32);
        using var sheet = new Tilesheet("static-index-" + Guid.NewGuid().ToString("N"), bitmap);
        sheet.DefaultRegion.TileSize = new Size(32, 32);
        var layer = CreateSolidLayer();
        var left = new Aabb(-95, 0, -90, 5);
        CheckAgainstFullWalk(layer, left);

        //Act + Assert
        layer[0, 0]!.CurrentFrame = sheet.GetFrame(0, 0);
        CheckAgainstFullWalk(layer, left);

        sheet.DefaultRegion.Overhang = new Spacing(110, 0, 0, 0);
        CheckAgainstFullWalk(layer, left);
        _found.Should().ContainSingle();

        layer[0, 0]!.CurrentFrame = default;
        CheckAgainstFullWalk(layer, left);
        _found.Should().BeEmpty();

        layer.OriginPx = new Point(160, 96);
        CheckAgainstFullWalk(layer, new Aabb(-160, -96, -128, -64));
        CheckAgainstFullWalk(layer, new Aabb(160, 96, 200, 130));

        layer.SetTileSize(48, 24);
        CheckAgainstFullWalk(layer, new Aabb(60, 25, 149, 102));
    }

    [Fact]
    public void QueryInstances_follows_insets_that_scale_with_the_size_of_the_frame()
    {
        //Arrange - 32 pixels to the left of a frame 32 pixels wide, drawn 32 pixels wide.
        using var bitmap = new GfxBitmap(64, 32);
        using var sheet = new Tilesheet("static-index-" + Guid.NewGuid().ToString("N"), bitmap);
        sheet.DefaultRegion.TileSize = new Size(32, 32);
        var layer = CreateSolidLayer();
        var tile = layer[0, 0]!;
        tile.CurrentFrame = sheet.GetFrame(0, 0);
        tile.AdjustCollisionArea = new CollisionAdjust(0, 0, left: -32, 0);
        var far = new Aabb(-95, 0, -90, 5);
        CheckAgainstFullWalk(layer, far);
        var before = _found.Count;

        //Act - the same insets are 128 pixels of the drawn tile for a frame 8 pixels wide.
        sheet.DefaultRegion.TileSize = new Size(8, 32);
        CheckAgainstFullWalk(layer, far);

        //Assert
        before.Should().Be(0);
        _found.Should().ContainSingle();
    }

    [Theory]
    [InlineData(CoordinateSystemTypes.Orthogonal)]
    [InlineData(CoordinateSystemTypes.IsometricRhombic)]
    [InlineData(CoordinateSystemTypes.IsometricAxial)]
    [InlineData(CoordinateSystemTypes.HexAxialFlatTop)]
    [InlineData(CoordinateSystemTypes.HexAxialPointedTop)]
    [InlineData(CoordinateSystemTypes.ObliqueRight)]
    [InlineData(CoordinateSystemTypes.ObliqueLeft)]
    public void QueryInstances_equals_a_full_walk_for_random_changes_and_areas(CoordinateSystemTypes coordinateSystem)
    {
        //Arrange
        var random = new Random(731);
        var layer = CreateSolidLayer(columns: 20, rows: 15);
        layer.CoordinateSystemType = coordinateSystem;
        var tiles = Tiles(layer).ToArray();
        var boxes = Enumerable.Range(0, 6)
            .Select(i => new Box(new Rectangle(random.Next(600), random.Next(400), 40, 40), isStatic: i < 3)).ToArray();
        foreach (var box in boxes)
            layer.ColliderRegistry.Register(box);

        for (int round = 0; round < 300; round++)
        {
            //Act
            var tile = tiles[random.Next(tiles.Length)];
            switch (random.Next(6))
            {
                case 0:
                    tile.CollisionsEnabled = !tile.CollisionsEnabled;
                    break;
                case 1:
                    tile.AdjustCollisionArea = new CollisionAdjust(
                        random.Next(-90, 40), random.Next(-90, 40), random.Next(-90, 40), random.Next(-90, 40));
                    break;
                case 2:
                    boxes[random.Next(boxes.Length)].TranslateWorldPx(random.Next(-80, 80), random.Next(-80, 80));
                    break;
            }

            float x = random.Next(-700, 1000) + 0.5f;
            float y = random.Next(-300, 700) - 0.25f;
            var area = new Aabb(x, y, x + random.Next(1, 200), y + random.Next(1, 200));

            //Assert
            CheckAgainstFullWalk(layer, area, ignore: random.Next(4) == 0 ? boxes[5] : null);
        }
    }

    [Fact]
    public void Resolve_gives_the_same_positions_with_and_without_the_index()
    {
        //Arrange
        var withIndex = RunMovers(useIndex: true);

        //Act
        var withoutIndex = RunMovers(useIndex: false);

        //Assert
        withIndex.Should().Equal(withoutIndex);
        withIndex.Should().Contain(entry => entry.StartsWith("hit"));
    }

    private List<string> RunMovers(bool useIndex)
    {
        var random = new Random(97);
        var layer = CreateSolidLayer(columns: 16, rows: 16);
        layer.ColliderRegistry.UseStaticIndex = useIndex;
        foreach (var tile in Tiles(layer).Where(_ => random.Next(3) != 0))
            tile.CollisionsEnabled = false;

        var log = new List<string>();
        var movers = Enumerable.Range(0, 8)
            .Select(_ => new Box(new Rectangle(random.Next(480), random.Next(480), 40, 40), isStatic: false)).ToArray();
        foreach (var mover in movers)
            layer.ColliderRegistry.Register(mover);
        layer.CollisionResolver.SolidOverlap += (_, other, overlap) => log.Add($"hit {other.BoundsWorldPx} {overlap}");

        for (int step = 0; step < 60; step++)
        {
            foreach (var mover in movers)
                mover.TranslateWorldPx(random.Next(-9, 10), random.Next(-9, 10));

            layer.CollisionResolver.Resolve();
            log.AddRange(movers.Select(mover => mover.CollisionArea.ToString()));
        }

        return log;
    }

    [Fact]
    public void QueryInstances_may_start_a_query_of_the_same_registry_from_the_bounds_of_a_collider()
    {
        //Arrange
        var layer = CreateSolidLayer();
        var inner = new List<ColliderInstance>();
        var asking = new AskingBox(() => layer.ColliderRegistry.QueryInstances(new Aabb(64, 64, 70, 70), 1, 1, inner));
        layer.ColliderRegistry.Register(asking);
        layer.ColliderRegistry.QueryInstances(new Aabb(0, 0, 20, 20), 1, 1, _found);

        //Act
        layer.ColliderRegistry.QueryInstances(new Aabb(0, 0, 20, 20), 1, 1, _found);

        //Assert
        _found.Select(i => i.Collider).Should().Equal(layer[0, 0]!.Collider!, asking);
        inner.Select(i => i.Collider).Should().Equal(layer[2, 2]!.Collider!);
    }

    [Fact]
    public void CollisionResolutionEnabled_switched_off_leaves_the_colliders_for_queries()
    {
        //Arrange
        var layer = CreateSolidLayer();
        var mover = new Box(new Rectangle(2, 2, 12, 12), isStatic: false);
        layer.ColliderRegistry.Register(mover);
        int hits = 0;
        layer.CollisionResolver.SolidOverlap += (_, _, _) => hits++;
        layer.CollisionResolver.TriggerOverlap += (_, _, _) => hits++;
        var start = mover.CollisionArea;
        bool enabledAtStart = layer.CollisionResolutionEnabled;

        //Act
        layer.CollisionResolutionEnabled = false;
        layer.CollisionResolver.Resolve();
        int hitsWhileOff = hits;
        var areaWhileOff = mover.CollisionArea;
        layer.ColliderRegistry.QueryInstances(mover.BoundsWorldPx, 1, 1, _found, mover);
        layer.CollisionResolutionEnabled = true;
        layer.CollisionResolver.Resolve();

        //Assert
        enabledAtStart.Should().BeTrue();
        hitsWhileOff.Should().Be(0);
        areaWhileOff.Should().Be(start);
        _found.Select(i => i.Collider).Should().Equal(layer[0, 0]!.Collider!);
        hits.Should().Be(1);
        mover.CollisionArea.Should().NotBe(start);
    }

    private class Box(Rectangle bounds, bool isStatic) : ICollider, ICollisionMovableEntity
    {
        public virtual Aabb BoundsWorldPx => Aabb.FromRectangle(CollisionArea);

        public ICollisionEntity Owner => this;

        public bool IsStatic { get; } = isStatic;

        public int CollisionGroup { get; set; } = 1;

        public int CollidesWith { get; set; } = 1;

        public CollisionResponseType ResponseType { get; set; } = CollisionResponseType.Solid;

        public Rectangle CollisionArea { get; private set; } = bounds;

        public void TranslateWorldPx(int dx, int dy) =>
            CollisionArea = new Rectangle(CollisionArea.X + dx, CollisionArea.Y + dy, CollisionArea.Width, CollisionArea.Height);

        public void CancelVelocityComponent(bool cancelX, bool cancelY)
        {
        }
    }

    private sealed class AskingBox(Action ask) : Box(new Rectangle(0, 0, 8, 8), isStatic: true)
    {
        private bool _asking;

        public override Aabb BoundsWorldPx
        {
            get
            {
                if (!_asking)
                {
                    _asking = true;
                    ask();
                    _asking = false;
                }

                return base.BoundsWorldPx;
            }
        }
    }
}
