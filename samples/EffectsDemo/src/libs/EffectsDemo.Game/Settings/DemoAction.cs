namespace EffectsDemo.Game.Settings;

/// <summary>What can be done at a touch of a button.</summary>
public enum DemoAction
{
    /// <summary>Nothing.</summary>
    None,

    /// <summary>Starts the tour.</summary>
    Tour,

    /// <summary>Throws sparks out of the campfire.</summary>
    Sparks,

    /// <summary>Lets a burst go off over the camp.</summary>
    Burst,

    /// <summary>Lays a wet log on the campfire. It goes off after a while.</summary>
    WetLog,
}
