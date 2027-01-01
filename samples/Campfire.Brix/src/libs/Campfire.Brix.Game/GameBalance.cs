namespace Campfire.Brix.Game;

/// <summary>
/// Every number that decides how hard the game is and how it feels, in one place. Distances are metres, times are
/// seconds, speeds are metres per second, and the strength of the fire goes from 0 (out) to 1 (as strong as it gets).
/// </summary>
public sealed class GameBalance
{
    /// <summary>Gets the numbers the game is played with.</summary>
    public static GameBalance Default { get; } = new();

    // ---- The fire: how much time the player has ----

    /// <summary>Gets how long a fire of full strength burns without new wood.</summary>
    public float FullFireSeconds { get; init; } = 115f;

    /// <summary>
    /// Gets the strength of the fire at the start of a game. It is too little for finding all friends, however fast
    /// the player is: nobody wins without wood.
    /// </summary>
    public float FireAtStart { get; init; } = 0.45f;

    /// <summary>Gets the strength that one piece of wood adds.</summary>
    public float FirePerWood { get; init; } = 0.3f;

    /// <summary>Gets the strength below which the fire is low: the warning sound plays and the display says so.</summary>
    public float LowFire { get; init; } = 0.3f;

    /// <summary>Gets the strength below which the fire is about to go out, and the warning comes more often.</summary>
    public float VeryLowFire { get; init; } = 0.15f;

    /// <summary>Gets the time between two warning sounds while the fire is low.</summary>
    public float LowFireWarningSeconds { get; init; } = 7f;

    /// <summary>Gets the time between two warning sounds while the fire is about to go out.</summary>
    public float VeryLowFireWarningSeconds { get; init; } = 3f;

    // ---- Wood ----

    /// <summary>Gets how many pieces of wood lie in the forest.</summary>
    public int WoodPieces { get; init; } = 18;

    /// <summary>Gets how many of those pieces lie near the camp.</summary>
    public int WoodPiecesNearCamp { get; init; } = 5;

    /// <summary>Gets how many pieces of wood the fox can carry.</summary>
    public int WoodCarriedAtMost { get; init; } = 3;

    /// <summary>Gets the distance from which the fox can pick up a piece of wood.</summary>
    public float WoodReach { get; init; } = 1.9f;

    /// <summary>Gets the part of its speed that the fox loses for each piece of wood it carries.</summary>
    public float SlowdownPerWood { get; init; } = 0.05f;

    /// <summary>Gets the part of its speed that the fox loses for each friend in the line behind it.</summary>
    public float SlowdownPerFriend { get; init; } = 0.05f;

    // ---- The fox and the camera ----

    /// <summary>Gets the walking speed of the fox.</summary>
    public float WalkSpeed { get; init; } = 3.1f;

    /// <summary>Gets the running speed of the fox.</summary>
    public float RunSpeed { get; init; } = 5f;

    /// <summary>Gets how fast the fox reaches its speed, in parts of the difference per second.</summary>
    public float SpeedResponse { get; init; } = 10f;

    /// <summary>Gets how fast the fox turns towards where it walks, in parts of the difference per second.</summary>
    public float TurnResponse { get; init; } = 9f;

    /// <summary>Gets how fast the camera turns, in radians per second.</summary>
    public float CameraTurnSpeed { get; init; } = 2.4f;

    /// <summary>Gets how fast the camera swings behind a walking fox by itself, in radians per second.</summary>
    public float CameraFollowSpeed { get; init; } = 0.8f;

    /// <summary>Gets the radius of the fox and its friends against trees and rocks.</summary>
    public float AnimalRadius { get; init; } = 0.45f;

    // ---- The friends ----

    /// <summary>Gets how near the fox has to come for a friend to follow it.</summary>
    public float FriendFoundDistance { get; init; } = 2.6f;

    /// <summary>Gets the space between two animals of the line behind the fox.</summary>
    public float LineSpacing { get; init; } = 1.45f;

    /// <summary>Gets the time between two calls of the fox.</summary>
    public float CallPauseSeconds { get; init; } = 3.5f;

    /// <summary>Gets how long the light over a friend that answers is seen.</summary>
    public float AnswerLightSeconds { get; init; } = 5f;

    /// <summary>Gets the time between the answers of two friends to one call.</summary>
    public float AnswerPauseSeconds { get; init; } = 0.55f;

    /// <summary>Gets the distance from which a lost friend hears the fox walking and makes a sound by itself.</summary>
    public float FriendHearsDistance { get; init; } = 13f;

    /// <summary>Gets the time between two sounds that a friend makes by itself.</summary>
    public float FriendSoundSeconds { get; init; } = 6f;

    // ---- The forest ----

    /// <summary>Gets the radius of the camp. A friend that comes this near is home.</summary>
    public float CampRadius { get; init; } = 7f;

    /// <summary>Gets the distance from the fire at which wood can be put on it.</summary>
    public float FireReach { get; init; } = 3.4f;

    /// <summary>Gets the radius of the forest the fox can walk in.</summary>
    public float ForestRadius { get; init; } = 52f;

    /// <summary>Gets the distance of the nearest friend from the camp.</summary>
    public float NearestFriend { get; init; } = 24f;

    /// <summary>Gets the distance of the farthest friend from the camp.</summary>
    public float FarthestFriend { get; init; } = 45f;

    /// <summary>Gets how many trees stand in the forest.</summary>
    public int Trees { get; init; } = 320;

    /// <summary>Gets how many rocks lie in the forest.</summary>
    public int Rocks { get; init; } = 40;

    /// <summary>
    /// Gets the free space that is always left between two trees or rocks. It has to be wider than an animal, so
    /// that every place of the forest can be reached.
    /// </summary>
    public float FreeSpaceBetweenObstacles { get; init; } = 1.5f;
}
