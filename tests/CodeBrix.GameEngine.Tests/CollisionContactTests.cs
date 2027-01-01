using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Numerics;
using CodeBrix.GameEngine.Drawing;
using CodeBrix.GameEngine.Drawing.Sprites;
using CodeBrix.GameEngine.Physics.Collisions;
using CodeBrix.GameEngine.Scenes;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests;

/// <summary>
/// The contacts of the collision step a game can read (<see cref="CollisionManager"/>), and the opt-in sweep that keeps
/// fast movers from passing through walls (<see cref="SceneLayer.SweepFastMovers"/>).
/// </summary>
public class CollisionContactTests : IDisposable
{
    private readonly Scene _scene = new();
    private readonly SceneLayer _layer;
    private readonly CollisionManager _collisions = Engine.Instance.Managers.Collisions;

    /// <summary>Makes a layer without colliders and collects its contacts.</summary>
    public CollisionContactTests()
    {
        _layer = _scene.AddLayer(40, 20, 32, 32);
        _collisions.CollectContacts = true;
    }

    /// <summary>Puts the shared manager and the registries back.</summary>
    public void Dispose()
    {
        _collisions.CollectContacts = false;
        _collisions.MaxPendingContacts = CollisionManager.DefaultMaxPendingContacts;
        SpriteManager.Instance.ClearImmediate();
        _scene.Dispose();
        Scene.ClearAllScenes();
        GC.SuppressFinalize(this);
    }

    private Box Add(Rectangle bounds, bool isStatic = false, CollisionResponseType response = CollisionResponseType.Solid)
    {
        var box = new Box(bounds, isStatic) { ResponseType = response };
        _layer.ColliderRegistry.Register(box);
        return box;
    }

    private void Resolve() => _layer.CollisionResolver.Resolve();

    [Fact]
    public void a_solid_contact_has_both_sides_and_the_push()
    {
        //Arrange - a body that has sunk two pixels into the floor.
        var floor = Add(new Rectangle(0, 100, 200, 20), isStatic: true);
        var body = Add(new Rectangle(10, 82, 20, 20));

        //Act
        Resolve();

        //Assert
        _collisions.TakeContacts().Should().Equal(
            new CollisionContact(_layer, body, floor, body, floor, ContactKind.Solid, new Vector2(0, -2)));
        _collisions.TakeContacts().Should().BeEmpty();
        body.CollisionArea.Y.Should().Be(80);
    }

    [Fact]
    public void a_trigger_contact_is_reported_without_a_push()
    {
        //Arrange
        var tile = _layer[2, 2]!;
        tile.CollisionType = TileCollisionType.Trigger;
        tile.Collider!.CollisionGroup = tile.Collider.CollidesWith = 1;
        var body = Add(new Rectangle(70, 70, 10, 10));

        //Act
        Resolve();

        //Assert
        var contact = _collisions.TakeContacts().Should().ContainSingle().Subject;
        contact.First.Should().BeSameAs(body);
        contact.Second.Should().BeSameAs(tile);
        contact.Kind.Should().Be(ContactKind.Trigger);
        contact.Push.Should().Be(Vector2.Zero);
        body.CollisionArea.Location.Should().Be(new Point(70, 70));
    }

    [Fact]
    public void two_colliders_that_keep_touching_are_listed_once_until_they_are_taken()
    {
        //Arrange - both move, so each of them finds the other one.
        Add(new Rectangle(0, 0, 20, 20), response: CollisionResponseType.Trigger);
        Add(new Rectangle(10, 0, 20, 20));

        //Act
        Resolve();
        Resolve();
        var contacts = new List<CollisionContact>();
        _collisions.TakeContacts(contacts);
        int first = contacts.Count;
        Resolve();
        _collisions.TakeContacts(contacts);

        //Assert
        first.Should().Be(1);
        contacts.Should().ContainSingle();
    }

    [Fact]
    public void nothing_is_collected_until_the_game_asks_for_it()
    {
        //Arrange
        _collisions.CollectContacts = false;
        Add(new Rectangle(0, 0, 20, 20), isStatic: true);
        Add(new Rectangle(10, 0, 20, 20));

        //Act
        Resolve();

        //Assert
        _collisions.PendingContacts.Should().BeEmpty();
    }

    [Fact]
    public void the_oldest_contacts_are_dropped_beyond_the_limit()
    {
        //Arrange
        _collisions.MaxPendingContacts = 2;
        long droppedBefore = _collisions.DroppedContacts;
        var coins = Enumerable.Range(0, 3)
            .Select(i => Add(new Rectangle(i * 20, 0, 10, 10), isStatic: true, CollisionResponseType.Trigger)).ToArray();
        Add(new Rectangle(0, 0, 100, 10), response: CollisionResponseType.Trigger);

        //Act
        Resolve();

        //Assert
        _collisions.PendingContacts.Select(c => c.Second).Should().Equal(coins[1], coins[2]);
        (_collisions.DroppedContacts - droppedBefore).Should().Be(1);
    }

