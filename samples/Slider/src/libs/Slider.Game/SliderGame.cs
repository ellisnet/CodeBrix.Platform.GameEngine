using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.GameEngine;
using CodeBrix.GameEngine.Audio;
using CodeBrix.GameEngine.Drawing.Direct.Particles;
using CodeBrix.GameEngine.Files;
using CodeBrix.GameEngine.Rendering;
using CodeBrix.GameEngine.Rendering.Backbuffers;
using CodeBrix.GameEngine.Timers;

namespace Slider.Game; //was previously: Gondwana.Games.Slider;

/// <summary>
/// The sliding picture puzzle on the engine: it shows a board, slides its pieces, plays the sounds and
/// celebrates a solved puzzle.
/// </summary>
/// <remarks>
/// <para>
/// The board, the scene and the sprites belong to the engine thread. Every public member can be called from
/// the UI thread: what changes the game is posted to the engine thread, and what takes time (reading and
/// scaling a picture) runs on a worker thread first. The events are raised on the UI thread.
/// </para>
/// <para>
/// The members that return a task use the current picture, so call them from the UI thread and one at a time.
/// </para>
/// </remarks>
public sealed class SliderGame
{
    private const float SlideSeconds = 0.15f;
    private const float LongestShuffleSlideSeconds = 0.06f;
    private const float LongestShuffleSeconds = 15f;
    private const double StatusSeconds = 0.25;
    private const int BoardMargin = 16;

    private static readonly GfxColor[] _confettiColors =
    [
        new(251, 216, 115), new(235, 110, 90), new(110, 190, 240), new(120, 205, 130), new(215, 140, 225)
    ];

    private readonly RenderSurfaceHost<BackbufferBase> _host;
    private readonly GfxTypeface _labelFont;
    private readonly AudioResource _slideSound;
    private readonly AudioResource _solvedSound;

    //These belong to the UI thread.
    private PuzzlePicture _picture;

    //These belong to the engine thread, once the engine runs.
    private SliderRound _round;
    private PuzzleBoardView _view;
    private ParticleSurface _confetti;
    private bool _gridLinesShown;
    private bool _homeSquaresShown;
    private SliderStatus _published;

    /// <summary>
    /// Initializes a new instance of the <see cref="SliderGame"/> class and shows the first puzzle, with the
    /// sample picture. Create it before the engine starts.
    /// </summary>
    /// <param name="host">The render surface to draw on.</param>
    /// <param name="labelFontFile">The font file for the home squares, by its name in <see cref="GameFiles"/>.</param>
    /// <param name="columns">The number of columns of the first puzzle.</param>
    /// <param name="rows">The number of rows of the first puzzle.</param>
    public SliderGame(
        RenderSurfaceHost<BackbufferBase> host, string labelFontFile, int columns, int rows)
    {
        ArgumentNullException.ThrowIfNull(host);

        _host = host;
        _host.RedrawDirtyRectangleOnly = true;
        _host.Backbuffer.ClearColor = BackgroundColor;

        _labelFont = GfxTypeface.FromData(GfxData.CreateCopy(GameFiles.ReadAllBytes(labelFontFile)))
            ?? throw new InvalidDataException($"The font of the home squares cannot be read: {labelFontFile}");

        _slideSound = LoadSound("move", "assets/75143__willc2-45220__slide-cup-16b-44k-0-747s.wav");
        _solvedSound = LoadSound("tada", "assets/177120__rdholder__2dogsound-tadaa1-3s-2013jan31-cc-by-30-us.wav");

        //The engine does not run yet, so there is no other thread to be careful about.
        _picture = PuzzlePicture.CreateSample();
        var board = new SlidingPuzzle(columns, rows);
        RebuildPuzzle(new SliderRound(board, ReadClock), CreateAtlas(_picture, board));

        //The timer runs on the engine thread. It keeps the time on the screen going.
        Timer.Add("slider-status", TimerType.PostCycle, TimerCycles.Repeating, StatusSeconds).Tick += OnStatusTimer;
    }

