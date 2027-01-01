using System;
using System.Drawing;

namespace Spot.Brix.Game;

/// <summary>
/// Says how large the picture of the game is and where the board lies in it. The picture always has the same
/// size in pixels: the engine fits it into the window, whatever the size of that is, so nothing here depends
/// on the window.
/// </summary>
public static class SpotBoardLayout
{
    /// <summary>
    /// The size of the picture in pixels. The largest board fits in the middle, and beside it there is room for
    /// the scores in the corners.
    /// </summary>
    public static readonly Size PictureSize = new(1280, 800);

    //The board keeps this distance from the upper and the lower edge of the picture.
    private const int Margin = 16;

    //The spots are pictures; on a board with very few squares they would otherwise be enlarged until they blur.
    private const int LargestCell = 160;

    /// <summary>
    /// Gets the edge length of one square: as large as the height of the picture allows.
    /// </summary>
    /// <param name="columns">The number of columns of the board.</param>
    /// <param name="rows">The number of rows of the board.</param>
    /// <returns>The edge length in pixels.</returns>
    public static int GetCellSize(int columns, int rows) =>
        Math.Min(LargestCell, (PictureSize.Height - 2 * Margin) / Math.Max(columns, rows));

    /// <summary>
    /// Gets the edge length of a spot at rest, which leaves a little of its square free.
    /// </summary>
    /// <param name="cellSize">The edge length of a square.</param>
    /// <returns>The edge length in pixels.</returns>
    public static int GetSpotSize(int cellSize) => cellSize * 7 / 8;

    /// <summary>
    /// Gets the place of the board, in the middle of the picture.
    /// </summary>
    /// <param name="columns">The number of columns of the board.</param>
    /// <param name="rows">The number of rows of the board.</param>
    /// <returns>The place in pixels of the picture.</returns>
    public static Rectangle GetBoardBounds(int columns, int rows)
    {
        int cellSize = GetCellSize(columns, rows);
        var size = new Size(columns * cellSize, rows * cellSize);

        return new Rectangle(
            new Point((PictureSize.Width - size.Width) / 2, (PictureSize.Height - size.Height) / 2),
            size);
    }
}
