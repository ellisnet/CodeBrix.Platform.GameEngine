using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Slider.Game; //was previously: Gondwana.Games.Slider;

/// <summary>
/// The board of a sliding picture puzzle and its rules. It knows nothing about pictures, sprites or the
/// engine, so the rules can be tested without any of them.
/// </summary>
/// <remarks>
/// Pieces are numbered by their home cells, row by row from the upper left corner. The last cell has no
/// piece: it is open at the start, and a piece beside the open cell can slide into it.
/// </remarks>
public sealed class SlidingPuzzle
{
    /// <summary>The value of the open cell in <see cref="Cells"/>.</summary>
    public const int OpenCell = -1;

    /// <summary>The smallest number of columns, and of rows.</summary>
    public const int MinimumSize = 3;

    /// <summary>The largest number of columns, and of rows.</summary>
    public const int MaximumSize = 20;

    private readonly int[] _cells;
    private int _open;

    /// <summary>
    /// Initializes a new instance of the <see cref="SlidingPuzzle"/> class with every piece at home.
    /// </summary>
    /// <param name="columns">The number of columns.</param>
    /// <param name="rows">The number of rows.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="columns"/> or <paramref name="rows"/> is less than <see cref="MinimumSize"/> or more
    /// than <see cref="MaximumSize"/>.
    /// </exception>
    public SlidingPuzzle(int columns, int rows)
    {
        if (!IsValidSize(columns))
            throw new ArgumentOutOfRangeException(nameof(columns));

        if (!IsValidSize(rows))
            throw new ArgumentOutOfRangeException(nameof(rows));

        Columns = columns;
        Rows = rows;
        _cells = Enumerable.Range(0, columns * rows).ToArray();
        _open = _cells.Length - 1;
        _cells[_open] = OpenCell;
    }

    /// <summary>Gets the number of columns.</summary>
    public int Columns { get; }

    /// <summary>Gets the number of rows.</summary>
    public int Rows { get; }

    /// <summary>Gets the number of slides the player has made since the last shuffle.</summary>
    public int MoveCount { get; private set; }

    /// <summary>Gets the column of the open cell.</summary>
    public int OpenColumn => _open % Columns;

    /// <summary>Gets the row of the open cell.</summary>
    public int OpenRow => _open / Columns;

    /// <summary>Gets the number of pieces on the board.</summary>
    public int TotalPieces => _cells.Length - 1;

    /// <summary>Gets the number of pieces that are on their home cells.</summary>
    public int CorrectPieces => Enumerable.Range(0, TotalPieces).Count(index => _cells[index] == index);

    /// <summary>Gets whether every piece is on its home cell.</summary>
    public bool IsSolved => CorrectPieces == TotalPieces;

    /// <summary>
    /// Gets the piece on each cell, row by row, with <see cref="OpenCell"/> for the open cell.
    /// </summary>
    public IReadOnlyList<int> Cells => Array.AsReadOnly(_cells);

    /// <summary>
    /// Gets whether a board can have this many columns, or this many rows.
    /// </summary>
    /// <param name="size">The number of columns or rows.</param>
    /// <returns><see langword="true"/> if the size is allowed; otherwise, <see langword="false"/>.</returns>
    public static bool IsValidSize(int size) => size is >= MinimumSize and <= MaximumSize;

    /// <summary>
    /// Rebuilds a board from the values of a saved puzzle, checking them first.
    /// </summary>
    /// <param name="columns">The number of columns.</param>
    /// <param name="rows">The number of rows.</param>
    /// <param name="cells">The piece on each cell, as <see cref="Cells"/> gives them.</param>
    /// <param name="moveCount">The number of slides the player had made.</param>
    /// <returns>The rebuilt board.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The size is not allowed.</exception>
    /// <exception cref="InvalidDataException">
    /// The cells do not hold every piece exactly once, the arrangement cannot be reached by sliding, or the
    /// number of slides is negative.
    /// </exception>
    public static SlidingPuzzle Restore(int columns, int rows, IReadOnlyList<int> cells, int moveCount)
    {
        var board = new SlidingPuzzle(columns, rows);

        if (cells is null
            || moveCount < 0
            || !cells.OrderBy(piece => piece).SequenceEqual(Enumerable.Range(OpenCell, columns * rows)))
        {
            throw new InvalidDataException("The saved puzzle has invalid pieces or an invalid move count.");
        }

        for (int index = 0; index < cells.Count; index++)
            board._cells[index] = cells[index];

        board._open = Array.IndexOf(board._cells, OpenCell);

        if (!board.CanBeSolved())
            throw new InvalidDataException("The saved puzzle has pieces that sliding cannot bring home.");

        board.MoveCount = moveCount;
        return board;
    }

