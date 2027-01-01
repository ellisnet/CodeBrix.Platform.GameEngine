using System.Collections.Generic;

namespace CodeBrix.Platform.GameEngine.Drawing.Animation; //CodeBrix (not from Gondwana)

/// <summary>
/// What is saved of a sprite that is bound to a state machine.
/// </summary>
internal sealed class SpriteAnimationState
{
    /// <summary>The key of the state machine.</summary>
    public string Machine { get; set; } = string.Empty;

    /// <summary>The state of the sprite.</summary>
    public string State { get; set; } = string.Empty;

    /// <summary>The state the sprite came from, while the transition is playing.</summary>
    public string? TransitionFrom { get; set; }

    /// <summary>Whether the binding was started.</summary>
    public bool Activated { get; set; }

    /// <summary>Whether an animation was playing. If not, the saved frame stays.</summary>
    public bool Playing { get; set; }

    /// <summary>Whether the animation of the state had ended by itself.</summary>
    public bool CycleEnded { get; set; }

    /// <summary>The inputs that are not 0; a boolean or a trigger is 1.</summary>
    public Dictionary<string, double>? Inputs { get; set; }
}
