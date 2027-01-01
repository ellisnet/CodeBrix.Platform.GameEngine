using CodeBrix.GameEngine.Drawing.Animation;
using CodeBrix.GameEngine.Drawing.Collisions;
using CodeBrix.GameEngine.Navigation;
using CodeBrix.GameEngine.Physics.Collisions;
using CodeBrix.GameEngine.Physics.Movement;
using CodeBrix.GameEngine.Rendering.Backbuffers;
using CodeBrix.GameEngine.Rendering.Views;
using CodeBrix.GameEngine.Scenes;
using System.Text.Json;
using System.Text.Json.Serialization;
using CodeBrix.Json.Extensions.References;
using System.Drawing;
using System.Numerics;
using System.Runtime.Serialization;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.GameEngine.Drawing.Sprites; //was previously: Gondwana.Drawing.Sprites;
/// <summary>
/// Represents a movable visual element on a scene layer that can be positioned, animated, and rendered with collision detection.
/// Sprites support alignment, positioning, animation, and can be managed through the <see cref="SpriteManager"/>.
/// </summary>
[JsonReferenceable]
public partial class Sprite : Tile, IMovableOnSceneLayer, ICollisionMovableEntity, IDisposable
{
    /// <summary>
    /// Occurs when the sprite has moved to a new position on the scene layer.
    /// </summary>
    public event Action<SpriteMovedEventArgs>? SpriteMoved;

    /// <summary>
    /// Occurs when the sprite's visual bounds have changed - for example after a rotation, alignment,
    /// offset, or frame-size change - and the affected region has been queued for refresh.
    /// </summary>
    /// <remarks>
    /// This event reports appearance changes rather than movement; use <see cref="SpriteMoved"/> to observe
    /// changes to the sprite's scene-layer coordinates. The handler receives the sprite whose bounds changed.
    /// </remarks>
    public event Action<Sprite>? VisualBoundsChanged;

    /// <summary>
    /// Occurs when the sprite is being disposed.
    /// </summary>
    public event Action<Sprite>? Disposing;

    #region private / internal fields

    [JsonPropertyName("SceneLayer")]
    internal SceneLayer _sceneLayer;

    private HorizontalAlignment _horizAlign;
    private VerticalAlignment _vertAlign;
    private int _nudgeX;
    private int _nudgeY;
    private Size _renderSize;
    private float _rotation;

    internal bool _pendingDispose = false;

    [JsonPropertyName("SceneLayerCoordinates")]
    private PointF _sceneLayerCoordinates;

    #endregion private / internal fields

    #region constructors / finalizer

    [JsonConstructor]
    internal Sprite() { }

    /// <summary>
    /// Initializes a new instance of the <see cref="Sprite"/> class with the specified scene layer and frame.
    /// </summary>
    /// <param name="sceneLayer">The scene layer to attach the sprite to.</param>
    /// <param name="frame">The initial frame for the sprite.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="sceneLayer"/> is null.</exception>
    protected internal Sprite(SceneLayer sceneLayer, Frame frame)
        : this(sceneLayer, frame, SpriteManager.Instance.DefaultCollisionProfile)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Sprite"/> class with the specified scene layer,
    /// frame and scene collision profile.
    /// </summary>
    /// <param name="sceneLayer">The scene layer to attach the sprite to.</param>
    /// <param name="frame">The initial frame for the sprite.</param>
    /// <param name="collisionProfileName">
    /// The name of the scene collision profile that supplies the sprite's collision group and
    /// interaction mask. The name is retained and resolved later when the layer has no scene yet.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="sceneLayer"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="collisionProfileName"/> is null or whitespace.</exception>
    protected internal Sprite(SceneLayer sceneLayer, Frame frame, string collisionProfileName)
    {
        if (sceneLayer == null)
            throw new ArgumentNullException(nameof(sceneLayer), "Sprite must be attached to a SceneLayer.");

        _sceneLayer = sceneLayer;
        animator = new Animator(this);
        pauseAnimation = false;
        _horizAlign = HorizontalAlignment.Center;
        _vertAlign = VerticalAlignment.Bottom;
        _nudgeX = 0;
        _nudgeY = 0;

        Movement = new MovementController(this, MovementState.ForSceneLayer(), this.SceneLayer);

        // The collider is attached BEFORE the first frame is assigned, so that a frame carrying a
        // collision type can register the sprite with the layer's collider registry right away.
        AttachCollider(new TileCollider(this, collisionGroup: CollisionMasks.None, collidesWith: CollisionMasks.None));

        SetCollisionProfile(collisionProfileName);
        CurrentFrame = frame;

        if (SpriteManager.Instance.SizeNewSpritesToSceneLayer)
            _renderSize = new Size(_sceneLayer.TileWidth, _sceneLayer.TileHeight);
        else
            _renderSize = CurrentFrame.TileSize;

        zOrder = 1;

        _sceneLayer.RefreshQueue.AddWorldRect(VisualBoundsWorld);

        SpriteManager.Instance.AddSprite(this);
    }

