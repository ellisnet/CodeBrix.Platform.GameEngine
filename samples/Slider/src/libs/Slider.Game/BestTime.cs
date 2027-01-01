using System;

namespace Slider.Game; //was previously: Gondwana.Games.Slider;

/// <summary>
/// One solved puzzle in the list of best times.
/// </summary>
/// <param name="Columns">The number of columns.</param>
/// <param name="Rows">The number of rows.</param>
/// <param name="Moves">The number of slides the player made.</param>
/// <param name="Elapsed">How long the player took.</param>
/// <param name="SolvedOn">When the puzzle was solved, in universal time.</param>
public sealed record BestTime(int Columns, int Rows, int Moves, TimeSpan Elapsed, DateTime SolvedOn);
