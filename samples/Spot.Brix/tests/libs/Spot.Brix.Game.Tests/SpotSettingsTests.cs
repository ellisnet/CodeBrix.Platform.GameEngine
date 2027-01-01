using System;
using System.IO;
using System.Threading.Tasks;
using CodeBrix.GameEngine.Files;
using SilverAssertions;
using Xunit;

namespace Spot.Brix.Game.Tests;

/// <summary>
/// Tests for the options of the player. Everything is written to a temporary folder.
/// </summary>
public class SpotSettingsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"spot_settings_{Guid.NewGuid():N}");
    private readonly LocalFolderGameStorage _storage;

    /// <summary>Opens a storage in a folder that is not there yet.</summary>
    public SpotSettingsTests() => _storage = LocalFolderGameStorage.Open("Spot.Brix", _folder);

    /// <summary>Removes the folder.</summary>
    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task An_option_comes_back_and_the_rest_of_the_configuration_stays()
    {
        //Arrange
        var token = TestContext.Current.CancellationToken;
        _storage.WriteText("gameengine.json", "{ \"EngineConfig\": { \"TargetFPS\": 47 } }");
        var settings = await SpotSettings.LoadAsync(_storage, token);

        //Act
        settings.MusicEnabled = false;
        await settings.SaveAsync(_storage, token);
        var loaded = await SpotSettings.LoadAsync(_storage, token);

        //Assert
        loaded.MusicEnabled.Should().BeFalse();
        loaded.CloudsEnabled.Should().BeTrue();
        _storage.TryReadText("gameengine.json", out var json).Should().BeTrue();
        json.Should().Contain("\"TargetFPS\": 47");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{ damaged")]
    [InlineData("[]")]
    public async Task Without_a_readable_file_every_option_has_its_default(string content)
    {
        //Arrange
        if (content is not null)
            _storage.WriteText("gameengine.json", content);

        //Act
        var settings = await SpotSettings.LoadAsync(_storage, TestContext.Current.CancellationToken);

        //Assert
        settings.MusicEnabled.Should().BeTrue();
        settings.GpuAccelerationEnabled.Should().BeFalse();
        Path.GetFileName(settings.EngineConfigPath).Should().Be(content is null ? "gameengine.json" : "gameengine-defaults.json");
    }

    [Fact]
    public async Task With_a_storage_that_fails_the_game_has_its_defaults()
    {
        //Arrange: without a registered storage everything throws
        var storage = new NoGameStorage();

        //Act
        var settings = await SpotSettings.LoadAsync(storage, TestContext.Current.CancellationToken);

        //Assert
        settings.MusicEnabled.Should().BeTrue();
        File.Exists(settings.EngineConfigPath).Should().BeFalse();
    }
}
