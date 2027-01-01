using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.GameEngine.Files;

/// <summary>
/// The place where a game keeps what it writes itself: settings, saved games, lists of best results. The game decides
/// what that place is and registers it as <see cref="Engine.Storage"/>: a folder (<see cref="LocalFolderGameStorage"/>),
/// or a class of its own for a database, a web server or anything else. Without one nothing is kept, and every use throws
/// (<see cref="NoGameStorage"/>).
/// </summary>
/// <remarks>
/// <para>
/// A name has forward slashes, such as "saves/first.json". The same rules hold on every system: no part of it is empty,
/// "." or "..", ends with a dot or a space, has a character or is a name that not every system allows. Upper and lower
/// case count. An implementation calls <see cref="GameFileName.Check"/>, and <see cref="GameFileName.CheckFolder"/> for
/// the folder of a list, and so refuses the same names as every other one.
/// </para>
/// <para>
/// <see cref="GameStorageExtensions"/> adds text and JSON to every storage. Wait for one write before the next one of the
/// same file starts, because a storage may finish them in another order. Members may be called on any thread.
/// </para>
/// <para>
/// An implementation throws when the storage fails, for example without a connection. It never answers then that there is no
/// such file, because a game would start with its defaults and save them over the real file. For the same reason a game
/// does not save over a file whose reading has thrown, unless the player wants that.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// Engine.Instance.Storage = LocalFolderGameStorage.Open("My Game");   // once, when the game starts
///
/// IGameStorage storage = Engine.Instance.Storage;
/// Settings settings = await storage.ReadJsonAsync&lt;Settings&gt;("settings.json") ?? new Settings();
/// await storage.WriteJsonAsync("settings.json", settings);
/// </code>
/// </example>
public interface IGameStorage
{
    /// <summary>Says whether there is a file with a name.</summary>
    /// <param name="name">The name, with forward slashes.</param>
    /// <param name="cancellationToken">Cancels the question.</param>
    /// <returns><see langword="true"/> if it is there.</returns>
    /// <exception cref="ArgumentException">The name breaks a rule.</exception>
    ValueTask<bool> ExistsAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>Reads a whole file.</summary>
    /// <param name="name">The name, with forward slashes.</param>
    /// <param name="cancellationToken">Cancels reading.</param>
    /// <returns>The bytes of the file, or <see langword="null"/> if there is no such file.</returns>
    /// <exception cref="ArgumentException">The name breaks a rule.</exception>
    ValueTask<byte[]?> ReadAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>Writes a file, or replaces it: all of it, or nothing if it fails. Then the old file is still there.</summary>
    /// <param name="name">The name, with forward slashes. Folders in it need not exist.</param>
    /// <param name="content">The whole content. It must not change before the write has ended.</param>
    /// <param name="cancellationToken">Cancels writing.</param>
    /// <returns>A task that ends when the file is written.</returns>
    /// <exception cref="ArgumentException">The name breaks a rule.</exception>
    ValueTask WriteAsync(string name, ReadOnlyMemory<byte> content, CancellationToken cancellationToken = default);

    /// <summary>Deletes a file.</summary>
    /// <param name="name">The name, with forward slashes.</param>
    /// <param name="cancellationToken">Cancels deleting.</param>
    /// <returns><see langword="true"/> if it was there.</returns>
    /// <exception cref="ArgumentException">The name breaks a rule.</exception>
    ValueTask<bool> DeleteAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>Lists the files of one folder, without those in the folders below it.</summary>
    /// <param name="folder">The folder, such as "saves"; an empty text for the top folder.</param>
    /// <param name="cancellationToken">Cancels listing.</param>
    /// <returns>
    /// The names as the other members take them, so with the folder, in the order of <see cref="StringComparer.Ordinal"/>;
    /// empty if there is no such folder.
    /// </returns>
    /// <exception cref="ArgumentException">The name of the folder breaks a rule.</exception>
    ValueTask<IReadOnlyList<string>> ListAsync(string folder = "", CancellationToken cancellationToken = default);
}
