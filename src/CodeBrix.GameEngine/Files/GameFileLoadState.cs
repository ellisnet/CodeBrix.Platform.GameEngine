namespace CodeBrix.GameEngine.Files;

/// <summary>How far an item of a <see cref="GameFileLoader"/> is.</summary>
public enum GameFileLoadState
{
    /// <summary>It waits for its turn, or for <see cref="GameFileLoader.Start"/>.</summary>
    Waiting,

    /// <summary>It is being fetched.</summary>
    Loading,

    /// <summary>It is there.</summary>
    Loaded,

    /// <summary>It could not be fetched; <see cref="GameFileLoadItem.Error"/> says why.</summary>
    Failed,
}
