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
/// The movement rules of one kind of unit: what each named terrain costs it, and which terrain it cannot
/// enter. Terrain without a rule keeps the cost of the map.
/// </summary>
/// <remarks>
/// A profile cannot open a cell that is not walkable: such cells are closed to every unit. Rules may be
/// changed at any time and are used by the next search.
/// </remarks>
public sealed class NavigationProfile
{
    private readonly Dictionary<string, double> _rules = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Sets what entering a terrain costs this unit, whatever the map says.
    /// </summary>
    /// <param name="terrain">The name of the terrain; upper and lower case are the same.</param>
    /// <param name="cost">The cost, from 1 to <see cref="NavigationGrid.MaximumTraversalCost"/>.</param>
    /// <returns>This profile, for method chaining.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="terrain"/> is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="cost"/> is outside its range.</exception>
    public NavigationProfile Allow(string terrain, double cost = 1)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(terrain);
        ValidateCost(cost);
        _rules[terrain] = cost;
        return this;
    }

    /// <summary>
    /// Forbids a terrain for this unit.
    /// </summary>
    /// <param name="terrain">The name of the terrain; upper and lower case are the same.</param>
    /// <returns>This profile, for method chaining.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="terrain"/> is empty.</exception>
    public NavigationProfile Block(string terrain)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(terrain);
        _rules[terrain] = double.PositiveInfinity;
        return this;
    }

    /// <summary>
    /// Gets an optional function that decides about single steps. It gets the cell the unit
    /// leaves, the cell it enters and the cost of entering it, and returns the cost to use instead, or
    /// positive infinity to forbid the step.
    /// </summary>
    /// <remarks>
    /// The returned cost must be at least 1. A diagonal step costs the square root of two times this
    /// value. The function must give the same answers during one search.
    /// </remarks>
    public Func<Point, Point, double, double>? AdjustCost { get; init; }

    internal double EntryCost(string terrain, double fallback) => _rules.GetValueOrDefault(terrain, fallback);

    internal static void ValidateCost(double cost)
    {
        if (!double.IsFinite(cost) || cost < 1 || cost > NavigationGrid.MaximumTraversalCost)
            throw new ArgumentOutOfRangeException(nameof(cost), "Cost must be between 1 and NavigationGrid.MaximumTraversalCost.");
    }
}
