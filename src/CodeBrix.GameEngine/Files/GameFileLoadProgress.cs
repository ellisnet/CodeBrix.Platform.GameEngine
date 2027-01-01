namespace CodeBrix.GameEngine.Files;

/// <summary>Where a <see cref="GameFileLoader"/> stands.</summary>
/// <param name="Done">How many items are loaded.</param>
/// <param name="Failed">How many items failed.</param>
/// <param name="Total">How many items there are.</param>
/// <param name="Fraction">
/// The part that is finished, 0 to 1, for a bar: loaded and failed items count as finished. It goes by bytes when the size
/// of every item is known, else by items. 1 without any items.
/// </param>
/// <param name="BytesReceived">The bytes of all items that have come so far.</param>
/// <param name="BytesExpected">The bytes of all items; <see langword="null"/> while the size of one of them is not known.</param>
public readonly record struct GameFileLoadProgress(int Done, int Failed, int Total, double Fraction, long BytesReceived, long? BytesExpected)
{
    /// <summary>Gets whether every item is loaded or has failed.</summary>
    public bool IsComplete => Done + Failed == Total;
}
