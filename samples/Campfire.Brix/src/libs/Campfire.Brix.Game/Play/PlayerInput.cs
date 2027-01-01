using System.Numerics;

namespace Campfire.Brix.Game.Play;

/// <summary>What the player does in one step of the game, whatever the device.</summary>
public readonly record struct PlayerInput
{
    /// <summary>Gets where to walk, seen from the camera: X to the right, Y away from the camera, length 1 at most.</summary>
    public Vector2 Walk { get; init; }

    /// <summary>Gets how to turn the camera: X to the right, Y upwards, each from -1 to 1.</summary>
    public Vector2 Look { get; init; }

    /// <summary>Gets whether the fox runs.</summary>
    public bool Run { get; init; }

    /// <summary>Gets whether the button for the wood was pressed in this step.</summary>
    public bool Wood { get; init; }

    /// <summary>Gets whether the button that calls the friends was pressed in this step.</summary>
    public bool Call { get; init; }

    /// <summary>Gets whether the button that starts and continues the game was pressed in this step.</summary>
    public bool Confirm { get; init; }

    /// <summary>Gets whether the button for the pause and the instructions was pressed in this step.</summary>
    public bool Help { get; init; }

    /// <summary>Gets whether the button that starts a new game from the instructions was pressed in this step.</summary>
    public bool Restart { get; init; }
}
