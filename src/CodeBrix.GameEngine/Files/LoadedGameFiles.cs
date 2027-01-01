using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;

namespace CodeBrix.GameEngine.Files;

/// <summary>The files a <see cref="GameFileLoader"/> holds in memory.</summary>
internal sealed class LoadedGameFiles
{
    private readonly ConcurrentDictionary<string, byte[]> _files = new(StringComparer.Ordinal);

    internal void Put(string name, byte[] bytes) => _files[name.Normalize()] = bytes;

    internal bool Contains(string name) => _files.ContainsKey(name.Normalize());

    internal bool TryOpen(string name, [NotNullWhen(true)] out Stream? stream)
    {
        stream = _files.TryGetValue(name.Normalize(), out byte[]? bytes) ? new MemoryStream(bytes, writable: false) : null;
        return stream is not null;
    }

    internal byte[]? Take(string name) => _files.TryRemove(name.Normalize(), out byte[]? bytes) ? bytes : null;

    internal void Clear() => _files.Clear();

    /// <summary>Adds the names of the files directly in a folder.</summary>
    internal void AddNamesIn(string folder, ISet<string> names)
    {
        string start = folder.Length == 0 ? string.Empty : folder.Normalize() + "/";
        foreach (string name in _files.Keys)
        {
            if (name.StartsWith(start, StringComparison.Ordinal) && name.IndexOf('/', start.Length) < 0)
                names.Add(name);
        }
    }
}
