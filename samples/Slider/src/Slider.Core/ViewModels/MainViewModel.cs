using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.GameEngine;
using CodeBrix.GameEngine.Host;
using CodeBrix.GameEngine.Host.Rendering;
using CodeBrix.GameEngine.Input.Keyboard;
using CodeBrix.GameEngine.Input.Mouse;
using CodeBrix.Platform.Simple;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Slider.Game;
using Windows.System;

namespace Slider.ViewModels;

/// <summary>
/// Implemented by the view model that runs the game on the page's canvas.
/// </summary>
public interface IManageGameCanvas
{
    /// <summary>
    /// Starts the game. The page calls this once, when the canvas first has a size.
    /// </summary>
    /// <param name="canvas">The canvas to play on.</param>
    void CanvasFirstStart(GameSurfaceCanvas canvas);
}

/// <summary>
/// The view model of the main page: it starts the engine, hands the player's input to the game and shows
/// what the game reports.
/// </summary>
/// <remarks>
/// This sample drives the engine directly, without a game host class. The board and the sprites belong to
/// the engine thread; <see cref="SliderGame"/> takes every call from here to that thread.
/// </remarks>
[Microsoft.UI.Xaml.Data.Bindable]
public class MainViewModel : SimpleViewModel, IManageGameCanvas
{
    private const int FirstSize = 4;

    private readonly HashSet<int> _shiftKeysDown = [];

    //The game and its clock stand still while a file picker or the Best Times dialog is on screen.
    private readonly GameDialogGate _dialogGate = new(
        () => Engine.Instance.IsRunning,
        () => Engine.Instance.IsPaused,
        () => Engine.Instance.Pause(),
        () => Engine.Instance.Resume());

    private SliderGame _game;
    private SliderStatus _status;
    private IPuzzleDialogs _dialogs;
    private BestTimeList _bestTimes = new();
    private bool _areBestTimesLoaded;
    private bool _isBusy;

    /// <summary>
    /// Initializes a new instance of the <see cref="MainViewModel"/> class.
    /// </summary>
    public MainViewModel()
    {
        if (IsDesignMode(true)) { return; } //Leave as the first line of constructor

        Debug.WriteLine("Main view model startup.");

        _ = LoadBestTimesAsync();
    }

    //In the storage that App has registered with the engine.
    private const string BestTimesFile = "best-times.json";

    #region | Bindable properties |

    /// <summary>Gets the numbers of columns and of rows a board can have.</summary>
    public IReadOnlyList<string> BoardSizes { get; } = Enumerable
        .Range(SlidingPuzzle.MinimumSize, SlidingPuzzle.MaximumSize - SlidingPuzzle.MinimumSize + 1)
        .Select(size => size.ToString())
        .ToList();

    private int _columnsIndex = FirstSize - SlidingPuzzle.MinimumSize;

    /// <summary>Gets or sets the chosen number of columns, as an index into <see cref="BoardSizes"/>.</summary>
    public int ColumnsIndex
    {
        get => _columnsIndex;
        set => SetProperty(ref _columnsIndex, value);
    }

    private int _rowsIndex = FirstSize - SlidingPuzzle.MinimumSize;

    /// <summary>Gets or sets the chosen number of rows, as an index into <see cref="BoardSizes"/>.</summary>
    public int RowsIndex
    {
        get => _rowsIndex;
        set => SetProperty(ref _rowsIndex, value);
    }

    private bool _showGridLines;

    /// <summary>Gets or sets whether there are lines between the cells of the board.</summary>
    public bool ShowGridLines
    {
        get => _showGridLines;
        set
        {
            SetProperty(ref _showGridLines, value);
            _game?.ShowGridLines(value);
        }
    }

    private string _phaseText = "";

    /// <summary>Gets what the player can do now.</summary>
    public string PhaseText
    {
        get => _phaseText;
        private set => SetProperty(ref _phaseText, value);
    }

    private string _correctText = "";

    /// <summary>Gets how many pieces are at home.</summary>
    public string CorrectText
    {
        get => _correctText;
        private set => SetProperty(ref _correctText, value);
    }

    private string _movesText = "";

    /// <summary>Gets how many moves the player has made.</summary>
    public string MovesText
    {
        get => _movesText;
        private set => SetProperty(ref _movesText, value);
    }

    private string _timeText = "";

    /// <summary>Gets how long the player has been solving the puzzle.</summary>
    public string TimeText
    {
        get => _timeText;
        private set => SetProperty(ref _timeText, value);
    }

