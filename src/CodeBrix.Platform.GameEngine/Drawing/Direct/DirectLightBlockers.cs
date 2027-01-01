using System;
using System.Collections.Generic;
using System.Drawing;
using CodeBrix.Platform.GameEngine.Drawing.Coordinates;
using CodeBrix.Platform.GameEngine.Scenes;

namespace CodeBrix.Platform.GameEngine.Drawing.Direct; //CodeBrix (not from Gondwana)

/// <summary>
/// Says which places of a scene block light: tiles chosen by a rule of the game, and free rectangles for
/// doors, crates and other things that are not tiles or that move.
/// </summary>
/// <remarks>
/// <para>
/// Give the same object to every light it is meant for: <see cref="DirectLightLayer.Blockers"/> for a whole
/// group of lights, <see cref="DirectRadialLight.Blockers"/> for one light, or the <c>Blockers</c> property of
/// a reveal source that belongs to no light. A darkness overlay that tracks a light takes over the light's
/// blockers, so the glow and the cleared darkness always have the same outline. A light without blockers
/// shines through everything.
/// </para>
/// <para>
/// Light does not stop at the face of a blocker but goes on into it, by one tile unless
/// <see cref="FaceDepthPx"/> says otherwise, so that the face of a wall is seen. It never comes out on the
/// other side, and two blockers that touch only at a corner let nothing through.
/// </para>
/// <para>
/// A light whose center lies inside a blocker (a torch on a wall tile) lights that blocker and shines out of
/// each of its sides that is not covered by another blocker. In a wall between two rooms these are both
/// rooms; to light only one of them, put the center of the light just in front of the wall. A light that is
/// covered on every side lights only the blocker it is in.
/// </para>
/// <para>
/// The edges of the shadows are a little soft, as those of a small flame are; <see cref="SourceSizePx"/> says
/// how much. Light is not reflected. The lit area of a light is computed when it is drawn, and only again after the light or a blocker near it has
/// changed. Like all drawing objects of the engine, blockers are changed on the engine thread.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// var lights = new DirectLightLayer(host, actorLayer)
/// {
///     Blockers = new DirectLightBlockers(actorLayer, tile => isWall[tile.GridCoordinatesAbs.X, tile.GridCoordinatesAbs.Y])
/// };
///
/// // a door that slides open
/// var door = lights.Blockers.AddRectangle(new RectangleF(448, 352, 32, 128));
/// door.WorldBounds = new RectangleF(448, 352, 32, 64);
///
/// // a wall was broken down: the rule gives another answer now
/// isWall[14, 9] = false;
/// lights.Blockers.RefreshTiles();
/// </code>
/// </example>
public sealed class DirectLightBlockers
{
    private readonly List<RectangleBlocker> _rectangles = [];
    private readonly List<LitArea> _litAreas = [];

    private Func<SceneLayerTile, bool>? _tileRule;
    private bool[]? _blockedTiles;      // the answers of the rule, row by row
    private float? _faceDepthPx;
    private float _sourceSizePx = DefaultSourceSizePx;

    private LayerGeometry _layerGeometry;
    private int _layerStamp;

    /// <summary>
    /// Initializes the blockers of a scene layer.
    /// </summary>
    /// <param name="sceneLayer">
    /// The layer the walls are on. It may be another layer than that of the lights, as long as both have the
    /// same <see cref="SceneLayer.Parallax"/>.
    /// </param>
    /// <param name="tileRule">
    /// Says for a tile of <paramref name="sceneLayer"/> whether it blocks light, or <see langword="null"/> when
    /// only rectangles do. It is called once for every tile now, and again by <see cref="RefreshTiles"/>.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="sceneLayer"/> is <see langword="null"/>.</exception>
    /// <exception cref="NotSupportedException">
    /// <paramref name="tileRule"/> is given and the layer is not orthogonal.
    /// </exception>
    public DirectLightBlockers(SceneLayer sceneLayer, Func<SceneLayerTile, bool>? tileRule = null)
    {
        SceneLayer = sceneLayer ?? throw new ArgumentNullException(nameof(sceneLayer));
        TileRule = tileRule;
    }

    /// <summary>
    /// Gets the scene layer whose tiles and world pixels these blockers use.
    /// </summary>
    /// <value>The <see cref="Scenes.SceneLayer"/> the walls are on.</value>
    public SceneLayer SceneLayer { get; }

