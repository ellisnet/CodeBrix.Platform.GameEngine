using System;
using System.Collections.Generic;
using System.Linq;
using CodeBrix.Platform.Simple;
using Microsoft.UI.Xaml;
using Slider.Game;

namespace Slider.ViewModels;

/// <summary>
/// The best times of one board size, as the Best Times dialog shows them.
/// </summary>
/// <param name="Heading">The board size.</param>
/// <param name="Lines">The times, best first.</param>
[Microsoft.UI.Xaml.Data.Bindable]
public sealed record BestTimesOfSize(string Heading, IReadOnlyList<BestTimeLine> Lines);

/// <summary>
/// One line of the Best Times dialog.
/// </summary>
/// <param name="Place">The place, counted from one.</param>
/// <param name="Time">The time.</param>
/// <param name="Moves">The number of moves.</param>
/// <param name="SolvedOn">The day the puzzle was solved.</param>
[Microsoft.UI.Xaml.Data.Bindable]
public sealed record BestTimeLine(string Place, string Time, string Moves, string SolvedOn);

/// <summary>
/// What the Best Times dialog binds to.
/// </summary>
[Microsoft.UI.Xaml.Data.Bindable]
public class BestTimesViewModel : SimpleViewModel
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BestTimesViewModel"/> class.
    /// </summary>
    /// <param name="times">The best times.</param>
    public BestTimesViewModel(BestTimeList times)
    {
        if (IsDesignMode(true)) { return; } //Leave as the first line of constructor

        ArgumentNullException.ThrowIfNull(times);

        Sizes = times.Times
            .GroupBy(time => (time.Columns, time.Rows))
            .Select(size => new BestTimesOfSize(
                $"{size.Key.Columns} x {size.Key.Rows}",
                size.Select((time, index) => new BestTimeLine(
                    $"{index + 1}.",
                    BestTimeList.Format(time.Elapsed),
                    $"{time.Moves} moves",
                    time.SolvedOn.ToLocalTime().ToString("yyyy-MM-dd"))).ToList()))
            .ToList();
    }

    #region | Bindable properties |

    /// <summary>Gets the best times, one entry for each board size that has any.</summary>
    public IReadOnlyList<BestTimesOfSize> Sizes { get; } = [];

    /// <summary>Gets whether to say that there are no best times yet.</summary>
    public Visibility EmptyVisibility => GetVisibility(Sizes.Count == 0);

    #endregion
}