    private string _bestTimeText = "";

    /// <summary>Gets the best time for the size of the present board.</summary>
    public string BestTimeText
    {
        get => _bestTimeText;
        private set => SetProperty(ref _bestTimeText, value);
    }

    private string _solvedText = "";

    /// <summary>Gets the message over a solved puzzle.</summary>
    public string SolvedText
    {
        get => _solvedText;
        private set
        {
            SetProperty(ref _solvedText, value);
            NotifyPropertyChanged(nameof(SolvedVisibility));
        }
    }

    /// <summary>Gets whether the message over a solved puzzle is shown.</summary>
    public Visibility SolvedVisibility => GetVisibility(!string.IsNullOrEmpty(_solvedText));

    private string _coordinateText = NoSquare;

    /// <summary>Gets the square under the pointer.</summary>
    public string CoordinateText
    {
        get => _coordinateText;
        private set => SetProperty(ref _coordinateText, value, notifyOnMainThread: true);
    }

    private string _infoText = "";

    /// <summary>Gets how fast the engine runs.</summary>
    public string InfoText
    {
        get => _infoText;
        private set => SetProperty(ref _infoText, value, notifyOnMainThread: true);
    }

    #endregion

    #region | Commands and their implementations |

    private SimpleCommand _newPuzzleCommand;

    /// <summary>Gets the command that starts a puzzle of the chosen size with the present picture.</summary>
    public SimpleCommand NewPuzzleCommand => (_newPuzzleCommand ??= new SimpleCommand(CanChangePuzzle,
        () => RunAsync(() => _game.StartNewPuzzleAsync(ChosenColumns, ChosenRows), "The puzzle could not be started")));

    private SimpleCommand _openPictureCommand;

    /// <summary>Gets the command that starts a puzzle with a picture of the player.</summary>
    public SimpleCommand OpenPictureCommand => (_openPictureCommand ??= new SimpleCommand(CanUseDialogs,
        () => RunAsync(OpenPictureAsync, "The picture could not be opened")));

    private async Task OpenPictureAsync()
    {
        string path = await _dialogGate.ChooseAsync(_dialogs.PickPictureAsync);

        if (path is not null)
            await _game.StartWithPictureAsync(path, ChosenColumns, ChosenRows);
    }

    private SimpleCommand _samplePictureCommand;

    /// <summary>Gets the command that starts a puzzle with the picture of the sample.</summary>
    public SimpleCommand SamplePictureCommand => (_samplePictureCommand ??= new SimpleCommand(CanChangePuzzle,
        () => RunAsync(() => _game.StartWithSamplePictureAsync(ChosenColumns, ChosenRows),
            "The puzzle could not be started")));

    private SimpleCommand _shuffleCommand;

    /// <summary>Gets the command that shuffles the puzzle and starts the clock.</summary>
    public SimpleCommand ShuffleCommand => (_shuffleCommand ??= new SimpleCommand(
        () => CanChangePuzzle() && !IsShuffling, () => _game.Shuffle()));

    private SimpleCommand _savePuzzleCommand;

    /// <summary>Gets the command that saves the puzzle with its picture.</summary>
    public SimpleCommand SavePuzzleCommand => (_savePuzzleCommand ??= new SimpleCommand(
        () => CanUseDialogs() && !IsShuffling,
        () => RunAsync(SavePuzzleAsync, "The puzzle could not be saved")));

    private async Task SavePuzzleAsync()
    {
        string path = await _dialogGate.ChooseAsync(() => _dialogs.PickSaveFileAsync("My puzzle"));

        //Saving waits for the engine thread, so it must not start before the game goes on.
        if (path is not null)
            await _game.SaveAsync(path);
    }

    private SimpleCommand _loadPuzzleCommand;

    /// <summary>Gets the command that loads a saved puzzle.</summary>
    public SimpleCommand LoadPuzzleCommand => (_loadPuzzleCommand ??= new SimpleCommand(CanUseDialogs,
        () => RunAsync(LoadPuzzleAsync, "The puzzle could not be loaded")));

    private async Task LoadPuzzleAsync()
    {
        string path = await _dialogGate.ChooseAsync(_dialogs.PickSavedPuzzleAsync);

        if (path is null)
            return;

        var (columns, rows) = await _game.LoadAsync(path);
        ColumnsIndex = columns - SlidingPuzzle.MinimumSize;
        RowsIndex = rows - SlidingPuzzle.MinimumSize;
        SolvedText = ""; //It was about the puzzle that has gone.
    }

