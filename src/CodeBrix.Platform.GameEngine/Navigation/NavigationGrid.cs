using System.Drawing;
using CodeBrix.Platform.GameEngine.Drawing.Coordinates;
using CodeBrix.Platform.GameEngine.Scenes;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.Platform.GameEngine.Navigation; //was previously: Gondwana.Navigation;
/// <summary>
/// The map used to find ways: which cells can be entered, from which side, and at what cost. Cells are
/// given as column and row, both from zero.
/// </summary>
/// <remarks>
/// <para>
/// A grid made for a <see cref="SceneLayer"/> takes the neighbors of each cell from the coordinate system
/// of the layer and follows its wrapping. The settings of a cell are read from its tile, the tile's frame
/// and the frame's region at each search (see <see cref="NavigationSettings"/>), so changes there need no
/// new grid. Settings made on the grid itself come before all of them and are not written to the scene.
/// Collision settings are not used: a tile that blocks sprites is only closed for the search when its
/// navigation settings say so.
/// </para>
/// <para>
/// A grid can also be made without a layer, as a plain map with square cells. Use a grid on one thread
/// at a time; with a layer that is the engine thread.
/// </para>
/// </remarks>
public sealed partial class NavigationGrid
{
    /// <summary>
    /// The highest cost of a cell. The sum of a way through every cell of the largest possible map still
    /// is a finite number.
    /// </summary>
    public const double MaximumTraversalCost = double.MaxValue / (2d * int.MaxValue * int.MaxValue);

    private static readonly CardinalDirections[] Directions = Enum.GetValues<CardinalDirections>();
    private static readonly NavigationSettings Inherit = new();
    private static readonly NavigationSettings Closed = new() { Walkable = false };
    private readonly Dictionary<Point, NavigationSettings> _overrides = [];
    private bool _allowDiagonals;

    /// <summary>
    /// Creates a plain map with square cells and four directions. All cells are open and cost one.
    /// </summary>
    /// <param name="width">The number of columns.</param>
    /// <param name="height">The number of rows.</param>
    public NavigationGrid(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        Width = width;
        Height = height;
    }

    /// <summary>
    /// Creates a map for a scene layer. The layer still belongs to its scene.
    /// </summary>
    /// <param name="layer">The layer whose tiles, coordinate system and wrapping are used.</param>
    public NavigationGrid(SceneLayer layer)
        : this((layer ?? throw new ArgumentNullException(nameof(layer))).GridColumnCount, layer.GridRowCount)
    {
        Layer = layer;
    }

    /// <summary>
    /// Creates a plain map with square cells from a table.
    /// </summary>
    /// <param name="walkable">The cells as [column, row]; <see langword="true"/> is open. The table is copied.</param>
    public NavigationGrid(bool[,] walkable)
        : this((walkable ?? throw new ArgumentNullException(nameof(walkable))).GetLength(0), walkable.GetLength(1))
    {
        for (int x = 0; x < Width; x++)
        {
            for (int y = 0; y < Height; y++)
            {
                if (!walkable[x, y])
                    _overrides[new Point(x, y)] = Closed;
            }
        }
    }

    /// <summary>Gets the number of columns.</summary>
    public int Width { get; }

    /// <summary>Gets the number of rows.</summary>
    public int Height { get; }

    /// <summary>Gets the layer of the map, or <see langword="null"/> for a plain map.</summary>
    public SceneLayer? Layer { get; }

    /// <summary>
    /// Gets a number that changes with every change made through this grid, to tell whether a kept result
    /// is out of date. Changes of the layer, its tiles and frames are not counted.
    /// </summary>
    public int Version { get; private set; }

    /// <summary>
    /// Gets or sets whether units may also move diagonally on maps with four-sided cells. The default is
    /// <see langword="false"/>.
    /// </summary>
    /// <remarks>
    /// A diagonal step costs the square root of two times the cost of the cell, and both cells beside it
    /// must be open. On hexagonal maps the setting has no effect: every cell has its six neighbors.
    /// </remarks>
    public bool AllowDiagonals
    {
        get => _allowDiagonals;
        set
        {
            if (_allowDiagonals == value)
                return;

            _allowDiagonals = value;
            Version++;
        }
    }

