using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.GameEngine.Physics.Collisions; //was previously: Gondwana.Physics.Collisions;
/// <summary>
/// Manages registration and querying of colliders, separating them into static and dynamic collections
/// for efficient collision detection.
/// </summary>
public sealed class ColliderRegistry
{
    private readonly HashSet<ICollider> _static = new();
    private readonly HashSet<ICollider> _dynamic = new();

    // Reused by QueryAabb so a broad-phase query does not allocate a fresh instance list and
    // de-duplication set on every call. QueryAabb is not re-entrant, matching QueryInstances.
    private readonly List<ColliderInstance> _instanceScratch = new();
    private readonly HashSet<ICollider> _uniqueScratch = new();

    // Fewer static colliders than this are walked as fast as they are looked up.
    private const int MinimumIndexedColliders = 32;

    private StaticTileIndex? _index;
    private int _staticVersion;
    private int _queriedVersion = -1;
    private int _indexInUse;

    /// <summary>
    /// Gets or sets whether queries may use the index of the static tiles. The results are the same
    /// either way; the tests compare them.
    /// </summary>
    internal bool UseStaticIndex { get; set; } = true;

    /// <summary>
    /// Tells the registry that the bounds of a fixed tile have changed.
    /// </summary>
    /// <param name="tile">The tile whose bounds have changed.</param>
    internal void InvalidateStaticBounds(CodeBrix.GameEngine.Scenes.SceneLayerTile tile)
    {
        if (tile.CollisionsEnabled || (tile.Collider is { } collider && _static.Contains(collider)))
            Interlocked.Increment(ref _staticVersion);
    }

    /// <summary>
    /// Gets or sets the scene layer whose repetition lattice this registry queries through.
    /// </summary>
    internal CodeBrix.GameEngine.Scenes.SceneLayer? SceneLayer { get; set; }

    /// <summary>The value of <see cref="TeleportDistancePx"/> at the start.</summary>
    public const float DefaultTeleportDistancePx = 512f;

    // Where each swept mover was at the end of the last collision step; the others are not in it.
    private readonly Dictionary<ICollider, Aabb> _previousBounds = [];
    private float _teleportDistancePx = DefaultTeleportDistancePx;

    /// <summary>
    /// Gets or sets how far, in world pixels, a swept mover can come between two collision steps. A longer move is
    /// a jump to another place: it is resolved where it ends and nothing on the way stops it. It matters only for
    /// movers swept with <see cref="CodeBrix.GameEngine.Scenes.SceneLayer.SweepFastMovers"/> or
    /// <see cref="CodeBrix.GameEngine.Drawing.Sprites.Sprite.SweepFastMovement"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not finite or is negative.</exception>
    public float TeleportDistancePx
    {
        get => _teleportDistancePx;
        set
        {
            if (!float.IsFinite(value) || value < 0f)
                throw new ArgumentOutOfRangeException(nameof(value), value, "The distance must be finite and not negative.");

            _teleportDistancePx = value;
        }
    }

    /// <summary>
    /// Makes the next move of a swept mover a jump to another place, whatever its length. Call it after you have
    /// put the mover somewhere else on purpose, for example through a door; otherwise the first wall on the way
    /// stops it. For a sprite use <see cref="CodeBrix.GameEngine.Drawing.Sprites.Sprite.ForgetMotion"/>.
    /// </summary>
    /// <param name="collider">The collider of the mover.</param>
    public void ForgetMotion(ICollider collider)
    {
        if (_previousBounds.Count > 0 && collider is not null)
            _previousBounds.Remove(collider);
    }

    internal bool IsDynamicMember(ICollider collider) => _dynamic.Contains(collider);

    internal void ForgetAllMotion() => _previousBounds.Clear();

    internal void RememberBounds(ICollider collider, in Aabb bounds) => _previousBounds[collider] = bounds;

