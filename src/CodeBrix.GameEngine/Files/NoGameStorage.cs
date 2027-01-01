using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.GameEngine.Files;

/// <summary>
/// The storage of an engine that was given none. It keeps nothing: every member throws a
/// <see cref="NotImplementedException"/> that says how to register a storage. So the engine never writes lasting files
/// that the developer of the game did not ask for.
/// </summary>
public sealed class NoGameStorage : IGameStorage
{
    private const string Message =
        "This game has no storage, so nothing can be kept or read. Register one when the game starts: " +
        "Engine.Instance.Storage = LocalFolderGameStorage.Open(\"My Game\") keeps files in a folder on this computer, " +
        "and any class of your own that implements IGameStorage can use a database, a web server or something else.";

    /// <summary>Always throws.</summary>
    /// <param name="name">Is not used.</param>
    /// <param name="cancellationToken">Is not used.</param>
    /// <returns>Nothing.</returns>
    /// <exception cref="NotImplementedException">Always.</exception>
    public ValueTask<bool> ExistsAsync(string name, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException(Message);

    /// <summary>Always throws.</summary>
    /// <param name="name">Is not used.</param>
    /// <param name="cancellationToken">Is not used.</param>
    /// <returns>Nothing.</returns>
    /// <exception cref="NotImplementedException">Always.</exception>
    public ValueTask<byte[]?> ReadAsync(string name, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException(Message);

    /// <summary>Always throws.</summary>
    /// <param name="name">Is not used.</param>
    /// <param name="content">Is not used.</param>
    /// <param name="cancellationToken">Is not used.</param>
    /// <returns>Nothing.</returns>
    /// <exception cref="NotImplementedException">Always.</exception>
    public ValueTask WriteAsync(string name, ReadOnlyMemory<byte> content, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException(Message);

    /// <summary>Always throws.</summary>
    /// <param name="name">Is not used.</param>
    /// <param name="cancellationToken">Is not used.</param>
    /// <returns>Nothing.</returns>
    /// <exception cref="NotImplementedException">Always.</exception>
    public ValueTask<bool> DeleteAsync(string name, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException(Message);

    /// <summary>Always throws.</summary>
    /// <param name="folder">Is not used.</param>
    /// <param name="cancellationToken">Is not used.</param>
    /// <returns>Nothing.</returns>
    /// <exception cref="NotImplementedException">Always.</exception>
    public ValueTask<IReadOnlyList<string>> ListAsync(string folder = "", CancellationToken cancellationToken = default) =>
        throw new NotImplementedException(Message);
}
