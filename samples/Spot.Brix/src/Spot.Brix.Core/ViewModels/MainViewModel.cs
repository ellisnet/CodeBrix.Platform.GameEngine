using CodeBrix.GameEngine;
using CodeBrix.GameEngine.Host.Rendering;
using CodeBrix.Platform.Simple;
using Microsoft.Extensions.Logging;
using Spot.Brix.Game;
using System;
using System.Diagnostics;
using System.Threading.Tasks;

namespace Spot.Brix.ViewModels;

public interface IManageGameCanvas
{
    void CanvasFirstStart(GameSurfaceCanvas canvas);
}

/// <summary>
/// Implemented by the page that can put the dialogs on screen. The view model owns the choices; the page
/// owns the XAML.
/// </summary>
public interface IShowGameDialogs
{
    /// <summary>
    /// Shows the New Game dialog and waits for the player to start or cancel.
    /// </summary>
    /// <param name="viewModel">The choices to show, and the ones the player edits.</param>
    /// <returns>
    /// The options to start a game with, or <see langword="null"/> when the player cancelled.
    /// </returns>
    Task<NewGameOptions> ShowNewGameDialogAsync(NewGameViewModel viewModel);

    /// <summary>
    /// Shows the How to Play dialog and waits until the player closes it.
    /// </summary>
    /// <returns>A task that ends when the dialog is closed.</returns>
    Task ShowHowToPlayDialogAsync();
}

[Microsoft.UI.Xaml.Data.Bindable]
public class MainViewModel : SimpleViewModel, IManageGameCanvas
{
    private SpotBrixGameHost _host;
    private SpotSettings _settings;
    private readonly Task _settingsLoaded = Task.CompletedTask;
    private IShowGameDialogs _dialogHost;

    //One dialog at a time, and the game (with its music) stands still while it is on screen.
    private readonly GameDialogGate _dialogGate = new(
        () => Engine.Instance.IsRunning,
        () => Engine.Instance.IsPaused,
        () => Engine.Instance.Pause(),
        () => Engine.Instance.Resume());

    public MainViewModel()
    {
        if (IsDesignMode(true)) { return; } //Leave as the first line of constructor

        Debug.WriteLine("Main view model startup.");

        //Seed the toggles from the saved options. The backing fields are set directly: going through
        //the property setters here would write every default straight back to the configuration file.
        _settingsLoaded = LoadSettingsAsync();
    }

    private async Task LoadSettingsAsync()
    {
        _settings = await SpotSettings.LoadAsync(Engine.Instance.Storage);
        _musicEnabled = _settings.MusicEnabled;
        _soundEffectsEnabled = _settings.SoundEffectsEnabled;
        _jiggleEnabled = _settings.JiggleEnabled;
        _cloudsEnabled = _settings.CloudsEnabled;
        _gpuAccelerationEnabled = _settings.GpuAccelerationEnabled;

        //The folder this sample uses answers at once, before the page binds. A slower storage would answer after that.
        NotifyPropertyChanged(nameof(MusicEnabled));
        NotifyPropertyChanged(nameof(SoundEffectsEnabled));
        NotifyPropertyChanged(nameof(JiggleEnabled));
        NotifyPropertyChanged(nameof(CloudsEnabled));
        NotifyPropertyChanged(nameof(GpuAccelerationEnabled));
    }

    #region | Bindable properties |

    //Only a change is written. The options must not be saved over the kept ones because the page sets what is there
    //already, above all when they could not be read.

    private bool _musicEnabled = true;
    public bool MusicEnabled
    {
        get => _musicEnabled;
        set
        {
            if (value == _musicEnabled)
                return;

            SetProperty(ref _musicEnabled, value);
            Persist(s => s.MusicEnabled = value);
            _host?.SetMusicEnabled(value);
        }
    }

    private bool _soundEffectsEnabled = true;
    public bool SoundEffectsEnabled
    {
        get => _soundEffectsEnabled;
        set
        {
            if (value == _soundEffectsEnabled)
                return;

            SetProperty(ref _soundEffectsEnabled, value);
            Persist(s => s.SoundEffectsEnabled = value);
            _host?.SetSoundEffectsEnabled(value);
        }
    }

    private bool _jiggleEnabled = true;
    public bool JiggleEnabled
    {
        get => _jiggleEnabled;
        set
        {
            if (value == _jiggleEnabled)
                return;

            SetProperty(ref _jiggleEnabled, value);
            Persist(s => s.JiggleEnabled = value);
            _host?.SetJiggleEnabled(value);
        }
    }

    private bool _cloudsEnabled = true;
    public bool CloudsEnabled
    {
        get => _cloudsEnabled;
        set
        {
            if (value == _cloudsEnabled)
                return;

            SetProperty(ref _cloudsEnabled, value);
            Persist(s => s.CloudsEnabled = value);
            _host?.SetCloudsEnabled(value);
        }
    }

    private bool _gpuAccelerationEnabled;

    /// <summary>
    /// Gets or sets whether the game surface renders on the GPU. The render tier is chosen when the
    /// canvas is first used, so a change here only takes effect the next time the sample is started.
    /// </summary>
    public bool GpuAccelerationEnabled
    {
        get => _gpuAccelerationEnabled;
        set
        {
            if (value == _gpuAccelerationEnabled)
                return;

            SetProperty(ref _gpuAccelerationEnabled, value);
            Persist(s => s.GpuAccelerationEnabled = value);
        }
    }

