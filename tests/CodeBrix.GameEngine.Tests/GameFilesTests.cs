using System;
using System.IO;
using CodeBrix.GameEngine.Files;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests;

/// <summary>
/// Covers <see cref="FolderGameFileSource"/> and <see cref="GameFiles"/>: a name that works on one system works on
/// every other, and one that does not work anywhere says why.
/// </summary>
public class GameFilesTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"ge_gamefiles_{Guid.NewGuid():N}");
    private readonly IGameFileSource _before = GameFiles.Source;
    private readonly FolderGameFileSource _source;

    /// <summary>Puts a few files into a temporary folder and lets the game read from it.</summary>
    public GameFilesTests()
    {
        Directory.CreateDirectory(Path.Combine(_folder, "Assets", "sounds"));
        File.WriteAllText(Path.Combine(_folder, "Assets", "text.txt"), "Inanna \u2605");
        File.WriteAllText(Path.Combine(_folder, "Assets", "sounds", "b.wav"), "b");
        File.WriteAllText(Path.Combine(_folder, "Assets", "sounds", "a.wav"), "a");
        _source = new FolderGameFileSource(_folder);
        GameFiles.Source = _source;
    }

    /// <summary>Gives the game its own files back and removes the folder.</summary>
    public void Dispose()
    {
        GameFiles.Source = _before;
        Directory.Delete(_folder, recursive: true);
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void The_helpers_read_text_bytes_and_streams()
    {
        //Act
        using var stream = GameFiles.OpenRead("Assets/sounds/a.wav");

        //Assert
        stream.ReadByte().Should().Be('a');
        GameFiles.ReadAllText("Assets/text.txt").Should().Be("Inanna \u2605");
        GameFiles.ReadAllBytes("Assets/sounds/b.wav").Should().Equal((byte)'b');
        GameFiles.Exists("Assets/sounds/b.wav").Should().BeTrue();
        GameFiles.Exists("Assets/sounds/c.wav").Should().BeFalse();
    }

    [Theory]
    [InlineData("assets/text.txt")]
    [InlineData("Assets/Text.txt")]
    [InlineData("Assets/text.TXT")]
    public void A_name_in_another_case_is_not_found_on_any_system(string name)
    {
        //Act
        Action act = () => _source.OpenRead(name);

        //Assert
        _source.Exists(name).Should().BeFalse();
        act.Should().Throw<FileNotFoundException>().Which.Message.Should().Contain("case");
    }

    [Fact]
    public void A_missing_file_is_named_in_the_error_together_with_the_folder()
    {
        //Act
        Action act = () => _source.OpenRead("Assets/none.png");

        //Assert
        var message = act.Should().Throw<FileNotFoundException>().Which.Message;
        message.Should().Contain("Assets/none.png");
        message.Should().Contain(_folder);
    }

    [Fact]
    public void A_file_that_appears_later_is_found_and_a_deleted_one_is_not()
    {
        //Arrange
        var path = Path.Combine(_folder, "Assets", "late.txt");
        var before = _source.Exists("Assets/late.txt");

        //Act
        File.WriteAllText(path, "x");
        var written = _source.Exists("Assets/late.txt");
        File.Delete(path);

        //Assert
        before.Should().BeFalse();
        written.Should().BeTrue();
        _source.Exists("Assets/late.txt").Should().BeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("/Assets/text.txt")]
    [InlineData("Assets/")]
    [InlineData("Assets//text.txt")]
    [InlineData("../text.txt")]
    [InlineData("Assets/../text.txt")]
    [InlineData("./text.txt")]
    [InlineData("Assets\\text.txt")]
    [InlineData("C:/text.txt")]
    [InlineData("Assets/what?.txt")]
    [InlineData("Assets/end.")]
    [InlineData("Assets/end ")]
    [InlineData("Assets/CON")]
    [InlineData("Assets/nul.txt")]
    [InlineData("Assets/a\0b")]
    public void A_name_that_some_system_cannot_have_is_refused(string name)
    {
        //Act
        Action open = () => _source.OpenRead(name);
        Action exists = () => _source.Exists(name);

        //Assert
        open.Should().Throw<ArgumentException>();
        exists.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData("Assets/two words.txt")]
    [InlineData("Assets/Übung (1).txt")]
    [InlineData(".hidden")]
    [InlineData("Assets/console.txt")]
    public void Ordinary_names_are_allowed(string name)
    {
        //Arrange
        File.WriteAllText(Path.Combine(_folder, name), "x");

        //Act
        var exists = _source.Exists(name);

        //Assert
        exists.Should().BeTrue();
        GameFiles.ReadAllText(name).Should().Be("x");
    }

    [Fact]
    public void ListFiles_gives_names_that_can_be_opened_in_order_and_without_folders()
    {
        //Act
        var names = GameFiles.ListFiles("Assets/sounds");

        //Assert
        names.Should().Equal("Assets/sounds/a.wav", "Assets/sounds/b.wav");
        GameFiles.ListFiles("Assets").Should().Equal("Assets/text.txt");
        GameFiles.ReadAllText(names[0]).Should().Be("a");
    }

    [Fact]
    public void A_source_that_cannot_list_says_so()
    {
        //Arrange
        IGameFileSource source = new PlainSource();

        //Act
        Action act = () => source.ListFiles("Assets");

        //Assert
        act.Should().Throw<NotSupportedException>();
    }

    private sealed class PlainSource : IGameFileSource
    {
        public Stream OpenRead(string name) => Stream.Null;

        public bool Exists(string name) => true;
    }
}
