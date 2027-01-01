using CodeBrix.GameEngine;
using CodeBrix.GameEngine.Host;
using CodeBrix.GameEngine.Host.Input.Gamepad;
using CodeBrix.Platform.Simple;
using EffectsDemo.Game.Hosting;
using EffectsDemo.Game.Play;
using EffectsDemo.Game.Scene;
using EffectsDemo.Game.Settings;
using EffectsDemo.Game.Tour;
using Microsoft.UI.Xaml;
using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace EffectsDemo.ViewModels;

/// <summary>Implemented by the view model that runs the demo; the page tells it what the pointer does.</summary>
public interface IRunDemo
{
    /// <summary>Starts the demo. The page calls this once, when it is loaded.</summary>
    /// <param name="keyboard">The element that has the keyboard focus.</param>
    void StartDemo(UIElement keyboard);

    /// <summary>Notes that somebody is there; the tour ends.</summary>
    void Touch();

    /// <summary>Turns the camera with the pointer.</summary>
    /// <param name="x">How far the pointer went to the right, in effective pixels.</param>
    /// <param name="y">How far it went down.</param>
    void Drag(double x, double y);

    /// <summary>Moves the camera nearer, or away below 0.</summary>
    /// <param name="notches">How many notches the wheel was turned.</param>
    void Wheel(double notches);

    /// <summary>Called when another line of the panel is marked, so that the page can bring it into view.</summary>
    event Action<int> LineMarked;
}

/// <summary>The view model of the main page. It owns the demo and shows what it reports.</summary>
[Microsoft.UI.Xaml.Data.Bindable]
public class MainViewModel : SimpleViewModel, IRunDemo
{
    private const float DragSpeed = 0.006f;

    private readonly DemoSession _session;
    private int _marked;

    /// <summary>Initializes a new instance of the <see cref="MainViewModel"/> class.</summary>
    public MainViewModel()
    {
        if (IsDesignMode(true)) { return; } //Leave as the first line of constructor

        Debug.WriteLine("Main view model startup.");

        _session = new DemoSession(Show);
        var rows = new List<PanelRow>();
        foreach (PanelItem item in Panel.Items)
        {
            bool isFirst = rows.Count == 0 || rows[^1].Heading != item.Group;
            rows.Add(new PanelRow(item, isFirst, (line, value) => _session.Do(rules => rules.Set(line, value)), line => _session.Do(rules => rules.Press(line))));
        }

        Rows = rows;
    }

    /// <inheritdoc />
    public event Action<int> LineMarked;

    #region | Bindable properties |

    /// <summary>Gets the picture.</summary>
    public EffectsScene Scene => _session?.Scene;

    /// <summary>Gets the lines of the panel.</summary>
    public IReadOnlyList<PanelRow> Rows { get; } = [];

    private bool _isPictureStill;

    /// <summary>Gets whether the picture rests: nobody sees it while the window is minimized.</summary>
    public bool IsPictureStill
    {
        get => _isPictureStill;
        private set => SetProperty(ref _isPictureStill, value);
    }

    private Visibility _panelVisibility = Visibility.Collapsed;

    /// <summary>Gets whether the panel is on the screen.</summary>
    public Visibility PanelVisibility
    {
        get => _panelVisibility;
        private set => SetEnumProperty(ref _panelVisibility, value);
    }

    private Visibility _hiddenVisibility = Visibility.Collapsed;

    /// <summary>Gets whether the button that brings the panel back is on the screen.</summary>
    public Visibility HiddenVisibility
    {
        get => _hiddenVisibility;
        private set => SetEnumProperty(ref _hiddenVisibility, value);
    }

    private Visibility _tourVisibility = Visibility.Collapsed;

    /// <summary>Gets whether the words of the tour are on the screen.</summary>
    public Visibility TourVisibility
    {
        get => _tourVisibility;
        private set => SetEnumProperty(ref _tourVisibility, value);
    }

    private string _tourTitle = "";

    /// <summary>Gets what the picture of the tour is called.</summary>
    public string TourTitle
    {
        get => _tourTitle;
        private set => SetProperty(ref _tourTitle, value);
    }

    private string _tourText = "";

