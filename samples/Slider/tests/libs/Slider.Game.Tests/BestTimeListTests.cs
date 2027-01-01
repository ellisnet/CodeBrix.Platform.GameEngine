using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CodeBrix.GameEngine.Files;
using SilverAssertions;
using Xunit;

namespace Slider.Game.Tests; //was previously: Gondwana.Games.Slider.Tests;

/// <summary>
/// Tests for the best times.
/// </summary>
public class BestTimeListTests
{
    [Fact]
    public void Add_keeps_the_best_times_of_each_board_size()
    {
        //Arrange
        var times = new BestTimeList();
        times.Add(Time(4, 4, seconds: 500, moves: 200));

        //Act
        for (int seconds = 15; seconds >= 1; seconds--)
            times.Add(Time(3, 3, seconds, moves: 10));

        //Assert
        times.Times.Count(time => time.Columns == 3).Should().Be(BestTimeList.TimesPerSize);
        times.Times.Count(time => time.Columns == 4).Should().Be(1);
        times.BestOf(3, 3).Elapsed.Should().Be(TimeSpan.FromSeconds(1));
        times.BestOf(4, 4).Moves.Should().Be(200);
        times.BestOf(5, 5).Should().BeNull();
    }

    [Fact]
    public void Add_tells_the_place_of_the_time()
    {
        //Arrange
        var times = new BestTimeList(Enumerable.Range(1, BestTimeList.TimesPerSize)
            .Select(index => Time(3, 3, seconds: index * 10, moves: 10)));

        //Act + Assert
        times.Add(Time(3, 3, seconds: 5, moves: 10)).Should().Be(1);
        times.Add(Time(3, 3, seconds: 10, moves: 9)).Should().Be(2);
        times.Add(Time(3, 3, seconds: 999, moves: 10)).Should().Be(0);
        times.Add(Time(3, 4, seconds: 999, moves: 10)).Should().Be(1);
    }

    [Fact]
    public void The_list_leaves_out_values_that_no_puzzle_can_have()
    {
        //Arrange + Act
        var times = new BestTimeList(
            [Time(2, 3, 1, 1), Time(3, 21, 1, 1), Time(3, 3, -1, 1), Time(3, 3, 1, 0), null, Time(3, 3, 1, 1)]);

        //Assert
        times.Times.Should().ContainSingle();
    }

    [Fact]
    public async Task ReadFrom_gives_back_what_WriteTo_has_written()
    {
        //Arrange
        string folder = Directory.CreateTempSubdirectory("slider-tests-").FullName;

        try
        {
            var storage = LocalFolderGameStorage.Open("Slider", folder);
            var times = new BestTimeList([Time(3, 3, 61, 40), Time(20, 20, 7000, 3000)]);

            //Act
            await times.WriteToAsync(storage, "best-times.json", TestContext.Current.CancellationToken);
            var loaded = await BestTimeList.ReadFromAsync(storage, "best-times.json", TestContext.Current.CancellationToken);

            //Assert
            loaded.Times.Should().Equal(times.Times);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task ReadFrom_starts_an_empty_list_when_the_file_is_missing_or_damaged()
    {
        //Arrange
        string folder = Directory.CreateTempSubdirectory("slider-tests-").FullName;

        try
        {
            var storage = LocalFolderGameStorage.Open("Slider", folder);

            //Act
            var missing = await BestTimeList.ReadFromAsync(storage, "best-times.json", TestContext.Current.CancellationToken);
            storage.WriteText("best-times.json", "{ damaged");
            var damaged = await BestTimeList.ReadFromAsync(storage, "best-times.json", TestContext.Current.CancellationToken);

            //Assert
            missing.Times.Should().BeEmpty();
            damaged.Times.Should().BeEmpty();
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Theory]
    [InlineData(0, "00:00")]
    [InlineData(65, "01:05")]
    [InlineData(3900, "1:05:00")]
    [InlineData(93900, "1.02:05:00")]
    public void Format_shows_hours_and_days_only_when_there_are_any(int seconds, string expected)
    {
        //Arrange + Act
        string text = BestTimeList.Format(TimeSpan.FromSeconds(seconds));

        //Assert
        text.Should().Be(expected);
    }

    private static BestTime Time(int columns, int rows, int seconds, int moves) =>
        new(columns, rows, moves, TimeSpan.FromSeconds(seconds), new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc));
}
