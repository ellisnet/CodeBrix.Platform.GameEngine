using System;
using System.Collections.Generic;
using System.Diagnostics;
using CodeBrix.GameEngine.Screens;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace CodeBrix.GameEngine.Host.Screens;

/// <summary>
/// Shows the screens of a game (introduction, pause, end) over its picture. Put it into the same cell of the page as the
/// surface or the 3D view of the game, after it, and set <see cref="Screens"/>.
/// </summary>
/// <remarks>
/// While no screen is open the view is collapsed and lets every click through. While one is open, the texts scroll when
/// the window is too small and the buttons stay in view. The buttons never take the keyboard focus from the game.
/// </remarks>
/// <example>
/// <code>
/// &lt;Grid&gt;
///     &lt;rendering:GameSurfaceCanvas x:Name="Surface" /&gt;
///     &lt;screens:GameScreenView x:Name="ScreenView" /&gt;
/// &lt;/Grid&gt;
///
/// ScreenView.Screens = new GameScreens(Engine.Instance);
/// ScreenView.Screens.Open(introduction);
/// </code>
/// </example>
public sealed partial class GameScreenView : Grid
{
    private const double ButtonSpacing = 14;

    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(15);

    private readonly DispatcherTimer _timer = new() { Interval = PollInterval };
    private readonly Dictionary<GameScreenButton, Button> _buttons = [];

    private GameScreens? _screens;
    private ScrollViewer? _scroller;
    private StackPanel? _buttonRow;
    private int _builtVersion = -1;
    private long _lastPoll;

    /// <summary>Creates the view.</summary>
    public GameScreenView()
    {
        Visibility = Visibility.Collapsed;
        _timer.Tick += OnTimerTick;
        Loaded += (_, _) => Update();
        Unloaded += (_, _) => _timer.Stop();
        SizeChanged += (_, _) => ArrangeButtons();
    }

    /// <summary>The dependency property of <see cref="Screens"/>.</summary>
    public static readonly DependencyProperty ScreensProperty = DependencyProperty.Register(
        nameof(Screens), typeof(GameScreens), typeof(GameScreenView),
        new PropertyMetadata(null, static (view, change) => ((GameScreenView)view).OnScreensChanged(change.NewValue as GameScreens)));

    /// <summary>Gets or sets the screens that the view shows; <see langword="null"/> for none.</summary>
    public GameScreens? Screens
    {
        get => (GameScreens?)GetValue(ScreensProperty);
        set => SetValue(ScreensProperty, value);
    }

    /// <summary>Gets the button on the page that stands for a button of the open screen, for tests.</summary>
    /// <param name="button">The button of the screen.</param>
    /// <returns>The button on the page.</returns>
    internal Button GetButton(GameScreenButton button) => _buttons[button];

    /// <summary>Gets what holds the buttons, for tests.</summary>
    internal StackPanel? ButtonRow => _buttonRow;

    private void OnScreensChanged(GameScreens? screens)
    {
        if (_screens is not null)
        {
            _screens.Changed -= OnChanged;
            _screens.Scrolled -= OnScrolled;
        }

        _screens = screens;
        _builtVersion = -1;
        if (_screens is not null)
        {
            _screens.Changed += OnChanged;
            _screens.Scrolled += OnScrolled;
        }

        Update();
    }

    // A change may come from the thread of the engine.
    private void OnChanged()
    {
        if (DispatcherQueue is { HasThreadAccess: false } queue)
            queue.TryEnqueue(Update);
        else
            Update();
    }

    private void Update()
    {
        var screens = _screens;
        var screen = screens?.Current;
        if (screens is null || screen is null)
        {
            _timer.Stop();
            Visibility = Visibility.Collapsed;
            Clear();
            screens?.Poll(0); // gives the keys back
            return;
        }

        var style = screen.Style ?? screens.Style;
        int version = screens.ContentVersion;
        if (version != _builtVersion)
        {
            _builtVersion = version;
            Build(screen, style);
        }

        foreach (var (model, button) in _buttons)
            Dress(button, model, style);

        Visibility = Visibility.Visible;
        if (!_timer.IsEnabled)
        {
            _lastPoll = Stopwatch.GetTimestamp();
            _timer.Start();
        }
    }

