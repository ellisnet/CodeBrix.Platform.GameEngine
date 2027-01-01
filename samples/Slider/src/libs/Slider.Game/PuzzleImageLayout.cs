using System;
using System.Drawing;

namespace Slider.Game; //was previously: Gondwana.Games.Slider;

/// <summary>
/// Works out how large the cells of a puzzle are and where the picture lies on them.
/// </summary>
public static class PuzzleImageLayout
{
    /// <summary>
    /// The smallest side of a cell that is worth playing with, in pixels. A picture that is much wider than
    /// it is high (or the other way round) would otherwise be cut into pieces that nobody can hit.
    /// </summary>
    public const int SmallestCell = 24;

    /// <summary>
    /// Works out the size of one cell, so that the board has the proportions of the picture as nearly as
    /// whole pixels allow and fits the available area.
    /// </summary>
    /// <param name="picture">The size of the picture, in pixels.</param>
    /// <param name="columns">The number of columns.</param>
    /// <param name="rows">The number of rows.</param>
    /// <param name="available">The size of the area the board may take, in pixels.</param>
    /// <returns>The size of one cell, in whole pixels.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A size or count is not positive.</exception>
    public static Size CellSize(Size picture, int columns, int rows, Size available)
    {
        RequirePositive(picture, nameof(picture));
        RequirePositive(available, nameof(available));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(columns);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rows);

        double scale = Math.Min(available.Width / (double)picture.Width, available.Height / (double)picture.Height);

        return new Size(
            Cell(picture.Width * scale / columns, available.Width / columns),
            Cell(picture.Height * scale / rows, available.Height / rows));
    }

    /// <summary>
    /// Works out where a picture lies when it is made as large as it can be inside an area without being cut
    /// or distorted. It is centred, and leaves two equal margins when the proportions differ.
    /// </summary>
    /// <param name="picture">The size of the picture, in pixels.</param>
    /// <param name="area">The size of the area, in pixels.</param>
    /// <returns>The place of the picture inside the area.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A size is not positive.</exception>
    public static RectangleF FitImage(Size picture, Size area)
    {
        RequirePositive(picture, nameof(picture));
        RequirePositive(area, nameof(area));

        double scale = Math.Min(area.Width / (double)picture.Width, area.Height / (double)picture.Height);
        float width = (float)(picture.Width * scale);
        float height = (float)(picture.Height * scale);

        return new RectangleF((area.Width - width) / 2f, (area.Height - height) / 2f, width, height);
    }

    private static int Cell(double wanted, int largest)
    {
        largest = Math.Max(1, largest);
        return Math.Clamp((int)Math.Round(wanted), Math.Min(SmallestCell, largest), largest);
    }

    private static void RequirePositive(Size size, string name)
    {
        if (size.Width <= 0 || size.Height <= 0)
            throw new ArgumentOutOfRangeException(name, "Both sides must be positive.");
    }
}