    /// <summary>
    /// Gets the model the New Game dialog binds to. It is kept for the life of the page so the dialog
    /// reopens on the previous game's choices.
    /// </summary>
    public NewGameViewModel NewGame { get; } = new();

    #endregion

    #region | Commands and their implementations |

    private SimpleCommand _newGameCommand;
    public SimpleCommand NewGameCommand => (_newGameCommand ??= new SimpleCommand((Func<object, Task>)(_ => ShowNewGameDialogAsync())));

    /// <summary>
    /// Puts the New Game dialog on screen and, if the player starts a game, hands the choices to the
    /// game host on the engine thread.
    /// </summary>
    private async Task ShowNewGameDialogAsync()
    {
        if (_host is null)
            return;

        if (_dialogHost is null)
        {
            //No page is wired up to show the dialog (design time, or a host without one): fall back to
            //the host's built-in quick game so the sample still starts.
            _host.StartDefaultGame();
            return;
        }

        try
        {
            await _dialogGate.ShowAsync(ShowNewGameDialogAndStartAsync);
        }
        catch (Exception ex)
        {
            //This runs fire-and-forget from the game surface, so nothing else would report a failure.
            Engine.Logger.LogError(ex, "The Spot.Brix New Game dialog failed.");
        }
    }

    private async Task ShowNewGameDialogAndStartAsync()
    {
        Engine.Logger.LogInformation("Spot.Brix New Game dialog opening.");

        var options = await _dialogHost.ShowNewGameDialogAsync(NewGame);

        if (options is null)
        {
            Engine.Logger.LogInformation("Spot.Brix New Game dialog cancelled.");
            return;
        }

        Engine.Logger.LogInformation("Spot.Brix New Game dialog accepted: {0}x{1}, {2} player(s).",
            options.BoardWidth, options.BoardHeight, options.PlayerCount);

        //The game is still paused here. The request waits for the engine thread, which takes it up first
        //thing when the game goes on, before anything of the last game can move.
        _host.StartNewGameOnEngineThread(options);
    }

    private SimpleCommand _howToPlayCommand;

    /// <summary>
    /// Gets the command that explains the rules.
    /// </summary>
    public SimpleCommand HowToPlayCommand => (_howToPlayCommand ??= new SimpleCommand((Func<Task>)ShowHowToPlayDialogAsync));

    private async Task ShowHowToPlayDialogAsync()
    {
        if (_dialogHost is null)
            return;

        try
        {
            await _dialogGate.ShowAsync(_dialogHost.ShowHowToPlayDialogAsync);
        }
        catch (Exception ex)
        {
            Engine.Logger.LogError(ex, "The Spot.Brix How to Play dialog failed.");
        }
    }

    #endregion

    #region | IManageGameCanvas implementation |

    /// <summary>
    /// Supplies the page that shows the dialogs. Called from the page's DataContextChanged handler, before
    /// the canvas starts.
    /// </summary>
    /// <param name="dialogHost">The page that can show the dialogs.</param>
    public void SetDialogHost(IShowGameDialogs dialogHost) => _dialogHost = dialogHost;

    public async void CanvasFirstStart(GameSurfaceCanvas canvas)
    {
        await _settingsLoaded;

        //The render tier has to be chosen before anything touches canvas.Host, which the game host does
        //as soon as it is constructed.
        canvas.UseGpuRendering = _gpuAccelerationEnabled;

        //The game is laid out for a picture of one size. The canvas fits that picture into the window and
        //takes the position of a click back through the same scale, so the window can have any size.
        canvas.SetRenderResolution(SpotBoardLayout.PictureSize.Width, SpotBoardLayout.PictureSize.Height);

        _host = new SpotBrixGameHost(canvas);
        _host.NewGameRequested += OnNewGameRequested;
        Engine.Instance.Resumed += _dialogGate.OnGameResumed;

        //Apply the saved toggle states before Initialize(), so the post-splash start-up already knows
        //whether the music should play.
        _host.SetMusicEnabled(_musicEnabled);
        _host.SetSoundEffectsEnabled(_soundEffectsEnabled);
        _host.SetJiggleEnabled(_jiggleEnabled);
        _host.SetCloudsEnabled(_cloudsEnabled);

        //The engine reads the same configuration file the options are saved in; pass the absolute path
        //so both sides use the copy next to the executable rather than one in the working directory.
        //Information keeps the sample's own milestones (splash, new game, game over) in the console
        //without the per-move detail the engine logs at Debug.
        _host.Initialize(configPath: _settings.EngineConfigPath, logLevel: LogLevel.Information);
    }

    private void OnNewGameRequested() => _ = ShowNewGameDialogAsync();

    #endregion

    private async void Persist(Action<SpotSettings> write)
    {
        if (_settings is null)
            return;

        try
        {
            write(_settings);
            await _settings.SaveAsync(Engine.Instance.Storage);
        }
        catch (Exception ex)
        {
            //A read-only working folder must not break the toggle itself.
            Engine.Logger.LogWarning(ex, "Spot.Brix could not save its options.");
        }
    }
}
