using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.GameEngine;
using CodeBrix.GameEngine.Files;
using CodeBrix.GameEngine.Rendering;
using CodeBrix.GameEngine.Rendering.Backbuffers;
using SilverAssertions;
using Xunit;
using EngineTimer = CodeBrix.GameEngine.Timers.Timer;

namespace Slider.Game.Tests;

/// <summary>
/// Tests for <see cref="SliderGame"/> with the engine running on its own thread, on a surface that nobody
/// sees and with sounds that nobody hears. The dialogs are wired as the main view model wires them.
/// </summary>
public sealed class SliderGameTests : IDisposable
{
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(20);

    private readonly string _folder = Directory.CreateTempSubdirectory("slider-tests-").FullName;
    private readonly IGameFileSource _gameFiles = GameFiles.Source;
    private readonly RenderSurfaceHost<BackbufferBase> _host;
    private readonly SliderGame _game;
    private readonly GameDialogGate _gate = new(
        () => Engine.Instance.IsRunning,
        () => Engine.Instance.IsPaused,
        () => Engine.Instance.Pause(),
        () => Engine.Instance.Resume());

    private volatile SliderStatus _status;

    /// <summary>Starts the game with a small puzzle.</summary>
    public SliderGameTests()
    {
        Directory.CreateDirectory(Path.Combine(_folder, "assets"));
        WriteSilence("assets/75143__willc2-45220__slide-cup-16b-44k-0-747s.wav");
        WriteSilence("assets/177120__rdholder__2dogsound-tadaa1-3s-2013jan31-cc-by-30-us.wav");
        File.WriteAllBytes(
            Path.Combine(_folder, "label.ttf"),
            GameFiles.ReadAllBytes("CodeBrix.Platform.Fonts.OpenSans/Fonts/OpenSans.ttf"));
        GameFiles.Source = new FolderGameFileSource(_folder);

        _host = new RenderSurfaceHost<BackbufferBase>(
            new UnseenSurface(640, 480), (width, height) => new BitmapBackbuffer(width, height));
        _game = new SliderGame(
            _host,
            "label.ttf",
            columns: 4,
            rows: 4);
        _game.StatusChanged += status => _status = status;

        Engine.Instance.Resumed += _gate.OnGameResumed;
        Engine.Instance.Start(new ImmediateContext());
    }

