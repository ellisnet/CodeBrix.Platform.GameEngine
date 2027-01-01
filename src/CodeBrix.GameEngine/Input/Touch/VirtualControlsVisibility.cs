namespace CodeBrix.GameEngine.Input.Touch;

/// <summary>When the controls on the screen are shown.</summary>
public enum VirtualControlsVisibility
{
    /// <summary>While the player used the screen last; a key or a gamepad button hides them, the next touch shows them.</summary>
    Auto = 0,

    /// <summary>Always.</summary>
    Always = 1,

    /// <summary>Never. They do not react to fingers either.</summary>
    Never = 2,
}
