using System;

namespace CodeBrix.GameEngine.Assets.Tiled; //CodeBrix (not from Gondwana)
/// <summary>
/// Thrown when a Tiled map or tile set cannot be read: the document is damaged, it is larger than the
/// engine reads, or it uses a way of writing that the engine does not know. The message says what was
/// found and what is supported instead.
/// </summary>
public class TiledMapException : FormatException
{
    /// <summary>Initializes a new instance of the <see cref="TiledMapException"/> class.</summary>
    /// <param name="message">What could not be read.</param>
    public TiledMapException(string message)
        : base(message) { }

    /// <summary>Initializes a new instance of the <see cref="TiledMapException"/> class with the document.</summary>
    /// <param name="message">What could not be read.</param>
    /// <param name="documentPath">The name of the document, or <see langword="null"/> when it is unknown.</param>
    /// <param name="innerException">The exception that caused this one, or <see langword="null"/>.</param>
    public TiledMapException(string message, string? documentPath, Exception? innerException = null)
        : base(message, innerException)
    {
        DocumentPath = documentPath;
    }

    /// <summary>Gets the name of the document that could not be read, or <see langword="null"/> when it is unknown.</summary>
    public string? DocumentPath { get; }
}