    /// <summary>Raised when there is something new to say about the puzzle.</summary>
    public event Action<SliderStatus> StatusChanged;

    /// <summary>Raised once when the player has solved a puzzle.</summary>
    public event Action<SliderStatus> PuzzleSolved;

    /// <summary>Gets the colour around the board.</summary>
    public static GfxColor BackgroundColor { get; } = new(24, 28, 36);

    private static AudioResource LoadSound(string key, string name)
    {
        using var file = GameFiles.OpenRead(name);
        return AudioResourceManager.Instance.LoadFromStream(key, file, Path.GetExtension(name));
    }

    /// <summary>
    /// Starts a new puzzle with the current picture.
    /// </summary>
    /// <param name="columns">The number of columns.</param>
    /// <param name="rows">The number of rows.</param>
    /// <returns>A task that ends when the new board is ready to be shown.</returns>
    public Task StartNewPuzzleAsync(int columns, int rows) => StartPuzzleAsync(columns, rows, () => _picture);

    /// <summary>
    /// Starts a new puzzle with the picture the sample paints itself.
    /// </summary>
    /// <param name="columns">The number of columns.</param>
    /// <param name="rows">The number of rows.</param>
    /// <returns>A task that ends when the new board is ready to be shown.</returns>
    public Task StartWithSamplePictureAsync(int columns, int rows) =>
        StartPuzzleAsync(columns, rows, PuzzlePicture.CreateSample);

    /// <summary>
    /// Starts a new puzzle with a picture of the player. When the file cannot be read, the present puzzle
    /// stays as it is.
    /// </summary>
    /// <param name="path">The full path of the picture file.</param>
    /// <param name="columns">The number of columns.</param>
    /// <param name="rows">The number of rows.</param>
    /// <returns>A task that ends when the new board is ready to be shown.</returns>
    /// <exception cref="InvalidDataException">The file is not a picture that can be used.</exception>
    public Task StartWithPictureAsync(string path, int columns, int rows) =>
        StartPuzzleAsync(columns, rows, () => PuzzlePicture.FromFile(path));

    /// <summary>
    /// Saves the puzzle with its picture.
    /// </summary>
    /// <param name="path">The full path of the file to write.</param>
    /// <returns>A task that ends when the file is complete.</returns>
    /// <exception cref="InvalidOperationException">The puzzle is being shuffled.</exception>
    public async Task SaveAsync(string path)
    {
        byte[] picture = _picture.FileBytes;
        var captured = new TaskCompletionSource<SliderSave>(TaskCreationOptions.RunContinuationsAsynchronously);

        Engine.Instance.EngineDispatcher.Post(() =>
        {
            try
            {
                captured.SetResult(SliderSave.FromRound(_round, picture));
            }
            catch (Exception ex)
            {
                captured.SetException(ex);
            }
        });

        var save = await captured.Task;
        await Task.Run(() => save.WriteTo(path));
    }

    /// <summary>
    /// Loads a saved puzzle with its picture. When the file cannot be read, the present puzzle stays as it is.
    /// </summary>
    /// <param name="path">The full path of the file to read.</param>
    /// <returns>The number of columns and rows of the loaded puzzle.</returns>
    /// <exception cref="InvalidDataException">The file is not a puzzle that this sample has saved.</exception>
    public async Task<(int Columns, int Rows)> LoadAsync(string path)
    {
        var (save, board, picture, atlas) = await Task.Run(() =>
        {
            var read = SliderSave.ReadFrom(path);
            var restored = read.RestoreBoard();
            var restoredPicture = read.Picture is null
                ? PuzzlePicture.CreateSample()
                : PuzzlePicture.FromBytes(read.Picture);

            return (read, restored, restoredPicture, CreateAtlas(restoredPicture, restored));
        });

        ReplacePicture(picture);
        Engine.Instance.EngineDispatcher.Post(() => RebuildPuzzle(
            new SliderRound(board, ReadClock, wasShuffled: save.WasShuffled, elapsed: save.Elapsed), atlas));

        return (board.Columns, board.Rows);
    }