    /// <summary>
    /// Gets how far a swept mover came since the last collision step; zero when that is not known or was a jump.
    /// </summary>
    /// <param name="collider">The collider of the mover.</param>
    /// <param name="now">Where it is now.</param>
    internal Vector2 GetMotion(ICollider collider, in Aabb now)
    {
        if (!_previousBounds.TryGetValue(collider, out var before))
            return Vector2.Zero;

        var from = before.Center;

        // On a wrapped layer a mover may have been put back by a whole period: what counts is the short way.
        if (SceneLayer is { } layer && (layer.WrapHorizontally || layer.WrapVertically))
            from = layer.GetPeriod().Nearest(from, now.Center);

        var motion = new Vector2(now.Center.X - from.X, now.Center.Y - from.Y);
        return motion.Length() <= _teleportDistancePx ? motion : Vector2.Zero;
    }

    /// <summary>
    /// Queries canonical colliders with translated bounds for every overlapping wrapped instance.
    /// Collision masks and the ignored collider apply to canonical identities.
    /// </summary>
    /// <param name="area">The axis-aligned bounding box to query within.</param>
    /// <param name="layerMask">The layer mask to test against each collider's <see cref="ICollider.CollidesWith"/> mask.</param>
    /// <param name="collidesWithMask">The collision mask to test against each collider's <see cref="ICollider.CollisionGroup"/>.</param>
    /// <param name="results">The list to populate with matching instances. This list is cleared before adding results.</param>
    /// <param name="ignore">An optional collider to exclude from the results.</param>
    /// <exception cref="InvalidOperationException">
    /// The owning layer wraps but cannot produce a valid repetition lattice, or the query would
    /// produce more than one million candidate instances.
    /// </exception>
    public void QueryInstances(in Aabb area, int layerMask, int collidesWithMask,
        List<ColliderInstance> results, ICollider? ignore = null)
    {
        results.Clear();

        // an empty area overlaps nothing
        if (area.Width <= 0 || area.Height <= 0)
            return;

        var layer = SceneLayer;
        var periodic = layer is not null && (layer.WrapHorizontally || layer.WrapVertically);
        var period = periodic ? layer!.GetPeriod() : default;
        var query = new System.Drawing.RectangleF(area.MinX, area.MinY, area.Width, area.Height);
        // The static and dynamic sets are walked in turn rather than through a LINQ concatenation,
        // so a per-frame broad-phase query allocates no enumerator. The visit order is unchanged.
        var box = area;
        void Collect(ICollider collider)
        {
            if (ReferenceEquals(collider, ignore) || (collider.CollisionGroup & collidesWithMask) == 0 || (layerMask & collider.CollidesWith) == 0)
                return;
            var bounds = collider.BoundsWorldPx;
            if (bounds.Width <= 0 || bounds.Height <= 0)
                return;
            if (!periodic)
            {
                if (box.Intersects(bounds)) results.Add(new(collider, bounds));
                return;
            }
            foreach (var offset in period.Offsets(new(bounds.MinX, bounds.MinY, bounds.Width, bounds.Height), query))
                results.Add(new(collider, new(bounds.MinX + offset.X, bounds.MinY + offset.Y, bounds.MaxX + offset.X, bounds.MaxY + offset.Y)));
        }

        // The index belongs to one query at a time. A query that starts while another one uses it (from
        // the bounds of a custom collider, or on another thread) walks the whole set, as do queries of
        // a wrapped layer and very large ones.
        if (UseStaticIndex && !periodic && layer is not null && _static.Count >= MinimumIndexedColliders &&
            StaticTileIndex.TryGetRange(area, out var range) &&
            Interlocked.CompareExchange(ref _indexInUse, 1, 0) == 0)
        {
            try
            {
                if (GetIndex(layer) is { } index)
                {
                    foreach (int ordinal in index.Candidates(range))
                        Collect(index[ordinal]);
                }
                else
                {
                    CollectAllStatic();
                }
            }
            finally
            {
                Volatile.Write(ref _indexInUse, 0);
            }
        }
        else
        {
            CollectAllStatic();
        }

        foreach (var collider in _dynamic)
            Collect(collider);

        void CollectAllStatic()
        {
            foreach (var collider in _static)
                Collect(collider);
        }
    }