    /// <summary>
    /// Copy constructor used when cloning a sprite onto a scene layer. The clone's movement
    /// controller and collider are built against <paramref name="sceneLayer"/>, so a clone
    /// placed on a different layer wraps and bounds against that layer rather than the source's.
    /// </summary>
    /// <param name="sprite">The sprite to copy.</param>
    /// <param name="sceneLayer">The scene layer the clone is attached to.</param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="sprite"/> or <paramref name="sceneLayer"/> is null.
    /// </exception>
    internal Sprite(Sprite sprite, SceneLayer sceneLayer)
    {
        ArgumentNullException.ThrowIfNull(sprite);

        _sceneLayer = sceneLayer
            ?? throw new ArgumentNullException(nameof(sceneLayer), "Sprite must be attached to a SceneLayer.");

        animator = new Animator(this);

        frame = sprite.frame;
        _horizAlign = sprite._horizAlign;
        _vertAlign = sprite._vertAlign;
        _nudgeX = sprite._nudgeX;
        _nudgeY = sprite._nudgeY;
        _renderSize = sprite._renderSize;
        _rotation = sprite._rotation;
        ZOrder = sprite.zOrder;
        visible = sprite.visible;
        _sceneLayerCoordinates = sprite.SceneLayerCoordinates;
        NavigationProfileName = sprite.NavigationProfileName;
        SweepFastMovement = sprite.SweepFastMovement;

        CopyCollisionSettingsFrom(sprite);

        Movement = new MovementController(this, MovementState.ForSceneLayer(), this.SceneLayer);
        AttachCollider(new TileCollider(this, collisionGroup: CollisionMasks.None, collidesWith: CollisionMasks.None));

        if (string.IsNullOrWhiteSpace(CollisionProfileName))
            SetCollisionProfile(SpriteManager.Instance.DefaultCollisionProfile);

        _sceneLayer.RefreshQueue.AddWorldRect(VisualBoundsWorld);

        SpriteManager.Instance.AddSprite(this);
        CopyAnimationStateFrom(sprite);
    }

    /// <summary>
    /// Finalizes an instance of the <see cref="Sprite"/> class and releases unmanaged resources.
    /// </summary>
    ~Sprite()
    {
        Dispose();
    }

    /// <summary>
    /// Rebuilds the live wiring a deserialized sprite is missing — animator, movement
    /// controller, and collider — and queues its screen area for refresh. Registration with
    /// <see cref="SpriteManager"/> is NOT done here; <see cref="EngineState"/>'s merge step
    /// owns registry membership.
    /// </summary>
    internal void RehydrateAfterDeserialization()
    {
        animator = new Animator(this);
        pauseAnimation = false;

        RehydrateCollisionAdjustAfterDeserialization();

        Movement = new MovementController(this, MovementState.ForSceneLayer(), this.SceneLayer);

        // AttachCollider re-applies the saved profile, collision type and registration; a save
        // written before collision profiles existed carries no profile name, so the sprite falls
        // back to the sprite manager's default.
        AttachCollider(new TileCollider(this, collisionGroup: CollisionMasks.None, collidesWith: CollisionMasks.None));

        if (string.IsNullOrWhiteSpace(CollisionProfileName))
            SetCollisionProfile(SpriteManager.Instance.DefaultCollisionProfile);

        _sceneLayer?.RefreshQueue?.AddWorldRect(VisualBoundsWorld);
    }

    #endregion constructors / finalizer

    #region IMovable / ICollisionMovableEntity Members

