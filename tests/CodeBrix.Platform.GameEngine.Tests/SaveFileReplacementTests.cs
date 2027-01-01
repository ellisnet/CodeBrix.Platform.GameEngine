using System;
using System.IO;
using System.Text;
using CodeBrix.Platform.GameEngine.Assets;
using CodeBrix.Platform.GameEngine.Configuration;
using CodeBrix.Platform.GameEngine.Drawing.Tilesheets.GTS;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Platform.GameEngine.Tests;

/// <summary>
/// The files the engine saves - engine state, asset bundles, tilesheet definitions and the engine
/// configuration - are replaced as a whole and never written over in place, so an interrupted save
/// cannot destroy the save before it.
/// </summary>
public class SaveFileReplacementTests : IDisposable
{
    private const string OldContent = "the old save, which stays as it is";

    private readonly string _workDirectory;

    /// <summary>Creates the temporary directory the fixture writes its files into.</summary>
    public SaveFileReplacementTests()
    {
        _workDirectory = Path.Combine(Path.GetTempPath(), $"ge_savefile_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_workDirectory);
        AssetsFile.ClearAll();
    }

    /// <summary>Clears the global assets registry and removes the temporary directory.</summary>
    public void Dispose()
    {
        AssetsFile.ClearAll();
        Directory.Delete(_workDirectory, recursive: true);
        GC.SuppressFinalize(this);
    }

    // A file that was open before the save still shows the old bytes afterwards only when the save put
    // a new file in its place.
    private string ReadThroughHandleOpenedBefore(string path, Action save)
    {
        if (OperatingSystem.IsWindows())
            Assert.Skip("Windows does not always replace a file another handle has open.");

        File.WriteAllText(path, OldContent);

        using var reader = new StreamReader(
            new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete),
            Encoding.UTF8);

        save();

        return reader.ReadToEnd();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EngineState_SaveToFile_replaces_the_old_save_as_a_whole(bool compress)
    {
        //Arrange
        var path = Path.Combine(_workDirectory, "state.json");

        //Act
        var seenByReader = ReadThroughHandleOpenedBefore(path, () => new EngineState().SaveToFile(path, compress));

        //Assert
        seenByReader.Should().Be(OldContent);
        LoadsAgain(() => EngineState.LoadFromFile(path, compress));
        Directory.GetFiles(_workDirectory).Should().ContainSingle();
    }

    [Fact]
    public void EngineConfigurationFile_Save_replaces_the_old_file_as_a_whole()
    {
        //Arrange
        var path = Path.Combine(_workDirectory, "gameengine.json");
        var configuration = EngineConfigurationFile.CreateNew(path, autoSave: false);
        configuration.EngineConfig.TargetFPS = 47;

        //Act
        var seenByReader = ReadThroughHandleOpenedBefore(path, configuration.Save);

        //Assert
        seenByReader.Should().Be(OldContent);
        EngineConfigurationFile.Load(path).EngineConfig.TargetFPS.Should().Be(47);
        Directory.GetFiles(_workDirectory).Should().ContainSingle();
    }

    [Fact]
    public void TilesheetDefinitionSerializer_Save_replaces_the_old_file_as_a_whole()
    {
        //Arrange
        var path = Path.Combine(_workDirectory, "sheet.gts");

        //Act
        var seenByReader = ReadThroughHandleOpenedBefore(
            path,
            () => TilesheetDefinitionSerializer.Save(path, new TilesheetDefinition()));

        //Assert
        seenByReader.Should().Be(OldContent);
        Directory.GetFiles(_workDirectory).Should().ContainSingle();
    }

    [Fact]
    public void AssetsFile_Save_that_fails_keeps_the_old_bundle_and_the_entries_in_memory()
    {
        //Arrange - an entry name longer than the archive format allows makes the save fail half way.
        var path = Path.Combine(_workDirectory, "bundle.zip");
        var bundle = AssetsFile.LoadOrCreate(path);
        bundle.Add(AssetTypes.Misc, "kept", new MemoryStream([1, 2, 3]));
        bundle.Save();
        var savedBytes = File.ReadAllBytes(path);
        bundle.Add(AssetTypes.Misc, "unsaved", new MemoryStream([4]));
        bundle.Add(AssetTypes.Misc, new string('n', 70_000), new MemoryStream([5]));

        //Act
        Action act = bundle.Save;

        //Assert
        act.Should().Throw<Exception>();
        File.ReadAllBytes(path).Should().Equal(savedBytes);
        Directory.GetFiles(_workDirectory).Should().ContainSingle();
        bundle.GetAllEntries().Should().HaveCount(3);
    }

    [Fact]
    public void AssetsFile_Save_still_writes_a_bundle_that_loads_again()
    {
        //Arrange
        var path = Path.Combine(_workDirectory, "bundle.zip");
        var bundle = AssetsFile.LoadOrCreate(path);
        bundle.Add(AssetTypes.Misc, "one", new MemoryStream([1, 2, 3]));
        bundle.Save();
        bundle.Add(AssetTypes.Misc, "two", new MemoryStream([4]));

        //Act
        bundle.Save();
        AssetsFile.ClearAll();

        //Assert
        AssetsFile.LoadOrCreate(path).GetAllEntries().Should().HaveCount(2);
        Directory.GetFiles(_workDirectory).Should().ContainSingle();
    }

    private static void LoadsAgain(Action load) => load.Should().NotThrow();
}
