using System;

namespace Slider.Game; //CodeBrix (not from Gondwana)

/// <summary>
/// What there is to say about a puzzle at one moment. It is a copy, so any thread can read it.
/// </summary>
/// <param name="Phase">What is going on.</param>
/// <param name="Columns">The number of columns.</param>
/// <param name="Rows">The number of rows.</param>
/// <param name="CorrectPieces">The number of pieces that are at home.</param>
/// <param name="TotalPieces">The number of pieces.</param>
/// <param name="MoveCount">The number of slides the player has made.</param>
/// <param name="Elapsed">How long the player has been solving the puzzle.</param>
public sealed record SliderStatus(
    SliderPhase Phase,
    int Columns,
    int Rows,
    int CorrectPieces,
    int TotalPieces,
    int MoveCount,
    TimeSpan Elapsed);
