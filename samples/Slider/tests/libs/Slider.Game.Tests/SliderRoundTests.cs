using System;
using System.Collections.Generic;
using System.Linq;
using SilverAssertions;
using Xunit;

namespace Slider.Game.Tests; //CodeBrix (not from Gondwana)

/// <summary>
/// Tests for <see cref="SliderRound"/>: when a piece may slide, how a shuffle runs, the time and the win.
/// </summary>
public class SliderRoundTests
{
    private double _now = 100;

    [Fact]
    public void A_new_round_waits_for_a_shuffle_and_keeps_no_time()
    {
        //Arrange
        var round = NewRound();

        //Act
        _now += 5;

        //Assert
        round.Phase.Should().Be(SliderPhase.Ready);
        round.Elapsed.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public void Moving_a_piece_away_and_back_without_a_shuffle_is_not_a_win()
    {
        //Arrange
        var round = NewRound();

        //Act
        round.TryMove(2, 1, out _).Should().BeTrue();
        round.EndSlide(out _);
        round.TryMove(2, 2, out _).Should().BeTrue();
        round.EndSlide(out _);

        //Assert
        round.Board.IsSolved.Should().BeTrue();
        round.Phase.Should().Be(SliderPhase.Ready);
    }

    [Fact]
    public void TryMove_refuses_a_second_piece_while_one_is_on_its_way()
    {
        //Arrange
        var round = NewRound();
        round.TryMove(2, 1, out _).Should().BeTrue();

        //Act
        bool moved = round.TryMove(2, 0, out _);

        //Assert
        moved.Should().BeFalse();
        round.EndSlide(out _);
        round.TryMove(2, 0, out _).Should().BeTrue();
    }

    [Theory]
    [InlineData(1, 0, 7)]  //right: the piece to the left of the open cell
    [InlineData(0, 1, 5)]  //down: the piece above the open cell
    public void TryMoveTowards_slides_the_piece_that_can_go_that_way(int columnStep, int rowStep, int piece)
    {
        //Arrange
        var round = NewRound();

        //Act
        bool moved = round.TryMoveTowards(columnStep, rowStep, out var move);

        //Assert
        moved.Should().BeTrue();
        move.PieceId.Should().Be(piece);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    public void TryMoveTowards_does_nothing_when_no_piece_can_go_that_way(int columnStep, int rowStep)
    {
        //Arrange - nothing lies to the right of the open cell, or below it
        var round = NewRound();

        //Act
        bool moved = round.TryMoveTowards(columnStep, rowStep, out _);

        //Assert
        moved.Should().BeFalse();
        round.IsSliding.Should().BeFalse();
    }

    [Fact]
    public void TryShuffle_goes_slide_by_slide_and_then_starts_the_clock()
    {
        //Arrange
        var round = NewRound();

        //Act
        round.TryShuffle(out _).Should().BeTrue();
        round.Phase.Should().Be(SliderPhase.Shuffling);
        _now += 3; //The time of the shuffle is not the player's.
        int slides = FinishShuffle(round);
        _now += 7;

        //Assert
        slides.Should().BeInRange(27, 28);
        round.Phase.Should().Be(SliderPhase.Playing);
        round.IsSliding.Should().BeFalse();
        round.Elapsed.Should().Be(TimeSpan.FromSeconds(7));
        round.Board.MoveCount.Should().Be(0);
        round.Board.IsSolved.Should().BeFalse();
    }

    [Fact]
    public void The_player_cannot_move_or_shuffle_during_a_shuffle()
    {
        //Arrange
        var round = NewRound();
        round.TryShuffle(out _).Should().BeTrue();

        //Act
        bool shuffled = round.TryShuffle(out _);
        bool moved = AllCells(round.Board).Any(cell => round.TryMove(cell.Column, cell.Row, out _));

        //Assert
        shuffled.Should().BeFalse();
        moved.Should().BeFalse();
    }

    [Fact]
    public void A_shuffle_that_is_asked_for_during_a_slide_starts_when_the_slide_has_ended()
    {
        //Arrange
        var round = NewRound();
        round.TryMove(2, 1, out _).Should().BeTrue();

        //Act
        bool startedAtOnce = round.TryShuffle(out _);
        var phaseDuringSlide = round.Phase;
        bool startedAfterwards = round.EndSlide(out _);

        //Assert
        startedAtOnce.Should().BeFalse();
        phaseDuringSlide.Should().Be(SliderPhase.Ready);
        startedAfterwards.Should().BeTrue();
        round.Phase.Should().Be(SliderPhase.Shuffling);
        FinishShuffle(round).Should().BeInRange(27, 28);
        round.Phase.Should().Be(SliderPhase.Playing);
    }

    [Fact]
    public void The_round_is_solved_when_the_last_slide_has_ended_and_the_time_stops()
    {
        //Arrange
        var round = NewRound();
        var shuffle = Shuffle(round);
        _now += 12;

        //Act - take the whole shuffle back
        TakeBack(round, shuffle, leave: 1);
        round.Phase.Should().Be(SliderPhase.Playing);
        MoveCell(round, shuffle[0].DestinationIndex).Should().BeTrue();
        var phaseDuringLastSlide = round.Phase;
        round.EndSlide(out _).Should().BeFalse();
        _now += 60;

        //Assert
        phaseDuringLastSlide.Should().Be(SliderPhase.Playing);
        round.Phase.Should().Be(SliderPhase.Solved);
        round.Elapsed.Should().Be(TimeSpan.FromSeconds(12));
        round.Board.MoveCount.Should().Be(shuffle.Count);
    }

    [Fact]
    public void A_solved_round_refuses_moves_until_it_is_shuffled_again()
    {
        //Arrange
        var round = NewRound();
        TakeBack(round, Shuffle(round), leave: 0);
        round.Phase.Should().Be(SliderPhase.Solved);

        //Act
        bool moved = round.TryMove(2, 1, out _);
        bool shuffled = round.TryShuffle(out _);

        //Assert
        moved.Should().BeFalse();
        shuffled.Should().BeTrue();
        round.Elapsed.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public void A_shuffle_that_is_asked_for_during_the_last_slide_does_not_swallow_the_win()
    {
        //Arrange
        var round = NewRound();
        var shuffle = Shuffle(round);
        TakeBack(round, shuffle, leave: 1);
        MoveCell(round, shuffle[0].DestinationIndex).Should().BeTrue();

        //Act
        round.TryShuffle(out _).Should().BeFalse();
        bool shuffleStarted = round.EndSlide(out _);

        //Assert
        shuffleStarted.Should().BeFalse();
        round.Phase.Should().Be(SliderPhase.Solved);
    }

    [Fact]
    public void A_loaded_round_goes_on_with_the_saved_time()
    {
        //Arrange
        var board = new SlidingPuzzle(3, 3);
        _ = board.ShuffleSteps(20, new Random(3)).Count();

        //Act
        var round = new SliderRound(board, () => _now, wasShuffled: true, elapsed: TimeSpan.FromSeconds(90));
        _now += 5;

        //Assert
        round.Phase.Should().Be(SliderPhase.Playing);
        round.Elapsed.Should().Be(TimeSpan.FromSeconds(95));
    }

    [Fact]
    public void A_loaded_round_that_was_solved_stays_solved()
    {
        //Arrange + Act
        var round = new SliderRound(
            new SlidingPuzzle(3, 3), () => _now, wasShuffled: true, elapsed: TimeSpan.FromSeconds(90));
        _now += 5;

        //Assert
        round.Phase.Should().Be(SliderPhase.Solved);
        round.Elapsed.Should().Be(TimeSpan.FromSeconds(90));
    }

    private SliderRound NewRound() => new(new SlidingPuzzle(3, 3), () => _now, new Random(42));

    private static int FinishShuffle(SliderRound round)
    {
        int slides = 1;

        while (round.EndSlide(out _))
            slides++;

        return slides;
    }

    private static List<PuzzleMove> Shuffle(SliderRound round)
    {
        var moves = new List<PuzzleMove>();
        round.TryShuffle(out var move).Should().BeTrue();

        do
        {
            moves.Add(move);
        }
        while (round.EndSlide(out move));

        return moves;
    }

    //Every slide of the shuffle is taken back by sliding the piece from where the shuffle put it.
    private static void TakeBack(SliderRound round, List<PuzzleMove> shuffle, int leave)
    {
        for (int index = shuffle.Count - 1; index >= leave; index--)
        {
            MoveCell(round, shuffle[index].DestinationIndex).Should().BeTrue();
            round.EndSlide(out _);
        }
    }

    private static bool MoveCell(SliderRound round, int index) =>
        round.TryMove(index % round.Board.Columns, index / round.Board.Columns, out _);

    private static IEnumerable<(int Column, int Row)> AllCells(SlidingPuzzle board) =>
        Enumerable.Range(0, board.Columns * board.Rows)
            .Select(index => (index % board.Columns, index / board.Columns));
}