    /// <summary>
    /// Shuffles the puzzle. When a piece is on its way, the shuffle starts when it has arrived.
    /// </summary>
    public void Shuffle() => Engine.Instance.EngineDispatcher.Post(() =>
    {
        bool started = _round.TryShuffle(out var move);

        if (!started)
            return;

        RemoveConfetti();
        _view.HideLastPiece();
        ShowSlide(move);
        PublishStatus();
    });

    /// <summary>
    /// Slides the piece at a point of the surface into the open cell, if it lies beside it.
    /// </summary>
    /// <param name="point">The point, in pixels of the render surface.</param>
    public void SlidePieceAt(Point point) => Engine.Instance.EngineDispatcher.Post(() =>
    {
        var cell = CellAt(point);

        if (cell is not null && _round.TryMove(cell.Value.X, cell.Value.Y, out var move))
            ShowSlide(move);
    });

    /// <summary>
    /// Slides a piece in a direction, if there is one beside the open cell that can go that way.
    /// </summary>
    /// <param name="columnStep">-1 for left, 1 for right, otherwise 0.</param>
    /// <param name="rowStep">-1 for up, 1 for down, otherwise 0.</param>
    public void SlidePieceTowards(int columnStep, int rowStep) => Engine.Instance.EngineDispatcher.Post(() =>
    {
        if (_round.TryMoveTowards(columnStep, rowStep, out var move))
            ShowSlide(move);
    });

    /// <summary>
    /// Shows or hides lines between the cells.
    /// </summary>
    /// <param name="show">Whether to show the lines.</param>
    public void ShowGridLines(bool show) => Engine.Instance.EngineDispatcher.Post(() =>
    {
        _gridLinesShown = show;
        _view.Layer.ShowGridLines = show;
    });

    /// <summary>
    /// Shows or hides the home square of every piece.
    /// </summary>
    /// <param name="show">Whether to show the home squares.</param>
    public void ShowHomeSquares(bool show) => Engine.Instance.EngineDispatcher.Post(() =>
    {
        if (_homeSquaresShown == show)
            return;

        _homeSquaresShown = show;
        _view.ShowHomeSquares(show);
    });

    /// <summary>
    /// Gets the cell at a point of the surface. Call this on the engine thread, as an input event does.
    /// </summary>
    /// <param name="point">The point, in pixels of the render surface.</param>
    /// <returns>
    /// The column and row, counted from zero, or <see langword="null"/> when the point is not on the board.
    /// </returns>
    public Point? CellAt(Point point)
    {
        var grid = _host.ViewManager.Views[0].ScreenPxToGrid(_view.Layer, point);
        int column = (int)MathF.Floor(grid.X);
        int row = (int)MathF.Floor(grid.Y);

        return column >= 0 && column < _round.Board.Columns && row >= 0 && row < _round.Board.Rows
            ? new Point(column, row)
            : null;
    }

    private static double ReadClock() => Engine.Instance.TotalSecondsEngineRunning;

    private async Task StartPuzzleAsync(int columns, int rows, Func<PuzzlePicture> getPicture)
    {
        var board = new SlidingPuzzle(columns, rows);

        var (picture, atlas) = await Task.Run(() =>
        {
            var chosen = getPicture();
            return (chosen, CreateAtlas(chosen, board));
        });

        ReplacePicture(picture);

        //The engine loop runs on its own thread and walks through the scene and the sprites in every cycle.
        //Posted to that thread, the swap happens between two cycles and never under the loop's feet.
        Engine.Instance.EngineDispatcher.Post(() => RebuildPuzzle(new SliderRound(board, ReadClock), atlas));
    }

    private void ReplacePicture(PuzzlePicture picture)
    {
        if (ReferenceEquals(picture, _picture))
            return;

        //The board has copies of the pixels, so nothing uses the last picture any more.
        _picture.Dispose();
        _picture = picture;
    }

    private PuzzleAtlas CreateAtlas(PuzzlePicture picture, SlidingPuzzle board)
    {
        //The puzzle is laid out for the engine's own resolution, not for the size of the window: when the
        //window changes, the finished image is fitted into it.
        var available = new Size(
            Math.Max(1, _host.Backbuffer.Width - 2 * BoardMargin),
            Math.Max(1, _host.Backbuffer.Height - 2 * BoardMargin));

        return PuzzleAtlas.Create(picture, board, available, _labelFont, BackgroundColor);
    }

