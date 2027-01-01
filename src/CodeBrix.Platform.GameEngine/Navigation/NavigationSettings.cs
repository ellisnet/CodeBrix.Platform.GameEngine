using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.Platform.GameEngine.Navigation; //was previously: Gondwana.Navigation;
/// <summary>
/// How units may move over a region of a tilesheet, a frame, or one tile of a scene. Every value is optional
/// and is inherited on its own: the tile comes first, then its frame, then the region. A value that is set
/// stays, also when it equals the inherited one and that changes later.
/// </summary>
public sealed record NavigationSettings
{
    /// <summary>
    /// Gets the name of the terrain, for the rules of <see cref="NavigationProfile"/>. An empty string
    /// removes an inherited name.
    /// </summary>
    public string? Terrain { get; init; }

    /// <summary>
    /// Gets whether units may enter the cell. This does not depend on the collision settings of the tile.
    /// </summary>
    public bool? Walkable { get; init; }

    /// <summary>
    /// Gets the cost of entering the cell, from 1 to <see cref="NavigationGrid.MaximumTraversalCost"/>.
    /// </summary>
    public double? TraversalCost { get; init; }

    /// <summary>
    /// Gets the sides through which the cell may be entered. A unit that moves east enters through the
    /// west side.
    /// </summary>
    public NavigationDirections? Entry { get; init; }

    /// <summary>
    /// Gets the sides through which the cell may be left. A unit that moves east leaves through the east
    /// side.
    /// </summary>
    public NavigationDirections? Exit { get; init; }

    private static readonly NavigationSettings Defaults = new()
    {
        Terrain = string.Empty,
        Walkable = true,
        TraversalCost = 1,
        Entry = NavigationDirections.All,
        Exit = NavigationDirections.All
    };

    /// <summary>
    /// Takes every value from the first source that has it.
    /// </summary>
    /// <param name="tile">The settings of one tile.</param>
    /// <param name="frame">The settings of its frame.</param>
    /// <param name="region">The settings of the frame's region.</param>
    /// <returns>
    /// Settings without gaps. What no source has is: no terrain name, walkable, cost 1, all sides open.
    /// </returns>
    public static NavigationSettings Resolve(
        NavigationSettings? tile,
        NavigationSettings? frame,
        NavigationSettings? region)
    {
        if (tile is null && frame is null && region is null)
            return Defaults;

        return new NavigationSettings
        {
            Terrain = tile?.Terrain ?? frame?.Terrain ?? region?.Terrain ?? Defaults.Terrain,
            Walkable = tile?.Walkable ?? frame?.Walkable ?? region?.Walkable ?? Defaults.Walkable,
            TraversalCost = tile?.TraversalCost ?? frame?.TraversalCost ?? region?.TraversalCost ?? Defaults.TraversalCost,
            Entry = tile?.Entry ?? frame?.Entry ?? region?.Entry ?? Defaults.Entry,
            Exit = tile?.Exit ?? frame?.Exit ?? region?.Exit ?? Defaults.Exit
        };
    }

    /// <summary>
    /// Checks the values.
    /// </summary>
    /// <returns>A message about the first wrong value, or <see langword="null"/> when all are valid.</returns>
    public string? GetValidationError()
    {
        if (TraversalCost is { } cost && !(cost is >= 1 and <= NavigationGrid.MaximumTraversalCost))
            return "Navigation TraversalCost must be between 1 and NavigationGrid.MaximumTraversalCost.";

        if (Entry is { } entry && (entry & ~NavigationDirections.All) != 0)
            return "Navigation Entry contains an unknown direction.";

        if (Exit is { } exit && (exit & ~NavigationDirections.All) != 0)
            return "Navigation Exit contains an unknown direction.";

        return null;
    }

    internal void ThrowIfInvalid()
    {
        if (GetValidationError() is { } error)
            throw new ArgumentException(error);
    }
}
