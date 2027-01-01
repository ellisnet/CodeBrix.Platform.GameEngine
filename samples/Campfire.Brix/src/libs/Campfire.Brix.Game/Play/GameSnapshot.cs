using System.Collections.Generic;
using System.Numerics;
using Campfire.Brix.Game.Forest;
using CodeBrix.GameEngine.Graphics3D;

namespace Campfire.Brix.Game.Play;

/// <summary>
/// The whole game at the end of one step. It never changes after it was made, so the engine thread hands it to the
/// thread that draws without a lock.
/// </summary>
public sealed class GameSnapshot
{
    /// <summary>Gets the number of the step, counted over all games.</summary>
    public long Step { get; init; }

    /// <summary>Gets the number of the game, counted from the start of the program.</summary>
    public int Game { get; init; }

    /// <summary>Gets what the game is doing.</summary>
    public GamePhase Phase { get; init; }

    /// <summary>Gets the forest.</summary>
    public ForestLayout Forest { get; init; }

    /// <summary>Gets how long this game has been played, without the pauses.</summary>
    public float PlayedSeconds { get; init; }

    /// <summary>Gets the fox.</summary>
    public GroundPose Fox { get; init; }

    /// <summary>Gets whether the fox runs.</summary>
    public bool IsRunning { get; init; }

    /// <summary>Gets the direction the camera looks in.</summary>
    public float CameraHeading { get; init; }

    /// <summary>Gets how steeply the camera looks down, in radians.</summary>
    public float CameraPitch { get; init; }

    /// <summary>Gets the strength of the fire, from 0 to 1.</summary>
    public float Fire { get; init; }

    /// <summary>Gets how many pieces of wood the fox carries.</summary>
    public int WoodCarried { get; init; }

    /// <summary>Gets where wood lies.</summary>
    public IReadOnlyList<Vector2> Wood { get; init; }

    /// <summary>Gets the friends, in the order of <see cref="AnimalKind"/>.</summary>
    public IReadOnlyList<FriendSnapshot> Friends { get; init; }

    /// <summary>Gets how many friends are at the camp.</summary>
    public int FriendsHome { get; init; }

    /// <summary>Gets how many friends follow the fox.</summary>
    public int FriendsFollowing { get; init; }

    /// <summary>Gets what the display suggests.</summary>
    public GameHint Hint { get; init; }

    /// <summary>Gets what happened in this step.</summary>
    public IReadOnlyList<GameEvent> Events { get; init; }
}
