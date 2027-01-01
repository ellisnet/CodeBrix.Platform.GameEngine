using System;
using System.Collections.Generic;
using System.IO;

namespace CodeBrix.GameEngine.Files;

/// <summary>Where the files come from that a game brings with it. Each system has its own.</summary>
public interface IGameFileSource
{
    /// <summary>Says whether there is a file with a name.</summary>
    /// <param name="name">The name, with forward slashes, such as "Assets/sounds/step.ogg".</param>
    /// <returns><see langword="true"/> if <see cref="OpenRead"/> would open it.</returns>
    bool Exists(string name);

    /// <summary>Opens a file for reading. The stream can seek.</summary>
    /// <param name="name">The name, with forward slashes.</param>
    /// <returns>The stream; the caller disposes it.</returns>
    /// <exception cref="FileNotFoundException">There is no such file.</exception>
    Stream OpenRead(string name);

    /// <summary>Lists the files of one folder, without those in the folders below it.</summary>
    /// <param name="folder">The folder, with forward slashes, such as "Assets/sounds"; an empty text for the top folder.</param>
    /// <returns>
    /// The names as <see cref="OpenRead"/> takes them, in alphabetical order; empty if there is no such folder.
    /// </returns>
    /// <exception cref="NotSupportedException">This source cannot list its files.</exception>
    IReadOnlyList<string> ListFiles(string folder) =>
        throw new NotSupportedException($"{GetType().Name} cannot list the files of a folder.");
}
