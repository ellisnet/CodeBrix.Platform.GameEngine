using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using CodeBrix.GameEngine.Serialization;
using Microsoft.Extensions.Logging;

namespace CodeBrix.GameEngine.Files;

/// <summary>
/// The files a game writes itself: settings, saved games, lists of best results. Each game has a folder of its own in
/// the place the system has for it, and the same code works on every system.
/// </summary>
/// <remarks>
/// <para>
/// The place is XDG_DATA_HOME or ~/.local/share on Linux, the local application data of the user on Windows, and
/// ~/Library/Application Support on macOS. Elsewhere the Host of the engine sets <see cref="SystemFolder"/>.
/// </para>
/// <para>
/// A file is either written completely or not changed at all, also when the power fails while it is written. The Try
/// methods answer <see langword="false"/> for a file that is missing, damaged or cannot be read, and write a line to the log
/// unless it is only missing: a game then goes on with its defaults. Writing throws when it fails.
/// </para>
/// <para>
/// Names have forward slashes, such as "saves/first.json", follow the same rules on every system, and cannot lead out of
/// the folder. Always use the same upper and lower case for the same file.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// var storage = GameStorage.Open("My Game");
/// if (!storage.TryReadJson("settings.json", out Settings? settings))
///     settings = new Settings();
/// storage.WriteJson("settings.json", settings);
/// </code>
/// </example>
public sealed class GameStorage
{
    private static readonly JsonSerializerOptions ReadableJson = new() { WriteIndented = true };
    private static string? _systemFolder;

    private GameStorage(string folder) => Folder = Path.GetFullPath(folder);

    /// <summary>
    /// Gets or sets the folder that holds the folders of all games. The Host of the engine sets it on a system where a
    /// game has a place of its own, such as Android; <see langword="null"/> goes back to the place the desktop has for it.
    /// </summary>
    [AllowNull]
    public static string SystemFolder
    {
        get => _systemFolder ?? DesktopFolder();
        set => _systemFolder = value is null ? null : Path.GetFullPath(value);
    }

    /// <summary>Gets the full path of the folder the files are in. It is created by the first file that is written.</summary>
    public string Folder { get; }

    /// <summary>Opens the files of a game.</summary>
    /// <param name="gameName">The name of the game. It is the name of the folder, so it must stay the same.</param>
    /// <param name="folder">
    /// A folder to use in place of the one of the system and the game, for example a temporary one in a test.
    /// </param>
    /// <returns>The storage. Nothing is written yet.</returns>
    public static GameStorage Open(string gameName, string? folder = null)
    {
        GameFileName.CheckSinglePart(gameName, nameof(gameName));
        return new GameStorage(string.IsNullOrEmpty(folder) ? Path.Combine(SystemFolder, gameName) : folder);
    }

    /// <summary>
    /// Opens the files of a game that keeps them next to the application, in one folder with its program. Use it for a
    /// game that is copied and not installed: an installed one usually may not write there. Where the Host has set
    /// <see cref="SystemFolder"/> there is no such folder, and this is the same as <see cref="Open"/>.
    /// </summary>
    /// <param name="gameName">The name of the game.</param>
    /// <returns>The storage. Nothing is written yet.</returns>
    public static GameStorage OpenBesideApplication(string gameName) =>
        Open(gameName, _systemFolder is null ? AppContext.BaseDirectory : null);

    /// <summary>Says whether there is a file with a name.</summary>
    /// <param name="name">The name, with forward slashes.</param>
    /// <returns><see langword="true"/> if it is there.</returns>
    public bool Exists(string name) => File.Exists(GetFullPath(name));

    /// <summary>Gives the full path of a file, for code that can only use a path.</summary>
    /// <param name="name">The name, with forward slashes. The file need not exist.</param>
    /// <returns>The path, always inside <see cref="Folder"/>.</returns>
    public string GetFullPath(string name)
    {
        GameFileName.Check(name, nameof(name));
        return GameFileName.PathIn(Folder, name);
    }

    /// <summary>Opens a file for reading. The stream can seek.</summary>
    /// <param name="name">The name, with forward slashes.</param>
    /// <returns>The stream; the caller disposes it.</returns>
    /// <exception cref="FileNotFoundException">There is no such file.</exception>
    public Stream OpenRead(string name)
    {
        string path = GetFullPath(name);
        if (!File.Exists(path))
            throw new FileNotFoundException($"There is no saved file \"{name}\" in \"{Folder}\".", name);
        return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
    }

    /// <summary>Reads a whole text file.</summary>
    /// <param name="name">The name, with forward slashes.</param>
    /// <param name="text">The text, if it could be read.</param>
    /// <returns><see langword="false"/> if the file is missing or cannot be read.</returns>
    public bool TryReadText(string name, [NotNullWhen(true)] out string? text) =>
        TryRead(name, stream =>
        {
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }, out text);

