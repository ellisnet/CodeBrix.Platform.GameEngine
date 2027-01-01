using System;
using System.Collections.Generic;
using System.IO;
using CodeBrix.GameEngine.Assets;

namespace CodeBrix.GameEngine.Files;

/// <summary>
/// Opens the files that a tilesheet definition or a saved state refers to, by the function the game gave, and keeps the
/// bundles among them so that each is read only once.
/// </summary>
internal sealed class StreamOpener
{
    private readonly Func<string, Stream> _openFile;
    private readonly Dictionary<string, AssetsFile> _assetsFiles = new(StringComparer.Ordinal);

    /// <summary>Creates the opener.</summary>
    /// <param name="openFile">Opens a file by its name.</param>
    public StreamOpener(Func<string, Stream> openFile)
    {
        ArgumentNullException.ThrowIfNull(openFile);
        _openFile = openFile;
    }

    /// <summary>Opens a file.</summary>
    /// <param name="name">The name, with forward slashes.</param>
    /// <returns>The stream; the caller disposes it.</returns>
    /// <exception cref="FileNotFoundException">The function of the game gave no stream.</exception>
    public Stream Open(string name) =>
        _openFile(name) ?? throw new FileNotFoundException($"The game gave no stream for the file \"{name}\".", name);

    /// <summary>Reads a bundle, or gives the one that was read before.</summary>
    /// <param name="name">The name, with forward slashes.</param>
    /// <param name="password">The password of the bundle.</param>
    /// <param name="encrypt">Whether the bundle is encrypted when it is saved.</param>
    /// <returns>The bundle.</returns>
    public AssetsFile OpenAssetsFile(string name, string? password = null, bool encrypt = false)
    {
        if (!_assetsFiles.TryGetValue(name, out var assetsFile))
        {
            using var stream = Open(name);
            assetsFile = AssetsFile.LoadNamed(stream, name, password, encrypt);
            _assetsFiles.Add(name, assetsFile);
        }

        return assetsFile;
    }

    /// <summary>Puts the name of a file together with the folder of the file that refers to it.</summary>
    /// <param name="folder">The folder, with forward slashes; empty for the top folder.</param>
    /// <param name="path">The path as it is written in the file, with slashes of either kind.</param>
    /// <returns>The name, without "." and, as far as the folder allows, without "..".</returns>
    public static string NameIn(string? folder, string path)
    {
        path = path.Replace('\\', '/');
        if (string.IsNullOrEmpty(folder) && !path.Contains("./", StringComparison.Ordinal))
            return path;
        if (path.StartsWith('/') || (path.Length > 1 && path[1] == ':'))
            return path;

        var parts = new List<string>();
        foreach (string part in $"{folder}/{path}".Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (part == "..")
            {
                if (parts.Count > 0 && parts[^1] != "..")
                    parts.RemoveAt(parts.Count - 1);
                else
                    parts.Add(part);
            }
            else if (part != ".")
            {
                parts.Add(part);
            }
        }

        return string.Join('/', parts);
    }

    /// <summary>Gives the folder part of a name.</summary>
    /// <param name="name">The name, with forward slashes.</param>
    /// <returns>The folder; empty for the top folder.</returns>
    public static string FolderOf(string name)
    {
        int slash = name.LastIndexOf('/');
        return slash < 0 ? string.Empty : name[..slash];
    }

    /// <summary>Copies a stream into memory, for readers that must seek.</summary>
    /// <param name="stream">The stream, from where it stands. It stays open.</param>
    /// <returns>The copy, at its start.</returns>
    public static MemoryStream Copy(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanRead)
            throw new ArgumentException("The stream must be readable.", nameof(stream));

        var copy = new MemoryStream();
        stream.CopyTo(copy);
        copy.Position = 0;
        return copy;
    }
}
