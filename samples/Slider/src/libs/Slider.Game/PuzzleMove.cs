namespace Slider.Game; //was previously: Gondwana.Games.Slider;

/// <summary>
/// One slide of one piece. Cells are counted row by row from the upper left corner.
/// </summary>
/// <param name="PieceId">The number of the piece that slides, which is also the number of its home cell.</param>
/// <param name="FromIndex">The cell the piece leaves. It is the open cell after the slide.</param>
/// <param name="DestinationIndex">The cell the piece slides into. It was the open cell before the slide.</param>
public readonly record struct PuzzleMove(int PieceId, int FromIndex, int DestinationIndex);
