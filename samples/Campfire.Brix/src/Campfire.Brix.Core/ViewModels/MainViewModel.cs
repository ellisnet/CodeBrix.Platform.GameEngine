using Campfire.Brix.Game.Play;
using Campfire.Brix.Hosting;
using Campfire.Brix.Rendering;
using CodeBrix.Platform.GameEngine;
using CodeBrix.Platform.Simple;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Windows.UI;

namespace Campfire.Brix.ViewModels;

/// <summary>Implemented by the view model that runs the game.</summary>
public interface IRunGame
{
    /// <summary>Starts the game. The page calls this once, when it is loaded.</summary>
    /// <param name="keyboard">The element that has the keyboard focus while the game is played.</param>
    void StartGame(UIElement keyboard);
}

/// <summary>
/// The view model of the main page. It owns the game session and the renderer, and shows what the session reports.
/// </summary>
[Microsoft.UI.Xaml.Data.Bindable]
public class MainViewModel : SimpleViewModel, IRunGame
{
    private const int FireBarLength = 170;
    private const string StartButtonsText = "Click the button, press A on the controller, or press Enter.";
    private const string PauseButtonsText = "Go on: A on the controller, or Enter. New game: Y on the controller, or R.";

    private static readonly Brush GoodFire = new SolidColorBrush(Color.FromArgb(255, 255, 160, 50));
    private static readonly Brush LowFire = new SolidColorBrush(Color.FromArgb(255, 255, 80, 60));

    private readonly SceneFeed _feed = new();

    /// <summary>Initializes a new instance of the <see cref="MainViewModel"/> class.</summary>
    public MainViewModel()
    {
        if (IsDesignMode(true)) { return; } //Leave as the first line of constructor

        Debug.WriteLine("Main view model startup.");

        Session = new CampfireSession(_feed, Show);
        Renderer = new CampfireSceneRenderer(_feed);
        Friends = Enum.GetValues<AnimalKind>().Select(kind => new FriendMark(kind)).ToList();
    }

    /// <summary>Gets the running game.</summary>
    public CampfireSession Session { get; }

    #region | Bindable properties |

    /// <summary>Gets the renderer of the 3D picture.</summary>
    public CampfireSceneRenderer Renderer { get; }

    /// <summary>Gets the five friends.</summary>
    public IReadOnlyList<FriendMark> Friends { get; } = [];

    private bool _isPictureStill;

    /// <summary>Gets whether the picture rests: nobody sees it while the window is minimized.</summary>
    public bool IsPictureStill
    {
        get => _isPictureStill;
        private set => SetProperty(ref _isPictureStill, value);
    }

    private int _fireLength;

    /// <summary>Gets the length of the bar that shows the strength of the fire.</summary>
    public int FireLength
    {
        get => _fireLength;
        private set => SetProperty(ref _fireLength, value);
    }

    private Brush _fireBrush = GoodFire;

    /// <summary>Gets the colour of that bar.</summary>
    public Brush FireBrush
    {
        get => _fireBrush;
        private set => SetProperty(ref _fireBrush, value);
    }

    private string _fireText = "";

    /// <summary>Gets the strength of the fire in words.</summary>
    public string FireText
    {
        get => _fireText;
        private set => SetProperty(ref _fireText, value);
    }

    private string _woodText = "";

    /// <summary>Gets how much wood the fox carries.</summary>
    public string WoodText
    {
        get => _woodText;
        private set => SetProperty(ref _woodText, value);
    }

    private string _homeText = "";

    /// <summary>Gets how many friends are at the camp.</summary>
    public string HomeText
    {
        get => _homeText;
        private set => SetProperty(ref _homeText, value);
    }

    private string _campText = "";

    /// <summary>Gets how far away the camp is.</summary>
    public string CampText
    {
        get => _campText;
        private set => SetProperty(ref _campText, value);
    }

    private int _campAngle;

    /// <summary>Gets where the camp is, in degrees clockwise from straight ahead.</summary>
    public int CampAngle
    {
        get => _campAngle;
        private set => SetProperty(ref _campAngle, value);
    }

    private string _hint = "";

    /// <summary>Gets what the player can do now.</summary>
    public string Hint
    {
        get => _hint;
        private set
        {
            SetProperty(ref _hint, value);
            HintVisibility = GetVisibility(value.Length > 0);
        }
    }

    private string _message = "";

    /// <summary>Gets what just happened.</summary>
    public string Message
    {
        get => _message;
        private set
        {
            SetProperty(ref _message, value);
            MessageVisibility = GetVisibility(value.Length > 0);
        }
    }

    private Visibility _hintVisibility = Visibility.Collapsed;

    /// <summary>Gets whether there is a hint.</summary>
    public Visibility HintVisibility
    {
        get => _hintVisibility;
        private set => SetEnumProperty(ref _hintVisibility, value);
    }

    private Visibility _messageVisibility = Visibility.Collapsed;

