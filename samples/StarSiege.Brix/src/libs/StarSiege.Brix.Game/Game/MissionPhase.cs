namespace StarSiege.Brix.Game; //was previously: Gondwana.Demos.StarSiege;

/// <summary>
/// The stage the mission has reached.
/// </summary>
public enum MissionPhase
{
    /// <summary>The title is on screen and the first mission has not begun.</summary>
    Ready,

    /// <summary>The mission is under way.</summary>
    Playing,

    /// <summary>The player has stopped the mission for a while.</summary>
    Paused,

    /// <summary>The Dreadnought was destroyed.</summary>
    Victory,

    /// <summary>The player's last ship was destroyed.</summary>
    Defeat
}