    private void RebuildPuzzle(SliderRound round, PuzzleAtlas atlas)
    {
        var last = _view;
        var view = new PuzzleBoardView(
            round.Board, atlas, new Size(_host.Backbuffer.Width, _host.Backbuffer.Height));

        view.Layer.ShowGridLines = _gridLinesShown;

        if (_homeSquaresShown)
            view.ShowHomeSquares(true);

        if (round.Phase == SliderPhase.Solved)
            view.ShowLastPiece();

        //The new scene goes on the surface before the last one goes away, so there is always one to draw.
        //The board lies in the middle of the surface, so the camera must not be moved to the edge of the scene.
        _host.Bind(view.Scene, limitCameraToWorldBoundPx: false);
        _view = view;
        _round = round;

        RemoveConfetti();
        _slideSound.Stop();
        last?.Dispose();
        PublishStatus();
    }

    private void ShowSlide(PuzzleMove move)
    {
        float seconds = _round.Phase == SliderPhase.Shuffling
            ? Math.Min(LongestShuffleSlideSeconds, LongestShuffleSeconds / SliderRound.ShuffleLength(_round.Board))
            : SlideSeconds;

        _slideSound.Play();
        _view.Slide(move, seconds, OnSlideEnded);
    }

    private void OnSlideEnded()
    {
        _slideSound.Stop();

        bool wasShuffling = _round.Phase == SliderPhase.Shuffling;

        if (_round.EndSlide(out var next))
        {
            ShowSlide(next);

            //While a shuffle runs, the timer publishes often enough.
            if (wasShuffling)
                return;
        }
        else if (_round.Phase == SliderPhase.Solved)
        {
            Celebrate();
        }

        PublishStatus();
    }

    private void Celebrate()
    {
        _view.ShowLastPiece();
        _solvedSound.Play();
        ThrowConfetti();

        var status = _round.GetStatus();
        Engine.Instance.UiDispatcher?.Post(() => PuzzleSolved?.Invoke(status));
    }

    private void ThrowConfetti()
    {
        RemoveConfetti();

        int width = _host.Backbuffer.Width;
        int height = _host.Backbuffer.Height;

        _confetti = new ParticleSurface(
            _host, _host.ViewManager.Views[0], new Rectangle(0, 0, width, height), "slider-confetti", 400)
        {
            GravityY = height * 0.6f,
            ZOrder = 10
        };

        for (int index = 0; index < _confettiColors.Length; index++)
        {
            var emitter = new ParticleEmitter
            {
                Position = new PointF(width * (index + 0.5f) / _confettiColors.Length, height * 0.3f),
                EmitRate = 0f, //Only the burst below.
                LifeRange = (1.2f, 2.6f),
                VelocityRangeX = (-width * 0.15f, width * 0.15f),
                VelocityRangeY = (-height * 0.45f, -height * 0.05f),
                SizeRange = (3f, 7f),
                JitterX = width * 0.1f,
                JitterY = height * 0.05f,
                Color = _confettiColors[index],
                BlendMode = GfxBlendMode.SrcOver
            };

            _confetti.Burst(emitter, 70);
        }
    }

    private void RemoveConfetti()
    {
        _confetti?.Dispose();
        _confetti = null;
    }

    private void OnStatusTimer()
    {
        //A particle surface asks for a new frame in every cycle, so it goes when it has nothing left to show.
        if (_confetti is { ActiveParticleCount: 0 })
            RemoveConfetti();

        PublishStatus();
    }

    private void PublishStatus()
    {
        var status = _round.GetStatus();

        //Before the engine starts there is no way to the UI thread; the timer publishes the first status then.
        if (Engine.Instance.UiDispatcher is not { } ui || status == _published)
            return;

        _published = status;
        ui.Post(() => StatusChanged?.Invoke(status));
    }
}
