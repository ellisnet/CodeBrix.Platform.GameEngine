using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace CodeBrix.GameEngine.Files;

/// <summary>Text and JSON for every <see cref="IGameStorage"/>.</summary>
/// <remarks>
/// <para>
/// Reading gives <see langword="null"/> (the default value of a value type) for a file that is missing, and for one whose
/// content is damaged, which also writes a line to the log: a game then goes on with its defaults.
/// </para>
/// <para>
/// When the storage itself fails, for example without a connection, its exception is thrown, and so is the
/// <see cref="NotImplementedException"/> of a game without a storage. The file may be there and be good. So if reading
/// throws, a game can go on with its defaults, but must not save them over the file. Writing throws whenever it fails.
/// </para>
/// </remarks>
public static class GameStorageExtensions
{
    internal static readonly JsonSerializerOptions ReadableJson = new() { WriteIndented = true };

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>Reads a whole text file.</summary>
    /// <param name="storage">The storage.</param>
    /// <param name="name">The name, with forward slashes.</param>
    /// <param name="cancellationToken">Cancels reading.</param>
    /// <returns>The text, or <see langword="null"/> if the file is missing or is not text in UTF-8.</returns>
    public static ValueTask<string?> ReadTextAsync(this IGameStorage storage, string name, CancellationToken cancellationToken = default) =>
        ReadAsync(storage, name, stream =>
        {
            using var reader = new StreamReader(stream, StrictUtf8);
            return reader.ReadToEnd();
        }, cancellationToken);

    /// <summary>Writes a text file (UTF-8): all of it, or nothing if it fails.</summary>
    /// <param name="storage">The storage.</param>
    /// <param name="name">The name, with forward slashes.</param>
    /// <param name="text">The whole text.</param>
    /// <param name="cancellationToken">Cancels writing.</param>
    /// <returns>A task that ends when the file is written.</returns>
    public static ValueTask WriteTextAsync(this IGameStorage storage, string name, string text, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(text);
        return storage.WriteAsync(name, Encoding.UTF8.GetBytes(text), cancellationToken);
    }

    /// <summary>Reads an object from a JSON file.</summary>
    /// <typeparam name="T">The type of the object.</typeparam>
    /// <param name="storage">The storage.</param>
    /// <param name="name">The name, with forward slashes.</param>
    /// <param name="options">How to read it; <see langword="null"/> for the usual way.</param>
    /// <param name="cancellationToken">Cancels reading.</param>
    /// <returns>The object, or <see langword="null"/> if the file is missing or damaged.</returns>
    public static ValueTask<T?> ReadJsonAsync<T>(
        this IGameStorage storage, string name, JsonSerializerOptions? options = null, CancellationToken cancellationToken = default) =>
        ReadAsync(storage, name, stream => JsonSerializer.Deserialize<T>(stream, options), cancellationToken);

    /// <summary>Reads an object from a JSON file with what the JSON source generator made for its type.</summary>
    /// <typeparam name="T">The type of the object.</typeparam>
    /// <param name="storage">The storage.</param>
    /// <param name="name">The name, with forward slashes.</param>
    /// <param name="typeInfo">The description of the type.</param>
    /// <param name="cancellationToken">Cancels reading.</param>
    /// <returns>The object, or <see langword="null"/> if the file is missing or damaged.</returns>
    public static ValueTask<T?> ReadJsonAsync<T>(
        this IGameStorage storage, string name, JsonTypeInfo<T> typeInfo, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(typeInfo);
        return ReadAsync(storage, name, stream => JsonSerializer.Deserialize(stream, typeInfo), cancellationToken);
    }

    /// <summary>Writes an object to a JSON file: all of it, or nothing if it fails.</summary>
    /// <typeparam name="T">The type of the object.</typeparam>
    /// <param name="storage">The storage.</param>
    /// <param name="name">The name, with forward slashes.</param>
    /// <param name="value">The object. It is read before the method returns, so the game can go on changing it.</param>
    /// <param name="options">How to write it; <see langword="null"/> for JSON with line breaks that people can read.</param>
    /// <param name="cancellationToken">Cancels writing.</param>
    /// <returns>A task that ends when the file is written.</returns>
    public static ValueTask WriteJsonAsync<T>(
        this IGameStorage storage, string name, T value, JsonSerializerOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(storage);
        return storage.WriteAsync(name, JsonSerializer.SerializeToUtf8Bytes(value, options ?? ReadableJson), cancellationToken);
    }

    /// <summary>Writes an object to a JSON file with what the JSON source generator made for its type.</summary>
    /// <typeparam name="T">The type of the object.</typeparam>
    /// <param name="storage">The storage.</param>
    /// <param name="name">The name, with forward slashes.</param>
    /// <param name="value">The object. It is read before the method returns, so the game can go on changing it.</param>
    /// <param name="typeInfo">The description of the type.</param>
    /// <param name="cancellationToken">Cancels writing.</param>
    /// <returns>A task that ends when the file is written.</returns>
    public static ValueTask WriteJsonAsync<T>(
        this IGameStorage storage, string name, T value, JsonTypeInfo<T> typeInfo, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(typeInfo);
        return storage.WriteAsync(name, JsonSerializer.SerializeToUtf8Bytes(value, typeInfo), cancellationToken);
    }

    private static async ValueTask<T?> ReadAsync<T>(
        IGameStorage storage, string name, Func<Stream, T?> read, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(storage);

        // Not inside the try: a storage that fails must not look like a missing file, or the game saves over a good one.
        byte[]? content = await storage.ReadAsync(name, cancellationToken).ConfigureAwait(false);
        if (content is null)
            return default;

        try
        {
            // A stream and not the bytes, because the readers of a stream also accept a byte order mark.
            using var stream = new MemoryStream(content, writable: false);
            return read(stream);
        }
        catch (Exception problem) when (problem is DecoderFallbackException or JsonException or NotSupportedException)
        {
            Engine.Logger.LogWarning(problem, "The saved file {Name} is damaged.", name);
            return default;
        }
    }
}