    /// <summary>Reads an object from a JSON file.</summary>
    /// <typeparam name="T">The type of the object.</typeparam>
    /// <param name="name">The name, with forward slashes.</param>
    /// <param name="value">The object, if it could be read.</param>
    /// <param name="options">How to read it; <see langword="null"/> for the usual way.</param>
    /// <returns><see langword="false"/> if the file is missing, damaged or cannot be read.</returns>
    public bool TryReadJson<T>(string name, [NotNullWhen(true)] out T? value, JsonSerializerOptions? options = null) =>
        TryRead(name, stream => JsonSerializer.Deserialize<T>(stream, options), out value);

    /// <summary>Reads an object from a JSON file with what the JSON source generator made for its type.</summary>
    /// <typeparam name="T">The type of the object.</typeparam>
    /// <param name="name">The name, with forward slashes.</param>
    /// <param name="typeInfo">The description of the type.</param>
    /// <param name="value">The object, if it could be read.</param>
    /// <returns><see langword="false"/> if the file is missing, damaged or cannot be read.</returns>
    public bool TryReadJson<T>(string name, JsonTypeInfo<T> typeInfo, [NotNullWhen(true)] out T? value)
    {
        ArgumentNullException.ThrowIfNull(typeInfo);
        return TryRead(name, stream => JsonSerializer.Deserialize(stream, typeInfo), out value);
    }

    /// <summary>Writes a file: all of it, or nothing if it fails.</summary>
    /// <param name="name">The name, with forward slashes. Folders in it are created.</param>
    /// <param name="write">Writes the content to the stream and leaves the stream open.</param>
    public void Write(string name, Action<Stream> write)
    {
        ArgumentNullException.ThrowIfNull(write);
        string path = GetFullPath(name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        AtomicFile.Write(path, write);
    }

    /// <summary>Writes a text file (UTF-8): all of it, or nothing if it fails.</summary>
    /// <param name="name">The name, with forward slashes.</param>
    /// <param name="text">The whole text.</param>
    public void WriteText(string name, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        Write(name, stream => stream.Write(System.Text.Encoding.UTF8.GetBytes(text)));
    }

    /// <summary>Writes an object to a JSON file: all of it, or nothing if it fails.</summary>
    /// <typeparam name="T">The type of the object.</typeparam>
    /// <param name="name">The name, with forward slashes.</param>
    /// <param name="value">The object.</param>
    /// <param name="options">How to write it; <see langword="null"/> for JSON with line breaks that people can read.</param>
    public void WriteJson<T>(string name, T value, JsonSerializerOptions? options = null) =>
        Write(name, stream => JsonSerializer.Serialize(stream, value, options ?? ReadableJson));

    /// <summary>Writes an object to a JSON file with what the JSON source generator made for its type.</summary>
    /// <typeparam name="T">The type of the object.</typeparam>
    /// <param name="name">The name, with forward slashes.</param>
    /// <param name="value">The object.</param>
    /// <param name="typeInfo">The description of the type.</param>
    public void WriteJson<T>(string name, T value, JsonTypeInfo<T> typeInfo)
    {
        ArgumentNullException.ThrowIfNull(typeInfo);
        Write(name, stream => JsonSerializer.Serialize(stream, value, typeInfo));
    }

    /// <summary>Deletes a file.</summary>
    /// <param name="name">The name, with forward slashes.</param>
    /// <returns><see langword="true"/> if it was there.</returns>
    public bool Delete(string name)
    {
        string path = GetFullPath(name);
        if (!File.Exists(path))
            return false;
        File.Delete(path);
        return true;
    }

    /// <summary>Lists the files of one folder, without those in the folders below it.</summary>
    /// <param name="folder">The folder, such as "saves"; an empty text for the top folder.</param>
    /// <returns>The names as the other methods take them, in alphabetical order; empty if there is no such folder.</returns>
    public IReadOnlyList<string> ListFiles(string folder = "")
    {
        ArgumentNullException.ThrowIfNull(folder);
        string path = folder.Length == 0 ? Folder : GetFullPath(folder);
        var names = new List<string>();
        if (!Directory.Exists(path))
            return names;

        foreach (string file in Directory.EnumerateFiles(path))
        {
            string fileName = Path.GetFileName(file);
            if (!AtomicFile.IsTemporary(fileName))
                names.Add(folder.Length == 0 ? fileName : $"{folder}/{fileName}");
        }
        names.Sort(StringComparer.Ordinal);
        return names;
    }

    private bool TryRead<T>(string name, Func<Stream, T?> read, [NotNullWhen(true)] out T? value)
    {
        value = default;
        if (!Exists(name))
            return false;

        try
        {
            using var stream = OpenRead(name);
            value = read(stream);
            return value is not null;
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            Engine.Logger.LogWarning(problem, "The saved file {Name} in {Folder} cannot be read.", name, Folder);
            return false;
        }
    }

    private static string DesktopFolder()
    {
        string folder = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);
        return folder.Length > 0
            ? folder
            : throw new InvalidOperationException("The system names no folder for the data of applications. Give GameStorage.Open a folder.");
    }
}
