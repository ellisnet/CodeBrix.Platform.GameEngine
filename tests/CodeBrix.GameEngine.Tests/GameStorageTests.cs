using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Serialization;
using CodeBrix.GameEngine.Files;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests;

/// <summary>
/// Covers <see cref="GameStorage"/>: saves survive a failed write, a missing or damaged file does no harm, and the
/// files are where the system wants them. Everything is written to a temporary folder.
/// </summary>
public partial class GameStorageTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"ge_storage_{Guid.NewGuid():N}");
    private readonly GameStorage _storage;

    /// <summary>Opens a storage in a folder that is not there yet.</summary>
    public GameStorageTests() => _storage = GameStorage.Open("My Game", _folder);

    /// <summary>Removes the folder.</summary>
    public void Dispose()
    {
        GameStorage.SystemFolder = null;
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void Opening_and_reading_create_nothing()
    {
        //Act
        var exists = _storage.Exists("settings.json");
        var read = _storage.TryReadText("settings.json", out var text);

        //Assert
        exists.Should().BeFalse();
        read.Should().BeFalse();
        text.Should().BeNull();
        _storage.ListFiles().Should().BeEmpty();
        _storage.Delete("settings.json").Should().BeFalse();
        Directory.Exists(_folder).Should().BeFalse();
    }

    [Fact]
    public void Text_json_and_bytes_come_back()
    {
        //Act
        _storage.WriteText("note.txt", "Inanna \u2605");
        _storage.WriteJson("saves/one.json", new Save("Fox", 3));
        _storage.WriteJson("saves/two.json", new Save("Owl", 4), StorageJson.Default.Save);
        _storage.Write("raw.bin", stream => stream.Write([1, 2]));

        //Assert
        _storage.TryReadText("note.txt", out var text).Should().BeTrue();
        text.Should().Be("Inanna \u2605");
        _storage.TryReadJson<Save>("saves/one.json", out var one).Should().BeTrue();
        one.Should().Be(new Save("Fox", 3));
        _storage.TryReadJson("saves/two.json", StorageJson.Default.Save, out var two).Should().BeTrue();
        two.Should().Be(new Save("Owl", 4));
        using var raw = _storage.OpenRead("raw.bin");
        raw.Length.Should().Be(2);
        _storage.ListFiles().Should().Equal("note.txt", "raw.bin");
        _storage.ListFiles("saves").Should().Equal("saves/one.json", "saves/two.json");
    }

    [Fact]
    public void A_failed_write_keeps_the_old_file()
    {
        //Arrange
        _storage.WriteText("save.json", "old");

        //Act
        Action act = () => _storage.Write("save.json", stream =>
        {
            stream.WriteByte(1);
            throw new IOException("disk full");
        });

        //Assert
        act.Should().Throw<IOException>();
        _storage.TryReadText("save.json", out var text).Should().BeTrue();
        text.Should().Be("old");
        Directory.GetFiles(_folder).Should().ContainSingle();
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ \"Name\": \"Fo")]
    [InlineData("[1, 2]")]
    [InlineData("null")]
    [InlineData("\0\0\0\0")]
    public void A_damaged_file_reads_as_none_and_can_be_written_again(string content)
    {
        //Arrange
        _storage.WriteText("save.json", content);

        //Act
        var read = _storage.TryReadJson<Save>("save.json", out var save);
        _storage.WriteJson("save.json", new Save("Fox", 1));

        //Assert
        read.Should().BeFalse();
        save.Should().BeNull();
        _storage.TryReadJson("save.json", out save).Should().BeTrue();
        save!.Name.Should().Be("Fox");
    }

    [Fact]
    public void OpenRead_of_a_missing_file_names_it()
    {
        //Act
        Action act = () => _storage.OpenRead("none.json");

        //Assert
        act.Should().Throw<FileNotFoundException>().Which.Message.Should().Contain("none.json");
    }

    [Theory]
    [InlineData("../other/save.json")]
    [InlineData("/etc/passwd")]
    [InlineData("a\\b")]
    [InlineData("")]
    public void A_name_cannot_leave_the_folder(string name)
    {
        //Act
        Action act = () => _storage.WriteText(name, "x");

        //Assert
        act.Should().Throw<ArgumentException>();
        Directory.Exists(_folder).Should().BeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("..")]
    [InlineData("A/B")]
    [InlineData("What?")]
    public void The_name_of_the_game_must_be_the_name_of_a_folder(string gameName)
    {
        //Act
        Action act = () => GameStorage.Open(gameName);

        //Assert
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Without_a_folder_the_files_are_in_a_folder_of_the_game_where_the_system_wants_them()
    {
        //Arrange
        var system = GameStorage.SystemFolder;

        //Act
        var storage = GameStorage.Open("My Game");

        //Assert
        storage.Folder.Should().Be(Path.Combine(system, "My Game"));
        system.Should().Be(Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify));
    }

    [Fact]
    public void Beside_the_application_is_the_folder_of_the_program_unless_the_host_names_another()
    {
        //Act
        var desktop = GameStorage.OpenBesideApplication("My Game");
        GameStorage.SystemFolder = _folder;
        var named = GameStorage.OpenBesideApplication("My Game");

        //Assert
        desktop.GetFullPath("save.json").Should().Be(Path.Combine(AppContext.BaseDirectory, "save.json"));
        named.Folder.Should().Be(Path.Combine(_folder, "My Game"));
    }

    [Fact]
    public void Delete_removes_a_file()
    {
        //Arrange
        _storage.WriteText("save.json", "x");

        //Act
        var deleted = _storage.Delete("save.json");

        //Assert
        deleted.Should().BeTrue();
        _storage.Exists("save.json").Should().BeFalse();
    }

    internal sealed record Save(string Name, int Level);

    [JsonSerializable(typeof(Save))]
    internal sealed partial class StorageJson : JsonSerializerContext;
}
