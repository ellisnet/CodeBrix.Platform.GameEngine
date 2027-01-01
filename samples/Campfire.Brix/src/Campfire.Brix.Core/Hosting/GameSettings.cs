using CodeBrix.GameEngine;
using CodeBrix.GameEngine.Files;
using Microsoft.Extensions.Logging;
using System;
using System.Threading.Tasks;

namespace Campfire.Brix.Hosting;

/// <summary>What the player chose. It is kept in the storage of the engine, so it is still there after the next start.</summary>
public sealed class GameSettings
{
    private const string FileName = "settings.json";

    /// <summary>Gets or sets whether the controller rumbles.</summary>
    public bool Rumble { get; set; } = true;

    /// <summary>Gets or sets whether the friends are heard all around the player, and not only left and right.</summary>
    public bool ThreeDSound { get; set; } = true;

    /// <summary>
    /// Reads the file. Without one everything is as it is at first, and also when the storage fails: then there is a line in
    /// the log, and the file stays as it is until the player changes a setting.
    /// </summary>
    /// <returns>A task that ends when the settings are here.</returns>
    public async Task LoadAsync()
    {
        try
        {
            if (await Engine.Instance.Storage.ReadJsonAsync<GameSettings>(FileName) is not { } saved)
                return;

            Rumble = saved.Rumble;
            ThreeDSound = saved.ThreeDSound;
        }
        catch (Exception problem)
        {
            Engine.Logger.LogWarning(problem, "The settings of the player could not be read.");
        }
    }

    /// <summary>Writes the file. When that fails there is a line in the log, and the game goes on.</summary>
    /// <returns>A task that ends when the file is written.</returns>
    public async Task SaveAsync()
    {
        try
        {
            await Engine.Instance.Storage.WriteJsonAsync(FileName, this);
        }
        catch (Exception problem)
        {
            Engine.Logger.LogWarning(problem, "The settings of the player could not be kept.");
        }
    }
}
