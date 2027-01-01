using Campfire.Brix.Game.Play;
using System.Numerics;

namespace Campfire.Brix.Rendering;

/// <summary>The colour of each friend: of its light in the forest and of its mark on the display.</summary>
public static class FriendColors
{
    /// <summary>Gets the colour of a friend.</summary>
    /// <param name="kind">The friend.</param>
    /// <returns>Red, green and blue, from 0 to 1.</returns>
    public static Vector3 Of(AnimalKind kind) => kind switch
    {
        AnimalKind.Cat => new Vector3(0.35f, 0.7f, 1f),
        AnimalKind.Dog => new Vector3(1f, 0.62f, 0.2f),
        AnimalKind.Pig => new Vector3(1f, 0.45f, 0.65f),
        AnimalKind.Bunny => new Vector3(0.8f, 0.65f, 1f),
        _ => new Vector3(0.45f, 1f, 0.55f),
    };
}