    private SimpleCommand _bestTimesCommand;

    /// <summary>Gets the command that shows the best times.</summary>
    public SimpleCommand BestTimesCommand => (_bestTimesCommand ??= new SimpleCommand(CanUseDialogs,
        () => RunAsync(() => _dialogGate.ShowAsync(() => _dialogs.ShowBestTimesAsync(new BestTimesViewModel(_bestTimes))),
            "The best times could not be shown")));

    private int ChosenColumns => ColumnsIndex + SlidingPuzzle.MinimumSize;

    private int ChosenRows => RowsIndex + SlidingPuzzle.MinimumSize;

    private bool IsShuffling => _status is { Phase: SliderPhase.Shuffling };

    private bool CanChangePuzzle() => _game is not null && !_isBusy;

    private bool CanUseDialogs() => CanChangePuzzle() && _dialogs is not null;

    /// <summary>
    /// Runs one command at a time: while a picker is open or a picture is being read, the others wait.
    /// </summary>
    private async Task RunAsync(Func<Task> action, string failure)
    {
        if (_isBusy)
            return;

        SetBusy(true);

        try
        {
            await action();
        }
        catch (Exception ex)
        {
            Engine.Logger.LogError(ex, "Slider: {Failure}.", failure);
            await ShowError($"{failure}: {ex.Message}");
        }
        finally
        {
            SetBusy(false);
            _dialogs?.FocusGame();
        }
    }

    private void SetBusy(bool isBusy)
    {
        _isBusy = isBusy;
        UpdateCommands();
    }

    private void UpdateCommands()
    {
        NewPuzzleCommand.RaiseCanExecuteChanged();
        OpenPictureCommand.RaiseCanExecuteChanged();
        SamplePictureCommand.RaiseCanExecuteChanged();
        ShuffleCommand.RaiseCanExecuteChanged();
        SavePuzzleCommand.RaiseCanExecuteChanged();
        LoadPuzzleCommand.RaiseCanExecuteChanged();
        BestTimesCommand.RaiseCanExecuteChanged();
    }

    #endregion

    #region | IManageGameCanvas implementation |

    /// <summary>
    /// Supplies the page that shows the file pickers and the dialogs. Called from the page's
    /// DataContextChanged handler, before the canvas starts.
    /// </summary>
    /// <param name="dialogs">The page.</param>
    public void SetDialogs(IPuzzleDialogs dialogs) => _dialogs = dialogs;

    /// <inheritdoc />
    public void CanvasFirstStart(GameSurfaceCanvas canvas)
    {
        //The first puzzle is built before the engine loop runs, so there is nothing to race with. Every
        //later change goes through the engine dispatcher; see SliderGame.
        _game = new SliderGame(
            canvas.Host,
            "CodeBrix.Platform.Fonts.OpenSans/Fonts/OpenSans.ttf",
            FirstSize,
            FirstSize);

        _game.StatusChanged += OnStatusChanged;
        _game.PuzzleSolved += OnPuzzleSolved;
        _game.ShowGridLines(_showGridLines);

        Engine.Instance.Configuration.TargetFPS = 120;
        Engine.Instance.Start(SynchronizationContext.Current);
        Engine.Instance.CPSCalculated += OnCpsCalculated;
        Engine.Instance.Resumed += _dialogGate.OnGameResumed;

        Engine.Instance.InitializeCodeBrixMouseAdapter(canvas);
        Engine.Instance.Input.MouseEventPoller.MouseEvent += OnMouseEvent;

        Engine.Instance.InitializeCodeBrixKeyboardAdapter(canvas);
        var keyboard = Engine.Instance.Input.KeyboardEventPoller;
        keyboard.StartMonitoringKeys(_arrowKeys.Keys.Concat(_shiftKeys));
        keyboard.KeyDown += OnKey;

        UpdateCommands();
    }

    #endregion

    #region | Input: these handlers run on the engine thread |

    private const string NoSquare = "Square: none";

    private static readonly Dictionary<int, (int ColumnStep, int RowStep)> _arrowKeys = new()
    {
        [(int)VirtualKey.Left] = (-1, 0),
        [(int)VirtualKey.Right] = (1, 0),
        [(int)VirtualKey.Up] = (0, -1),
        [(int)VirtualKey.Down] = (0, 1)
    };

