namespace EffectsDemo.Game.Settings;

/// <summary>What a line of the panel is.</summary>
public enum PanelItemKind
{
    /// <summary>On or off.</summary>
    Switch,

    /// <summary>A number between two limits.</summary>
    Range,

    /// <summary>One of several words.</summary>
    Choice,

    /// <summary>Something that happens once.</summary>
    Action,
}
