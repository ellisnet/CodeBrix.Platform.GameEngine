using CodeBrix.GameEngine.Physics.Collisions;
using CodeBrix.GameEngine.Rendering.Views;
using CodeBrix.GameEngine.Scenes;
using CodeBrix.GameEngine.Skia;
using CodeBrix.GameEngine.Timers;
using System.Collections.ObjectModel;
using System.Drawing;
using System.Numerics;
using CodeBrix.GameEngine.Drawing.Animation;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.GameEngine.Drawing.Sprites; //was previously: Gondwana.Drawing.Sprites;
public sealed class SpriteManager : IDisposable
{
    private static readonly Lazy<SpriteManager> _instance = new(() => new SpriteManager());

    public static SpriteManager Instance => _instance.Value;

    internal readonly List<Sprite> _spriteList = new();
    private readonly object _spriteListLock = new();

    private long _lastTick = EngineSimulationClock.GetCurrentTick();

    /// <summary>
    /// Event raised when a new sprite is created.
    /// </summary>
    public event Action<Sprite>? SpriteCreated;

    private SpriteManager() { }

    /// <summary>
    /// Gets a read-only collection of all sprites currently managed by the sprite manager.
    /// </summary>
    public ReadOnlyCollection<Sprite> AllSprites
    {
        get
        {
            lock (_spriteListLock)
                return new List<Sprite>(_spriteList).AsReadOnly();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether new sprites should be automatically sized to their scene layer.
    /// </summary>
    public bool SizeNewSpritesToSceneLayer { get; set; } = true;

    private string _defaultCollisionProfile = CollisionProfileNames.Actor;

    /// <summary>
    /// Gets or sets the name of the scene collision profile assigned to newly created sprites when
    /// no profile is specified explicitly.
    /// </summary>
    /// <value>Defaults to <see cref="CollisionProfileNames.Actor"/>.</value>
    /// <exception cref="ArgumentException">Thrown when the value is null or whitespace.</exception>
    public string DefaultCollisionProfile
    {
        get => _defaultCollisionProfile;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("Default collision profile cannot be empty.", nameof(value));

            _defaultCollisionProfile = value;
        }
    }

    #region public methods

    /// <summary>
    /// Creates a new sprite on the specified scene layer with the given frame.
    /// </summary>
    /// <param name="sceneLayer">The scene layer on which to create the sprite.</param>
    /// <param name="frame">The frame to use for the sprite.</param>
    /// <param name="id">Optional nickname/identifier for the sprite.</param>
    /// <param name="collisionProfileName">
    /// Optional scene collision profile name. When omitted, <see cref="DefaultCollisionProfile"/> is used.
    /// </param>
    /// <returns>The newly created sprite.</returns>
    public Sprite CreateSprite(
        SceneLayer sceneLayer,
        Frame frame,
        string? id = null,
        string? collisionProfileName = null)
    {
        var profileName = string.IsNullOrWhiteSpace(collisionProfileName)
            ? DefaultCollisionProfile
            : collisionProfileName;

        var sprite = new Sprite(sceneLayer, frame, profileName);
        sprite.Nickname = id;
        PublishCreatedSprite(sprite);
        return sprite;
    }

    /// <summary>
    /// Creates a new sprite with the values of a template.
    /// </summary>
    /// <param name="template">The template, whose values are copied.</param>
    /// <param name="sceneLayer">The scene layer on which to create the sprite.</param>
    /// <param name="position">The position in the grid coordinates of the layer.</param>
    /// <param name="id">Optional nickname/identifier for the sprite.</param>
    /// <returns>The newly created sprite. <see cref="SpriteCreated"/> sees it with all its values.</returns>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="template"/> or <paramref name="sceneLayer"/> is null.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the position or the rotation is not finite.</exception>
    /// <exception cref="ArgumentException">
    /// Thrown when the template has both a cycle and a state machine, or its cycle or its state does not exist.
    /// </exception>
    /// <exception cref="KeyNotFoundException">
    /// Thrown when the scene does not have the collision profile or the navigation profile.
    /// </exception>
    public Sprite CreateSprite(SpriteTemplate template, SceneLayer sceneLayer, Vector2 position, string? id = null)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(sceneLayer);

        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y))
            throw new ArgumentOutOfRangeException(nameof(position), position, "The position must be finite.");

        if (template.AnimationKey is not null && template.StateMachine is not null)
            throw new ArgumentException("A template has either a cycle or a state machine.", nameof(template));

        Cycle? cycle = template.AnimationKey is null
            ? null
            : Cycle.GetAnimationCycle(template.AnimationKey)
                ?? throw new ArgumentException($"No cycle '{template.AnimationKey}' is registered.", nameof(template));

        var profileName = string.IsNullOrWhiteSpace(template.CollisionProfileName)
            ? DefaultCollisionProfile
            : template.CollisionProfileName;

        var sprite = new Sprite(sceneLayer, template.Frame, profileName);

        try
        {
            sprite.Nickname = id;
            sprite.ZOrder = template.ZOrder;
            sprite.Rotation = template.Rotation;
            sprite.HorizAlign = template.HorizAlign;
            sprite.VertAlign = template.VertAlign;
            sprite.NudgeX = template.NudgeX;
            sprite.NudgeY = template.NudgeY;
            sprite.EnableFog = template.EnableFog;

            if (template.RenderSize is { } renderSize)
                sprite.RenderSize = renderSize;

            sprite.SetPosition(position);

            if (template.NavigationProfileName is not null)
                sprite.SetNavigationProfile(template.NavigationProfileName);

            if (template.AdjustCollisionArea is { } insets)
                sprite.AdjustCollisionArea = insets;

            if (template.CollisionType is { } collisionType)
                sprite.CollisionType = collisionType;

            sprite.AdjustCollisionAreaByFrame = template.AdjustCollisionAreaByFrame;
            sprite.CollisionTypeByFrame = template.CollisionTypeByFrame;
            sprite.SweepFastMovement = template.SweepFastMovement;

            if (template.StateMachine is not null)
            {
                sprite.BindStateMachine(template.StateMachine, template.InitialState, template.StartAnimation);
            }
            else if (cycle is not null)
            {
                sprite.TileAnimator.CurrentCycle = cycle;

                if (template.StartAnimation)
                    sprite.TileAnimator.StartAnimation();
            }

            // last, so that no frame shows the sprite half made
            sprite.Visible = template.Visible;
        }
        catch
        {
            RemoveUnfinishedSprite(sprite);
            throw;
        }

        PublishCreatedSprite(sprite);
        return sprite;
    }

    /// <summary>
    /// Creates a copy of the specified sprite, preserving its current scene layer.
    /// </summary>
    /// <param name="sprite">The sprite to clone. Cannot be null.</param>
    /// <returns>A new Sprite instance that is a copy of the specified sprite, assigned to the same scene layer.</returns>
    public Sprite CloneSprite(Sprite sprite) => CloneSprite(sprite, sprite.SceneLayer);

    /// <summary>
    /// Creates a clone of the specified sprite on the given scene layer.
    /// </summary>
    /// <param name="sprite">The sprite to clone.</param>
    /// <param name="sceneLayer">The scene layer for the cloned sprite.</param>
    /// <returns>The cloned sprite.</returns>
    public Sprite CloneSprite(Sprite sprite, SceneLayer sceneLayer)
    {
        Sprite newSprite = new Sprite(sprite, sceneLayer);

        PublishCreatedSprite(newSprite);
        return newSprite;
    }

    /// <summary>
    /// Creates a clone of the sprite with the specified ID on the given scene layer.
    /// </summary>
    /// <param name="id">The ID/nickname of the sprite to clone.</param>
    /// <param name="sceneLayer">The scene layer for the cloned sprite.</param>
    /// <returns>The cloned sprite, or null if no sprite with the specified ID exists.</returns>
    public Sprite? CloneSprite(string id, SceneLayer sceneLayer)
    {
        Sprite? sprite = GetSpriteByID(id);

        if (sprite != null)
            return CloneSprite(sprite, sceneLayer);

        return null;
    }

    /// <summary>
    /// Removes and disposes the specified sprite.
    /// </summary>
    /// <param name="sprite">The sprite to remove.</param>
    public void Remove(Sprite sprite)
    {
        sprite.Dispose();
    }

    /// <summary>
    /// Removes and disposes the sprite with the specified ID.
    /// </summary>
    /// <param name="ID">The ID/nickname of the sprite to remove.</param>
    public void Remove(string ID)
    {
        Sprite? sprite = GetSpriteByID(ID);
        if (sprite != null)
            Remove(sprite);
    }

    /// <summary>
    /// Removes and disposes all sprites currently managed by the sprite manager.
    /// </summary>
    public void Clear()
    {
        List<Sprite> tempSprites;
        lock (_spriteListLock)
            tempSprites = new List<Sprite>(_spriteList);
        foreach (Sprite sprite in tempSprites)
            Remove(sprite);
    }

    /// <summary>
    /// Removes and disposes all sprites NOW, without waiting for the engine cycle's deferred
    /// disposal sweep. For quiescent-engine paths only (state load/clear, engine teardown) —
    /// the deferred path exists to keep mid-cycle removal safe.
    /// </summary>
    internal void ClearImmediate()
    {
        List<Sprite> tempSprites;
        lock (_spriteListLock)
        {
            tempSprites = new List<Sprite>(_spriteList);
            _spriteList.Clear();
        }

        foreach (Sprite sprite in tempSprites)
            sprite.DisposeImmediate();
    }

    /// <summary>
    /// Retrieves a sprite by its ID/nickname.
    /// </summary>
    /// <param name="ID">The ID/nickname of the sprite to retrieve.</param>
    /// <returns>The sprite with the specified ID, or null if not found.</returns>
    public Sprite? GetSpriteByID(string ID)
    {
        List<Sprite> snapshot;
        lock (_spriteListLock)
            snapshot = new List<Sprite>(_spriteList);

        foreach (Sprite sprite in snapshot)
        {
            if (sprite.Nickname == ID)
                return sprite;
        }

        return null;
    }

    // world
    /// <summary>
    /// Gets all sprites within the specified world rectangle range.
    /// </summary>
    /// <param name="worldRect">The world rectangle to search within.</param>
    /// <param name="sceneLayer">Optional scene layer to filter by. If null, searches all layers.</param>
    /// <param name="fullEnclosures">If true, only returns sprites fully contained within the rectangle. If false, returns sprites that intersect with the rectangle.</param>
    /// <returns>A list of sprites within the specified range.</returns>
    public List<Sprite> GetSpritesInWorldRectRange(
        Rectangle worldRect,
        SceneLayer? sceneLayer = null,
        bool fullEnclosures = false)
    {
        List<Sprite> retSprites = new();

        List<Sprite> snapshot;
        lock (_spriteListLock)
            snapshot = new List<Sprite>(_spriteList);

        foreach (Sprite sprite in snapshot)
        {
            if ((sceneLayer is null) || (sprite.SceneLayer == sceneLayer))
            {
                if (fullEnclosures)
                {
                    if (worldRect.Contains(sprite.VisualBoundsWorld))
                        retSprites.Add(sprite);
                }
                else
                {
                    if (sprite.VisualBoundsWorld.IntersectsWith(worldRect))
                        retSprites.Add(sprite);
                }
            }
        }

        return retSprites;
    }

    // screen
    /// <summary>
    /// Gets all sprites within the specified view rectangle range.
    /// </summary>
    /// <param name="view">The view to use for coordinate transformation.</param>
    /// <param name="viewRectPx">The view rectangle in pixels to search within.</param>
    /// <param name="sceneLayer">Optional scene layer to filter by. If null, searches all layers.</param>
    /// <param name="fullEnclosures">If true, only returns sprites fully contained within the rectangle. If false, returns sprites that intersect with the rectangle.</param>
    /// <returns>A list of sprites within the specified view range.</returns>
    public List<Sprite> GetSpritesInViewRectRange(
        View view,
        Rectangle viewRectPx,
        SceneLayer? sceneLayer = null,
        bool fullEnclosures = false)
    {
        var retSprites = new List<Sprite>();

        List<Sprite> snapshot;
        lock (_spriteListLock)
            snapshot = new List<Sprite>(_spriteList);

        foreach (var sprite in snapshot)
        {
            if ((sceneLayer is null) || (sprite.SceneLayer == sceneLayer))
            {
                var rectScreen = sprite.GetVisualBoundsScreen(view).ToPixelAlignedRect();

                if (fullEnclosures)
                {
                    if (viewRectPx.Contains(rectScreen))
                        retSprites.Add(sprite);
                }
                else
                {
                    if (rectScreen.IntersectsWith(viewRectPx))
                        retSprites.Add(sprite);
                }
            }
        }

        return retSprites;
    }

    /// <summary>
    /// Gets all sprites at the specified view pixel coordinate.
    /// </summary>
    /// <param name="view">The view to use for coordinate transformation.</param>
    /// <param name="viewPxlPt">The pixel coordinate in the view to check.</param>
    /// <param name="sceneLayer">Optional scene layer to filter by. If null, searches all layers.</param>
    /// <returns>A list of sprites at the specified pixel location.</returns>
    public List<Sprite> GetSpritesAtViewPixel(
        View view,
        Point viewPxlPt,
        SceneLayer? sceneLayer = null)
    {
        var retSprites = new List<Sprite>();

        List<Sprite> snapshot;
        lock (_spriteListLock)
            snapshot = new List<Sprite>(_spriteList);

        foreach (Sprite sprite in snapshot)
        {
            if ((sceneLayer is null) || (sprite.SceneLayer == sceneLayer))
            {
                if (sprite.GetVisualBoundsScreen(view).Contains(viewPxlPt))
                    retSprites.Add(sprite);
            }
        }

        return retSprites;
    }

    #endregion public methods

    #region internal methods

    /// <summary>
    /// Raises <see cref="SpriteCreated"/> for a sprite that has just registered itself. When a handler
    /// throws, the caller never receives the sprite and cannot remove it, so it is taken out of the
    /// registry and disposed before the exception continues.
    /// </summary>
    /// <param name="sprite">The newly created sprite.</param>
    private void PublishCreatedSprite(Sprite sprite)
    {
        try
        {
            SpriteCreated?.Invoke(sprite);
        }
        catch
        {
            RemoveUnfinishedSprite(sprite);
            throw;
        }
    }

    private void RemoveUnfinishedSprite(Sprite sprite)
    {
        lock (_spriteListLock)
            _spriteList.Remove(sprite);

        sprite.DisposeImmediate();
    }

    internal void AddSprite(Sprite sprite)
    {
        lock (_spriteListLock)
            _spriteList.Add(sprite);
    }

    /// <summary>
    /// Resolves retained collision profile names for the sprites whose layer has just become
    /// attached to a scene.
    /// </summary>
    /// <param name="sceneLayer">The layer that joined a scene.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="sceneLayer"/> is null.</exception>
    internal void RefreshCollisionProfiles(SceneLayer sceneLayer)
    {
        ArgumentNullException.ThrowIfNull(sceneLayer);

        List<Sprite> snapshot;

        lock (_spriteListLock)
            snapshot = new List<Sprite>(_spriteList);

        foreach (var sprite in snapshot)
        {
            // A restored or partially built sprite list can hold a null entry; skip it rather
            // than letting a layer join a scene throw.
            if (sprite is null)
                continue;

            if (ReferenceEquals(sprite.SceneLayer, sceneLayer))
                sprite.RefreshCollisionProfile();
        }
    }

    /// <summary>
    /// Shifts the movement time baseline forward after a global engine pause, so sprite
    /// movement does not see the paused time as one giant delta on the first resumed cycle.
    /// </summary>
    /// <param name="pausedTicks">The duration of the pause, in ticks.</param>
    /// <param name="resumeTick">The current tick at the moment of resume.</param>
    internal void ShiftTimeBaselineForResume(long pausedTicks, long resumeTick)
    {
        _lastTick = HighResTimer.ShiftBaselineForResume(_lastTick, pausedTicks, resumeTick);
    }

    internal void MoveSprites(long tick)
    {
        if (tick <= _lastTick)
            return;

        float duration = HighResTimer.GetDuration(_lastTick, tick);

        lock (_spriteListLock)
        {
            for (int i = 0; i < _spriteList.Count; i++)
            {
                var sprite = _spriteList[i];

                if (sprite._pendingDispose)
                    continue;

                sprite.Movement.AdvanceMovement(duration);
                sprite.AdvanceResize(duration);
                sprite.AdvanceJiggle(duration);
            }

            SweepDisposedSprites();
        }

        _lastTick = tick;
    }

    private void SweepDisposedSprites()
    {
        int i = 0;
        while (i < _spriteList.Count)
        {
            if (!_spriteList[i]._pendingDispose)
            {
                i++;
                continue;
            }

            _spriteList[i].DisposeImmediate();

            int last = _spriteList.Count - 1;
            _spriteList[i] = _spriteList[last];
            _spriteList.RemoveAt(last);
        }
    }

    #endregion internal methods

    public void Dispose()
    {
        Clear();
    }
}