    /// <summary>
    /// Gets the movement space used by this sprite.
    /// </summary>
    public MovementSpace PositionSpace => MovementSpace.Grid;

    /// <summary>
    /// Gets the current position of the sprite in scene layer coordinates.
    /// </summary>
    /// <returns>A <see cref="Vector2"/> representing the sprite's position.</returns>
    public Vector2 GetPosition() => new Vector2(_sceneLayerCoordinates.X, _sceneLayerCoordinates.Y);

    /// <summary>
    /// Sets the position of the sprite in scene layer grid coordinates and updates the display.
    /// </summary>
    /// <param name="pos">The new position for the sprite.</param>
    public void SetPosition(Vector2 pos)
    {
        PointF oldCoord = _sceneLayerCoordinates;
        Rectangle oldDraw = VisualBoundsWorld;

        // commit the move
        _sceneLayerCoordinates = new PointF(pos.X, pos.Y);

        // compute destination draw rect AFTER updating coords
        Rectangle newDraw = VisualBoundsWorld;

        Rectangle movementWorldRect = Rectangle.Union(oldDraw, newDraw);
        movementWorldRect.Inflate(5, 5);

        _sceneLayer.RefreshQueue.AddWorldRect(movementWorldRect);

        SpriteMoved?.Invoke(new SpriteMovedEventArgs(this, oldCoord, _sceneLayerCoordinates));
    }

    /// <summary>
    /// Gets or sets the clockwise visual rotation, in degrees, around the centre of the
    /// sprite's render rectangle. Values are normalised into the range 0 (inclusive) to
    /// 360 (exclusive).
    /// </summary>
    /// <remarks>
    /// Rotation affects rendering and dirty-region bounds only. Collision geometry stays
    /// axis-aligned and continues to use <see cref="Tile.CollisionArea"/>.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when the supplied value is not a finite number of degrees.
    /// </exception>
    [JsonInclude]
    public float Rotation
    {
        get { return _rotation; }
        set
        {
            if (!float.IsFinite(value))
                throw new ArgumentOutOfRangeException(nameof(value), "Rotation must be a finite number of degrees.");

            float normalized = value % 360f;

            if (normalized < 0f)
                normalized += 360f;

            if (_rotation.Equals(normalized))
                return;

            // add to refresh queue before and after property change
            if (_sceneLayer != null)
            {
                var oldBounds = this.VisualBoundsWorld;
                _rotation = normalized;
                InvalidateVisualChange(oldBounds, this.VisualBoundsWorld);
            }
            else
                _rotation = normalized;
        }
    }

    /// <summary>
    /// Gets the axis-aligned world-pixel bounds enclosing the rotated sprite. With a
    /// <see cref="Rotation"/> of zero this is identical to <see cref="DrawLocationWorld"/>.
    /// </summary>
    [JsonIgnore]
    public Rectangle VisualBoundsWorld => GetRotatedBounds(DrawLocationWorld, _rotation);

    /// <summary>
    /// Gets the axis-aligned screen-pixel bounds enclosing the rotated sprite.
    /// </summary>
    /// <param name="view">The view supplying the camera and viewport transformation.</param>
    /// <returns>The rotated sprite's bounding rectangle in screen space.</returns>
    public RectangleF GetVisualBoundsScreen(View view) =>
        GetRotatedBounds(GetDrawLocationScreen(view), _rotation);

    internal RectangleF GetVisualBoundsScreen(RectangleF renderRectScreen) =>
        GetRotatedBounds(renderRectScreen, _rotation);

    /// <summary>
    /// Draws this sprite to the supplied backbuffer, applying <see cref="Rotation"/> about the centre of
    /// <paramref name="destRectScreen"/> before the frame is drawn.
    /// </summary>
    /// <param name="backbuffer">The backbuffer that receives the sprite's current frame.</param>
    /// <param name="destRectScreen">The destination rectangle in screen coordinates.</param>
    /// <remarks>
    /// Rotation lives here rather than in each backbuffer so every rendering backend produces the same
    /// transformed output. When <see cref="Rotation"/> is zero the base implementation is used unchanged.
    /// </remarks>
    public override void Draw(BackbufferBase backbuffer, RectangleF destRectScreen)
    {
        if (_rotation == 0f)
        {
            base.Draw(backbuffer, destRectScreen);
            return;
        }

        float centerX = destRectScreen.Left + (destRectScreen.Width * 0.5f);
        float centerY = destRectScreen.Top + (destRectScreen.Height * 0.5f);
        var canvas = backbuffer.Canvas;

        canvas.Save();

        try
        {
            canvas.RotateDegrees(_rotation, centerX, centerY);
            base.Draw(backbuffer, destRectScreen);
        }
        finally
        {
            canvas.Restore();
        }
    }