    [Theory]
    [InlineData(false, 300)]   // as before: it lands on the far side
    [InlineData(true, 80)]     // swept: it stops at the near side
    public void only_a_swept_mover_is_stopped_by_a_thin_wall(bool sweep, int expectedX)
    {
        //Arrange
        _layer.SweepFastMovers = sweep;
        var wall = Add(new Rectangle(100, 0, 4, 200), isStatic: true);
        var bullet = Add(new Rectangle(10, 50, 20, 20));
        Resolve();

        //Act
        bullet.TranslateWorldPx(290, 0);
        Resolve();

        //Assert
        bullet.CollisionArea.Should().Be(new Rectangle(expectedX, 50, 20, 20));
        _collisions.TakeContacts().Select(c => c.Second).Should().Equal(sweep ? [wall] : []);
        bullet.Cancelled.Should().Be((sweep, false));
    }

    [Fact]
    public void a_swept_mover_stops_at_the_first_wall_and_slides_along_it()
    {
        //Arrange
        _layer.SweepFastMovers = true;
        var near = Add(new Rectangle(100, 0, 4, 400), isStatic: true);
        Add(new Rectangle(150, 0, 4, 400), isStatic: true);
        var body = Add(new Rectangle(10, 50, 20, 20));
        Resolve();

        //Act
        body.TranslateWorldPx(200, 120);
        Resolve();

        //Assert
        body.CollisionArea.Location.Should().Be(new Point(80, 170));
        _collisions.TakeContacts().Select(c => c.Second).Should().Equal(near);
    }

    [Fact]
    public void a_swept_mover_is_pushed_back_out_of_the_side_it_came_in_by()
    {
        //Arrange - half its width in one step: no short steps, but the wall is thinner than that.
        _layer.SweepFastMovers = true;
        Add(new Rectangle(30, 0, 4, 200), isStatic: true);
        var body = Add(new Rectangle(10, 50, 20, 20));
        Resolve();

        //Act
        body.TranslateWorldPx(10, 0);
        Resolve();

        //Assert
        body.CollisionArea.X.Should().Be(10);
    }

    [Fact]
    public void a_swept_mover_that_ends_beside_a_wall_touches_nothing()
    {
        //Arrange
        _layer.SweepFastMovers = true;
        Add(new Rectangle(100, 0, 10, 200), isStatic: true);
        Add(new Rectangle(0, 70, 100, 10), isStatic: true);
        var body = Add(new Rectangle(3, 13, 7, 7));
        Resolve();

        //Act
        body.TranslateWorldPx(90, 50);
        Resolve();

        //Assert
        body.CollisionArea.Location.Should().Be(new Point(93, 63));
        _collisions.TakeContacts().Should().BeEmpty();
        body.Cancelled.Should().Be((false, false));
    }

    [Fact]
    public void a_swept_mover_touches_the_triggers_on_its_way_up_to_the_wall()
    {
        //Arrange
        _layer.SweepFastMovers = true;
        var coin = Add(new Rectangle(60, 55, 6, 6), isStatic: true, CollisionResponseType.Trigger);
        var wall = Add(new Rectangle(100, 0, 4, 200), isStatic: true);
        Add(new Rectangle(160, 55, 6, 6), isStatic: true, CollisionResponseType.Trigger);
        var body = Add(new Rectangle(10, 50, 20, 20));
        Resolve();

        //Act
        body.TranslateWorldPx(290, 0);
        Resolve();

        //Assert
        _collisions.TakeContacts().Select(c => (c.Second, c.Kind)).Should().Equal(
            (wall, ContactKind.Solid), (coin, ContactKind.Trigger));
    }

    [Theory]
    [InlineData(true, 512f)]
    [InlineData(false, 200f)]
    public void a_jump_to_another_place_is_not_stopped_on_the_way(bool forget, float teleportDistance)
    {
        //Arrange
        _layer.SweepFastMovers = true;
        _layer.ColliderRegistry.TeleportDistancePx = teleportDistance;
        Add(new Rectangle(100, 0, 4, 200), isStatic: true);
        var body = Add(new Rectangle(10, 50, 20, 20));
        Resolve();

        //Act
        body.TranslateWorldPx(290, 0);
        if (forget)
            _layer.ColliderRegistry.ForgetMotion(body);
        Resolve();

        //Assert
        body.CollisionArea.X.Should().Be(300);
    }

