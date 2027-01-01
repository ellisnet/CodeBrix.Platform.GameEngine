using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.GameEngine.Files;
using SilverAssertions;
using Xunit;
using static CodeBrix.GameEngine.Tests.LocalFolderGameStorageTests;

namespace CodeBrix.GameEngine.Tests;

/// <summary>
/// Covers <see cref="Engine.Storage"/> and what every <see cref="IGameStorage"/> gets: without a registered one everything
/// throws, a class of the game can be registered, and text and JSON work over it, damaged files included.
/// </summary>
public class GameStorageTests : IDisposable
{
    private readonly MemoryStorage _storage = new();

    /// <summary>Takes the storage out of the engine.</summary>
    public void Dispose()
    {
        Engine.Instance.Storage = null;
        GC.SuppressFinalize(this);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Without_a_registered_storage_everything_says_how_to_register_one()
    {
        //Arrange
        IGameStorage storage = Engine.Instance.Storage;
        Func<Task>[] uses =
        [
            async () => await storage.ExistsAsync("a.json", Token),
            async () => await storage.ReadAsync("a.json", Token),
            async () => await storage.WriteAsync("a.json", new byte[] { 1 }, Token),
            async () => await storage.DeleteAsync("a.json", Token),
            async () => await storage.ListAsync(cancellationToken: Token),
            async () => await storage.ReadTextAsync("a.txt", Token),
            async () => await storage.WriteTextAsync("a.txt", "x", Token),
            async () => await storage.ReadJsonAsync<Save>("a.json", cancellationToken: Token),
            async () => await storage.ReadJsonAsync("a.json", StorageJson.Default.Save, Token),
            async () => await storage.WriteJsonAsync("a.json", new Save("Fox", 1), cancellationToken: Token),
        ];

        //Act + Assert
        storage.Should().BeOfType<NoGameStorage>();
        foreach (var use in uses)
            (await use.Should().ThrowAsync<NotImplementedException>()).Which.Message.Should().Contain("Engine.Instance.Storage =");
    }

    [Fact]
    public void A_game_registers_its_own_storage_and_null_goes_back_to_none()
    {
        //Act
        Engine.Instance.Storage = _storage;
        var registered = Engine.Instance.Storage;
        Engine.Instance.Storage = null;

        //Assert
        registered.Should().BeSameAs(_storage);
        Engine.Instance.Storage.Should().BeOfType<NoGameStorage>();
    }

    [Fact]
    public async Task Text_and_json_come_back_from_any_storage()
    {
        //Act
        await _storage.WriteTextAsync("note.txt", "Inanna \u2605", Token);
        await _storage.WriteJsonAsync("saves/one.json", new Save("Fox", 3), cancellationToken: Token);
        await _storage.WriteJsonAsync("saves/two.json", new Save("Owl", 4), StorageJson.Default.Save, Token);

        //Assert
        (await _storage.ReadTextAsync("note.txt", Token)).Should().Be("Inanna \u2605");
        (await _storage.ReadJsonAsync<Save>("saves/one.json", cancellationToken: Token)).Should().Be(new Save("Fox", 3));
        (await _storage.ReadJsonAsync("saves/two.json", StorageJson.Default.Save, Token)).Should().Be(new Save("Owl", 4));
        Encoding.UTF8.GetString(_storage.Files["saves/one.json"]).Should().Contain("\n");
    }

    [Fact]
    public async Task A_file_with_a_byte_order_mark_is_read_as_well()
    {
        //Arrange
        _storage.Files["save.json"] = [.. Encoding.UTF8.Preamble, .. "{\"Name\":\"Fox\",\"Level\":2}"u8];

        //Act
        var save = await _storage.ReadJsonAsync<Save>("save.json", cancellationToken: Token);
        var text = await _storage.ReadTextAsync("save.json", Token);

        //Assert
        save.Should().Be(new Save("Fox", 2));
        text.Should().StartWith("{");
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ \"Name\": \"Fo")]
    [InlineData("[1, 2]")]
    [InlineData("null")]
    [InlineData("\0\0\0\0")]
    public async Task A_damaged_file_reads_as_none(string content)
    {
        //Arrange
        _storage.Files["save.json"] = Encoding.UTF8.GetBytes(content);

        //Act + Assert
        (await _storage.ReadJsonAsync<Save>("save.json", cancellationToken: Token)).Should().BeNull();
        (await _storage.ReadJsonAsync("save.json", StorageJson.Default.Save, Token)).Should().BeNull();
    }

    [Fact]
    public async Task A_missing_file_and_text_that_is_not_utf8_are_none()
    {
        //Act
        var missing = await _storage.ReadJsonAsync<Save>("save.json", cancellationToken: Token);
        var missingNumber = await _storage.ReadJsonAsync<int>("count.json", cancellationToken: Token);
        _storage.Files["note.txt"] = [(byte)'a', 0xFF, 0xFE];
        _storage.Files["save.json"] = [.. "{\"Name\":\""u8, 0xFF, .. "\",\"Level\":2}"u8];
        var damagedText = await _storage.ReadTextAsync("note.txt", Token);
        var damagedJson = await _storage.ReadJsonAsync<Save>("save.json", cancellationToken: Token);

        //Assert
        missing.Should().BeNull();
        missingNumber.Should().Be(0);
        damagedText.Should().BeNull();
        damagedJson.Should().BeNull();
    }