    /// <summary>Gets what to look at in it.</summary>
    public string TourText
    {
        get => _tourText;
        private set => SetProperty(ref _tourText, value);
    }

    private string _tourNumber = "";

    /// <summary>Gets which picture of the tour it is.</summary>
    public string TourNumber
    {
        get => _tourNumber;
        private set => SetProperty(ref _tourNumber, value);
    }

    private string _frameRateText = "";

    /// <summary>Gets how many pictures are drawn in a second.</summary>
    public string FrameRateText
    {
        get => _frameRateText;
        private set => SetProperty(ref _frameRateText, value);
    }

    private string _cameraHelp = "";

    /// <summary>Gets how the camera is moved.</summary>
    public string CameraHelp
    {
        get => _cameraHelp;
        private set => SetProperty(ref _cameraHelp, value);
    }

    private string _linesHelp = "";

    /// <summary>Gets how the lines of the panel are used.</summary>
    public string LinesHelp
    {
        get => _linesHelp;
        private set => SetProperty(ref _linesHelp, value);
    }

    private string _actionsHelp = "";

    /// <summary>Gets what else there is to press.</summary>
    public string ActionsHelp
    {
        get => _actionsHelp;
        private set => SetProperty(ref _actionsHelp, value);
    }

    private string _hideText = "";

    /// <summary>Gets the words on the button that hides the panel.</summary>
    public string HideText
    {
        get => _hideText;
        private set => SetProperty(ref _hideText, value);
    }

    private string _showText = "";

    /// <summary>Gets the words on the button that brings the panel back.</summary>
    public string ShowText
    {
        get => _showText;
        private set => SetProperty(ref _showText, value);
    }

    #endregion

    #region | Commands and their implementations |

    private SimpleCommand _togglePanelCommand;

    /// <summary>Gets the command that hides the panel and brings it back.</summary>
    public SimpleCommand TogglePanelCommand => (_togglePanelCommand ??= new SimpleCommand(() => _session.Do(rules => rules.TogglePanel())));

    #endregion

    #region | IRunDemo implementation |

    /// <inheritdoc />
    public void StartDemo(UIElement keyboard)
    {
        Engine engine = Engine.Instance;
        engine.Paused += () => engine.UiDispatcher?.Post(() => IsPictureStill = engine.IsPaused);
        engine.Resumed += () => engine.UiDispatcher?.Post(() => IsPictureStill = engine.IsPaused);
        engine.InitializeCodeBrixKeyboardAdapter(keyboard);
        engine.InitializeSdlGamepadManager();
        _session.Start();
    }

    /// <inheritdoc />
    public void Touch() => _session.Do(rules => rules.Touch());

    // The place goes with the pointer, so the camera goes the other way.
    /// <inheritdoc />
    public void Drag(double x, double y) => _session.Do(rules => rules.Turn((float)-x * DragSpeed, (float)y * DragSpeed));

    /// <inheritdoc />
    public void Wheel(double notches) => _session.Do(rules => rules.MoveNearer((float)notches * 0.12f));

    #endregion

    private void Show(DemoDisplay display)
    {
        PanelVisibility = GetVisibility(display.IsPanelVisible);
        HiddenVisibility = GetVisibility(!display.IsPanelVisible && !display.IsTour);
        TourVisibility = GetVisibility(display.IsTour);
        CameraHelp = display.Help.Camera;
        LinesHelp = display.Help.Lines;
        ActionsHelp = display.Help.Actions;
        HideText = $"Hide ({display.Help.PanelKey})";
        ShowText = $"Show the panel ({display.Help.PanelKey})";
        FrameRateText = $"{display.FrameRate} pictures per second";
        if (display.IsTour)
        {
            TourStep step = TourPlan.Steps[display.TourStep];
            TourTitle = step.Title;
            TourText = step.Text;
            TourNumber = $"Show me all: picture {display.TourStep + 1} of {TourPlan.Steps.Count}";
            return;
        }

        for (int index = 0; index < Rows.Count; index++)
            Rows[index].Show(display.Settings, index == display.Selected);
        if (_marked != display.Selected)
        {
            _marked = display.Selected;
            LineMarked?.Invoke(_marked);
        }
    }
}