    private void OnTimerTick(object? sender, object e)
    {
        long now = Stopwatch.GetTimestamp();
        double elapsed = Stopwatch.GetElapsedTime(_lastPoll, now).TotalSeconds;
        _lastPoll = now;
        _screens?.Poll(elapsed);
    }

    private void OnScrolled(double distance) =>
        _scroller?.ChangeView(null, Math.Clamp(_scroller.VerticalOffset + distance, 0, _scroller.ScrollableHeight), null, true);

    private void Clear()
    {
        Children.Clear();
        _buttons.Clear();
        _scroller = null;
        _buttonRow = null;
        _builtVersion = -1;
    }

    private void Build(GameScreen screen, GameScreenStyle style)
    {
        int version = _builtVersion;
        Clear();
        _builtVersion = version;

        // Also a transparent brush catches the clicks, so that none reaches the game.
        Background = Brush(style.Shade);

        var texts = new StackPanel { Spacing = 10 };
        texts.Children.Add(CreateText(screen.Title, style, style.TitleSize, isHeading: true, isCentered: style.CentersTitle || screen.Placement == GameScreenPlacement.Bottom));
        if (!string.IsNullOrEmpty(screen.Subtitle))
            texts.Children.Add(CreateText(screen.Subtitle, style, style.LargeTextSize, isCentered: style.CentersTitle));
        foreach (var part in screen.Parts)
            AddPart(texts, part, style);

        _scroller = new ScrollViewer
        {
            Content = texts,
            IsTabStop = false,
            HorizontalScrollMode = ScrollMode.Disabled,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };

        var panel = new Grid { RowSpacing = 14 };
        panel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        panel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        panel.Children.Add(_scroller);

        var foot = CreateFoot(screen, style);
        SetRow(foot, 1);
        panel.Children.Add(foot);

        Children.Add(new Border
        {
            Background = Brush(style.Background),
            BorderBrush = Brush(style.Border),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(style.CornerRadius),
            Padding = new Thickness(34, 16, 34, 16),
            Margin = new Thickness(12),
            MaxWidth = screen.MaxWidth,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = screen.Placement == GameScreenPlacement.Bottom ? VerticalAlignment.Bottom : VerticalAlignment.Center,
            Child = panel,
        });
        ArrangeButtons();
    }

    private StackPanel CreateFoot(GameScreen screen, GameScreenStyle style)
    {
        var foot = new StackPanel { Spacing = 8 };
        _buttonRow = new StackPanel { Spacing = ButtonSpacing, HorizontalAlignment = HorizontalAlignment.Center };
        foreach (var model in screen.Buttons)
        {
            var button = CreateButton(model, style);
            _buttons[model] = button;
            _buttonRow.Children.Add(button);
        }

        foot.Children.Add(_buttonRow);
        if (!string.IsNullOrEmpty(screen.ButtonsHint))
            foot.Children.Add(CreateText(screen.ButtonsHint, style, style.TextSize, isCentered: true));
        return foot;
    }

    private Button CreateButton(GameScreenButton model, GameScreenStyle style)
    {
        var button = new Button
        {
            FontSize = style.LargeTextSize,
            Padding = new Thickness(26, 10, 26, 10),
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(style.ButtonCornerRadius),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            IsTabStop = false,
            AllowFocusOnInteraction = false,
        };
        if (style.FontFamily is not null)
            button.FontFamily = new FontFamily(style.FontFamily);

        // The template of the button takes these for the pointer over it and for the press.
        var text = Brush(style.ButtonText);
        button.Foreground = text;
        button.Resources["ButtonForegroundPointerOver"] = text;
        button.Resources["ButtonForegroundPressed"] = text;
        button.Resources["ButtonBackgroundPointerOver"] = Brush(style.PointedButton);
        button.Resources["ButtonBackgroundPressed"] = Brush(style.PressedButton);
        button.Click += (_, _) => _screens?.Press(model);
        return button;
    }

