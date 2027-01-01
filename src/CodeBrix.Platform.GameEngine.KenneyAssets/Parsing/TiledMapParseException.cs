using System;
using CodeBrix.GameEngine.Assets.Tiled;

namespace CodeBrix.GameEngine.KenneyAssets.Parsing;

/// <summary>
/// Thrown when a Tiled document cannot be parsed, or uses a feature this library does not support. It is
/// the <see cref="TiledMapException"/> of the engine for a document of a Kenney bundle, so a game that
/// reads maps of its own as well can catch that one for both.
/// </summary>
/// <remarks>
/// The message always says what the document did and what is supported instead, because "the map did
/// not load" is not something a game developer can act on. A caller that would rather branch than
/// catch can use the <c>TryParse</c> methods of <see cref="TiledMapParser"/>, which hand back the same
/// message as a string.
/// </remarks>
public sealed class TiledMapParseException : TiledMapException
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TiledMapParseException"/> class.
    /// </summary>
    /// <param name="message">The message that describes what could not be parsed.</param>
    public TiledMapParseException(string message)
        : base(message) { }

    /// <summary>
    /// Initializes a new instance of the <see cref="TiledMapParseException"/> class with the document
    /// that failed.
    /// </summary>
    /// <param name="message">The message that describes what could not be parsed.</param>
    /// <param name="documentPath">The archive path of the document, or <see langword="null"/> when it is unknown.</param>
    public TiledMapParseException(string message, string? documentPath)
        : base(message, documentPath) { }

    /// <summary>
    /// Initializes a new instance of the <see cref="TiledMapParseException"/> class with the document
    /// that failed and the underlying failure.
    /// </summary>
    /// <param name="message">The message that describes what could not be parsed.</param>
    /// <param name="documentPath">The archive path of the document, or <see langword="null"/> when it is unknown.</param>
    /// <param name="innerException">The exception that caused this one, such as an XML syntax error.</param>
    public TiledMapParseException(string message, string? documentPath, Exception innerException)
        : base(message, documentPath, innerException) { }
}