    /// <summary>
    /// Applies a world-pixel translation. Used by collision resolution.
    /// </summary>
    /// <param name="dx">The horizontal pixel offset to apply.</param>
    /// <param name="dy">The vertical pixel offset to apply.</param>
    public void TranslateWorldPx(int dx, int dy)
    {
        if (dx == 0 && dy == 0)
            return;

        // Use the integer collision rectangle only to determine how a world-pixel
        // translation maps into the scene layer's coordinate system.
        var originalRect = CollisionArea;
        var translatedRect = originalRect;

        translatedRect.X += dx;
        translatedRect.Y += dy;

        var originalSceneCoord = GetSceneLayerCoordsFromSpriteWorldRect(originalRect);

        var translatedSceneCoord = GetSceneLayerCoordsFromSpriteWorldRect(translatedRect);

        var sceneDelta = new Vector2(
            translatedSceneCoord.X - originalSceneCoord.X,
            translatedSceneCoord.Y - originalSceneCoord.Y);

        // Apply only the calculated delta to the precise current position.
        // Do not reconstruct the absolute position from the integer rectangle.
        SetPosition(GetPosition() + sceneDelta);
    }

    /// <inheritdoc/>
    public void CancelVelocityComponent(bool cancelX, bool cancelY)
    {
        Movement.ZeroVelocityComponent(cancelX, cancelY);
    }

    /// <summary>
    /// Gets or sets whether this sprite is stopped by every wall on its way, however fast it is;
    /// <see langword="null"/>, the default, leaves it to <see cref="SceneLayer.SweepFastMovers"/>, which also
    /// describes what it does.
    /// </summary>
    /// <remarks>The setting is saved with the game and is copied to clones.</remarks>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? SweepFastMovement { get; set; }

    /// <summary>
    /// Makes the next move of this sprite a jump to another place. Call it after you have put a swept sprite
    /// somewhere else on purpose, for example through a door or for a new life; otherwise the first wall on the
    /// way stops it. For a sprite that is not swept it does nothing.
    /// </summary>
    public void ForgetMotion()
    {
        if (_collider is { } collider)
            _sceneLayer.ColliderRegistry.ForgetMotion(collider);
    }

    #endregion IMovable / ICollisionMovableEntity Members

    #region public properties

    /// <summary>
    /// Gets the movement controller for this sprite.
    /// </summary>
    [JsonIgnore]
    public MovementController Movement { get; private set; }

    /// <summary>
    /// Gets the name of the navigation profile chosen with <see cref="SetNavigationProfile"/>, or
    /// <see langword="null"/> when the sprite follows the rules of the map alone.
    /// </summary>
    /// <remarks>
    /// The name is saved with the game and is copied to clones; the profiles themselves are not saved, see
    /// <see cref="Scene.NavigationProfiles"/>.
    /// </remarks>
    [JsonInclude]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? NavigationProfileName { get; private set; }

    /// <summary>
    /// Gets the movement rules of this sprite from its scene, or <see langword="null"/> when no profile was
    /// chosen.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown when the sprite has a profile but no scene.</exception>
    /// <exception cref="KeyNotFoundException">
    /// Thrown when the scene has no profile of the chosen name.
    /// </exception>
    [JsonIgnore]
    public NavigationProfile? NavigationProfile
    {
        get
        {
            if (NavigationProfileName is not { } name)
                return null;

            var scene = _sceneLayer?.Scene
                ?? throw new InvalidOperationException($"Navigation profile '{name}' requires a scene.");

            return scene.NavigationProfiles.Get(name);
        }
    }

