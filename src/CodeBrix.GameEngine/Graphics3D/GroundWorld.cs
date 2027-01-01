using System;
using System.Collections.Generic;
using System.Drawing;
using System.Numerics;
using CodeBrix.GameEngine.Navigation;

namespace CodeBrix.GameEngine.Graphics3D;

/// <summary>
/// The ground of a 3D game as its rules see it: a round or rectangular area, what stands in the way on it, and how somebody
/// walks there. It has no picture and no graphics device; places are the (X, Z) of the scene, and everybody who walks is a
/// circle. The same calls give the same results.
/// </summary>
/// <remarks>
/// Once it is filled, every thread may read it, except for <see cref="FindPath"/> and <see cref="CanReach"/>, which belong
/// to one thread at a time. A change is not seen by somebody who reads at the same time.
/// </remarks>
public sealed class GroundWorld
{
    // How far somebody may be in an obstacle or over the edge and still counts as free: what was pushed out just touches it.
    private const float Tolerance = 2e-3f;
    private const int PushRounds = 32;

    private readonly List<GroundObstacle> _obstacles = [];
    private readonly Vector2 _half;
    private readonly float _round;
    private readonly Dictionary<float, WalkGrid> _grids = [];
    private float _cellSize = 0.5f;

    private GroundWorld(Vector2 middle, Vector2 half, float round)
    {
        Middle = middle;
        _half = half;
        _round = round;
    }

    /// <summary>Gets the middle of the area.</summary>
    public Vector2 Middle { get; }

    /// <summary>Gets whether the area is round.</summary>
    public bool IsRound => _round > 0f;

    /// <summary>Gets the sides of the area along X and Z; for a round one they are both its diameter.</summary>
    public Vector2 Size => _half * 2f;

    /// <summary>Gets what stands in the way.</summary>
    public IReadOnlyList<GroundObstacle> Obstacles => _obstacles;

    /// <summary>
    /// Gets or sets how fine ways are searched: the side of a cell in metres, 0.5 by default. Narrower gaps than that may not
    /// be found. A very large area needs larger cells.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a positive number.</exception>
    public float PathCellSize
    {
        get => _cellSize;
        set
        {
            ThrowIfNoSize(value, nameof(value));
            _cellSize = value;
            _grids.Clear();
        }
    }

    /// <summary>Makes a round area.</summary>
    /// <param name="radius">Its radius in metres.</param>
    /// <param name="middle">Its middle.</param>
    /// <returns>The area, without obstacles.</returns>
    public static GroundWorld Round(float radius, Vector2 middle = default)
    {
        ThrowIfNoSize(radius, nameof(radius));
        return new GroundWorld(middle, new Vector2(radius), radius);
    }

    /// <summary>Makes a rectangular area.</summary>
    /// <param name="size">Its sides along X and Z in metres.</param>
    /// <param name="middle">Its middle.</param>
    /// <returns>The area, without obstacles.</returns>
    public static GroundWorld Rectangle(Vector2 size, Vector2 middle = default)
    {
        ThrowIfNoSize(size.X, nameof(size));
        ThrowIfNoSize(size.Y, nameof(size));
        return new GroundWorld(middle, size / 2f, 0f);
    }

    /// <summary>Puts an obstacle into the area.</summary>
    /// <param name="obstacle">The obstacle, made with <see cref="GroundObstacle.Circle"/> or <see cref="GroundObstacle.Box"/>.</param>
    public void Add(GroundObstacle obstacle)
    {
        if (!(obstacle.Reach > 0f))
            throw new ArgumentException("An obstacle has a size.", nameof(obstacle));
        _obstacles.Add(obstacle);
        _grids.Clear();
    }

    /// <summary>Takes an obstacle away.</summary>
    /// <param name="obstacle">The obstacle.</param>
    /// <returns><see langword="true"/> if it was there.</returns>
    public bool Remove(GroundObstacle obstacle)
    {
        _grids.Clear();
        return _obstacles.Remove(obstacle);
    }

    /// <summary>Takes all obstacles away.</summary>
    public void Clear()
    {
        _obstacles.Clear();
        _grids.Clear();
    }