    [Fact]
    public void moving_over_the_seam_of_a_wrapped_layer_is_a_short_way()
    {
        //Arrange - the layer is 320 pixels wide; the wall is on the long way back.
        using var scene = new Scene();
        var layer = scene.AddLayer(10, 10, 32, 32);
        layer.WrapHorizontally = layer.SweepFastMovers = true;
        var wall = new Box(new Rectangle(150, 0, 4, 320), isStatic: true);
        var body = new Box(new Rectangle(295, 50, 20, 20), isStatic: false);
        layer.ColliderRegistry.Register(wall);
        layer.ColliderRegistry.Register(body);
        layer.CollisionResolver.Resolve();

        //Act - ten pixels to the right, and back by one period.
        body.TranslateWorldPx(10 - 320, 0);
        layer.CollisionResolver.Resolve();

        //Assert
        body.CollisionArea.X.Should().Be(-15);
        _collisions.TakeContacts().Should().BeEmpty();
    }

    [Theory]
    [InlineData(false, null, false)]
    [InlineData(true, null, true)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    public void a_sprite_decides_for_itself_or_follows_its_layer(bool layerSweeps, bool? spriteSweeps, bool isStopped)
    {
        //Arrange
        var wall = _layer[10, 5]!;
        wall.CollisionType = TileCollisionType.Blocking;
        _layer.SweepFastMovers = layerSweeps;
        var sprite = SpriteManager.Instance.CreateSprite(
            new SpriteTemplate
            {
                RenderSize = new Size(16, 16),
                CollisionType = TileCollisionType.Blocking,
                SweepFastMovement = spriteSweeps
            },
            _layer,
            new Vector2(6, 5));
        Resolve();

        //Act
        sprite.SetPosition(new Vector2(14, 5));
        Resolve();

        //Assert
        sprite.CollisionArea.Right.Should().Be(isStopped ? wall.CollisionArea.Left : sprite.CollisionArea.Right);
        (sprite.GetPosition().X < 10).Should().Be(isStopped);
    }

    [Fact]
    public void a_sprite_that_forgot_its_motion_lands_where_it_was_put()
    {
        //Arrange
        _layer[10, 5]!.CollisionType = TileCollisionType.Blocking;
        var sprite = SpriteManager.Instance.CreateSprite(
            new SpriteTemplate
            {
                RenderSize = new Size(16, 16), CollisionType = TileCollisionType.Blocking, SweepFastMovement = true
            },
            _layer,
            new Vector2(6, 5));
        Resolve();

        //Act
        sprite.SetPosition(new Vector2(14, 5));
        sprite.ForgetMotion();
        Resolve();

        //Assert
        sprite.GetPosition().Should().Be(new Vector2(14, 5));
    }

    [Fact]
    public void a_saved_game_keeps_who_is_swept()
    {
        //Arrange
        string folder = Directory.CreateTempSubdirectory("ge_sweep_").FullName;
        try
        {
            string path = Path.Combine(folder, "save.json");
            _scene.ID = "map";
            _layer.SweepFastMovers = true;
            SpriteManager.Instance.CreateSprite(_layer, default, "slow").SweepFastMovement = false;
            SpriteManager.Instance.CreateSprite(_layer, default, "usual");

            //Act
            Engine.Instance.State.SaveToFile(path);
            SpriteManager.Instance.ClearImmediate();
            _scene.Dispose();
            EngineState.LoadFromFile(path);

            //Assert
            Scene.GetSceneByID("map")![0]!.SweepFastMovers.Should().BeTrue();
            SpriteManager.Instance.GetSpriteByID("slow")!.SweepFastMovement.Should().Be(false);
            SpriteManager.Instance.GetSpriteByID("usual")!.SweepFastMovement.Should().BeNull();
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private sealed class Box(Rectangle bounds, bool isStatic) : ICollider, ICollisionMovableEntity
    {
        private Rectangle _bounds = bounds;

        public Aabb BoundsWorldPx => Aabb.FromRectangle(_bounds);

        public ICollisionEntity Owner => this;

        public bool IsStatic => isStatic;

        public int CollisionGroup { get; set; } = 1;

        public int CollidesWith { get; set; } = 1;

        public CollisionResponseType ResponseType { get; set; }

        public Rectangle CollisionArea => _bounds;

        public (bool X, bool Y) Cancelled { get; private set; }

        public void TranslateWorldPx(int dx, int dy) => _bounds.Offset(dx, dy);

        public void CancelVelocityComponent(bool cancelX, bool cancelY) =>
            Cancelled = (Cancelled.X || cancelX, Cancelled.Y || cancelY);
    }
}
