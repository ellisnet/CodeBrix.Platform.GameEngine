using System;
using System.Collections.Generic;
using System.IO;

namespace CodeBrix.GameEngine.Files;

/// <summary>The files that were loaded into memory, and behind them the files the game brings with it.</summary>
/// <param name="front">The loaded files, those that are asked first at the start.</param>
/// <param name="behind">The source of the files of the game.</param>
internal sealed class LayeredGameFileSource(LoadedGameFiles[] front, IGameFileSource behind) : IGameFileSource
{
    internal LoadedGameFiles[] Front { get; } = front;

    internal IGameFileSource Behind { get; } = behind;

    public bool Exists(string name)
    {
        GameFileName.Check(name, nameof(name));
        return Array.Exists(Front, files => files.Contains(name)) || Behind.Exists(name);
    }

    public Stream OpenRead(string name)
    {
        GameFileName.Check(name, nameof(name));
        foreach (LoadedGameFiles files in Front)
        {
            if (files.TryOpen(name, out Stream? stream))
                return stream;
        }

        return Behind.OpenRead(name);
    }

    public IReadOnlyList<string> ListFiles(string folder)
    {
        var names = new SortedSet<string>(Behind.ListFiles(folder), StringComparer.Ordinal);
        foreach (LoadedGameFiles files in Front)
            files.AddNamesIn(folder, names);

        return [.. names];
    }
}
