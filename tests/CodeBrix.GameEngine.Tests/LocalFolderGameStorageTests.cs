using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.GameEngine.Files;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests;

/// <summary>
/// Covers <see cref="LocalFolderGameStorage"/>: saves survive a failed write, a missing or damaged file does no harm, and the
/// files are where the system wants them. Everything is written to a temporary folder.
/// </summary>
public partial class LocalFolderGameStorageTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"ge_storage_{Guid.NewGuid():N}");
    private readonly LocalFolderGameStorage _storage;

    /// <summary>Opens a storage in a folder that is not there yet.</summary>
    public LocalFolderGameStorageTests() => _storage = LocalFolderGameStorage.Open("My Game", _folder);

    /// <summary>Removes the folder.</summary>
    public void Dispose()
    {
        LocalFolderGameStorage.SystemFolder = null;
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
        Action act = () => LocalFolderGameStorage.Open(gameName);

        //Assert
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Without_a_folder_the_files_are_in_a_folder_of_the_game_where_the_system_wants_them()
    {
        //Arrange
        var system = LocalFolderGameStorage.SystemFolder;

        //Act
        var storage = LocalFolderGameStorage.Open("My Game");

        //Assert
        storage.Folder.Should().Be(Path.Combine(system, "My Game"));
        system.Should().Be(Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify));
    }

    [Fact]
    public void Beside_the_application_is_the_folder_of_the_program_unless_the_host_names_another()
    {
        //Act
        var desktop = LocalFolderGameStorage.OpenBesideApplication("My Game");
        LocalFolderGameStorage.SystemFolder = _folder;
        var named = LocalFolderGameStorage.OpenBesideApplication("My Game");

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

    [Fact]
    public async Task As_the_storage_of_the_engine_it_keeps_the_same_files()
    {
        //Arrange
        IGameStorage storage = _storage;
        var token = TestContext.Current.CancellationToken;

        //Act
        await storage.WriteAsync("saves/b.bin", new byte[] { 1, 2 }, token);
        await storage.WriteAsync("saves/a.bin", new byte[] { 3 }, token);
        var content = await storage.ReadAsync("saves/b.bin", token);
        var names = await storage.ListAsync("saves", token);
        var deleted = await storage.DeleteAsync("saves/b.bin", token);

        //Assert
        content.Should().Equal(new byte[] { 1, 2 });
        names.Should().Equal("saves/a.bin", "saves/b.bin");
        deleted.Should().BeTrue();
        (await storage.ExistsAsync("saves/b.bin", token)).Should().BeFalse();
        (await storage.ReadAsync("saves/b.bin", token)).Should().BeNull();
        (await storage.DeleteAsync("saves/b.bin", token)).Should().BeFalse();
        (await storage.ListAsync("none", token)).Should().BeEmpty();
        _storage.Exists("saves/a.bin").Should().BeTrue();
    }

    [Fact]
    public void Everything_is_done_when_the_asynchronous_members_return()
    {
        //Arrange
        IGameStorage storage = _storage;
        var token = TestContext.Current.CancellationToken;

        //Act
        var write = storage.WriteJsonAsync("save.json", new Save("Fox", 3), cancellationToken: token);
        var isWritten = _storage.Exists("save.json");
        var read = storage.ReadJsonAsync<Save>("save.json", cancellationToken: token);

        //Assert
        write.IsCompletedSuccessfully.Should().BeTrue();
        isWritten.Should().BeTrue();
        read.IsCompletedSuccessfully.Should().BeTrue();
        storage.ExistsAsync("save.json", token).IsCompletedSuccessfully.Should().BeTrue();
        storage.ListAsync(cancellationToken: token).IsCompletedSuccessfully.Should().BeTrue();
        storage.DeleteAsync("save.json", token).IsCompletedSuccessfully.Should().BeTrue();
    }

    [Fact]
    public async Task A_cancelled_or_impossible_write_changes_nothing()
    {
        //Arrange
        IGameStorage storage = _storage;
        _storage.WriteText("save.json", "old");

        //Act
        Func<Task> cancelled = async () => await storage.WriteTextAsync("save.json", "new", new CancellationToken(canceled: true));
        Func<Task> outside = async () => await storage.WriteTextAsync("../save.json", "new", TestContext.Current.CancellationToken);
        Func<Task> listOutside = async () => await storage.ListAsync("..", TestContext.Current.CancellationToken);

        //Assert
        await cancelled.Should().ThrowAsync<OperationCanceledException>();
        await outside.Should().ThrowAsync<ArgumentException>();
        await listOutside.Should().ThrowAsync<ArgumentException>();
        _storage.TryReadText("save.json", out var text).Should().BeTrue();
        text.Should().Be("old");
    }

    internal sealed record Save(string Name, int Level);

    [JsonSerializable(typeof(Save))]
    internal sealed partial class StorageJson : JsonSerializerContext;
}
