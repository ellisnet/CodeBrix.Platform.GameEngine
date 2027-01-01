using Campfire.Brix.Game.Play;
using Campfire.Brix.Hosting;
using Campfire.Brix.Rendering;
using CodeBrix.GameEngine;
using CodeBrix.GameEngine.Graphics3D;
using CodeBrix.GameEngine.Host;
using CodeBrix.GameEngine.Host.Input.Gamepad;
using CodeBrix.GameEngine.Screens;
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
/// The view model of the main page. It owns the game session and the 3D scene, and shows what the session reports.
/// </summary>
[Microsoft.UI.Xaml.Data.Bindable]
public class MainViewModel : SimpleViewModel, IRunGame
{
    private const int FireBarLength = 170;

    private static readonly Brush GoodFire = new SolidColorBrush(Color.FromArgb(255, 255, 160, 50));
    private static readonly Brush LowFire = new SolidColorBrush(Color.FromArgb(255, 255, 80, 60));

    /// <summary>Initializes a new instance of the <see cref="MainViewModel"/> class.</summary>
    public MainViewModel()
    {
        if (IsDesignMode(true)) { return; } //Leave as the first line of constructor

        Debug.WriteLine("Main view model startup.");

        var feed = new StepFeed<GameSnapshot>();
        Session = new CampfireSession(feed, Show);
        Screens = Session.Screens;
        Scene = new CampfireScene(feed);
        Friends = Enum.GetValues<AnimalKind>().Select(kind => new FriendMark(kind)).ToList();
    }

    /// <summary>Gets the running game.</summary>
    public CampfireSession Session { get; }

    #region | Bindable properties |

    /// <summary>Gets the 3D picture of the game.</summary>
    public CampfireScene Scene { get; }

    /// <summary>Gets the instructions, the pause and the end of a game.</summary>
    public GameScreens Screens { get; }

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

    private string _helpText = "";

    /// <summary>Gets how to open the instructions.</summary>
    public string HelpText
    {
        get => _helpText;
        private set => SetProperty(ref _helpText, value);
    }

    #endregion

    #region | IRunGame implementation |

    /// <inheritdoc />
    public async void StartGame(UIElement keyboard)
    {
        Engine.Instance.Paused += () => Engine.Instance.UiDispatcher?.Post(() => IsPictureStill = Engine.Instance.IsPaused);
        Engine.Instance.Resumed += () => Engine.Instance.UiDispatcher?.Post(() => IsPictureStill = Engine.Instance.IsPaused);
        Engine.Instance.InitializeCodeBrixKeyboardAdapter(keyboard);
        Engine.Instance.InitializeSdlGamepadManager();
        await Session.StartAsync();
    }

    #endregion

    private void Show(GameDisplay display)
    {
        DisplayVisibility = GetVisibility(display.Phase == GamePhase.Playing);
        FireLength = FireBarLength * display.FirePercent / 100;
        FireBrush = display.IsFireLow ? LowFire : GoodFire;
        FireText = "Fire: " + display.FireText;
        WoodText = display.WoodCarried == 0 ? "Wood: none" : $"Wood: {display.WoodCarried} on your back";
        HomeText = $"Friends home: {display.FriendsHome} of {Friends.Count}";
        CampText = display.CampDistance <= 7 ? "You are at the camp" : $"Camp: {display.CampDistance} steps away";
        CampAngle = display.CampAngle;
        Hint = display.Hint;
        Message = display.Message;
        HelpText = display.HelpText;
        foreach (FriendMark friend in Friends)
            friend.Show(display);
    }
}