    /// <summary>
    /// Gets or sets the rule that says for a tile whether it blocks light.
    /// </summary>
    /// <value>The rule, or <see langword="null"/> when no tile blocks light.</value>
    /// <remarks>
    /// The answers are kept. When the rule would answer differently because the game has changed something,
    /// call <see cref="RefreshTiles"/>. Tiles can block light only on an orthogonal layer; on every other
    /// layer use <see cref="AddRectangle"/>.
    /// </remarks>
    /// <exception cref="NotSupportedException">A rule is set and the layer is not orthogonal.</exception>
    public Func<SceneLayerTile, bool>? TileRule
    {
        get => _tileRule;
        set
        {
            if (value is not null && SceneLayer.CoordinateSystem is not OrthogonalCoordinates)
                throw new NotSupportedException("Tiles can block light only on an orthogonal scene layer. Use AddRectangle on other layers.");

            _tileRule = value;
            RefreshTiles();
        }
    }

    /// <summary>
    /// Gets or sets how far light goes into a blocker, in world pixels.
    /// </summary>
    /// <value>
    /// The depth, measured from the face that is lit; <see langword="null"/>, the default, means one tile of
    /// <see cref="SceneLayer"/>. It never exceeds the size of the blocker itself. With 0 the light stops at the
    /// face, and walls stay dark.
    /// </value>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative or not a number.</exception>
    public float? FaceDepthPx
    {
        get => _faceDepthPx;
        set
        {
            if (value is { } depth && !(depth >= 0f))
                throw new ArgumentOutOfRangeException(nameof(value));

            if (_faceDepthPx == value)
                return;

            _faceDepthPx = value;

            foreach (var area in _litAreas.ToArray())
                area.OnBlockersChanged();
        }
    }

    /// <summary>
    /// The value <see cref="SourceSizePx"/> begins with.
    /// </summary>
    public const float DefaultSourceSizePx = 4f;

    /// <summary>
    /// Gets or sets the size of the lights themselves, which makes the edges of their shadows soft.
    /// </summary>
    /// <value>
    /// The radius of the flame or lamp in world pixels; the default is <see cref="DefaultSourceSizePx"/>. With 0
    /// every light is a single point, and its shadows have sharp edges.
    /// </value>
    /// <remarks>
    /// The edge of a shadow is narrow at the corner that throws it and becomes wider with the distance from it, the
    /// more so the larger the light is and the nearer it is to the corner. A single light or reveal source can have
    /// a size of its own: <see cref="DirectRadialLight.SourceSizePx"/>.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative, infinite or not a number.</exception>
    public float SourceSizePx
    {
        get => _sourceSizePx;
        set
        {
            LitArea.CheckSourceSize(value);

            if (_sourceSizePx == value)
                return;

            _sourceSizePx = value;

            foreach (var area in _litAreas.ToArray())
                area.OnBlockersChanged();
        }
    }

    /// <summary>
    /// Gets the rectangles that block light in addition to the tiles.
    /// </summary>
    /// <value>A live view of the rectangles, in the order they were added.</value>
    public IReadOnlyList<RectangleBlocker> Rectangles => _rectangles;

    /// <summary>
    /// Adds a rectangle that blocks light.
    /// </summary>
    /// <param name="worldBounds">The rectangle in world pixels of <see cref="SceneLayer"/>.</param>
    /// <returns>The new blocker. Set its bounds to move it.</returns>
    public RectangleBlocker AddRectangle(RectangleF worldBounds)
    {
        var blocker = new RectangleBlocker(this, worldBounds);
        _rectangles.Add(blocker);
        OnRegionChanged(worldBounds);
        return blocker;
    }

    /// <summary>
    /// Removes a rectangle, so that it no longer blocks light.
    /// </summary>
    /// <param name="blocker">The rectangle to remove.</param>
    /// <returns>
    /// <see langword="true"/> if the rectangle belonged to this object and has been removed; otherwise
    /// <see langword="false"/>.
    /// </returns>
    public bool RemoveRectangle(RectangleBlocker blocker)
    {
        if (blocker is null || !_rectangles.Remove(blocker))
            return false;

        OnRegionChanged(blocker.WorldBounds);
        return true;
    }

    /// <summary>
    /// Asks <see cref="TileRule"/> again for every tile and redraws the lights near the tiles whose answer has
    /// changed.
    /// </summary>
    /// <remarks>
    /// Call it after the game has changed what the rule looks at. It is one call of the rule per tile of the
    /// layer: cheap when a wall changes, not meant for every frame of a very large map.
    /// </remarks>
    public void RefreshTiles()
    {
        int columns = SceneLayer.GridColumnCount;
        int rows = SceneLayer.GridRowCount;
        var before = _blockedTiles;
        bool[]? after = null;
        List<Point>? changed = null;

        if (_tileRule is not null)
        {
            after = new bool[columns * rows];

            for (int row = 0; row < rows; row++)
                for (int column = 0; column < columns; column++)
                    after[row * columns + column] = SceneLayer[column, row] is { } tile && _tileRule(tile);
        }

        _blockedTiles = after;

        if (_litAreas.Count == 0)
            return;

        for (int i = 0; i < columns * rows; i++)
        {
            if ((before is not null && before[i]) != (after is not null && after[i]))
                (changed ??= []).Add(new Point(i % columns, i / columns));
        }

        if (changed is null)
            return;

        foreach (var area in _litAreas.ToArray())
        {
            foreach (var cell in changed)
            {
                if (!Touches(TileBounds(cell.X, cell.Y), area.Bounds))
                    continue;

                area.OnBlockersChanged();
                break;
            }
        }
    }

