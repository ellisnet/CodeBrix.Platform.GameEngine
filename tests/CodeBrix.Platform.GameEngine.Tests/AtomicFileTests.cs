using System;
using System.IO;
using CodeBrix.Platform.GameEngine.Serialization;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Platform.GameEngine.Tests;

/// <summary>
/// Covers <see cref="AtomicFile"/>, the writer behind every save file of the engine: the new content
/// takes the place of the old only when it is complete, and a failed write leaves the old file and
/// nothing else behind.
/// </summary>
public class AtomicFileTests : IDisposable
{
    private readonly string _workDirectory;

    /// <summary>Creates the temporary directory the fixture writes its files into.</summary>
    public AtomicFileTests()
    {
        _workDirectory = Path.Combine(Path.GetTempPath(), $"ge_atomicfile_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_workDirectory);
    }

    /// <summary>Removes the temporary directory.</summary>
    public void Dispose()
    {
        Directory.Delete(_workDirectory, recursive: true);
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void WriteAllText_creates_a_file_and_replaces_it_the_next_time()
    {
        //Arrange
        var path = Path.Combine(_workDirectory, "save.json");

        //Act
        AtomicFile.WriteAllText(path, "a first and longer content");
        AtomicFile.WriteAllText(path, "Inanna \u2605");

        //Assert
        File.ReadAllText(path).Should().Be("Inanna \u2605");
        File.ReadAllBytes(path)[0].Should().Be((byte)'I');
        Directory.GetFiles(_workDirectory).Should().ContainSingle();
    }

    [Fact]
    public void Write_keeps_the_old_file_and_leaves_no_other_behind_when_writing_fails()
    {
        //Arrange
        var path = Path.Combine(_workDirectory, "save.json");
        File.WriteAllText(path, "old");

        //Act
        Action act = () => AtomicFile.Write(path, stream =>
        {
            stream.WriteByte(1);
            throw new IOException("disk full");
        });

        //Assert
        act.Should().Throw<IOException>().WithMessage("disk full");
        File.ReadAllText(path).Should().Be("old");
        Directory.GetFiles(_workDirectory).Should().ContainSingle();
    }

    [Fact]
    public void Write_leaves_nothing_behind_when_a_new_file_fails()
    {
        //Arrange
        var path = Path.Combine(_workDirectory, "save.json");

        //Act
        Action act = () => AtomicFile.Write(path, _ => throw new InvalidOperationException());

        //Assert
        act.Should().Throw<InvalidOperationException>();
        Directory.GetFiles(_workDirectory).Should().BeEmpty();
    }

    [Fact]
    public void Write_replaces_the_file_a_symbolic_link_points_to_and_keeps_the_link_and_the_mode()
    {
        //Arrange
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("Making a symbolic link needs a special right on Windows, and it has no Unix file mode.");
            return;
        }

        var target = Path.Combine(_workDirectory, "target.json");
        var link = Path.Combine(_workDirectory, "link.json");
        File.WriteAllText(target, "old");
        File.CreateSymbolicLink(link, target);
        const UnixFileMode mode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        File.SetUnixFileMode(target, mode);

        //Act
        AtomicFile.WriteAllText(link, "new");

        //Assert
        File.ReadAllText(target).Should().Be("new");
        new FileInfo(link).LinkTarget.Should().Be(target);
        File.GetUnixFileMode(target).Should().Be(mode);
    }
}
