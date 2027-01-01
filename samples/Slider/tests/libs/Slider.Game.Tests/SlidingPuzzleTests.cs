using System;
using System.IO;
using System.Linq;
using SilverAssertions;
using Xunit;

namespace Slider.Game.Tests; //was previously: Gondwana.Games.Slider.Tests;

/// <summary>
/// Tests for the rules of the board.
/// </summary>
public class SlidingPuzzleTests
{
    [Fact]
    public void A_new_board_is_solved_and_its_last_cell_is_open()
    {
        //Arrange + Act
        var board = new SlidingPuzzle(4, 3);

        //Assert
        board.TotalPieces.Should().Be(11);
        board.CorrectPieces.Should().Be(11);
        board.PieceAt(3, 2).Should().Be(SlidingPuzzle.OpenCell);
        board.IsSolved.Should().BeTrue();
        board.MoveCount.Should().Be(0);
    }

    [Theory]
    [InlineData(2, 3)]
    [InlineData(3, 2)]
    [InlineData(21, 3)]
    [InlineData(3, 21)]
    public void A_board_of_an_invalid_size_throws(int columns, int rows)
    {
        //Arrange + Act
        Action act = () => _ = new SlidingPuzzle(columns, rows);

        //Assert
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(0, 0)]  //far away
    [InlineData(1, 1)]  //diagonal
    [InlineData(2, 2)]  //the open cell itself
    [InlineData(3, 2)]  //beside the open cell, but off the board
    [InlineData(-1, 2)] //off the board
    public void TryMove_refuses_a_cell_that_is_not_beside_the_open_cell(int column, int row)
    {
        //Arrange
        var board = new SlidingPuzzle(3, 3);

        //Act
        bool moved = board.TryMove(column, row, out _);

        //Assert
        moved.Should().BeFalse();
        board.MoveCount.Should().Be(0);
        board.IsSolved.Should().BeTrue();
    }

    [Fact]
    public void TryMove_does_not_wrap_around_the_edge_of_the_board()
    {
        //Arrange - the open cell goes to the end of the middle row
        var board = new SlidingPuzzle(3, 3);
        board.TryMove(2, 1, out _).Should().BeTrue();

        //Act - the first cell of the next row has the next number, but does not lie beside it
        bool moved = board.TryMove(0, 2, out _);

        //Assert
        moved.Should().BeFalse();
    }

    [Fact]
    public void TryMove_slides_the_piece_and_can_take_it_back()
    {
        //Arrange
        var board = new SlidingPuzzle(3, 3);

        //Act
        bool moved = board.TryMove(2, 1, out var move);

        //Assert
        moved.Should().BeTrue();
        move.Should().Be(new PuzzleMove(5, 5, 8));
        board.PieceAt(2, 1).Should().Be(SlidingPuzzle.OpenCell);
        board.PieceAt(2, 2).Should().Be(5);
        board.OpenColumn.Should().Be(2);
        board.OpenRow.Should().Be(1);
        board.IsSolved.Should().BeFalse();
        board.CorrectPieces.Should().Be(7);

        board.TryMove(2, 2, out _).Should().BeTrue();
        board.IsSolved.Should().BeTrue();
        board.MoveCount.Should().Be(2);
    }

    [Fact]
    public void ShuffleSteps_makes_one_legal_slide_after_another_and_never_takes_one_back()
    {
        //Arrange
        var board = new SlidingPuzzle(4, 3);
        int open = board.Cells.Count - 1;
        int lastPiece = SlidingPuzzle.OpenCell;
        int steps = 0;

        //Act + Assert
        foreach (var move in board.ShuffleSteps(36, new Random(1234)))
        {
            move.DestinationIndex.Should().Be(open);
            move.PieceId.Should().NotBe(lastPiece);
            board.Cells[move.DestinationIndex].Should().Be(move.PieceId);
            board.Cells[move.FromIndex].Should().Be(SlidingPuzzle.OpenCell);

            int distance = Math.Abs(move.FromIndex % 4 - move.DestinationIndex % 4)
                + Math.Abs(move.FromIndex / 4 - move.DestinationIndex / 4);
            distance.Should().Be(1);

            open = move.FromIndex;
            lastPiece = move.PieceId;
            steps++;
        }

        steps.Should().BeInRange(36, 37);
    }

