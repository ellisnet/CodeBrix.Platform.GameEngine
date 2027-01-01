using System.Drawing;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.Platform.GameEngine.Navigation; //was previously: Gondwana.Navigation;
/// <summary>
/// The result of one search: the cells of the way and its cost. Later changes of the map do not change it.
/// </summary>
public sealed class NavigationPath
{
    private readonly NavigationProfile? _profile;
    private readonly List<Point> _stepOffsets;

    internal NavigationPath(
        NavigationGrid grid,
        NavigationProfile? profile,
        List<Point> waypoints,
        List<Point> stepOffsets,
        double totalCost)
    {
        Grid = grid;
        _profile = profile;
        Waypoints = waypoints.AsReadOnly();
        _stepOffsets = stepOffsets;
        TotalCost = totalCost;
    }

    internal NavigationGrid Grid { get; }

    /// <summary>
    /// Gets whether there is a way. It is also <see langword="true"/> when start and destination are the
    /// same open cell.
    /// </summary>
    public bool Found => Waypoints.Count != 0;

    /// <summary>
    /// Gets the cells of the way in order, with start and destination. Empty when there is no way.
    /// </summary>
    public IReadOnlyList<Point> Waypoints { get; }

    /// <summary>
    /// Gets the sum of the costs of all steps; the start costs nothing. Positive infinity when there is
    /// no way.
    /// </summary>
    public double TotalCost { get; }

    /// <summary>
    /// Gets the direction of the step to a cell of the way, as the difference of columns and rows before
    /// the map wraps: a step west from column zero is (-1, 0), although it ends in the last column.
    /// </summary>
    /// <param name="waypointIndex">
    /// The index of the cell the step ends in, from 1 to the last index of <see cref="Waypoints"/>.
    /// </param>
    /// <returns>The difference of columns and rows.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when there is no step to this index.</exception>
    public Point GetStepOffset(int waypointIndex)
    {
        if (waypointIndex < 1 || waypointIndex >= Waypoints.Count)
            throw new ArgumentOutOfRangeException(nameof(waypointIndex));

        return _stepOffsets[waypointIndex - 1];
    }

    internal bool CanOccupy(Point tile) => Grid.IsWalkable(tile, _profile);

    internal bool CanStep(int waypointIndex)
    {
        var offset = GetStepOffset(waypointIndex);
        var from = Waypoints[waypointIndex - 1];
        var to = Waypoints[waypointIndex];
        return Grid.StepsFrom(from, _profile).Any(step => step.Tile == to && step.Offset == offset);
    }

    internal NavigationPath Replan(Point from) => Grid.FindPath(from, Waypoints[^1], _profile);
}