    //Which of these a Shift key reports depends on the desktop.
    private static readonly int[] _shiftKeys =
        [(int)VirtualKey.Shift, (int)VirtualKey.LeftShift, (int)VirtualKey.RightShift];

    private void OnMouseEvent(MouseEventArgs e)
    {
        var cell = _game.CellAt(e.CurrentPosition);

        CoordinateText = cell is null ? NoSquare : $"Square: {PuzzleAtlas.SquareName(cell.Value.X, cell.Value.Y)}";

        if (e.LeftButtonJustPressed)
            _game.SlidePieceAt(e.CurrentPosition);
    }

    private void OnKey(KeyDownEventArgs e)
    {
        if (_arrowKeys.TryGetValue(e.KeyCode, out var step))
        {
            //One slide for each press: a key that is held a little too long must not move two pieces.
            if (e.KeyAction == KeyAction.Pressed)
                _game.SlidePieceTowards(step.ColumnStep, step.RowStep);

            return;
        }

        if (e.KeyAction == KeyAction.Released)
            _shiftKeysDown.Remove(e.KeyCode);
        else
            _shiftKeysDown.Add(e.KeyCode);

        _game.ShowHomeSquares(_shiftKeysDown.Count > 0);
    }

    private void OnCpsCalculated(CyclesPerSecondCalculatedEventArgs e)
    {
        InfoText = $"FPS: {e.NetCPS:N2}\nCPS: {e.GrossCPS:N2}\nSample: {e.SampleTime:N2}";
    }

    #endregion

    #region | What the game reports: these handlers run on the UI thread |

    private void OnStatusChanged(SliderStatus status)
    {
        bool wasShuffling = IsShuffling;
        _status = status;

        PhaseText = status.Phase switch
        {
            SliderPhase.Shuffling => "Shuffling...",
            SliderPhase.Playing => "Put the picture together.",
            SliderPhase.Solved => "Solved! Shuffle to play again.",
            _ => "Shuffle to start."
        };
        CorrectText = $"Correct: {status.CorrectPieces} of {status.TotalPieces}";
        MovesText = $"Moves: {status.MoveCount}";
        TimeText = $"Time: {BestTimeList.Format(status.Elapsed)}";
        BestTimeText = _bestTimes.BestOf(status.Columns, status.Rows) is { } best
            ? $"Best {best.Columns} x {best.Rows}: {BestTimeList.Format(best.Elapsed)}"
            : $"Best {status.Columns} x {status.Rows}: none yet";

        if (status.Phase != SliderPhase.Solved)
            SolvedText = "";

        if (wasShuffling != IsShuffling)
            UpdateCommands();
    }

    private void OnPuzzleSolved(SliderStatus status)
    {
        var time = new BestTime(status.Columns, status.Rows, status.MoveCount, status.Elapsed, DateTime.UtcNow);
        int place = _bestTimes.Add(time);

        string result = $"Solved in {BestTimeList.Format(status.Elapsed)} with {status.MoveCount} moves.";
        SolvedText = place == 1 ? $"{result}\nThis is the best time for {status.Columns} x {status.Rows}!" : result;

        if (place > 0)
            _ = KeepBestTimesAsync();
    }

    private async Task LoadBestTimesAsync()
    {
        try
        {
            var kept = await BestTimeList.ReadFromAsync(Engine.Instance.Storage, BestTimesFile);

            //With a slow storage the player may have solved a puzzle already.
            bool hasNewTimes = _bestTimes.Times.Count > 0;
            _bestTimes = new BestTimeList(kept.Times.Concat(_bestTimes.Times));
            _areBestTimesLoaded = true;

            if (hasNewTimes)
                await KeepBestTimesAsync();
        }
        catch (Exception ex)
        {
            Engine.Logger.LogWarning(ex, "Slider could not read the best times. Those of this run are not kept.");
        }
    }

    private async Task KeepBestTimesAsync()
    {
        //The list is not complete before the kept times are here. Writing it would lose them, above all when reading has
        //failed.
        if (!_areBestTimesLoaded)
            return;

        try
        {
            await _bestTimes.WriteToAsync(Engine.Instance.Storage, BestTimesFile);
        }
        catch (Exception ex)
        {
            //The times stay in the list until the sample is closed; a read-only folder must not spoil the win.
            Engine.Logger.LogWarning(ex, "Slider could not keep the best times.");
        }
    }

    #endregion
}