    internal bool IsHex => Layer?.CoordinateSystemType is
        CoordinateSystemTypes.HexAxialFlatTop or CoordinateSystemTypes.HexAxialPointedTop;

    /// <summary>
    /// Finds the cheapest way between two cells.
    /// </summary>
    /// <param name="start">The first cell.</param>
    /// <param name="destination">The last cell.</param>
    /// <returns>
    /// The way. <see cref="NavigationPath.Found"/> is <see langword="false"/> when there is none, also when
    /// one of the two cells is closed or outside the map.
    /// </returns>
    public NavigationPath FindPath(Point start, Point destination) =>
        FindPath(start, destination, null);

    /// <summary>
    /// Finds the cheapest way between two cells for one kind of unit.
    /// </summary>
    /// <param name="start">The first cell.</param>
    /// <param name="destination">The last cell.</param>
    /// <param name="profile">The movement rules of the unit, or <see langword="null"/>.</param>
    /// <returns>
    /// The way. <see cref="NavigationPath.Found"/> is <see langword="false"/> when there is none, also when
    /// one of the two cells is closed to the unit or outside the map.
    /// </returns>
    public NavigationPath FindPath(Point start, Point destination, NavigationProfile? profile) =>
        Pathfinder.FindPath(this, start, destination, profile);

    /// <summary>
    /// Replaces what this grid itself says about a cell. The tile, its frame and its tilesheet are not
    /// changed.
    /// </summary>
    /// <param name="tile">The cell.</param>
    /// <param name="settings">
    /// The values that come before those of the tile, or <see langword="null"/> to use those of the tile again.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the cell is outside the map.</exception>
    /// <exception cref="ArgumentException">Thrown when a value is not valid.</exception>
    public void SetSettings(Point tile, NavigationSettings? settings)
    {
        CheckBounds(tile);
        settings?.ThrowIfInvalid();

        if (settings is null || settings == Inherit)
        {
            if (_overrides.Remove(tile))
                Version++;

            return;
        }

        if (_overrides.GetValueOrDefault(tile) == settings)
            return;

        _overrides[tile] = settings;
        Version++;
    }

    /// <summary>
    /// Gets the settings a search uses for a cell: those of this grid, then of the tile, its frame and the
    /// frame's region.
    /// </summary>
    /// <param name="tile">The cell.</param>
    /// <returns>Settings without gaps.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the cell is outside the map.</exception>
    public NavigationSettings GetSettings(Point tile)
    {
        CheckBounds(tile);
        var authored = Layer?[tile]?.EffectiveNavigation;

        if (_overrides.TryGetValue(tile, out var settings))
            return NavigationSettings.Resolve(settings, authored, null);

        return authored ?? NavigationSettings.Resolve(null, null, null);
    }

    // Start an edit with just the existing overrides. Copying the effective settings
    // would freeze unrelated values that should still follow a changing frame.
    private NavigationSettings Overrides(Point tile) => _overrides.GetValueOrDefault(tile, Inherit);

    /// <summary>
    /// Sets the terrain name of a cell on this grid.
    /// </summary>
    /// <param name="tile">The cell.</param>
    /// <param name="terrain">The name used by the rules of a profile; an empty string for no name.</param>
    public void SetTerrain(Point tile, string terrain)
    {
        ArgumentNullException.ThrowIfNull(terrain);
        SetSettings(tile, Overrides(tile) with { Terrain = terrain });
    }

    /// <summary>
    /// Gets the terrain name of a cell.
    /// </summary>
    /// <param name="tile">The cell.</param>
    /// <returns>The name, or an empty string.</returns>
    public string GetTerrain(Point tile) => GetSettings(tile).Terrain!;

    /// <summary>
    /// Opens or closes a cell on this grid. Its cost and terrain are kept.
    /// </summary>
    /// <param name="tile">The cell.</param>
    /// <param name="walkable"><see langword="true"/> to open the cell.</param>
    public void SetWalkable(Point tile, bool walkable) =>
        SetSettings(tile, Overrides(tile) with { Walkable = walkable });

