using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace CodeBrix.GameEngine.Files;

/// <summary>
/// Opens the files a game brings with it, by name. The same code works on every system: on the desktop the files are in
/// the folder of the application, elsewhere they are inside the application package.
/// </summary>
/// <remarks>
/// A name starts from the folder of the application and has forward slashes: "Assets/sounds/step.ogg". Upper and lower
/// case count on every system. What the game writes itself goes to its
/// <see cref="IGameStorage"/>.
/// </remarks>
public static class GameFiles
{
    private static readonly Lock _gate = new();
    private static volatile IGameFileSource _source = new FolderGameFileSource(AppContext.BaseDirectory);

    /// <summary>
    /// Gets or sets where the files come from. The Host of the engine sets it; a test can set its own. While a
    /// <see cref="GameFileLoader"/> holds files, what is read here has them in front; setting keeps them there.
    /// </summary>
    public static IGameFileSource Source
    {
        get => _source;
        set
        {
            ArgumentNullException.ThrowIfNull(value);

            // One that was read here while files were loaded and is given back has those of that time in front.
            if (value is LayeredGameFileSource layered)
                value = layered.Behind;
            lock (_gate)
                Use(Loaded, value);
        }
    }

    // Callers hold _gate.
    private static LoadedGameFiles[] Loaded => _source is LayeredGameFileSource layered ? layered.Front : [];

    private static IGameFileSource Behind => _source is LayeredGameFileSource layered ? layered.Behind : _source;

    private static void Use(LoadedGameFiles[] front, IGameFileSource behind) =>
        _source = front.Length == 0 ? behind : new LayeredGameFileSource(front, behind);

    /// <summary>Lets loaded files be found, before all others. Does nothing if they are found already.</summary>
    internal static void PutInFront(LoadedGameFiles files)
    {
        lock (_gate)
        {
            if (Array.IndexOf(Loaded, files) < 0)
                Use([files, .. Loaded], Behind);
        }
    }

    /// <summary>Takes back <see cref="PutInFront"/>.</summary>
    internal static void TakeAway(LoadedGameFiles files)
    {
        lock (_gate)
            Use(Array.FindAll(Loaded, other => other != files), Behind);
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