    /// <summary>
    /// Chooses the movement rules this sprite uses in later calls of
    /// <see cref="MovementController.NavigateTo(NavigationGrid, Point, float)"/>. A movement that has begun
    /// keeps its rules.
    /// </summary>
    /// <param name="name">
    /// The name of a profile in <see cref="Scene.NavigationProfiles"/>, or <see langword="null"/> for the
    /// rules of the map alone.
    /// </param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="name"/> is empty.</exception>
    /// <exception cref="KeyNotFoundException">Thrown when the scene has no profile of this name.</exception>
    public void SetNavigationProfile(string? name)
    {
        if (name is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            _sceneLayer.Scene?.NavigationProfiles.Get(name);
        }

        NavigationProfileName = name;
    }

    /// <summary>
    /// Gets or sets the horizontal alignment of the sprite relative to its scene layer coordinates.
    /// </summary>
    [JsonInclude]
    public HorizontalAlignment HorizAlign
    {
        get { return _horizAlign; }
        set => SetVisualProperty(ref _horizAlign, value);
    }

    /// <summary>
    /// Gets or sets the vertical alignment of the sprite relative to its scene layer coordinates.
    /// </summary>
    [JsonInclude]
    public VerticalAlignment VertAlign
    {
        get { return _vertAlign; }
        set => SetVisualProperty(ref _vertAlign, value);
    }

    /// <summary>
    /// Gets or sets the horizontal pixel offset (nudge) to apply to the sprite's position.
    /// </summary>
    [JsonInclude]
    public int NudgeX
    {
        get { return _nudgeX; }
        set => SetVisualProperty(ref _nudgeX, value);
    }

    /// <summary>
    /// Gets or sets the vertical pixel offset (nudge) to apply to the sprite's position.
    /// </summary>
    [JsonInclude]
    public int NudgeY
    {
        get { return _nudgeY; }
        set => SetVisualProperty(ref _nudgeY, value);
    }

    /// <summary>
    /// Gets or sets the size at which the sprite will be rendered.
    /// </summary>
    [JsonInclude]
    public Size RenderSize
    {
        get { return _renderSize; }
        set => SetVisualProperty(ref _renderSize, value);
    }