    /// <summary>Gets whether there is a message.</summary>
    public Visibility MessageVisibility
    {
        get => _messageVisibility;
        private set => SetEnumProperty(ref _messageVisibility, value);
    }

    private Visibility _displayVisibility = Visibility.Collapsed;

    /// <summary>Gets whether the display of the running game is on screen.</summary>
    public Visibility DisplayVisibility
    {
        get => _displayVisibility;
        private set => SetEnumProperty(ref _displayVisibility, value);
    }

    private Visibility _instructionsVisibility = Visibility.Visible;

    /// <summary>Gets whether the instructions are on screen.</summary>
    public Visibility InstructionsVisibility
    {
        get => _instructionsVisibility;
        private set => SetEnumProperty(ref _instructionsVisibility, value);
    }

    private Visibility _storyVisibility = Visibility.Visible;

    /// <summary>Gets whether the instructions begin with the story: only before the first game.</summary>
    public Visibility StoryVisibility
    {
        get => _storyVisibility;
        private set => SetEnumProperty(ref _storyVisibility, value);
    }

    private Visibility _pauseVisibility = Visibility.Collapsed;

    /// <summary>Gets whether the instructions were opened during a game.</summary>
    public Visibility PauseVisibility
    {
        get => _pauseVisibility;
        private set => SetEnumProperty(ref _pauseVisibility, value);
    }

    private Visibility _endVisibility = Visibility.Collapsed;

    /// <summary>Gets whether the end screen is on screen.</summary>
    public Visibility EndVisibility
    {
        get => _endVisibility;
        private set => SetEnumProperty(ref _endVisibility, value);
    }

    private string _startText = "Start the game";

    /// <summary>Gets the words on the button of the instructions.</summary>
    public string StartText
    {
        get => _startText;
        private set => SetProperty(ref _startText, value);
    }

    private string _buttonsText = StartButtonsText;

    /// <summary>Gets what can be pressed instead of the buttons of the instructions.</summary>
    public string ButtonsText
    {
        get => _buttonsText;
        private set => SetProperty(ref _buttonsText, value);
    }

    private string _endTitle = "";

    /// <summary>Gets the title of the end screen.</summary>
    public string EndTitle
    {
        get => _endTitle;
        private set => SetProperty(ref _endTitle, value);
    }

    private string _endText = "";

    /// <summary>Gets the text of the end screen.</summary>
    public string EndText
    {
        get => _endText;
        private set => SetProperty(ref _endText, value);
    }

    #endregion

    #region | Commands and their implementations |

    private SimpleCommand _confirmCommand;

    /// <summary>Gets the command that starts the game, goes on with it, or plays again.</summary>
    public SimpleCommand ConfirmCommand => (_confirmCommand ??= new SimpleCommand(() => Session.PressConfirm()));

    private SimpleCommand _restartCommand;

    /// <summary>Gets the command that begins a new game from the instructions.</summary>
    public SimpleCommand RestartCommand => (_restartCommand ??= new SimpleCommand(() => Session.PressRestart()));

    #endregion

    #region | IRunGame implementation |

    /// <inheritdoc />
    public void StartGame(UIElement keyboard)
    {
        Engine.Instance.Paused += () => Engine.Instance.UiDispatcher?.Post(() => IsPictureStill = Engine.Instance.IsPaused);
        Engine.Instance.Resumed += () => Engine.Instance.UiDispatcher?.Post(() => IsPictureStill = Engine.Instance.IsPaused);
        Session.Start(keyboard);
    }

    #endregion

    private void Show(GameDisplay display)
    {
        DisplayVisibility = GetVisibility(display.Phase == GamePhase.Playing);
        InstructionsVisibility = GetVisibility(display.Phase is GamePhase.Introduction or GamePhase.Help);
        StoryVisibility = GetVisibility(display.Phase != GamePhase.Help);
        PauseVisibility = GetVisibility(display.Phase == GamePhase.Help);
        EndVisibility = GetVisibility(display.Phase is GamePhase.Won or GamePhase.Lost);
        StartText = display.Phase == GamePhase.Help ? "Go on" : "Start the game";
        ButtonsText = display.Phase == GamePhase.Help ? PauseButtonsText : StartButtonsText;
        EndTitle = display.Phase == GamePhase.Won ? "Everyone is home!" : "The fire went out";
        EndText = display.EndText;

        FireLength = FireBarLength * display.FirePercent / 100;
        FireBrush = display.IsFireLow ? LowFire : GoodFire;
        FireText = "Fire: " + display.FireText;
        WoodText = display.WoodCarried == 0 ? "Wood: none" : $"Wood: {display.WoodCarried} on your back";
        HomeText = $"Friends home: {display.FriendsHome} of {Friends.Count}";
        CampText = display.CampDistance <= 7 ? "You are at the camp" : $"Camp: {display.CampDistance} steps away";
        CampAngle = display.CampAngle;
        Hint = display.Hint;
        Message = display.Message;
        foreach (FriendMark friend in Friends)
            friend.Show(display);
    }
}
