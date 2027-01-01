using System;
using System.Collections.Generic;

namespace Slider.Game; //CodeBrix (not from Gondwana)

/// <summary>
/// One puzzle from its first shuffle to its solution: it decides when a piece may slide, runs the shuffle
/// one slide at a time, keeps the time and notices when the puzzle is solved.
/// </summary>
/// <remarks>
/// <para>
/// The board changes when a slide starts, and the caller shows the slide and then calls
/// <see cref="EndSlide"/>. Until then no other piece moves, so the board and the screen never disagree by
/// more than the one piece that is on its way.
/// </para>
/// <para>
/// Only a puzzle that has been shuffled can be solved. Moving one piece away from the finished picture and
/// back again is not a win.
/// </para>
/// </remarks>
public sealed class SliderRound
{
    private readonly Func<double> _clock;
    private readonly Random _random;
    private TimeSpan _elapsedBefore;
    private double _startedAt;
    private IEnumerator<PuzzleMove> _shuffle;
    private bool _shuffleRequested;

    /// <summary>
    /// Initializes a new instance of the <see cref="SliderRound"/> class.
    /// </summary>
    /// <param name="board">The board to play on.</param>
    /// <param name="clock">Gives the present time in seconds. It should stand still while the game is paused.</param>
    /// <param name="random">The source of random numbers, or <see langword="null"/> for the shared one.</param>
    /// <param name="wasShuffled">Whether the board comes from a saved puzzle that had been shuffled.</param>
    /// <param name="elapsed">How long the player had already been solving the saved puzzle.</param>
    public SliderRound(
        SlidingPuzzle board,
        Func<double> clock,
        Random random = null,
        bool wasShuffled = false,
        TimeSpan elapsed = default)
    {
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(clock);

        Board = board;
        _clock = clock;
        _random = random;
        _elapsedBefore = elapsed;

        if (!wasShuffled)
            return;

        if (board.IsSolved)
            Phase = SliderPhase.Solved;
        else
            StartPlaying();
    }

    /// <summary>Gets the board. Move its pieces only through this class.</summary>
    public SlidingPuzzle Board { get; }

    /// <summary>Gets what is going on.</summary>
    public SliderPhase Phase { get; private set; } = SliderPhase.Ready;

    /// <summary>Gets whether a piece is on its way.</summary>
    public bool IsSliding { get; private set; }

    /// <summary>Gets how long the player has been solving the puzzle.</summary>
    public TimeSpan Elapsed => Phase == SliderPhase.Playing
        ? _elapsedBefore + TimeSpan.FromSeconds(Math.Max(0, _clock() - _startedAt))
        : _elapsedBefore;

    /// <summary>
    /// Gets a copy of everything there is to say about the puzzle now.
    /// </summary>
    /// <returns>The status.</returns>
    public SliderStatus GetStatus() => new(
        Phase, Board.Columns, Board.Rows, Board.CorrectPieces, Board.TotalPieces, Board.MoveCount, Elapsed);

    /// <summary>
    /// Starts to slide the piece on a cell into the open cell, if the player may do that now.
    /// </summary>
    /// <param name="column">The column of the piece, counted from zero.</param>
    /// <param name="row">The row of the piece, counted from zero.</param>
    /// <param name="move">The slide to show.</param>
    /// <returns><see langword="true"/> if a slide has started; otherwise, <see langword="false"/>.</returns>
    public bool TryMove(int column, int row, out PuzzleMove move)
    {
        move = default;

        if (IsSliding || Phase is SliderPhase.Shuffling or SliderPhase.Solved)
            return false;

        IsSliding = Board.TryMove(column, row, out move);
        return IsSliding;
    }

    /// <summary>
    /// Starts to slide a piece in a direction, if there is one that can go that way: with "left" it is the
    /// piece to the right of the open cell.
    /// </summary>
    /// <param name="columnStep">-1 for left, 1 for right, otherwise 0.</param>
    /// <param name="rowStep">-1 for up, 1 for down, otherwise 0.</param>
    /// <param name="move">The slide to show.</param>
    /// <returns><see langword="true"/> if a slide has started; otherwise, <see langword="false"/>.</returns>
    public bool TryMoveTowards(int columnStep, int rowStep, out PuzzleMove move) =>
        TryMove(Board.OpenColumn - columnStep, Board.OpenRow - rowStep, out move);

    /// <summary>
    /// Asks for a shuffle. It starts at once, or when the piece that is on its way has arrived. A shuffle
    /// that is already going on is left alone.
    /// </summary>
    /// <param name="move">The first slide of the shuffle to show.</param>
    /// <returns>
    /// <see langword="true"/> if a slide has started; <see langword="false"/> if there is none to show now.
    /// </returns>
    public bool TryShuffle(out PuzzleMove move)
    {
        move = default;

        if (Phase == SliderPhase.Shuffling)
            return false;

        if (IsSliding)
        {
            _shuffleRequested = true;
            return false;
        }

        _shuffleRequested = false;
        _elapsedBefore = TimeSpan.Zero;
        Phase = SliderPhase.Shuffling;
        _shuffle = Board.ShuffleSteps(ShuffleLength(Board), _random).GetEnumerator();
        return TryNextShuffleMove(out move);
    }

    /// <summary>
    /// Tells the round that the piece that was on its way has arrived.
    /// </summary>
    /// <param name="next">The next slide of a shuffle to show.</param>
    /// <returns>
    /// <see langword="true"/> if another slide has started; otherwise, <see langword="false"/>.
    /// </returns>
    public bool EndSlide(out PuzzleMove next)
    {
        next = default;
        IsSliding = false;

        if (Phase == SliderPhase.Shuffling)
            return TryNextShuffleMove(out next);

        if (Phase == SliderPhase.Playing && Board.IsSolved)
        {
            _elapsedBefore = Elapsed;
            _shuffleRequested = false; //The player sees the solution first.
            Phase = SliderPhase.Solved;
            return false;
        }

        return _shuffleRequested && TryShuffle(out next);
    }

    /// <summary>
    /// Gets how many slides it takes to mix a board well.
    /// </summary>
    /// <param name="board">The board.</param>
    /// <returns>The number of slides.</returns>
    public static int ShuffleLength(SlidingPuzzle board) => board.Columns * board.Rows * 3;

    private bool TryNextShuffleMove(out PuzzleMove move)
    {
        if (_shuffle.MoveNext())
        {
            move = _shuffle.Current;
            IsSliding = true;
            return true;
        }

        move = default;
        _shuffle.Dispose();
        _shuffle = null;
        StartPlaying();
        return false;
    }

    private void StartPlaying()
    {
        _startedAt = _clock();
        Phase = SliderPhase.Playing;
    }
}