    private void Dress(Button button, GameScreenButton model, GameScreenStyle style)
    {
        bool isPressed = ReferenceEquals(_screens?.PressedButton, model);
        bool isSelected = _buttons.Count > 1 && ReferenceEquals(_screens?.SelectedButton, model);
        var line = Brush(isSelected ? style.Selection : System.Drawing.Color.Transparent);
        button.Content = model.Text;
        button.Background = Brush(isPressed ? style.PressedButton : model.IsSecondary ? style.SecondaryButton : style.Button);
        button.BorderBrush = line;
        button.Resources["ButtonBorderBrushPointerOver"] = line;
        button.Resources["ButtonBorderBrushPressed"] = line;
    }

    // A row that is wider than the window becomes a column.
    private void ArrangeButtons()
    {
        if (_buttonRow is null || _screens?.Current is not { } screen)
            return;

        bool isColumn = screen.ButtonsInColumn;
        if (!isColumn && ActualWidth > 0)
        {
            double width = ButtonSpacing * Math.Max(0, _buttons.Count - 1);
            foreach (var button in _buttons.Values)
            {
                button.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
                width += button.DesiredSize.Width;
            }

            const double edges = 2 * (34 + 1);
            isColumn = width > Math.Min(ActualWidth - 24, screen.MaxWidth) - edges;
        }

        _buttonRow.Orientation = isColumn ? Orientation.Vertical : Orientation.Horizontal;
    }

    private static void AddPart(StackPanel texts, GameScreenPart part, GameScreenStyle style)
    {
        switch (part)
        {
            case GameScreenText text:
                texts.Children.Add(CreateText(text.Text, style, text.IsCentered ? style.LargeTextSize : style.TextSize, isCentered: text.IsCentered));
                break;

            case GameScreenSection section:
                texts.Children.Add(CreateText(section.Heading, style, style.HeadingSize, isHeading: true));
                foreach (string paragraph in section.Paragraphs)
                    texts.Children.Add(CreateText(paragraph, style, style.TextSize));
                break;

            case GameControlsTable table:
                texts.Children.Add(CreateTable(table, style));
                break;
        }
    }

    private static Grid CreateTable(GameControlsTable table, GameScreenStyle style)
    {
        var grid = new Grid { RowSpacing = 2, ColumnSpacing = 18 };
        foreach (double share in new[] { 1.2, 1, 1 })
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(share, GridUnitType.Star) });

        AddRow([table.ActionHeading, table.ControllerHeading, table.KeyboardHeading], isHeading: true);
        foreach (var row in table.Rows)
            AddRow([row.Action, row.Controller, row.Keyboard], isHeading: false);
        return grid;

        void AddRow(string[] cells, bool isHeading)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            for (int column = 0; column < cells.Length; column++)
            {
                var cell = CreateText(cells[column], style, isHeading ? style.HeadingSize : style.TextSize, isHeading);
                SetColumn(cell, column);
                SetRow(cell, grid.RowDefinitions.Count - 1);
                grid.Children.Add(cell);
            }
        }
    }

    private static TextBlock CreateText(string text, GameScreenStyle style, double size, bool isHeading = false, bool isCentered = false)
    {
        var block = new TextBlock
        {
            Text = text,
            FontSize = size,
            Foreground = Brush(isHeading ? style.Heading : style.Text),
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = isCentered ? TextAlignment.Center : TextAlignment.Left,
        };
        if (isHeading)
            block.FontWeight = FontWeights.SemiBold;
        if (style.FontFamily is not null)
            block.FontFamily = new FontFamily(style.FontFamily);
        return block;
    }

    private static SolidColorBrush Brush(System.Drawing.Color color) => new(Windows.UI.Color.FromArgb(color.A, color.R, color.G, color.B));
}