    /// <summary>
    /// Gets the piece on a cell.
    /// </summary>
    /// <param name="column">The column, counted from zero.</param>
    /// <param name="row">The row, counted from zero.</param>
    /// <returns>
    /// The piece, or <see cref="OpenCell"/> when the cell is open or is not on the board.
    /// </returns>
    public int PieceAt(int column, int row) => IsOnBoard(column, row) ? _cells[row * Columns + column] : OpenCell;

    /// <summary>
    /// Gets the home cell of a piece. It does not change when the pieces are shuffled.
    /// </summary>
    /// <param name="piece">The piece.</param>
    /// <returns>The column and row of the piece's home cell, counted from zero.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The board has no such piece.</exception>
    public (int Column, int Row) HomeOf(int piece)
    {
        if (piece < 0 || piece >= TotalPieces)
            throw new ArgumentOutOfRangeException(nameof(piece));

        return (piece % Columns, piece / Columns);
    }

    /// <summary>
    /// Slides the piece on a cell into the open cell, if the two are side by side.
    /// </summary>
    /// <param name="column">The column of the piece, counted from zero.</param>
    /// <param name="row">The row of the piece, counted from zero.</param>
    /// <param name="move">The slide that was made.</param>
    /// <returns><see langword="true"/> if the piece slid; otherwise, <see langword="false"/>.</returns>
    public bool TryMove(int column, int row, out PuzzleMove move)
    {
        move = default;

        if (!IsOnBoard(column, row))
            return false;

        int from = row * Columns + column;

        if (!NeighborsOf(_open).Contains(from))
            return false;

        move = SwapWithOpenCell(from);
        MoveCount++;
        return true;
    }

    /// <summary>
    /// Shuffles the board with legal slides, so that it can always be solved, and hands out each slide as it
    /// is made. A caller that animates the shuffle asks for the next slide when the last one has ended.
    /// </summary>
    /// <remarks>
    /// A slide never takes back the one before it. Slides of a shuffle do not count as moves of the player:
    /// the move count starts again at zero. When the slides end on the solved picture, one more is made.
    /// </remarks>
    /// <param name="moves">The number of slides.</param>
    /// <param name="random">The source of random numbers, or <see langword="null"/> for the shared one.</param>
    /// <returns>The slides, each one made when it is asked for.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="moves"/> is negative.</exception>
    public IEnumerable<PuzzleMove> ShuffleSteps(int moves, Random random = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(moves);
        return Steps(moves, random ?? Random.Shared);
    }

    private IEnumerable<PuzzleMove> Steps(int moves, Random random)
    {
        MoveCount = 0;
        int previousOpen = -1;

        for (int made = 0; made < moves; made++)
        {
            //The open cell always has at least two neighbours, so one is left when the last one is excluded.
            int[] candidates = NeighborsOf(_open).Where(index => index != previousOpen).ToArray();
            int from = candidates[random.Next(candidates.Length)];

            previousOpen = _open;
            yield return SwapWithOpenCell(from);
        }

        //A shuffle that happens to end on the solved picture is no puzzle.
        if (moves > 0 && IsSolved)
            yield return SwapWithOpenCell(NeighborsOf(_open).First(index => index != previousOpen));
    }

    private PuzzleMove SwapWithOpenCell(int from)
    {
        int destination = _open;
        int piece = _cells[from];
        _cells[destination] = piece;
        _cells[from] = OpenCell;
        _open = from;
        return new PuzzleMove(piece, from, destination);
    }

    private bool IsOnBoard(int column, int row) => column >= 0 && column < Columns && row >= 0 && row < Rows;

    private IEnumerable<int> NeighborsOf(int index)
    {
        int column = index % Columns;
        int row = index / Columns;

        if (column > 0)
            yield return index - 1;

        if (column + 1 < Columns)
            yield return index + 1;

        if (row > 0)
            yield return index - Columns;

        if (row + 1 < Rows)
            yield return index + Columns;
    }

    /// <summary>
    /// Every slide is one swap, and moves the open cell by one step. So the pieces can only come home when the
    /// number of swaps they need is even exactly when the number of steps to the last cell is even.
    /// </summary>
    private bool CanBeSolved()
    {
        int[] cells = _cells.Select(piece => piece == OpenCell ? TotalPieces : piece).ToArray();
        int swaps = 0;

        for (int index = 0; index < cells.Length; index++)
        {
            while (cells[index] != index)
            {
                int other = cells[index];
                (cells[index], cells[other]) = (cells[other], cells[index]);
                swaps++;
            }
        }

        int steps = Columns - 1 - OpenColumn + (Rows - 1 - OpenRow);
        return swaps % 2 == steps % 2;
    }
}