    private StaticTileIndex? GetIndex(CodeBrix.GameEngine.Scenes.SceneLayer layer)
    {
        // read before the tiles are, so that a change made meanwhile leads to a new index
        int version = Volatile.Read(ref _staticVersion);

        if (_index is null || _index.Version != version)
        {
            // A new index costs more than one walk through the set. In a layer whose tiles change all
            // the time it would be made for a single query, so the first query after a change does without.
            if (_queriedVersion != version)
            {
                _queriedVersion = version;
                _index = null;
                return null;
            }

            _index = new StaticTileIndex(layer, _static, version);
        }
        else if (!_index.Matches(layer))
        {
            _index = new StaticTileIndex(layer, _static, version);
        }

        return _index;
    }

    /// <summary>
    /// Gets the collection of static colliders registered in this registry.
    /// </summary>
    public IEnumerable<ICollider> StaticColliders => _static;
    
    /// <summary>
    /// Gets the collection of dynamic colliders registered in this registry.
    /// </summary>
    public IEnumerable<ICollider> DynamicColliders => _dynamic;

    /// <summary>
    /// Registers a collider with the registry. The collider is added to either the static or dynamic
    /// collection based on its <see cref="ICollider.IsStatic"/> property.
    /// </summary>
    /// <param name="collider">The collider to register.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="collider"/> is <c>null</c>.</exception>
    public void Register(ICollider collider)
    {
        if (collider is null)
            throw new ArgumentNullException(nameof(collider));

        if (!collider.IsStatic)
            _dynamic.Add(collider);
        else if (_static.Add(collider))
            Interlocked.Increment(ref _staticVersion);
    }

    /// <summary>
    /// Unregisters a collider from the registry, removing it from either the static or dynamic collection
    /// based on its <see cref="ICollider.IsStatic"/> property.
    /// </summary>
    /// <param name="collider">The collider to unregister. If <c>null</c>, no action is taken.</param>
    public void Unregister(ICollider collider)
    {
        if (collider is null)
            return;

        ForgetMotion(collider);

        if (!collider.IsStatic)
            _dynamic.Remove(collider);
        else if (_static.Remove(collider))
            Interlocked.Increment(ref _staticVersion);
    }

    /// <summary>
    /// Broad-phase query: returns colliders overlapping the given AABB that also
    /// match the provided layer mask (bitwise AND with their LayerMask / CollidesWithMask).
    /// On periodic layers, returns unique canonical identities for overlapping images.
    /// Use <see cref="QueryInstances"/> when translated bounds are needed.
    /// </summary>
    /// <param name="area">The axis-aligned bounding box to query within.</param>
    /// <param name="layerMask">The layer mask to test against each collider's <see cref="ICollider.CollidesWith"/> mask.</param>
    /// <param name="collidesWithMask">The collision mask to test against each collider's <see cref="ICollider.CollisionGroup"/>.</param>
    /// <param name="results">The list to populate with matching colliders. This list is cleared before adding results.</param>
    /// <param name="ignore">An optional collider to exclude from the results.</param>
    public void QueryAabb(
        in Aabb area,
        int layerMask,
        int collidesWithMask,
        List<ICollider> results,
        ICollider? ignore = null)
    {
        QueryInstances(area, layerMask, collidesWithMask, _instanceScratch, ignore);
        results.Clear();
        _uniqueScratch.Clear();

        foreach (var instance in _instanceScratch)
        {
            if (_uniqueScratch.Add(instance.Collider))
                results.Add(instance.Collider);
        }

        _instanceScratch.Clear();
        _uniqueScratch.Clear();
    }
}
