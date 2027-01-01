using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.Platform.GameEngine.Drawing.Animation; //was previously: Gondwana.Drawing.Animation;
/// <summary>
/// Why an animation stopped.
/// </summary>
public enum AnimationStopReason
{
    /// <summary>It ended by itself: the last frame was shown for its full time.</summary>
    Completed,

    /// <summary>It was stopped, or its frames have no display time.</summary>
    Stopped,

    /// <summary>The state of a sprite with a state machine changed while it played.</summary>
    Interrupted
}

/// <summary>
/// Provides data for animator-related events, containing references to the tile and animator involved in the event.
/// </summary>
public class AnimatorEventArgs : EventArgs
{
    /// <summary>
    /// The tile associated with the animator event.
    /// </summary>
    public Tile Tile;

    /// <summary>
    /// The animator that raised the event.
    /// </summary>
    public Animator Animator;

    /// <summary>
    /// Gets why the animation stopped, in the <see cref="Animation.Animator.Stopped"/> event;
    /// <see langword="null"/> in the other events.
    /// </summary>
    public AnimationStopReason? StopReason { get; }

    internal AnimatorEventArgs(Tile tile, Animator animator, AnimationStopReason reason)
        : this(tile, animator)
    {
        StopReason = reason;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="AnimatorEventArgs"/> class with the specified tile and animator.
    /// </summary>
    /// <param name="tile">The tile associated with the event.</param>
    /// <param name="animator">The animator that raised the event.</param>
    protected internal AnimatorEventArgs(Tile tile, Animator animator)
    {
        Tile = tile;
        Animator = animator;
    }
}