    /// <summary>
    /// Gets or sets the current frame displayed by the sprite. Overridden so that a frame
    /// change invalidates the rotated visual bounds rather than the unrotated draw rectangle.
    /// </summary>
    [JsonInclude]
    public override Frame CurrentFrame
    {
        get { return base.CurrentFrame; }
        set
        {
            // add to refresh queue before and after property change
            if (_sceneLayer != null)
            {
                var oldBounds = this.VisualBoundsWorld;
                base.CurrentFrame = value;
                InvalidateVisualChange(oldBounds, this.VisualBoundsWorld);
            }
            else
                base.CurrentFrame = value;
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether the sprite is visible and should be rendered.
    /// Overridden so that the refresh covers the rotated visual bounds.
    /// </summary>
    [JsonInclude]
    public override bool Visible
    {
        get { return visible; }
        set
        {
            if (visible == value)
                return;

            visible = value;
            _sceneLayer?.RefreshQueue?.AddWorldRect(VisualBoundsWorld);
        }
    }

    /// <summary>
    /// Gets the world-space pixel rectangle where the sprite will be drawn, taking into account alignment, size, and nudge offsets.
    /// </summary>
    [JsonIgnore]
    public override Rectangle DrawLocationWorld
    {
        get
        {
            // get the "top left" of the Sprite gridCoordinates value
            Point pxlPt = _sceneLayer.CoordinateSystem.GetAnchorPixelAtSceneLayerCoordinates(_sceneLayer, SceneLayerCoordinates);

            // adjust X coord
            switch (HorizAlign)
            {
                case HorizontalAlignment.Left:
                    // no adjustment necessary
                    break;

                case HorizontalAlignment.Center:
                    // shift right by half the difference between Tile Width values
                    // if Sprite Width > GridPt Width, Sprite will shift left
                    pxlPt.X += (_sceneLayer.TileWidth - _renderSize.Width) / 2;
                    break;

                case HorizontalAlignment.Right:
                    // shift right by the entire difference between Tile Width values
                    // if Sprite Width > GridPt Width, Sprite will shift left
                    pxlPt.X += (_sceneLayer.TileWidth - _renderSize.Width);
                    break;

                default:
                    // shouldn't get here...
                    break;
            }

            // adjust Y coord
            switch (VertAlign)
            {
                case VerticalAlignment.Top:
                    // no adjustment necessary
                    break;

                case VerticalAlignment.Middle:
                    // shift down by half the difference between Tile Height values
                    // if Sprite Height > GridPt Height, Sprite will shift up
                    pxlPt.Y += (_sceneLayer.TileHeight - _renderSize.Height) / 2;
                    break;

                case VerticalAlignment.Bottom:
                    // shift down by the entire difference between Tile Height values
                    // if Sprite Height > GridPt Height, Sprite will shift up
                    pxlPt.Y += (_sceneLayer.TileHeight - _renderSize.Height);
                    break;

                default:
                    // shouldn't get here...
                    break;
            }

            pxlPt.X += NudgeX;
            pxlPt.Y += NudgeY;

            return new Rectangle(pxlPt, _renderSize);
        }
    }

    /// <summary>
    /// Gets a value indicating whether the sprite's position is fixed. Always returns false for sprites.
    /// </summary>
    [JsonIgnore]
    public override bool IsPositionFixed => false;

    /// <summary>
    /// Gets the scene layer coordinates of the sprite.
    /// </summary>
    [JsonIgnore]
    public override PointF SceneLayerCoordinates => _sceneLayerCoordinates;

    /// <summary>
    /// Gets the scene layer that this sprite is attached to.
    /// </summary>
    [JsonIgnore]
    public override SceneLayer SceneLayer => _sceneLayer;

    /// <summary>
    /// Gets or sets the Z-order (depth) of the sprite for rendering. Higher values are drawn on top.
    /// Minimum value is 1.
    /// </summary>
    [JsonInclude]
    public override int ZOrder
    {
        get { return zOrder; }
        set
        {
            value = Math.Max(1, value);

            if (zOrder == value)
                return;

            base.ZOrder = value;
            _sceneLayer?.RefreshQueue?.AddWorldRect(VisualBoundsWorld);
        }
    }

    #endregion public properties

    #region internal methods

    /// <summary>
    /// Converts a sprite's world-pixel rectangle back into SceneLayer coordinates,
    /// reversing any visual placement adjustments (nudges and alignment) applied
    /// during rendering. This is primarily used when collision resolution modifies
    /// a sprite's position in pixel space and the sprite's SceneLayer position
    /// must be updated to match.
    /// </summary>
    /// <param name="worldRectPx">The world-pixel rectangle to convert.</param>
    /// <returns>The scene layer coordinates corresponding to the world-pixel rectangle.</returns>
    internal PointF GetSceneLayerCoordsFromSpriteWorldRect(Rectangle worldRectPx)
    {
        // work the Sprites.DrawLocation method backwards...
        worldRectPx.X -= NudgeX;
        worldRectPx.Y -= NudgeY;

        // adjust X coord
        switch (HorizAlign)
        {
            case HorizontalAlignment.Left:
                // no adjustment necessary
                break;

            case HorizontalAlignment.Center:
                // shift left by half the difference between Tile Width values
                // if Sprite Width > GridPt Width, Sprite will shift right
                worldRectPx.X -= (_sceneLayer.TileWidth - worldRectPx.Width) / 2;
                break;

            case HorizontalAlignment.Right:
                // shift left by the entire difference between Tile Width values
                // if Sprite Width > GridPt Width, Sprite will shift right
                worldRectPx.X -= (_sceneLayer.TileWidth - worldRectPx.Width);
                break;

            default:
                // shouldn't get here...
                break;
        }

        // adjust Y coord
        switch (VertAlign)
        {
            case VerticalAlignment.Top:
                // no adjustment necessary
                break;

            case VerticalAlignment.Middle:
                // shift up by half the difference between Tile Height values
                // if Sprite Height > GridPt Height, Sprite will shift down
                worldRectPx.Y -= (_sceneLayer.TileHeight - worldRectPx.Height) / 2;
                break;

            case VerticalAlignment.Bottom:
                // shift up by the entire difference between Tile Height values
                // if Sprite Height > GridPt Height, Sprite will shift down
                worldRectPx.Y -= (_sceneLayer.TileHeight - worldRectPx.Height);
                break;

            default:
                // shouldn't get here...
                break;
        }

        // find and return the grid coordinates after the Sprite adjustments have been considered
        return _sceneLayer.CoordinateSystem.GetSceneLayerCoordinatesAtPixel(_sceneLayer, worldRectPx.Location);
    }

    #endregion

    #region IDisposable Members

    /// <summary>
    /// Releases all resources used by the sprite and removes it from the sprite manager.
    /// </summary>
    public override void Dispose()
    {
        _pendingDispose = true;
    }

    internal void DisposeImmediate()
    {
        GC.SuppressFinalize(this);

        // An event of this sprite may be the one that disposes of it (a game loaded at a waypoint): what
        // raised the event must see that the sprite is gone.
        _pendingDispose = true;

        Disposing?.Invoke(this);

        if (_sceneLayer != null)
        {
            // Mark the last draw region as dirty so the background under this sprite is repainted.
            // VisualBoundsWorld is a world-space rectangle that also covers any rotation.
            // A sprite on a layer that was never made live (for example one read from a save
            // whose scenes were not merged) has no refresh queue.
            _sceneLayer.RefreshQueue?.AddWorldRect(VisualBoundsWorld);
        }

        // clear the events
        SpriteMoved = null;
        VisualBoundsChanged = null;
        StateChanged = null;
        Disposing = null;

        base.Dispose();
    }

    #endregion IDisposable Members

    #region rotation helpers

    /// <summary>
    /// Sets a field that changes where or how large the sprite is drawn, and has the area before and after the
    /// change drawn again. Does nothing when the value is the same.
    /// </summary>
    private void SetVisualProperty<T>(ref T field, T value)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return;

        // add to refresh queue before and after property change
        var oldBounds = _sceneLayer is null ? Rectangle.Empty : VisualBoundsWorld;
        field = value;

        if (_sceneLayer is not null)
            InvalidateVisualChange(oldBounds, VisualBoundsWorld);
    }

    /// <summary>
    /// Queues the union of the sprite's previous and current visual bounds for refresh,
    /// inflated slightly to absorb rounding at the edges of a rotated rectangle, then raises
    /// <see cref="VisualBoundsChanged"/>.
    /// </summary>
    private void InvalidateVisualChange(Rectangle oldBounds, Rectangle newBounds)
    {
        if (_sceneLayer == null)
            return;

        var dirtyBounds = Rectangle.Union(oldBounds, newBounds);
        dirtyBounds.Inflate(2, 2);
        _sceneLayer.RefreshQueue?.AddWorldRect(dirtyBounds);

        VisualBoundsChanged?.Invoke(this);
    }

    /// <summary>
    /// Returns the smallest whole-pixel rectangle enclosing <paramref name="rect"/> after it is
    /// rotated clockwise by <paramref name="degrees"/> about its own centre.
    /// </summary>
    private static Rectangle GetRotatedBounds(Rectangle rect, float degrees)
    {
        if (degrees % 360f == 0f)
            return rect;

        var bounds = GetRotatedBounds(new RectangleF(rect.X, rect.Y, rect.Width, rect.Height), degrees);

        return Rectangle.FromLTRB(
            (int)MathF.Floor(bounds.Left),
            (int)MathF.Floor(bounds.Top),
            (int)MathF.Ceiling(bounds.Right),
            (int)MathF.Ceiling(bounds.Bottom));
    }

    /// <summary>
    /// Returns the axis-aligned rectangle enclosing <paramref name="rect"/> after it is rotated
    /// clockwise by <paramref name="degrees"/> about its own centre.
    /// </summary>
    private static RectangleF GetRotatedBounds(RectangleF rect, float degrees)
    {
        if (rect.IsEmpty || degrees % 360f == 0f)
            return rect;

        float radians = degrees * MathF.PI / 180f;
        float sin = MathF.Abs(MathF.Sin(radians));
        float cos = MathF.Abs(MathF.Cos(radians));
        float width = (rect.Width * cos) + (rect.Height * sin);
        float height = (rect.Width * sin) + (rect.Height * cos);
        float centerX = rect.Left + (rect.Width * 0.5f);
        float centerY = rect.Top + (rect.Height * 0.5f);

        return new RectangleF(
            centerX - (width * 0.5f),
            centerY - (height * 0.5f),
            width,
            height);
    }

    #endregion rotation helpers
}