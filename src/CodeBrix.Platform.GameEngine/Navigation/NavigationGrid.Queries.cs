using System.Drawing;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.Platform.GameEngine.Navigation; //was previously: Gondwana.Navigation;
public sealed partial class NavigationGrid
{
    /// <summary>
    /// Finds all cells a unit can reach, for example to show the possible moves of a turn.
    /// </summary>
    /// <param name="start">The cell of the unit.</param>
    /// <param name="budget">What the way may cost at most; without it all reachable cells are found.</param>
    /// <param name="profile">The movement rules of the unit, or <see langword="null"/>.</param>
    /// <returns>
    /// The cells with the cost of the cheapest way to each, the start with cost zero included. Empty when
    /// the unit cannot stand on <paramref name="start"/>.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="budget"/> is negative.</exception>
    public IReadOnlyDictionary<Point, double> GetReachableTiles(
        Point start,
        double budget = double.PositiveInfinity,
        NavigationProfile? profile = null)
    {
        if (double.IsNaN(budget) || budget < 0)
            throw new ArgumentOutOfRangeException(nameof(budget));

        return MeasureCosts(start, profile, budget, nextSteps: null);
    }

    /// <summary>
    /// Measures the cheapest ways of all cells to one destination, for many units with the same goal.
    /// </summary>
    /// <param name="destination">The goal.</param>
    /// <param name="profile">The movement rules of the units, or <see langword="null"/>.</param>
    /// <returns>The distances and the next step of every cell.</returns>
    public DistanceField CreateDistanceField(Point destination, NavigationProfile? profile = null)
    {
        var nextSteps = new Dictionary<Point, Point>();
        var distances = MeasureCosts(destination, profile, double.PositiveInfinity, nextSteps);
        return new DistanceField(destination, distances, nextSteps);
    }

    private Dictionary<Point, double> MeasureCosts(
        Point origin,
        NavigationProfile? profile,
        double budget,
        Dictionary<Point, Point>? nextSteps)
    {
        var distances = new Dictionary<Point, double>();

        if (!IsWalkable(origin, profile))
            return distances;

        // A range asks "where can I go from here?" A distance field asks
        // "who can reach me?" Only the second query records directions home.
        bool backwards = nextSteps is not null;
        var frontier = new PriorityQueue<Point, (double Cost, long Order)>();
        long order = 0;
        distances[origin] = 0;
        frontier.Enqueue(origin, (0, order++));

        while (frontier.TryDequeue(out var current, out var priority))
        {
            if (priority.Cost > distances[current])
                continue;

            foreach (var step in StepsFrom(current, profile, backwards))
            {
                double cost = priority.Cost + step.Cost;

                if (cost > budget || cost >= distances.GetValueOrDefault(step.Tile, double.PositiveInfinity))
                    continue;

                distances[step.Tile] = cost;

                if (nextSteps is not null)
                    nextSteps[step.Tile] = current;

                frontier.Enqueue(step.Tile, (cost, order++));
            }
        }

        return distances;
    }

    /// <summary>
    /// Counts the steps of the shortest ways of all cells to one destination. Every step counts one,
    /// whatever it costs and also when it is diagonal.
    /// </summary>
    /// <param name="destination">The goal.</param>
    /// <param name="profile">The movement rules of the units, or <see langword="null"/>.</param>
    /// <returns>The number of steps and the next step of every cell.</returns>
    public DistanceField CreateStepField(Point destination, NavigationProfile? profile = null)
    {
        var distances = new Dictionary<Point, double>();
        var nextSteps = new Dictionary<Point, Point>();

        if (IsWalkable(destination, profile))
        {
            var frontier = new Queue<Point>();
            distances[destination] = 0;
            frontier.Enqueue(destination);

            while (frontier.TryDequeue(out var current))
            {
                foreach (var step in StepsFrom(current, profile, backwards: true))
                {
                    // A FIFO queue visits every tile one step away before any two steps away.
                    if (!distances.TryAdd(step.Tile, distances[current] + 1))
                        continue;

                    nextSteps[step.Tile] = current;
                    frontier.Enqueue(step.Tile);
                }
            }
        }

        return new DistanceField(destination, distances, nextSteps);
    }
}
