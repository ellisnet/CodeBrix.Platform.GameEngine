using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Slider.Game; //was previously: Gondwana.Games.Slider;

/// <summary>
/// A saved puzzle: the board, the time and the picture. The picture is part of it, so a saved puzzle can be
/// loaded when the picture file has been moved or deleted.
/// </summary>
public sealed class SliderSave
{
    private const int CurrentVersion = 1;

    /// <summary>The largest saved puzzle that is read, in bytes. A picture takes a third more as text.</summary>
    private const long MaximumFileBytes = PuzzlePicture.MaximumFileBytes / 3 * 4 + 1024 * 1024;

    private static readonly JsonSerializerOptions _jsonOptions = new() { WriteIndented = true };

    /// <summary>Gets or sets the version of the format.</summary>
    public int Version { get; set; } = CurrentVersion;

    /// <summary>Gets or sets the number of columns.</summary>
    public int Columns { get; set; }

    /// <summary>Gets or sets the number of rows.</summary>
    public int Rows { get; set; }

    /// <summary>Gets or sets the piece on each cell, as <see cref="SlidingPuzzle.Cells"/> gives them.</summary>
    public int[] Cells { get; set; } = [];

    /// <summary>Gets or sets the number of slides the player has made.</summary>
    public int MoveCount { get; set; }

    /// <summary>Gets or sets how long the player has been solving the puzzle.</summary>
    public TimeSpan Elapsed { get; set; }

    /// <summary>Gets or sets whether the puzzle has been shuffled.</summary>
    public bool WasShuffled { get; set; }

    /// <summary>
    /// Gets or sets the content of the picture file, or <see langword="null"/> for the sample picture.
    /// </summary>
    public byte[] Picture { get; set; }

    /// <summary>
    /// Copies the state of a round. Call this on the thread that plays the round.
    /// </summary>
    /// <param name="round">The round.</param>
    /// <param name="picture">The content of the picture file, or <see langword="null"/> for the sample picture.</param>
    /// <returns>The saved puzzle.</returns>
    /// <exception cref="InvalidOperationException">The puzzle is being shuffled.</exception>
    public static SliderSave FromRound(SliderRound round, byte[] picture)
    {
        ArgumentNullException.ThrowIfNull(round);

        if (round.Phase == SliderPhase.Shuffling)
            throw new InvalidOperationException("A puzzle cannot be saved while it is being shuffled.");

        return new SliderSave
        {
            Columns = round.Board.Columns,
            Rows = round.Board.Rows,
            Cells = round.Board.Cells.ToArray(),
            MoveCount = round.Board.MoveCount,
            Elapsed = round.Elapsed,
            WasShuffled = round.Phase != SliderPhase.Ready,
            Picture = picture
        };
    }

    /// <summary>
    /// Rebuilds the board, checking every value first.
    /// </summary>
    /// <returns>The board.</returns>
    /// <exception cref="InvalidDataException">A value is not one that this sample writes.</exception>
    public SlidingPuzzle RestoreBoard()
    {
        if (Version != CurrentVersion)
            throw new InvalidDataException("The puzzle was saved by another version of this sample.");

        if (!SlidingPuzzle.IsValidSize(Columns) || !SlidingPuzzle.IsValidSize(Rows))
            throw new InvalidDataException("The saved puzzle has an invalid number of columns or rows.");

        if (Elapsed < TimeSpan.Zero)
            throw new InvalidDataException("The saved puzzle has an invalid time.");

        return SlidingPuzzle.Restore(Columns, Rows, Cells, MoveCount);
    }

    /// <summary>
    /// Writes the puzzle as JSON text.
    /// </summary>
    /// <returns>The text.</returns>
    public string ToJson() => JsonSerializer.Serialize(this, _jsonOptions);

    /// <summary>
    /// Reads a puzzle from JSON text and checks it.
    /// </summary>
    /// <param name="json">The text.</param>
    /// <returns>The puzzle.</returns>
    /// <exception cref="InvalidDataException">The text is not a puzzle that this sample has saved.</exception>
    public static SliderSave FromJson(string json)
    {
        try
        {
            var save = JsonSerializer.Deserialize<SliderSave>(json)
                ?? throw new InvalidDataException("The file holds no saved puzzle.");

            save.RestoreBoard();
            return save;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("The file is not a saved puzzle.", ex);
        }
    }

    /// <summary>
    /// Writes the puzzle to a file. A file that is already there stays whole until the new one is complete.
    /// </summary>
    /// <param name="path">The full path of the file.</param>
    public void WriteTo(string path) => SafeFile.WriteAllText(path, ToJson());

    /// <summary>
    /// Reads a puzzle from a file and checks it.
    /// </summary>
    /// <param name="path">The full path of the file.</param>
    /// <returns>The puzzle.</returns>
    /// <exception cref="InvalidDataException">The file is not a puzzle that this sample has saved.</exception>
    public static SliderSave ReadFrom(string path)
    {
        if (new FileInfo(path).Length > MaximumFileBytes)
            throw new InvalidDataException("The file is too large to be a saved puzzle.");

        return FromJson(File.ReadAllText(path));
    }
}