    /// <summary>
    /// Opens or closes a cell on this grid. Its cost and terrain are kept.
    /// </summary>
    /// <param name="x">The column.</param>
    /// <param name="y">The row.</param>
    /// <param name="walkable"><see langword="true"/> to open the cell.</param>
    public void SetWalkable(int x, int y, bool walkable) => SetWalkable(new Point(x, y), walkable);

    /// <summary>
    /// Tells whether a cell is open. Cells outside the map are not.
    /// </summary>
    /// <param name="tile">The cell.</param>
    public bool IsWalkable(Point tile) => IsWalkable(tile, null);

    /// <summary>
    /// Tells whether a cell is open to a unit. Cells outside the map are not.
    /// </summary>
    /// <param name="tile">The cell.</param>
    /// <param name="profile">The movement rules of the unit, or <see langword="null"/>.</param>
    public bool IsWalkable(Point tile, NavigationProfile? profile) =>
        Contains(tile) && AllowsUnit(GetSettings(tile), profile);

    private static bool AllowsUnit(NavigationSettings settings, NavigationProfile? profile) =>
        settings.Walkable == true && double.IsFinite(EntryCost(settings, profile));

    /// <summary>
    /// Sets the cost of entering a cell on this grid.
    /// </summary>
    /// <param name="tile">The cell.</param>
    /// <param name="cost">
    /// The cost, from 1 to <see cref="MaximumTraversalCost"/>. A cost below 1 is not possible, because the
    /// search relies on every step costing at least 1.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a value is outside its range.</exception>
    public void SetTraversalCost(Point tile, double cost)
    {
        NavigationProfile.ValidateCost(cost);
        SetSettings(tile, Overrides(tile) with { TraversalCost = cost });
    }

    /// <summary>
    /// Sets the cost of entering a cell on this grid.
    /// </summary>
    /// <param name="x">The column.</param>
    /// <param name="y">The row.</param>
    /// <param name="cost">The cost, from 1 to <see cref="MaximumTraversalCost"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a value is outside its range.</exception>
    public void SetTraversalCost(int x, int y, double cost) => SetTraversalCost(new Point(x, y), cost);

    /// <summary>
    /// Gets the cost of entering a cell.
    /// </summary>
    /// <param name="tile">The cell.</param>
    public double GetTraversalCost(Point tile) => GetTraversalCost(tile, null);

    /// <summary>
    /// Gets the cost of entering a cell for a unit, without the additions for a diagonal step and without
    /// <see cref="NavigationProfile.AdjustCost"/>.
    /// </summary>
    /// <param name="tile">The cell.</param>
    /// <param name="profile">The movement rules of the unit, or <see langword="null"/>.</param>
    /// <returns>
    /// The cost, or positive infinity when the profile forbids the terrain. Whether the cell is open is told
    /// by <see cref="IsWalkable(Point, NavigationProfile)"/>.
    /// </returns>
    public double GetTraversalCost(Point tile, NavigationProfile? profile) =>
        EntryCost(GetSettings(tile), profile);

    private static double EntryCost(NavigationSettings settings, NavigationProfile? profile)
    {
        double cost = settings.TraversalCost!.Value;
        return profile?.EntryCost(settings.Terrain!, cost) ?? cost;
    }

    /// <summary>
    /// Tells whether one step is possible, by the rules of the search.
    /// </summary>
    /// <param name="from">The cell to leave.</param>
    /// <param name="to">The cell to enter.</param>
    public bool CanStep(Point from, Point to) => CanStep(from, to, null);

    /// <summary>
    /// Tells whether one step is possible for a unit, by the rules of the search.
    /// </summary>
    /// <param name="from">The cell to leave.</param>
    /// <param name="to">The cell to enter.</param>
    /// <param name="profile">The movement rules of the unit, or <see langword="null"/>.</param>
    public bool CanStep(Point from, Point to, NavigationProfile? profile) =>
        StepsFrom(from, profile).Any(step => step.Tile == to);