    /// <summary>
    /// Moves a circle out of everything it stands in, and back into the area if it left it. A circle that walks against a
    /// tree slides along it.
    /// </summary>
    /// <param name="position">The middle of the circle.</param>
    /// <param name="radius">The radius of the circle.</param>
    /// <returns>A free place beside it. In a corner that is too narrow for the circle it may still touch something.</returns>
    public Vector2 PushOut(Vector2 position, float radius)
    {
        if (!float.IsFinite(position.X + position.Y))
            return Middle;

        // Again and again, because being pushed out of one obstacle can move the circle against its neighbour.
        for (int round = 0; round < PushRounds; round++)
        {
            bool isMoved = false;
            for (int index = 0; index < _obstacles.Count; index++)
                isMoved |= _obstacles[index].Push(ref position, radius);

            Vector2 inside = Inside(position, radius);
            isMoved |= inside != position;
            position = inside;
            if (!isMoved)
                break;
        }

        return position;
    }

    /// <summary>
    /// Walks: moves a circle along a way, as far as that goes, and lets it slide along what is in its way. A fast circle does
    /// not jump over an obstacle, and one that started in a free place is always in a free place afterwards.
    /// </summary>
    /// <param name="from">Where the circle is.</param>
    /// <param name="way">The way it wants to go, in metres: its velocity times the time.</param>
    /// <param name="radius">The radius of the circle.</param>
    /// <returns>Where it is then.</returns>
    public Vector2 Walk(Vector2 from, Vector2 way, float radius)
    {
        float length = way.Length();
        if (!float.IsFinite(length))
            return from;

        // Nobody has to go farther than through the whole area.
        float longest = Size.Length();
        if (length > longest)
        {
            way *= longest / length;
            length = longest;
        }

        int parts = Math.Max(1, (int)MathF.Ceiling(length / MathF.Max(radius, 0.05f)));
        for (int part = 0; part < parts; part++)
        {
            Vector2 next = PushOut(from + (way / parts), radius);
            if (!IsFree(next, radius) && IsFree(from, radius))
                return from;
            from = next;
        }

        return from;
    }

    /// <summary>Gets whether a circle stands in the area and in no obstacle.</summary>
    /// <param name="position">The middle of the circle.</param>
    /// <param name="radius">The radius of the circle.</param>
    /// <returns><see langword="true"/> if nothing is there.</returns>
    public bool IsFree(Vector2 position, float radius)
    {
        if (!IsInside(position, radius))
            return false;
        foreach (GroundObstacle obstacle in _obstacles)
        {
            if (obstacle.DistanceTo(position) < radius - Tolerance)
                return false;
        }

        return true;
    }

    /// <summary>Gets whether a circle can go straight from one place to another.</summary>
    /// <param name="from">The start.</param>
    /// <param name="to">The end.</param>
    /// <param name="radius">The radius of the circle; 0 for a look from one place to the other.</param>
    /// <returns><see langword="true"/> if nothing is in the way.</returns>
    public bool IsWayFree(Vector2 from, Vector2 to, float radius)
    {
        // Neither a circle nor a rectangle has a bay: between two places inside everything is inside.
        if (!IsInside(from, radius) || !IsInside(to, radius))
            return false;
        foreach (GroundObstacle obstacle in _obstacles)
        {
            float distance = obstacle.DistanceToWay(from, to);
            if (distance < radius - Tolerance || (radius <= Tolerance && distance <= 0f))
                return false;
        }

        return true;
    }

    /// <summary>Looks for a free place at random.</summary>
    /// <param name="random">The random numbers: with the same seed the same places are found.</param>
    /// <param name="rules">What the place has to be like.</param>
    /// <param name="place">The place.</param>
    /// <returns><see langword="true"/> if there is one.</returns>
    public bool TryFindPlace(Random random, GroundPlaceRules rules, out Vector2 place)
    {
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(rules);
        Vector2 around = rules.Around ?? Middle;
        float farthest = MathF.Min(rules.Farthest, IsRound && rules.Around is null ? _round : float.PositiveInfinity);
        for (int attempt = 0; attempt < rules.Attempts; attempt++)
        {
            place = RandomPlace(random, around, rules.Nearest, farthest);
            float distance = Vector2.Distance(place, around);
            if (distance >= rules.Nearest - Tolerance && distance <= farthest + Tolerance
                && IsFree(place, rules.Radius) && IsAwayFrom(rules, place))
                return true;
        }

        place = around;
        return false;
    }

