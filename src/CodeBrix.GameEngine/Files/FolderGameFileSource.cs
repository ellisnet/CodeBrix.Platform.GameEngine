using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;

namespace CodeBrix.GameEngine.Files;

/// <summary>Takes the files of a game from a folder and the folders in it.</summary>
/// <remarks>
/// Upper and lower case count on every system. A name in the wrong case is not found on Windows and macOS either,
/// so the mistake shows where the game is written, and not only later on Linux or Android.
/// </remarks>
public sealed class FolderGameFileSource : IGameFileSource
{
    private readonly string _folder;
    private readonly ConcurrentDictionary<string, bool> _namesInRightCase = new(StringComparer.Ordinal);

    /// <summary>Creates the source.</summary>
    /// <param name="folder">The folder the names start from.</param>
    public FolderGameFileSource(string folder)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        _folder = Path.GetFullPath(folder);
    }

    /// <inheritdoc />
    public bool Exists(string name)
    {
        GameFileName.Check(name, nameof(name));
        return IsThere(name);
    }

    /// <inheritdoc />
    public Stream OpenRead(string name)
    {
        GameFileName.Check(name, nameof(name));
        if (IsThere(name))
            return File.OpenRead(GameFileName.PathIn(_folder, name));

        string message = $"The game has no file \"{name}\" in \"{_folder}\".";
        if (FindInAnyCase(name) is { } actual)
            message += $" There is \"{actual}\": upper and lower case must be the same.";
        throw new FileNotFoundException(message, name);
    }

    /// <inheritdoc />
    public IReadOnlyList<string> ListFiles(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        if (folder.Length > 0)
            GameFileName.Check(folder, nameof(folder));

        var names = new List<string>();
        string path = folder.Length == 0 ? _folder : GameFileName.PathIn(_folder, folder);
        if (!Directory.Exists(path) || (folder.Length > 0 && FindInAnyCase(folder) != folder.Normalize()))
            return names;

        foreach (string file in Directory.EnumerateFiles(path))
            names.Add(folder.Length == 0 ? Path.GetFileName(file) : $"{folder}/{Path.GetFileName(file)}");
        names.Sort(StringComparer.Ordinal);
        return names;
    }

    private bool IsThere(string name)
    {
        if (!File.Exists(GameFileName.PathIn(_folder, name)))
            return false;

        if (_namesInRightCase.ContainsKey(name))
            return true;
        if (FindInAnyCase(name) != name.Normalize())
            return false;

        _namesInRightCase[name] = true;
        return true;
    }

    // The name as the file system has it, the exact one first; null if there is none in any case.
    private string? FindInAnyCase(string name)
    {
        string path = _folder;
        var found = new List<string>();
        foreach (string part in name.Normalize().Split('/'))
        {
            if (!Directory.Exists(path))
                return null;

            string? match = null;
            foreach (string entry in Directory.EnumerateFileSystemEntries(path))
            {
                string entryName = Path.GetFileName(entry);
                if (entryName.Normalize() == part)
                {
                    match = entryName;
                    break;
                }

                if (entryName.Normalize().Equals(part, StringComparison.OrdinalIgnoreCase))
                    match ??= entryName;
            }

            if (match is null)
                return null;

            found.Add(match.Normalize());
            path = Path.Combine(path, match);
        }

        return string.Join('/', found);
    }
}
