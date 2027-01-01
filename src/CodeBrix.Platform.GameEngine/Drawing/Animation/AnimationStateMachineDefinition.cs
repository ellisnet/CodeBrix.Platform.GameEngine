using System.Collections.Generic;

namespace CodeBrix.Platform.GameEngine.Drawing.Animation; //was previously: Gondwana.Drawing.Animation;

/// <summary>
/// Describes what a kind of sprite can be doing, which animation belongs to it, and when one follows the
/// other. An <see cref="AnimationStateMachine"/> is made from it; later changes of the description have no
/// effect on that one.
/// </summary>
public sealed class AnimationStateMachineDefinition
{
    /// <summary>
    /// Gets or sets the name of the state machine.
    /// </summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the state a sprite begins with when no other is asked for.
    /// </summary>
    public string DefaultState { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the states.
    /// </summary>
    public List<AnimationStateDefinition> States { get; set; } = [];

    /// <summary>
    /// Gets or sets the inputs the conditions of the transitions compare.
    /// </summary>
    public List<AnimationParameterDefinition> Parameters { get; set; } = [];

    /// <summary>
    /// Gets or sets the transitions. <see cref="Sprites.Sprite.SetState"/> needs none: without one it goes
    /// straight to the new state.
    /// </summary>
    public List<AnimationTransitionDefinition> Transitions { get; set; } = [];
}

/// <summary>
/// A state of a state machine.
/// </summary>
public sealed class AnimationStateDefinition
{
    /// <summary>
    /// Gets or sets the name of the state, unique in its state machine without regard to upper and lower case.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the key of the <see cref="Cycle"/> that plays in this state, or <see langword="null"/>
    /// to keep the frame that is showing.
    /// </summary>
    public string? AnimationKey { get; set; }
}

/// <summary>
/// When a transition is taken without <see cref="Sprites.Sprite.SetState"/>.
/// </summary>
public enum AnimationTransitionTiming
{
    /// <summary>
    /// As soon as its conditions are met. A transition without conditions is never taken by itself: it only
    /// says which animations play when the game asks for the state.
    /// </summary>
    Conditional,

    /// <summary>
    /// As soon as its conditions are met, and in the next update when it has none.
    /// </summary>
    Automatic,

    /// <summary>
    /// When the animation of the state it starts from has ended by itself, and its conditions are met then or
    /// later. That animation must be of the type <see cref="CycleType.Simple"/>.
    /// </summary>
    OnCycleEnd
}

/// <summary>
/// A way from one state to another. There can be one for each pair of states and direction.
/// </summary>
public sealed class AnimationTransitionDefinition
{
    /// <summary>
    /// Gets or sets the state the transition starts from.
    /// </summary>
    public string From { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the state the transition leads to.
    /// </summary>
    public string To { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the rank among the transitions that could be taken at the same time: the highest is
    /// taken, and among equal ones the first in the list.
    /// </summary>
    public int Priority { get; set; }

    /// <summary>
    /// Gets or sets when the transition is taken by itself.
    /// </summary>
    public AnimationTransitionTiming Timing { get; set; }

    /// <summary>
    /// Gets or sets the conditions, which must all be met for the transition to be taken by itself.
    /// </summary>
    public List<AnimationConditionDefinition> Conditions { get; set; } = [];

    /// <summary>
    /// Gets or sets the keys of the cycles that play once, one after the other, before the animation of the
    /// new state. They must be of the type <see cref="CycleType.Simple"/>.
    /// </summary>
    public List<string> AnimationKeys { get; set; } = [];
}