    /// <summary>Gets a number that changes when the layer's tiles have been moved, resized or wrapped.</summary>
    internal int LayerStamp
    {
        get
        {
            var now = new LayerGeometry(
                SceneLayer.TileWidth,
                SceneLayer.TileHeight,
                SceneLayer.OriginPx,
                SceneLayer.WrapHorizontally,
                SceneLayer.WrapVertically,
                SceneLayer.CoordinateSystem is OrthogonalCoordinates);

            if (now != _layerGeometry)
            {
                _layerGeometry = now;
                _layerStamp++;
            }

            return _layerStamp;
        }
    }

    /// <summary>Gets whether any tile can block light.</summary>
    internal bool HasTiles => _blockedTiles is not null && SceneLayer.CoordinateSystem is OrthogonalCoordinates;

    /// <summary>Gets the number of lights and reveal sources that use these blockers.</summary>
    internal int LitAreaCount => _litAreas.Count;

    internal void Attach(LitArea area) => _litAreas.Add(area);

    internal void Detach(LitArea area) => _litAreas.Remove(area);

    /// <summary>Gets whether the tile of a cell blocks light; a wrapped layer goes on beyond its edges.</summary>
    internal bool IsTileBlocked(int column, int row)
    {
        int columns = SceneLayer.GridColumnCount;
        int rows = SceneLayer.GridRowCount;

        if (SceneLayer.WrapHorizontally)
            column = Modulo(column, columns);

        if (SceneLayer.WrapVertically)
            row = Modulo(row, rows);

        return column >= 0 && column < columns && row >= 0 && row < rows && _blockedTiles![row * columns + column];
    }

    /// <summary>Gets whether two world rectangles meet, on a wrapped layer in any of their repetitions.</summary>
    internal bool Touches(RectangleF content, RectangleF query)
    {
        if (!SceneLayer.WrapHorizontally && !SceneLayer.WrapVertically)
            return content.IntersectsWith(query);

        foreach (var _ in SceneLayer.GetWrappedOffsets(content, query))
            return true;

        return false;
    }

    private RectangleF TileBounds(int column, int row)
        => new(
            column * SceneLayer.TileWidth - SceneLayer.OriginPx.X,
            row * SceneLayer.TileHeight - SceneLayer.OriginPx.Y,
            SceneLayer.TileWidth,
            SceneLayer.TileHeight);

    private void OnRegionChanged(RectangleF region)
    {
        foreach (var area in _litAreas.ToArray())
        {
            if (Touches(region, area.Bounds))
                area.OnBlockersChanged();
        }
    }

    private static int Modulo(int value, int period)
    {
        int remainder = value % period;
        return remainder < 0 ? remainder + period : remainder;
    }

    private readonly record struct LayerGeometry(int TileWidth, int TileHeight, Point Origin, bool WrapColumns, bool WrapRows, bool IsOrthogonal);

    /// <summary>
    /// A rectangle in world pixels that blocks light. Made by <see cref="AddRectangle"/>.
    /// </summary>
    public sealed class RectangleBlocker
    {
        private readonly DirectLightBlockers _owner;
        private RectangleF _worldBounds;
        private bool _enabled = true;

        internal RectangleBlocker(DirectLightBlockers owner, RectangleF worldBounds)
        {
            _owner = owner;
            _worldBounds = worldBounds;
        }

        /// <summary>
        /// Gets or sets the bounds in world pixels.
        /// </summary>
        /// <value>The rectangle that blocks light; an empty one blocks nothing.</value>
        public RectangleF WorldBounds
        {
            get => _worldBounds;
            set
            {
                if (_worldBounds == value)
                    return;

                var before = _worldBounds;
                _worldBounds = value;
                Notify(before);
                Notify(value);
            }
        }

        /// <summary>
        /// Gets or sets whether the rectangle blocks light at present.
        /// </summary>
        /// <value><see langword="true"/>, the default, when it blocks light.</value>
        public bool Enabled
        {
            get => _enabled;
            set
            {
                if (_enabled == value)
                    return;

                Notify(_worldBounds);
                _enabled = value;
                Notify(_worldBounds);
            }
        }

        // A disabled rectangle, or one that was removed, changes nothing by moving.
        private void Notify(RectangleF region)
        {
            if (_enabled && _owner._rectangles.Contains(this))
                _owner.OnRegionChanged(region);
        }
    }
}
