using System;
using System.Collections.Generic;
using System.Globalization;

namespace EffectsDemo.Game.Settings;

/// <summary>
/// One line of the panel: how it is called, and how it reads and changes the settings. The page makes its controls of these
/// lines, and the keyboard and the controller walk through the same ones.
/// </summary>
public sealed class PanelItem
{
    private readonly Func<DemoSettings, float> _get;
    private readonly Func<DemoSettings, float, DemoSettings> _set;

    private PanelItem(
        PanelItemKind kind, string group, string title, float lowest, float highest, float step,
        Func<DemoSettings, float> get, Func<DemoSettings, float, DemoSettings> set)
    {
        Kind = kind;
        Group = group;
        Title = title;
        Lowest = lowest;
        Highest = highest;
        Step = step;
        _get = get;
        _set = set;
    }

    /// <summary>Gets what kind of line it is.</summary>
    public PanelItemKind Kind { get; }

    /// <summary>Gets the heading it stands under.</summary>
    public string Group { get; }

    /// <summary>Gets its name.</summary>
    public string Title { get; }

    /// <summary>Gets the smallest value.</summary>
    public float Lowest { get; }

    /// <summary>Gets the largest value.</summary>
    public float Highest { get; }

    /// <summary>Gets how much one press changes.</summary>
    public float Step { get; }

    /// <summary>Gets the words of a <see cref="PanelItemKind.Choice"/>.</summary>
    public IReadOnlyList<string> Words { get; private init; } = [];

    /// <summary>Gets what an <see cref="PanelItemKind.Action"/> does.</summary>
    public DemoAction Action { get; private init; }

    /// <summary>Gets the words on the button of an <see cref="PanelItemKind.Action"/>.</summary>
    public string ActionText { get; private init; } = string.Empty;

    /// <summary>Makes a switch.</summary>
    /// <param name="group">The heading.</param>
    /// <param name="title">The name.</param>
    /// <param name="get">Reads it.</param>
    /// <param name="set">Changes it.</param>
    /// <returns>The line.</returns>
    public static PanelItem Switch(string group, string title, Func<DemoSettings, bool> get, Func<DemoSettings, bool, DemoSettings> set) =>
        new(PanelItemKind.Switch, group, title, 0f, 1f, 1f, settings => get(settings) ? 1f : 0f, (settings, value) => set(settings, value >= 0.5f));

    /// <summary>Makes a number, shown in percent.</summary>
    /// <param name="group">The heading.</param>
    /// <param name="title">The name.</param>
    /// <param name="lowest">The smallest value.</param>
    /// <param name="highest">The largest value.</param>
    /// <param name="get">Reads it.</param>
    /// <param name="set">Changes it.</param>
    /// <returns>The line.</returns>
    public static PanelItem Range(string group, string title, float lowest, float highest, Func<DemoSettings, float> get, Func<DemoSettings, float, DemoSettings> set) =>
        new(PanelItemKind.Range, group, title, lowest, highest, 0.05f, get, set);

    /// <summary>Makes a choice of the names of an enumeration.</summary>
    /// <typeparam name="T">The enumeration; its values count from 0.</typeparam>
    /// <param name="group">The heading.</param>
    /// <param name="title">The name.</param>
    /// <param name="get">Reads it.</param>
    /// <param name="set">Changes it.</param>
    /// <param name="words">The words to show; the names of the values when there are none.</param>
    /// <returns>The line.</returns>
    public static PanelItem Choice<T>(string group, string title, Func<DemoSettings, T> get, Func<DemoSettings, T, DemoSettings> set, params string[] words)
        where T : struct, Enum
    {
        T[] values = Enum.GetValues<T>();
        return new PanelItem(
            PanelItemKind.Choice, group, title, 0f, values.Length - 1, 1f,
            settings => Array.IndexOf(values, get(settings)), (settings, value) => set(settings, values[(int)value]))
        {
            Words = words.Length == values.Length ? words : Enum.GetNames<T>(),
        };
    }

    /// <summary>Makes a button.</summary>
    /// <param name="group">The heading.</param>
    /// <param name="title">The name.</param>
    /// <param name="action">What it does.</param>
    /// <param name="text">The words on it.</param>
    /// <returns>The line.</returns>
    public static PanelItem Button(string group, string title, DemoAction action, string text) =>
        new(PanelItemKind.Action, group, title, 0f, 0f, 0f, _ => 0f, (settings, _) => settings) { Action = action, ActionText = text };

    /// <summary>Reads the value.</summary>
    /// <param name="settings">The settings.</param>
    /// <returns>The value.</returns>
    public float Get(DemoSettings settings) => _get(settings);

    /// <summary>Changes the value.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="value">The new value; it is brought between the limits. One that is no number changes nothing.</param>
    /// <returns>The new settings.</returns>
    public DemoSettings Set(DemoSettings settings, float value)
    {
        if (!float.IsFinite(value))
            return settings;
        value = Math.Clamp(value, Lowest, Highest);
        return _set(settings, Kind == PanelItemKind.Range ? value : MathF.Round(value));
    }

    /// <summary>Goes some steps on. A choice begins again after its last word, a number stops at its limits.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="steps">How many steps; below 0 it goes back.</param>
    /// <returns>The new settings.</returns>
    public DemoSettings Change(DemoSettings settings, int steps)
    {
        float value = Get(settings);
        switch (Kind)
        {
            case PanelItemKind.Switch:
                return Set(settings, steps > 0 ? 1f : 0f);
            case PanelItemKind.Choice:
                int count = Words.Count;
                return Set(settings, ((((int)value + steps) % count) + count) % count);
            case PanelItemKind.Range:
                // On whole steps, also after the slider left it in between.
                return Set(settings, MathF.Round((value / Step) + steps) * Step);
            default:
                return settings;
        }
    }

    /// <summary>Does what a click or the button for it does: the other way for a switch, the next word for a choice.</summary>
    /// <param name="settings">The settings.</param>
    /// <returns>The new settings.</returns>
    public DemoSettings Press(DemoSettings settings) => Kind switch
    {
        PanelItemKind.Switch => Set(settings, Get(settings) > 0.5f ? 0f : 1f),
        PanelItemKind.Choice => Change(settings, 1),
        _ => settings,
    };

    /// <summary>Gets the value in words.</summary>
    /// <param name="settings">The settings.</param>
    /// <returns>The text.</returns>
    public string Text(DemoSettings settings) => Kind switch
    {
        PanelItemKind.Switch => Get(settings) > 0.5f ? "On" : "Off",
        PanelItemKind.Choice => Words[Math.Clamp((int)Get(settings), 0, Words.Count - 1)],
        PanelItemKind.Range => MathF.Round(Get(settings) * 100f).ToString("0", CultureInfo.InvariantCulture) + " %",
        _ => ActionText,
    };
}