    /// <summary>Finds a way round the obstacles. The engine's <see cref="NavigationGrid"/> searches it.</summary>
    /// <param name="from">The start.</param>
    /// <param name="to">The end. When it is not free, the way ends as near to it as it can.</param>
    /// <param name="radius">The radius of the circle that walks.</param>
    /// <returns>
    /// The corners of the way, with the start first and the end last; between two of them one walks straight on. Empty when
    /// there is no way.
    /// </returns>
    public IReadOnlyList<Vector2> FindPath(Vector2 from, Vector2 to, float radius)
    {
        from = PushOut(from, radius);
        to = PushOut(to, radius);
        if (!IsFree(from, radius) || !IsFree(to, radius))
            return [];
        if (IsWayFree(from, to, radius))
            return [from, to];
        return GridFor(radius).FindPath(from, to);
    }

    /// <summary>Gets whether there is a way from one place to another.</summary>
    /// <param name="from">The start.</param>
    /// <param name="to">The end.</param>
    /// <param name="radius">The radius of the circle that walks.</param>
    /// <returns><see langword="true"/> if <see cref="FindPath"/> finds one and the end itself is free.</returns>
    public bool CanReach(Vector2 from, Vector2 to, float radius) => IsFree(to, radius) && FindPath(from, to, radius).Count > 0;

    /// <summary>Gets whether a circle is in the area, whatever stands there.</summary>
    /// <param name="position">The middle of the circle.</param>
    /// <param name="radius">The radius of the circle.</param>
    /// <returns><see langword="true"/> if it is.</returns>
    public bool IsInside(Vector2 position, float radius = 0f) =>
        Vector2.Distance(Inside(position, radius), position) <= Tolerance;

    private WalkGrid GridFor(float radius)
    {
        if (!_grids.TryGetValue(radius, out WalkGrid? grid))
        {
            grid = new WalkGrid(this, radius, _cellSize);
            _grids[radius] = grid;
        }

        return grid;
    }

    private Vector2 Inside(Vector2 position, float radius)
    {
        Vector2 offset = position - Middle;
        if (IsRound)
        {
            float edge = MathF.Max(0f, _round - radius);
            return offset.LengthSquared() > edge * edge ? Middle + (Vector2.Normalize(offset) * edge) : position;
        }

        Vector2 room = Vector2.Max(_half - new Vector2(radius), Vector2.Zero);
        Vector2 clamped = Vector2.Clamp(offset, -room, room);
        return clamped == offset ? position : Middle + clamped;
    }

    private Vector2 RandomPlace(Random random, Vector2 around, float nearest, float farthest)
    {
        if (!float.IsFinite(farthest))
            return Middle + (new Vector2((random.NextSingle() * 2f) - 1f, (random.NextSingle() * 2f) - 1f) * _half);

        // The square root spreads the places evenly over the area.
        float distance = MathF.Sqrt(float.Lerp(nearest * nearest, farthest * farthest, random.NextSingle()));
        return around + (Headings.Direction(random.NextSingle() * MathF.Tau) * distance);
    }

    private static bool IsAwayFrom(GroundPlaceRules rules, Vector2 place)
    {
        if (rules.Others is null)
            return true;
        foreach (Vector2 other in rules.Others)
        {
            if (Vector2.Distance(other, place) < rules.DistanceToOthers)
                return false;
        }

        return true;
    }

    private static void ThrowIfNoSize(float value, string name)
    {
        if (!(value > 0f) || !float.IsFinite(value))
            throw new ArgumentOutOfRangeException(name, value, "A size is a positive number.");
    }

    /// <summary>The area as cells, each free or not for a circle of one size.</summary>
    private sealed class WalkGrid
    {
        private readonly GroundWorld _world;
        private readonly float _radius;
        private readonly float _cell;
        private readonly Vector2 _first;
        private readonly bool[,] _isTight;
        private readonly NavigationGrid _grid;
        private readonly NavigationProfile _profile;