    /// <summary>Stops the engine and removes what the game has left.</summary>
    public void Dispose()
    {
        Engine.Instance.Resumed -= _gate.OnGameResumed;
        Engine.Instance.StopAndWait();
        Engine.Instance.Resume();
        EngineTimer.ClearAll();
        _host.Dispose();
        GameFiles.Source = _gameFiles;
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task The_camera_leaves_the_board_in_the_middle_of_the_surface()
    {
        //Arrange
        var token = TestContext.Current.CancellationToken;

        //Act
        await _game.StartNewPuzzleAsync(3, 5);
        await WaitForAsync(status => status.Rows == 5, token);
        await Task.Delay(100, token);

        //Assert - the scene has its margins from the board view, so the camera has to stay where it is
        _host.ViewManager.Views[0].Camera.PositionPx.Should().Be(System.Drawing.PointF.Empty);
    }

    [Fact]
    public async Task A_new_puzzle_replaces_one_that_is_being_shuffled()
    {
        //Arrange
        var token = TestContext.Current.CancellationToken;
        _game.Shuffle();
        await WaitForAsync(status => status.Phase == SliderPhase.Shuffling, token);

        //Act
        await _game.StartNewPuzzleAsync(3, 3);
        await WaitForAsync(status => status.Columns == 3, token);
        await Task.Delay(600, token);

        //Assert - nothing of the old shuffle has reached the new board
        _status.Phase.Should().Be(SliderPhase.Ready);
        _status.CorrectPieces.Should().Be(_status.TotalPieces);

        //and the new one can be shuffled to the end
        _game.Shuffle();
        await WaitForAsync(status => status.Phase == SliderPhase.Playing, token);
    }

    [Fact]
    public async Task A_loaded_puzzle_replaces_one_that_is_being_shuffled()
    {
        //Arrange
        var token = TestContext.Current.CancellationToken;
        var (path, board) = WriteShuffledPuzzle(TimeSpan.FromSeconds(90));
        _game.Shuffle();
        await WaitForAsync(status => status.Phase == SliderPhase.Shuffling, token);

        //Act
        var size = await _game.LoadAsync(path);
        await WaitForAsync(status => status.Columns == 5, token);
        await Task.Delay(600, token);

        //Assert
        size.Should().Be((5, 3));
        _status.Phase.Should().Be(SliderPhase.Playing);
        _status.CorrectPieces.Should().Be(board.CorrectPieces);
        _status.Elapsed.Should().BeGreaterThan(TimeSpan.FromSeconds(90));
    }

    [Fact]
    public async Task A_puzzle_is_saved_after_the_picker_has_closed()
    {
        //Arrange
        var token = TestContext.Current.CancellationToken;
        string path = Path.Combine(_folder, "My puzzle.slider");

        //Act
        string chosen = await _gate.ChooseAsync(() => PickAsync(path, TimeSpan.FromMilliseconds(200), token));
        await _game.SaveAsync(chosen).WaitAsync(_patience, token);

        //Assert
        SliderSave.ReadFrom(path).Columns.Should().Be(4);
        Engine.Instance.IsPaused.Should().BeFalse();
    }

    [Fact]
    public async Task A_puzzle_is_loaded_after_the_picker_has_closed()
    {
        //Arrange
        var token = TestContext.Current.CancellationToken;
        var (path, _) = WriteShuffledPuzzle(TimeSpan.Zero);

        //Act
        string chosen = await _gate.ChooseAsync(() => PickAsync(path, TimeSpan.FromMilliseconds(200), token));
        await _game.LoadAsync(chosen).WaitAsync(_patience, token);

        //Assert
        await WaitForAsync(status => status.Columns == 5, token);
    }

    [Fact]
    public async Task The_clock_stands_still_while_a_dialog_is_open()
    {
        //Arrange
        var token = TestContext.Current.CancellationToken;
        var (path, _) = WriteShuffledPuzzle(TimeSpan.Zero);
        await _game.LoadAsync(path);
        await WaitForAsync(status => status.Phase == SliderPhase.Playing, token);
        double before = Engine.Instance.TotalSecondsEngineRunning;
        double opened = 0;
        double closing = 0;

        //Act
        await _gate.ShowAsync(async () =>
        {
            opened = Engine.Instance.TotalSecondsEngineRunning;
            await Task.Delay(3000, token);
            closing = Engine.Instance.TotalSecondsEngineRunning;
        });

        //Assert
        closing.Should().Be(opened);
        var elapsed = _status.Elapsed;
        await WaitForAsync(status => status.Elapsed > elapsed, token);
        _status.Elapsed.Should().BeLessThan(elapsed + TimeSpan.FromSeconds(2));
        (Engine.Instance.TotalSecondsEngineRunning - before).Should().BeLessThan(2.5);
    }

    [Fact]
    public async Task A_shuffle_stops_behind_a_dialog_and_goes_on_after_it()
    {
        //Arrange - all the slides of this shuffle take less time than the dialog is open
        var token = TestContext.Current.CancellationToken;
        await _game.StartNewPuzzleAsync(3, 3);
        await WaitForAsync(status => status.Columns == 3, token);
        _game.Shuffle();
        await WaitForAsync(status => status.Phase == SliderPhase.Shuffling, token);

        //Act
        await _gate.ShowAsync(() => Task.Delay(3000, token));
        var phase = await ReadPhaseAsync(token);

        //Assert
        phase.Should().Be(SliderPhase.Shuffling);
        await WaitForAsync(status => status.Phase == SliderPhase.Playing, token);
    }

    private static async Task<string> PickAsync(string path, TimeSpan time, CancellationToken token)
    {
        await Task.Delay(time, token);
        return path;
    }

    private async Task WaitForAsync(Func<SliderStatus, bool> isReached, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(_patience);

        while (_status is not { } status || !isReached(status))
            await Task.Delay(10, timeout.Token);
    }

    //A puzzle that is being shuffled refuses to be saved, and it is asked on the engine thread.
    private async Task<SliderPhase> ReadPhaseAsync(CancellationToken token)
    {
        try
        {
            await _game.SaveAsync(Path.Combine(_folder, "phase.slider")).WaitAsync(_patience, token);
            return _status.Phase == SliderPhase.Shuffling ? SliderPhase.Playing : _status.Phase;
        }
        catch (InvalidOperationException)
        {
            return SliderPhase.Shuffling;
        }
    }

    private (string Path, SlidingPuzzle Board) WriteShuffledPuzzle(TimeSpan elapsed)
    {
        var board = new SlidingPuzzle(5, 3);
        _ = board.ShuffleSteps(30, new Random(7)).Count();
        var round = new SliderRound(board, () => 0, wasShuffled: true, elapsed: elapsed);
        string path = Path.Combine(_folder, "shuffled.slider");
        SliderSave.FromRound(round, picture: null).WriteTo(path);
        return (path, board);
    }

    private void WriteSilence(string name)
    {
        const int Rate = 8000;
        const int Bytes = Rate / 10 * sizeof(short);

        using var writer = new BinaryWriter(File.Create(Path.Combine(_folder, name)));
        writer.Write("RIFF"u8);
        writer.Write(36 + Bytes);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(Rate);
        writer.Write(Rate * sizeof(short));
        writer.Write((short)sizeof(short));
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(Bytes);
        writer.Write(new byte[Bytes]);
    }

    private sealed class UnseenSurface(int width, int height) : RenderSurfaceAdapterBase(width, height)
    {
        public override void Present(GfxImage bufferImage, GfxRectI bufferRect, GfxRect destRect)
        {
        }
    }

    /// <summary>Runs what is posted at once, so the reports of the game arrive in order.</summary>
    private sealed class ImmediateContext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object state) => d(state);
    }
}
