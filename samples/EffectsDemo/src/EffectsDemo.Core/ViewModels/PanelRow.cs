using CodeBrix.Platform.Simple;
using EffectsDemo.Game.Settings;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using System;
using System.Diagnostics;
using Windows.UI;

namespace EffectsDemo.ViewModels;

/// <summary>One line of the panel on the page.</summary>
[Microsoft.UI.Xaml.Data.Bindable]
public class PanelRow : SimpleViewModel
{
    // While somebody drags a slider, older values that are still on their way must not pull it back.
    private static readonly TimeSpan OwnTime = TimeSpan.FromSeconds(0.4);

    private static readonly Brush MarkedBrush = new SolidColorBrush(Color.FromArgb(0x70, 0xC2, 0x62, 0x1C));
    private static readonly Brush PlainBrush = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0));

    private readonly Action<PanelItem, float> _set;
    private readonly Action<PanelItem> _press;
    private long _changed;
    private bool _isShowing;

    /// <summary>Initializes a new instance of the <see cref="PanelRow"/> class.</summary>
    /// <param name="item">The line.</param>
    /// <param name="isFirst">Whether the heading stands over it.</param>
    /// <param name="set">Gives the line a value.</param>
    /// <param name="press">Presses the line.</param>
    public PanelRow(PanelItem item, bool isFirst, Action<PanelItem, float> set, Action<PanelItem> press)
    {
        Item = item;
        _set = set;
        _press = press;
        HeadingVisibility = GetVisibility(isFirst);
        SliderVisibility = GetVisibility(item.Kind == PanelItemKind.Range);
        ButtonVisibility = GetVisibility(item.Kind != PanelItemKind.Range);
        _value = item.Lowest;
    }

    /// <summary>Gets the line.</summary>
    public PanelItem Item { get; }

    /// <summary>Gets the heading.</summary>
    public string Heading => Item.Group;

    /// <summary>Gets the name.</summary>
    public string Title => Item.Title;

    /// <summary>Gets the smallest value of the slider.</summary>
    public double Lowest => Item.Lowest;

    /// <summary>Gets the largest value of the slider.</summary>
    public double Highest => Item.Highest;

    /// <summary>Gets whether the heading is over the line.</summary>
    public Visibility HeadingVisibility { get; }

    /// <summary>Gets whether the line has a slider.</summary>
    public Visibility SliderVisibility { get; }

    /// <summary>Gets whether the line has a button.</summary>
    public Visibility ButtonVisibility { get; }

    private double _value;

    /// <summary>Gets or sets the value of the slider. The page sets it when somebody moves the slider.</summary>
    public double Value
    {
        get => _value;
        set
        {
            if (_isShowing || Math.Abs(value - _value) < 0.001)
                return;
            _value = value;
            _changed = Stopwatch.GetTimestamp();
            _set(Item, (float)value);
        }
    }

    private string _text = "";

    /// <summary>Gets the value in words.</summary>
    public string Text
    {
        get => _text;
        private set => SetProperty(ref _text, value);
    }

    private Brush _markBrush = PlainBrush;

    /// <summary>Gets what is behind the line: a colour when the keyboard and the controller change it.</summary>
    public Brush MarkBrush
    {
        get => _markBrush;
        private set => SetProperty(ref _markBrush, value);
    }

    private SimpleCommand _pressCommand;

    /// <summary>Gets the command of the button.</summary>
    public SimpleCommand PressCommand => (_pressCommand ??= new SimpleCommand(() => _press(Item)));

    /// <summary>Shows the newest values.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="isMarked">Whether the line is the marked one.</param>
    public void Show(DemoSettings settings, bool isMarked)
    {
        Text = Item.Text(settings);
        MarkBrush = isMarked ? MarkedBrush : PlainBrush;
        double value = Item.Get(settings);
        if (Item.Kind != PanelItemKind.Range || Math.Abs(value - _value) < 0.001 || Stopwatch.GetElapsedTime(_changed) < OwnTime)
            return;

        _isShowing = true;
        _value = value;
        NotifyPropertyChanged(nameof(Value));
        _isShowing = false;
    }
}
