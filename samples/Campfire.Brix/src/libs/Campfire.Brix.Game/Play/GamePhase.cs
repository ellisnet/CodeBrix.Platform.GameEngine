namespace Campfire.Brix.Game.Play;

/// <summary>What the game is doing. The forest and the fire stand still in every phase but <see cref="Playing"/>.</summary>
public enum GamePhase
{
    /// <summary>The introductory screen is open; no game was played yet.</summary>
    Introduction,

    /// <summary>The game is played.</summary>
    Playing,

    /// <summary>The introductory screen was opened during the game.</summary>
    Help,

    /// <summary>All friends are at the camp.</summary>
    Won,

    /// <summary>The fire went out.</summary>
    Lost,
}
