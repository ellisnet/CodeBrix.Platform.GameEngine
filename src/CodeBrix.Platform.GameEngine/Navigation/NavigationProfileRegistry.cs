using System.Diagnostics.CodeAnalysis;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.Platform.GameEngine.Navigation; //was previously: Gondwana.Navigation;
/// <summary>
/// The named movement profiles of one scene. Sprites refer to a profile by its name, see
/// <see cref="Drawing.Sprites.Sprite.SetNavigationProfile"/>.
/// </summary>
/// <remarks>
/// The profiles are not saved with the game, because they may contain functions; the names chosen by the
/// sprites are. Define the profiles again after a saved game has been loaded.
/// </remarks>
public sealed class NavigationProfileRegistry
{
    private readonly Dictionary<string, NavigationProfile> _profiles = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Defines a profile, or replaces the one of the same name for all later searches.
    /// </summary>
    /// <param name="name">The name; upper and lower case are the same.</param>
    /// <param name="profile">The movement rules.</param>
    /// <returns><paramref name="profile"/>, for method chaining.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="name"/> is empty.</exception>
    public NavigationProfile Define(string name, NavigationProfile profile)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(profile);

        _profiles[name] = profile;
        return profile;
    }

    /// <summary>
    /// Gets a profile.
    /// </summary>
    /// <param name="name">The name; upper and lower case are the same.</param>
    /// <returns>The profile.</returns>
    /// <exception cref="KeyNotFoundException">Thrown when the scene has no profile of this name.</exception>
    public NavigationProfile Get(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        if (!TryGet(name, out var profile))
            throw new KeyNotFoundException($"Navigation profile '{name}' is not defined in this scene.");

        return profile;
    }

    /// <summary>
    /// Looks for a profile.
    /// </summary>
    /// <param name="name">The name; it may be empty or <see langword="null"/>.</param>
    /// <param name="profile">The profile, or <see langword="null"/> when there is none.</param>
    /// <returns><see langword="true"/> when the scene has a profile of this name.</returns>
    public bool TryGet(string? name, [NotNullWhen(true)] out NavigationProfile? profile)
    {
        profile = null;
        return !string.IsNullOrWhiteSpace(name) && _profiles.TryGetValue(name, out profile);
    }

    /// <summary>
    /// Gets the names defined at present.
    /// </summary>
    /// <returns>A copy of the list of names.</returns>
    public IReadOnlyCollection<string> GetProfileNames() => _profiles.Keys.ToArray();
}
