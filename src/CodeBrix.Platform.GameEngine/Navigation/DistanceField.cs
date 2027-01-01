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
/// The distances of all cells to one destination, and the way there. Any number of units with the same
/// movement rules can use one field to walk to the same goal, each with a single lookup per step.
/// </summary>
/// <remarks>
/// A field is a snapshot: make a new one after the map or the rules have changed.
/// </remarks>
public sealed class DistanceField
{
    private readonly Dictionary<Point, double> _distances;
    private readonly Dictionary<Point, Point> _nextSteps;

    internal DistanceField(
        Point destination,
        Dictionary<Point, double> distances,
        Dictionary<Point, Point> nextSteps)
    {
        Destination = destination;
        _distances = distances;
        _nextSteps = nextSteps;
    }

    /// <summary>Gets the cell all ways of this field lead to.</summary>
    public Point Destination { get; }

    /// <summary>
    /// Gets what the cheapest way from a cell to the destination costs; for a field from
    /// <see cref="NavigationGrid.CreateStepField"/> the number of steps.
    /// </summary>
    /// <param name="from">The cell to start from.</param>
    /// <returns>The distance, or positive infinity when there is no way.</returns>
    public double GetDistance(Point from) => _distances.GetValueOrDefault(from, double.PositiveInfinity);

    /// <summary>
    /// Gets the next cell on the way from a cell to the destination.
    /// </summary>
    /// <param name="from">The cell to start from.</param>
    /// <returns>The next cell, or <see langword="null"/> at the destination and where there is no way.</returns>
    public Point? GetNextStep(Point from) => _nextSteps.TryGetValue(from, out var next) ? next : null;
}
