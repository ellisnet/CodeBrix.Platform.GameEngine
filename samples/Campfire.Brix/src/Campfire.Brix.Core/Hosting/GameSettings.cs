using CodeBrix.GameEngine.Files;

namespace Campfire.Brix.Hosting;

/// <summary>What the player chose. It is kept in a file, so it is still there after the next start.</summary>
public sealed class GameSettings
{
    private const string FileName = "settings.json";
    private static readonly GameStorage Storage = GameStorage.OpenBesideApplication("Campfire.Brix");

    /// <summary>Gets or sets whether the controller rumbles.</summary>
    public bool Rumble { get; set; } = true;

    /// <summary>Gets or sets whether the friends are heard all around the player, and not only left and right.</summary>
    public bool ThreeDSound { get; set; } = true;

    /// <summary>Reads the file. Without one everything is as it is at first.</summary>
    /// <returns>The settings.</returns>
    public static GameSettings Load() => Storage.TryReadJson(FileName, out GameSettings settings) ? settings : new GameSettings();

    /// <summary>Writes the file.</summary>
    public void Save() => Storage.WriteJson(FileName, this);
}
