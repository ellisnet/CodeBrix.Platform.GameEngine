using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Slider.Game; //was previously: Gondwana.Games.Slider;

/// <summary>
/// The best times, separately for each board size. A shorter time is better, and with equal times the one
/// with fewer moves.
/// </summary>
public sealed class BestTimeList
{
    /// <summary>The number of times that are kept for each board size.</summary>
    public const int TimesPerSize = 10;

    private static readonly JsonSerializerOptions _jsonOptions = new() { WriteIndented = true };

    private List<BestTime> _times;

    /// <summary>
    /// Initializes a new instance of the <see cref="BestTimeList"/> class.
    /// </summary>
    /// <param name="times">
    /// The times to start with, in any order, or <see langword="null"/> for none. Values that no puzzle can
    /// have are left out.
    /// </param>
    public BestTimeList(IEnumerable<BestTime> times = null) => _times = Ranked((times ?? []).Where(IsPossible));

    /// <summary>
    /// Gets the times: small boards first, and the best time of each size first.
    /// </summary>
    public IReadOnlyList<BestTime> Times => _times;

    /// <summary>
    /// Adds a time, if it is good enough to be kept.
    /// </summary>
    /// <param name="time">The time.</param>
    /// <returns>
    /// The place of the time among those of its board size, counted from one, or 0 when it is not kept.
    /// </returns>
    public int Add(BestTime time)
    {
        ArgumentNullException.ThrowIfNull(time);
        _times = Ranked(_times.Append(time));
        return OfSize(time.Columns, time.Rows).ToList().FindIndex(kept => ReferenceEquals(kept, time)) + 1;
    }

    /// <summary>
    /// Gets the best time for a board size.
    /// </summary>
    /// <param name="columns">The number of columns.</param>
    /// <param name="rows">The number of rows.</param>
    /// <returns>The best time, or <see langword="null"/> when no puzzle of this size has been solved.</returns>
    public BestTime BestOf(int columns, int rows) => OfSize(columns, rows).FirstOrDefault();

    /// <summary>
    /// Writes the times to a file.
    /// </summary>
    /// <param name="path">The full path of the file.</param>
    public void WriteTo(string path) => SafeFile.WriteAllText(path, JsonSerializer.Serialize(_times, _jsonOptions));

    /// <summary>
    /// Reads the times from a file.
    /// </summary>
    /// <param name="path">The full path of the file.</param>
    /// <returns>The times. There are none when the file does not exist or is not a list of best times.</returns>
    public static BestTimeList ReadFrom(string path)
    {
        if (!File.Exists(path))
            return new BestTimeList();

        try
        {
            return new BestTimeList(JsonSerializer.Deserialize<List<BestTime>>(File.ReadAllText(path)));
        }
        catch (JsonException)
        {
            return new BestTimeList();
        }
    }

    /// <summary>
    /// Writes a duration as minutes and seconds, with hours and days only when there are any.
    /// </summary>
    /// <param name="duration">The duration.</param>
    /// <returns>The text.</returns>
    public static string Format(TimeSpan duration)
    {
        if (duration.Days > 0)
            return duration.ToString(@"d\.hh\:mm\:ss");

        return duration.ToString(duration.Hours > 0 ? @"h\:mm\:ss" : @"mm\:ss");
    }

    private IEnumerable<BestTime> OfSize(int columns, int rows) =>
        _times.Where(time => time.Columns == columns && time.Rows == rows);

    private static List<BestTime> Ranked(IEnumerable<BestTime> times) => times
        .GroupBy(time => (time.Columns, time.Rows))
        .OrderBy(size => size.Key.Columns).ThenBy(size => size.Key.Rows)
        .SelectMany(size => size.OrderBy(time => time.Elapsed).ThenBy(time => time.Moves).Take(TimesPerSize))
        .ToList();

    private static bool IsPossible(BestTime time) => time is not null
        && SlidingPuzzle.IsValidSize(time.Columns)
        && SlidingPuzzle.IsValidSize(time.Rows)
        && time.Moves > 0
        && time.Elapsed >= TimeSpan.Zero;
}
