using System;
using System.IO;
using System.Linq;
using SilverAssertions;
using Xunit;

namespace Slider.Game.Tests; //was previously: Gondwana.Games.Slider.Tests;

/// <summary>
/// Tests for saved puzzles.
/// </summary>
public class SliderSaveTests
{
    [Fact]
    public void A_saved_puzzle_comes_back_with_its_board_time_and_picture()
    {
        //Arrange
        var board = new SlidingPuzzle(4, 3);
        _ = board.ShuffleSteps(30, new Random(7)).Count();
        var round = new SliderRound(board, () => 0, wasShuffled: true, elapsed: TimeSpan.FromSeconds(90));

        //Act
        var loaded = SliderSave.FromJson(SliderSave.FromRound(round, [1, 2, 3, 4]).ToJson());

        //Assert
        loaded.RestoreBoard().Cells.Should().Equal(board.Cells);
        loaded.Elapsed.Should().Be(TimeSpan.FromSeconds(90));
        loaded.WasShuffled.Should().BeTrue();
        loaded.Picture.Should().Equal(new byte[] { 1, 2, 3, 4 });
    }

    [Fact]
    public void A_puzzle_with_the_sample_picture_is_saved_without_a_picture()
    {
        //Arrange
        var round = new SliderRound(new SlidingPuzzle(3, 3), () => 0);

        //Act
        var loaded = SliderSave.FromJson(SliderSave.FromRound(round, picture: null).ToJson());

        //Assert
        loaded.Picture.Should().BeNull();
        loaded.WasShuffled.Should().BeFalse();
    }

    [Fact]
    public void FromRound_refuses_a_puzzle_that_is_being_shuffled()
    {
        //Arrange
        var round = new SliderRound(new SlidingPuzzle(3, 3), () => 0);
        round.TryShuffle(out _).Should().BeTrue();

        //Act
        Action act = () => SliderSave.FromRound(round, picture: null);

        //Assert
        act.Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("not a puzzle")]
    [InlineData("{}")]
    [InlineData("{\"Version\":2,\"Columns\":3,\"Rows\":3,\"Cells\":[0,1,2,3,4,5,6,7,-1]}")]
    [InlineData("{\"Version\":1,\"Columns\":2,\"Rows\":3,\"Cells\":[0,1,2,3,4,-1]}")]
    [InlineData("{\"Version\":1,\"Columns\":3,\"Rows\":21,\"Cells\":[]}")]
    [InlineData("{\"Version\":1,\"Columns\":3,\"Rows\":3,\"Cells\":null}")]
    [InlineData("{\"Version\":1,\"Columns\":3,\"Rows\":3,\"Cells\":[0,1,2,3,4,5,6,6,-1]}")]
    [InlineData("{\"Version\":1,\"Columns\":3,\"Rows\":3,\"Cells\":[0,1,2,3,4,5,6,7,-1],\"Elapsed\":\"-00:00:01\"}")]
    [InlineData("{\"Version\":1,\"Columns\":3,\"Rows\":3,\"Cells\":[0,1,2,3,4,5,6,7,-1],\"Picture\":\"***\"}")]
    public void FromJson_refuses_what_is_not_a_saved_puzzle(string json)
    {
        //Arrange + Act
        Action act = () => SliderSave.FromJson(json);

        //Assert
        act.Should().Throw<InvalidDataException>();
    }

    [Fact]
    public void WriteTo_replaces_the_file_and_leaves_nothing_else_behind()
    {
        //Arrange
        string folder = Directory.CreateTempSubdirectory("slider-tests-").FullName;

        try
        {
            string path = Path.Combine(folder, "My puzzle.slider");
            File.WriteAllText(path, "older content");
            var save = SliderSave.FromRound(new SliderRound(new SlidingPuzzle(5, 3), () => 0), picture: null);

            //Act
            save.WriteTo(path);

            //Assert
            SliderSave.ReadFrom(path).Columns.Should().Be(5);
            Directory.GetFiles(folder).Should().ContainSingle();
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
