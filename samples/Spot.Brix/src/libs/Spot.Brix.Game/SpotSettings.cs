using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.GameEngine;
using CodeBrix.GameEngine.Configuration;
using CodeBrix.GameEngine.Files;
using Microsoft.Extensions.Logging;

namespace Spot.Brix;

/// <summary>
/// The player's option choices, persisted in the "spot" section of the engine configuration file
/// (<c>gameengine.json</c>) so they survive a restart.
/// </summary>
/// <remarks>
/// The options go through the storage of the engine, whatever that is. The sample calls
/// <see cref="SaveAsync"/> after every change: there are five toggles and they change at human speed, so
/// nothing is gained by batching the writes and a crash never loses a choice. Values are stored as the
/// strings <c>"true"</c> and <c>"false"</c>, which is what
/// <see cref="EngineConfiguration.GetConfigurationValue"/> deals in.
/// </remarks>
public sealed class SpotSettings
{
    /// <summary>The configuration section this sample keeps its options in.</summary>
    public const string SectionName = "spot";

    /// <summary>
    /// The folder of everything the sample writes: its options, and the finished board. It is next to the
    /// executable, where the system allows that. The application registers it as the storage of the engine.
    /// </summary>
    public static LocalFolderGameStorage Folder { get; } = LocalFolderGameStorage.OpenBesideApplication("Spot.Brix");

    /// <summary>
    /// The full path of the configuration file for the engine, which is the file with the options. The engine
    /// reads it by its path, and its default is a relative one, which would look for the file wherever the
    /// process happened to be started from. When the options could not be read, the engine could not read the
    /// file either and would not start, so this is then a file that does not exist: the engine has its defaults.
    /// </summary>
    public string EngineConfigPath => Folder.GetFullPath(_isReadable ? ConfigFileName : "gameengine-defaults.json");

    private const string ConfigFileName = "gameengine.json";
    private const string KeyMusic = "music";
    private const string KeySoundEffects = "soundEffects";
    private const string KeyJiggle = "jiggle";
    private const string KeyClouds = "clouds";
    private const string KeyGpuAcceleration = "gpuAcceleration";

    private readonly EngineConfigurationFile _configFile;

    private readonly bool _isReadable;

    private SpotSettings(EngineConfigurationFile configFile, bool isReadable = true)
    {
        _configFile = configFile;
        _isReadable = isReadable;
    }

    /// <summary>
    /// Reads the saved options from the engine configuration file. A missing or unreadable file yields
    /// the defaults rather than an error, so a first run behaves like a run with everything switched on.
    /// </summary>
    /// <param name="storage">Where the options are.</param>
    /// <param name="cancellationToken">Cancels reading.</param>
    /// <returns>The loaded settings.</returns>
    public static async Task<SpotSettings> LoadAsync(IGameStorage storage, CancellationToken cancellationToken = default)
    {
        try
        {
            if (await storage.ReadAsync(ConfigFileName, cancellationToken) is not { } content)
                return new SpotSettings(EngineConfigurationFile.CreateNew());

            using var stream = new MemoryStream(content);
            return new SpotSettings(EngineConfigurationFile.Load(stream));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            //Damaged, or the storage fails. The file stays as it is until the player changes an option.
            Engine.Logger.LogWarning(ex, "The options of Spot.Brix could not be read, so they have their defaults.");
            return new SpotSettings(EngineConfigurationFile.CreateNew(), isReadable: false);
        }
    }

    /// <summary>Writes the options, together with everything else that is in the configuration file.</summary>
    /// <param name="storage">Where the options go.</param>
    /// <param name="cancellationToken">Cancels writing.</param>
    /// <returns>A task that ends when the file is written.</returns>
    public ValueTask SaveAsync(IGameStorage storage, CancellationToken cancellationToken = default)
    {
        using var stream = new MemoryStream();
        _configFile.Save(stream);
        return storage.WriteAsync(ConfigFileName, stream.ToArray(), cancellationToken);
    }

    /// <summary>Gets or sets whether the background music plays.</summary>
    public bool MusicEnabled
    {
        get => GetBool(KeyMusic, defaultValue: true);
        set => SetBool(KeyMusic, value);
    }

    /// <summary>Gets or sets whether the short sound effects play.</summary>
    public bool SoundEffectsEnabled
    {
        get => GetBool(KeySoundEffects, defaultValue: true);
        set => SetBool(KeySoundEffects, value);
    }

    /// <summary>Gets or sets whether the current player's spots jiggle.</summary>
    public bool JiggleEnabled
    {
        get => GetBool(KeyJiggle, defaultValue: true);
        set => SetBool(KeyJiggle, value);
    }

    /// <summary>Gets or sets whether clouds drift across the background.</summary>
    public bool CloudsEnabled
    {
        get => GetBool(KeyClouds, defaultValue: true);
        set => SetBool(KeyClouds, value);
    }

    /// <summary>
    /// Gets or sets whether the game surface renders on the GPU. The render tier is fixed when the
    /// canvas is first used, so a change only takes effect the next time the sample is started.
    /// </summary>
    public bool GpuAccelerationEnabled
    {
        get => GetBool(KeyGpuAcceleration, defaultValue: false);
        set => SetBool(KeyGpuAcceleration, value);
    }

    private bool GetBool(string key, bool defaultValue)
    {
        var raw = _configFile.EngineConfig.GetConfigurationValue(SectionName, key, defaultValue ? "true" : "false");

        return string.Equals(raw, "true", StringComparison.OrdinalIgnoreCase);
    }

    private void SetBool(string key, bool value)
    {
        _configFile.EngineConfig.SetConfigurationValue(SectionName, key, value ? "true" : "false");

        // Keep the running engine's own copy of the configuration in step with the file.
        if (Engine.Instance.IsInitialized)
            Engine.Instance.Configuration.SetConfigurationValue(SectionName, key, value ? "true" : "false");
    }
}
