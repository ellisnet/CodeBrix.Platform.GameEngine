using System;
using System.Drawing;
using CodeBrix.GraphicsCore.Skia;

namespace Slider.Game; //was previously: Gondwana.Games.Slider;

/// <summary>
/// The picture of a puzzle, cut to the size of the board: once as it is, and once with the home square
/// written on every piece. A piece is one cell of these bitmaps.
/// </summary>
/// <remarks>
/// Making the bitmaps of a large picture takes a moment. This class touches neither the engine nor a
/// sprite, so it is made on a worker thread, and the engine thread only swaps the finished board in.
/// </remarks>
public sealed class PuzzleAtlas
{
    private PuzzleAtlas(GfxBitmap plain, GfxBitmap labeled, Size cellSize)
    {
        Plain = plain;
        Labeled = labeled;
        CellSize = cellSize;
    }

    /// <summary>Gets the picture as it is.</summary>
    public GfxBitmap Plain { get; }

    /// <summary>Gets the picture with the home square written on every piece.</summary>
    public GfxBitmap Labeled { get; }

    /// <summary>Gets the size of one cell, in pixels.</summary>
    public Size CellSize { get; }

    /// <summary>
    /// Cuts a picture to the size of a board.
    /// </summary>
    /// <param name="picture">The picture.</param>
    /// <param name="board">The board the picture is for.</param>
    /// <param name="available">The size of the area the board may take, in pixels.</param>
    /// <param name="labelFont">The font of the home squares.</param>
    /// <param name="background">The colour around a picture that does not fill the board.</param>
    /// <returns>The bitmaps of the board. The tilesheets that are made from them dispose them.</returns>
    public static PuzzleAtlas Create(
        PuzzlePicture picture, SlidingPuzzle board, Size available, GfxTypeface labelFont, GfxColor background)
    {
        ArgumentNullException.ThrowIfNull(picture);
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(labelFont);

        var pictureSize = new Size(picture.Bitmap.Width, picture.Bitmap.Height);
        Size cell = PuzzleImageLayout.CellSize(pictureSize, board.Columns, board.Rows, available);
        var boardSize = new Size(cell.Width * board.Columns, cell.Height * board.Rows);
        RectangleF place = PuzzleImageLayout.FitImage(pictureSize, boardSize);

        var plain = new GfxBitmap(boardSize.Width, boardSize.Height, GfxColorType.Rgba8888, GfxAlphaType.Premul);

        using (var canvas = new GfxCanvas(plain))
        {
            canvas.Clear(background);
            canvas.DrawBitmap(
                picture.Bitmap,
                new GfxRect(place.Left, place.Top, place.Right, place.Bottom),
                new GfxSamplingOptions(GfxFilterMode.Linear, GfxMipmapMode.Linear));
            canvas.Flush();
        }

        var labeled = plain.Copy();

        using (var canvas = new GfxCanvas(labeled))
        {
            DrawHomeSquares(canvas, board, cell, labelFont);
            canvas.Flush();
        }

        return new PuzzleAtlas(plain, labeled, cell);
    }

    /// <summary>
    /// Gets the text that names a square: its column and row, counted from one as a player counts.
    /// </summary>
    /// <param name="column">The column, counted from zero.</param>
    /// <param name="row">The row, counted from zero.</param>
    /// <returns>The text.</returns>
    public static string SquareName(int column, int row) => $"{column + 1},{row + 1}";

    private static void DrawHomeSquares(GfxCanvas canvas, SlidingPuzzle board, Size cell, GfxTypeface typeface)
    {
        float fontSize = Math.Clamp(Math.Min(cell.Width, cell.Height) * 0.26f, 9f, 25f);

        using var font = new GfxFont(typeface, fontSize) { Edging = GfxFontEdging.Antialias };
        using var textPaint = new GfxPaint { IsAntialias = true, Color = GfxColors.White };
        using var platePaint = new GfxPaint { IsAntialias = true, Color = new GfxColor(9, 14, 22, 215) };

        for (int piece = 0; piece < board.TotalPieces; piece++)
        {
            (int column, int row) = board.HomeOf(piece);
            string text = SquareName(column, row);
            float centerX = (column + 0.5f) * cell.Width;
            float centerY = (row + 0.5f) * cell.Height;
            float width = Math.Min(cell.Width - 2f, font.MeasureText(text) + 10f);
            float height = Math.Min(cell.Height - 2f, fontSize + 8f);

            //The plate keeps the text readable on any picture.
            canvas.DrawRoundRect(centerX - width / 2, centerY - height / 2, width, height, 4f, 4f, platePaint);
            canvas.DrawText(text, centerX, centerY + fontSize * 0.36f, GfxTextAlign.Center, font, textPaint);
        }
    }
}