    [Fact]
    public void ShuffleSteps_keeps_every_piece_and_starts_the_move_count_again()
    {
        //Arrange
        var board = new SlidingPuzzle(5, 4);
        board.TryMove(4, 2, out _).Should().BeTrue();

        //Act
        _ = board.ShuffleSteps(71, new Random(1234)).Count();

        //Assert
        board.MoveCount.Should().Be(0);
        board.IsSolved.Should().BeFalse();
        board.Cells.OrderBy(piece => piece).Should().Equal(Enumerable.Range(-1, 20));
    }

    [Fact]
    public void ShuffleSteps_never_ends_on_the_solved_picture()
    {
        //Arrange - short shuffles often come back to the start
        for (int seed = 0; seed < 500; seed++)
        {
            var board = new SlidingPuzzle(3, 3);

            //Act
            _ = board.ShuffleSteps(12, new Random(seed)).Count();

            //Assert
            board.IsSolved.Should().BeFalse();
        }
    }

    [Fact]
    public void ShuffleSteps_makes_only_the_slides_that_are_asked_for()
    {
        //Arrange
        var board = new SlidingPuzzle(3, 3);

        //Act
        _ = board.ShuffleSteps(50, new Random(15)).Take(1).Count();

        //Assert
        board.CorrectPieces.Should().Be(7);
    }

    [Fact]
    public void HomeOf_stays_the_same_when_the_board_is_shuffled()
    {
        //Arrange
        var board = new SlidingPuzzle(4, 3);

        //Act
        _ = board.ShuffleSteps(40, new Random(13)).Count();

        //Assert
        board.HomeOf(2).Should().Be((2, 0));
        board.HomeOf(9).Should().Be((1, 2));
    }

    [Fact]
    public void Restore_accepts_every_shuffled_board()
    {
        for (int seed = 0; seed < 100; seed++)
        {
            //Arrange
            var board = new SlidingPuzzle(4, 3);
            _ = board.ShuffleSteps(30 + seed % 2, new Random(seed)).Count();

            //Act
            var restored = SlidingPuzzle.Restore(4, 3, board.Cells, 12);

            //Assert
            restored.Cells.Should().Equal(board.Cells);
            restored.MoveCount.Should().Be(12);
            restored.OpenColumn.Should().Be(board.OpenColumn);
            restored.OpenRow.Should().Be(board.OpenRow);
        }
    }

    [Theory]
    [InlineData("0,1,2,3,4,5,6,6,-1", 0)]     //a piece twice
    [InlineData("0,1,2,3,4,5,6,-1,-1", 0)]    //two open cells
    [InlineData("0,1,2,3,4,5,6,-1", 0)]       //a cell too few
    [InlineData("0,1,2,3,4,5,6,8,-1", 0)]     //a piece the board does not have
    [InlineData("0,1,2,3,4,5,7,6,-1", 0)]     //two pieces changed places: no slide can do that
    [InlineData("0,1,2,3,4,5,6,7,-1", -1)]    //a negative move count
    public void Restore_refuses_a_board_that_cannot_exist(string cells, int moveCount)
    {
        //Arrange
        int[] values = cells.Split(',').Select(int.Parse).ToArray();

        //Act
        Action act = () => SlidingPuzzle.Restore(3, 3, values, moveCount);

        //Assert
        act.Should().Throw<InvalidDataException>();
    }

    [Fact]
    public void Restore_refuses_missing_cells()
    {
        //Arrange + Act
        Action act = () => SlidingPuzzle.Restore(3, 3, null, 0);

        //Assert
        act.Should().Throw<InvalidDataException>();
    }
}