        public WalkGrid(GroundWorld world, float radius, float cell)
        {
            _world = world;
            _radius = radius;
            _cell = cell;
            int columns = ((int)MathF.Ceiling(world._half.X / cell) * 2) + 1;
            int rows = ((int)MathF.Ceiling(world._half.Y / cell) * 2) + 1;
            _first = world.Middle - (new Vector2(columns / 2, rows / 2) * cell);

            bool[,] isFree = new bool[columns, rows];
            _isTight = new bool[columns, rows];
            for (int column = 0; column < columns; column++)
            {
                for (int row = 0; row < rows; row++)
                    isFree[column, row] = world.IsInside(PositionOf(new Point(column, row)), radius);
            }

            foreach (GroundObstacle obstacle in world._obstacles)
                Mark(obstacle, isFree);
            _grid = new NavigationGrid(isFree) { AllowDiagonals = true };

            // Two free cells beside an obstacle can have its edge between them. Only there is it worth a look.
            _profile = new NavigationProfile
            {
                AdjustCost = (from, to, cost) =>
                    _isTight[from.X, from.Y] && _isTight[to.X, to.Y] && !_world.IsWayFree(PositionOf(from), PositionOf(to), _radius)
                        ? double.PositiveInfinity
                        : cost,
            };
        }

        public IReadOnlyList<Vector2> FindPath(Vector2 from, Vector2 to)
        {
            if (NearestCell(from) is not Point start || NearestCell(to) is not Point end)
                return [];
            NavigationPath path = _grid.FindPath(start, end, _profile);
            if (!path.Found)
                return [];

            var points = new List<Vector2>(path.Waypoints.Count + 2) { from };
            foreach (Point cell in path.Waypoints)
                points.Add(PositionOf(cell));
            points.Add(to);
            return Straighten(points);
        }

        // From each corner straight on to the farthest point that can be reached so.
        private List<Vector2> Straighten(List<Vector2> points)
        {
            var corners = new List<Vector2> { points[0] };
            int at = 0;
            while (at < points.Count - 1)
            {
                int next = points.Count - 1;
                while (next > at + 1 && !_world.IsWayFree(points[at], points[next], _radius))
                    next--;
                if (points[next] != corners[^1])
                    corners.Add(points[next]);
                at = next;
            }

            return corners;
        }

        private Point? NearestCell(Vector2 position)
        {
            Vector2 cell = (position - _first) / _cell;
            int column = (int)MathF.Round(cell.X);
            int row = (int)MathF.Round(cell.Y);
            Point? nearest = null;
            float best = float.PositiveInfinity;
            for (int x = column - 2; x <= column + 2; x++)
            {
                for (int y = row - 2; y <= row + 2; y++)
                {
                    var candidate = new Point(x, y);
                    float distance = Vector2.DistanceSquared(PositionOf(candidate), position);
                    if (distance < best && _grid.IsWalkable(candidate) && _world.IsWayFree(position, PositionOf(candidate), _radius))
                    {
                        nearest = candidate;
                        best = distance;
                    }
                }
            }

            return nearest;
        }

        private void Mark(GroundObstacle obstacle, bool[,] isFree)
        {
            float reach = obstacle.Reach + _radius + _cell;
            Vector2 low = (obstacle.Position - new Vector2(reach) - _first) / _cell;
            Vector2 high = (obstacle.Position + new Vector2(reach) - _first) / _cell;
            int lastColumn = (int)MathF.Min(MathF.Ceiling(high.X), isFree.GetLength(0) - 1);
            int lastRow = (int)MathF.Min(MathF.Ceiling(high.Y), isFree.GetLength(1) - 1);
            for (int column = (int)MathF.Max(0f, MathF.Floor(low.X)); column <= lastColumn; column++)
            {
                for (int row = (int)MathF.Max(0f, MathF.Floor(low.Y)); row <= lastRow; row++)
                {
                    float distance = obstacle.DistanceTo(PositionOf(new Point(column, row)));
                    if (distance < _radius - Tolerance || distance <= 0f)
                        isFree[column, row] = false;
                    else if (distance < _radius + _cell)
                        _isTight[column, row] = true;
                }
            }
        }

        private Vector2 PositionOf(Point cell) => _first + (new Vector2(cell.X, cell.Y) * _cell);
    }
}
