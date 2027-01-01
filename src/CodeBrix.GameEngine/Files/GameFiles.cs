using System;
using System.Collections.Generic;
using System.IO;

namespace CodeBrix.GameEngine.Files;

/// <summary>
/// Opens the files a game brings with it, by name. The same code works on every system: on the desktop the files are in
/// the folder of the application, elsewhere they are inside the application package.
/// </summary>
/// <remarks>
/// A name starts from the folder of the application and has forward slashes: "Assets/sounds/step.ogg". Upper and lower
/// case count on every system. Use <see cref="GameStorage"/> for what the game writes itself.
/// </remarks>
public static class GameFiles
{
    private static IGameFileSource _source = new FolderGameFileSource(AppContext.BaseDirectory);

    /// <summary>Gets or sets where the files come from. The Host of the engine sets it; a test can set its own.</summary>
    public static IGameFileSource Source
    {
        get => _source;
        set => _source = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>Says whether there is a file with a name.</summary>
    /// <param name="name">The name, with forward slashes, such as "Assets/sounds/step.ogg".</param>
    /// <returns><see langword="true"/> if it is there.</returns>
    public static bool Exists(string name) => _source.Exists(name);

    /// <summary>Opens a file for reading. The stream can seek.</summary>
    /// <param name="name">The name, with forward slashes.</param>
    /// <returns>The stream; the caller disposes it.</returns>
    /// <exception cref="FileNotFoundException">There is no such file.</exception>
    public static Stream OpenRead(string name) => _source.OpenRead(name);

    /// <summary>Reads a whole file.</summary>
    /// <param name="name">The name, with forward slashes.</param>
    /// <returns>The bytes of the file.</returns>
    /// <exception cref="FileNotFoundException">There is no such file.</exception>
    public static byte[] ReadAllBytes(string name)
    {
        using var stream = OpenRead(name);
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    /// <summary>Reads a whole text file (UTF-8, or what its byte order mark says).</summary>
    /// <param name="name">The name, with forward slashes.</param>
    /// <returns>The text of the file.</returns>
    /// <exception cref="FileNotFoundException">There is no such file.</exception>
    public static string ReadAllText(string name)
    {
        using var reader = new StreamReader(OpenRead(name));
        return reader.ReadToEnd();
    }

    /// <summary>Lists the files of one folder, without those in the folders below it.</summary>
    /// <param name="folder">The folder, with forward slashes, such as "Assets/sounds"; an empty text for the top folder.</param>
    /// <returns>The names as <see cref="OpenRead"/> takes them, in alphabetical order; empty if there is no such folder.</returns>
    public static IReadOnlyList<string> ListFiles(string folder) => _source.ListFiles(folder);
}
