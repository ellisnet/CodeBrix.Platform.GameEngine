using System;
using System.Drawing;
using System.Numerics;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.Platform.GameEngine.Drawing;
using CodeBrix.Platform.GameEngine.Drawing.Coordinates;
using CodeBrix.Platform.GameEngine.Drawing.Sprites;
using CodeBrix.Platform.GameEngine.Drawing.Tilesheets;
using CodeBrix.Platform.GameEngine.Scenes;

namespace Slider.Game; //was previously: Gondwana.Games.Slider;

/// <summary>
/// Shows a board on the screen: a scene with one layer, whose cells are the cells of the board, and one
/// sprite for each piece. The sprites only show the board; where a piece is, the board knows.
/// </summary>
/// <remarks>Use this class on the engine thread only.</remarks>
internal sealed class PuzzleBoardView : IDisposable
{
    private static int _sheetNumber;

    private readonly SceneLayer _layer;
    private readonly Tilesheet _plain;
    private readonly Tilesheet _labeled;
    private readonly Sprite[] _pieces;
    private readonly int _columns;

    /// <summary>
    /// Initializes a new instance of the <see cref="PuzzleBoardView"/> class, with every piece where the
    /// board has it. The last piece of the picture waits hidden on its home cell until the puzzle is solved.
    /// </summary>
    /// <param name="board">The board to show.</param>
    /// <param name="atlas">The picture, cut to the size of the board.</param>
    /// <param name="surface">The size of the surface the board is centred on, in pixels.</param>
    public PuzzleBoardView(SlidingPuzzle board, PuzzleAtlas atlas, Size surface)
    {
        _columns = board.Columns;

        //The sheets of the last board are still in use when the next board is built, so the names differ.
        _sheetNumber++;
        _plain = LoadSheet($"slider-{_sheetNumber}", atlas.Plain, atlas.CellSize);
        _labeled = LoadSheet($"slider-{_sheetNumber}-homes", atlas.Labeled, atlas.CellSize);

        Scene = new Scene();
        _layer = Scene.AddLayer(board.Columns, board.Rows, atlas.CellSize.Width, atlas.CellSize.Height,
            0, 1f, CoordinateSystemTypes.Orthogonal);

        //The origin is the point of the layer that lies in the corner of the surface.
        _layer.OriginPx = new Point(
            -(surface.Width - board.Columns * atlas.CellSize.Width) / 2,
            -(surface.Height - board.Rows * atlas.CellSize.Height) / 2);

        _pieces = new Sprite[board.TotalPieces + 1];

        for (int index = 0; index < board.Cells.Count; index++)
        {
            int piece = board.Cells[index];

            if (piece != SlidingPuzzle.OpenCell)
                _pieces[piece] = CreatePiece(piece, index);
        }

        _pieces[^1] = CreatePiece(board.TotalPieces, board.TotalPieces);
        _pieces[^1].Visible = false;
    }

    /// <summary>Gets the scene to bind to the render surface.</summary>
    public Scene Scene { get; }

    /// <summary>Gets the layer whose cells are the cells of the board.</summary>
    public SceneLayer Layer => _layer;

    /// <summary>
    /// Slides a piece to where the board has already put it.
    /// </summary>
    /// <param name="move">The slide the board made.</param>
    /// <param name="seconds">How long the slide takes.</param>
    /// <param name="ended">
    /// Called when the piece has arrived. It is not called when the view is disposed before that.
    /// </param>
    public void Slide(PuzzleMove move, float seconds, Action ended) =>
        _pieces[move.PieceId].Movement
            .MoveTo(PositionOf(move.DestinationIndex), seconds, null, 0.01f)
            .OnComplete(ended);

    /// <summary>
    /// Shows the last piece of the picture, so that a solved picture has no hole.
    /// </summary>
    public void ShowLastPiece() => _pieces[^1].Visible = true;

    /// <summary>
    /// Hides the last piece of the picture again, so that its cell is open.
    /// </summary>
    public void HideLastPiece() => _pieces[^1].Visible = false;

    /// <summary>
    /// Shows or hides the home square of every piece.
    /// </summary>
    /// <param name="show">Whether to show the home squares.</param>
    public void ShowHomeSquares(bool show)
    {
        for (int piece = 0; piece < _pieces.Length - 1; piece++)
            _pieces[piece].CurrentFrame = FrameOf(piece, show ? _labeled : _plain);
    }

    /// <summary>
    /// Releases the sprites, the scene and the tilesheets. Bind another scene to the surface first.
    /// </summary>
    public void Dispose()
    {
        foreach (var sprite in _pieces)
            sprite.Dispose();

        Scene.Dispose();
        TilesheetRegistry.Instance.Remove(_plain.Name, dispose: true);
        TilesheetRegistry.Instance.Remove(_labeled.Name, dispose: true);
    }

    private static Tilesheet LoadSheet(string name, GfxBitmap bitmap, Size cellSize)
    {
        var sheet = TilesheetRegistry.Instance.LoadFromBitmap(name, bitmap);
        sheet.DefaultRegion.TileSize = cellSize;
        return sheet;
    }

    private Sprite CreatePiece(int piece, int index)
    {
        var sprite = SpriteManager.Instance.CreateSprite(_layer, FrameOf(piece, _plain), $"piece-{piece}");
        sprite.SetPosition(PositionOf(index));
        sprite.Visible = true;
        return sprite;
    }

    private Frame FrameOf(int piece, Tilesheet sheet) => new(sheet, piece % _columns, piece / _columns);

    private Vector2 PositionOf(int index) => new(index % _columns, index / _columns);
}