    [Fact]
    public async Task A_storage_that_fails_does_not_look_like_a_missing_file()
    {
        //Arrange
        Exception[] failures = [new InvalidOperationException("no connection"), new IOException(), new JsonException(), new NotSupportedException()];
        Func<Task>[] reads =
        [
            async () => await _storage.ReadTextAsync("save.json", Token),
            async () => await _storage.ReadJsonAsync<Save>("save.json", cancellationToken: Token),
            async () => await _storage.ReadJsonAsync("save.json", StorageJson.Default.Save, Token),
        ];

        //Act + Assert
        foreach (var failure in failures)
        {
            _storage.Failure = failure;
            foreach (var read in reads)
                (await read.Should().ThrowAsync<Exception>()).Which.Should().BeSameAs(failure);
        }
    }

    [Fact]
    public async Task Cancelling_a_missing_implementation_and_a_wrong_name_are_not_hidden()
    {
        //Arrange
        Func<Task> wrongName = async () => await _storage.ReadTextAsync("../save.json", Token);
        Func<Task> cancelled = async () => await _storage.ReadTextAsync("save.json", new CancellationToken(canceled: true));
        Func<Task> missing = async () => await _storage.ReadTextAsync("save.json", Token);

        //Act + Assert
        await wrongName.Should().ThrowAsync<ArgumentException>();
        await cancelled.Should().ThrowAsync<OperationCanceledException>();
        _storage.Failure = new NotImplementedException();
        await missing.Should().ThrowAsync<NotImplementedException>();
    }

    [Fact]
    public async Task A_failed_write_is_not_hidden()
    {
        //Arrange
        _storage.Failure = new IOException("disk full");

        //Act
        Func<Task> act = async () => await _storage.WriteTextAsync("save.json", "x", Token);

        //Assert
        await act.Should().ThrowAsync<IOException>();
    }

    [Fact]
    public async Task The_state_of_the_engine_goes_through_any_storage()
    {
        //Arrange
        using var written = new MemoryStream();
        new EngineState().SaveToStream(written);

        //Act
        await _storage.WriteAsync("save.json", written.ToArray(), Token);
        using var read = new MemoryStream((await _storage.ReadAsync("save.json", Token))!);
        Action act = () => EngineState.LoadFromStream(read);

        //Assert
        act.Should().NotThrow();
    }

    [Theory]
    [InlineData("a\\b")]
    [InlineData("saves/")]
    [InlineData("con.txt")]
    public void A_storage_of_a_game_can_check_names(string name)
    {
        //Act
        Action act = () => GameFileName.Check(name);
        Action actFolder = () => GameFileName.CheckFolder(name);
        Action topFolder = () => GameFileName.CheckFolder("");

        //Assert
        act.Should().Throw<ArgumentException>().Which.ParamName.Should().Be("name");
        actFolder.Should().Throw<ArgumentException>();
        topFolder.Should().NotThrow();
    }

    // What a game might write for itself. It is never finished at once, as a database or a server is not.
    private sealed class MemoryStorage : IGameStorage
    {
        public Dictionary<string, byte[]> Files { get; } = [];

        public Exception? Failure { get; set; }

        public async ValueTask<bool> ExistsAsync(string name, CancellationToken cancellationToken = default)
        {
            await Begin(name, cancellationToken);
            return Files.ContainsKey(name);
        }

        public async ValueTask<byte[]?> ReadAsync(string name, CancellationToken cancellationToken = default)
        {
            await Begin(name, cancellationToken);
            return Files.GetValueOrDefault(name);
        }

        public async ValueTask WriteAsync(string name, ReadOnlyMemory<byte> content, CancellationToken cancellationToken = default)
        {
            await Begin(name, cancellationToken);
            Files[name] = content.ToArray();
        }

        public async ValueTask<bool> DeleteAsync(string name, CancellationToken cancellationToken = default)
        {
            await Begin(name, cancellationToken);
            return Files.Remove(name);
        }

        public async ValueTask<IReadOnlyList<string>> ListAsync(string folder = "", CancellationToken cancellationToken = default)
        {
            GameFileName.CheckFolder(folder);
            await Task.Yield();
            return [.. Files.Keys
                .Where(name => name[..Math.Max(name.LastIndexOf('/'), 0)] == folder)
                .Order(StringComparer.Ordinal)];
        }

        private async Task Begin(string name, CancellationToken cancellationToken)
        {
            GameFileName.Check(name);
            await Task.Yield();
            cancellationToken.ThrowIfCancellationRequested();
            if (Failure is not null)
                throw Failure;
        }
    }
}