    internal IEnumerable<(Point Tile, double Cost, Point Offset)> StepsFrom(
        Point current,
        NavigationProfile? profile = null,
        bool backwards = false)
    {
        if (!Contains(current))
            yield break;

        var here = GetSettings(current);

        if (!AllowsUnit(here, profile))
            yield break;

        foreach (var direction in Directions)
        {
            bool diagonal = !IsHex && direction is (CardinalDirections.NE or CardinalDirections.SE
                or CardinalDirections.SW or CardinalDirections.NW);

            if (diagonal && !AllowDiagonals)
                continue;

            if (Neighbor(current, direction) is not Point neighbor ||
                neighbor == current || !Contains(neighbor))
                continue;

            var there = GetSettings(neighbor);

            if (!AllowsUnit(there, profile) || !AllowsDirection(here, there, direction, backwards))
                continue;

            // Looking backwards from the goal visits a predecessor. Charge the cost
            // to enter the CURRENT cell, just as a unit would on the way to the goal.
            Point from = backwards ? neighbor : current;
            Point to = backwards ? current : neighbor;

            // A diagonal cannot squeeze past either of the two walls beside it.
            if (diagonal && (!IsWalkable(new Point(from.X, to.Y), profile) ||
                !IsWalkable(new Point(to.X, from.Y), profile)))
                continue;

            var arrival = backwards ? here : there;
            double cost = EntryCost(arrival, profile);

            if (profile?.AdjustCost is { } adjust)
            {
                cost = adjust(from, to, cost);

                if (double.IsPositiveInfinity(cost))
                    continue;

                NavigationProfile.ValidateCost(cost);
            }

            double length = diagonal ? Math.Sqrt(2) : 1;
            var offset = StepOffset(current, neighbor, direction);
            yield return (neighbor, length * cost, offset);
        }
    }

    private static bool AllowsDirection(
        NavigationSettings here,
        NavigationSettings there,
        CardinalDirections direction,
        bool backwards)
    {
        // Compass values run clockwise. Four positions across the dial gives
        // the opposite side. To go east, leave via E and enter via W.
        var facing = (NavigationDirections)(1 << (int)direction);
        var opposite = (NavigationDirections)(1 << (((int)direction + 4) % 8));

        if (backwards)
            return (there.Exit & opposite) != 0 && (here.Entry & facing) != 0;

        return (here.Exit & facing) != 0 && (there.Entry & opposite) != 0;
    }

    private Point? Neighbor(Point from, CardinalDirections direction)
    {
        if (Layer is not null)
            return Layer.GetAdjacentTile(Layer[from]!, direction)?.GridCoordinatesAbs;

        return SquareNeighbor(from, direction);
    }

    private Point StepOffset(Point from, Point to, CardinalDirections direction)
    {
        // On a two-column ring, east and west lead to the same tile. Use the
        // actual legal edge before wrapping so a one-way gate stays one-way.
        if (Layer is { WrapHorizontally: true } or { WrapVertically: true })
        {
            Point? local = Layer.CoordinateSystemType switch
            {
                CoordinateSystemTypes.HexAxialFlatTop => HexAxialFlatTopCoordinates.GetNeighborCell(from, direction),
                CoordinateSystemTypes.HexAxialPointedTop => HexAxialPointedTop.GetNeighborCell(from, direction),
                _ => SquareNeighbor(from, direction)
            };

            to = local ?? throw new InvalidOperationException("The selected edge has no local neighbor.");
        }

        return new Point(to.X - from.X, to.Y - from.Y);
    }

    private static Point? SquareNeighbor(Point from, CardinalDirections direction)
    {
        return direction switch
        {
            CardinalDirections.N => new Point(from.X, from.Y - 1),
            CardinalDirections.NE => new Point(from.X + 1, from.Y - 1),
            CardinalDirections.E => new Point(from.X + 1, from.Y),
            CardinalDirections.SE => new Point(from.X + 1, from.Y + 1),
            CardinalDirections.S => new Point(from.X, from.Y + 1),
            CardinalDirections.SW => new Point(from.X - 1, from.Y + 1),
            CardinalDirections.W => new Point(from.X - 1, from.Y),
            CardinalDirections.NW => new Point(from.X - 1, from.Y - 1),
            _ => null
        };
    }

    private bool Contains(Point tile) =>
        (uint)tile.X < Width && (uint)tile.Y < Height;

    private void CheckBounds(Point tile)
    {
        if (!Contains(tile))
            throw new ArgumentOutOfRangeException(nameof(tile));
    }
}
