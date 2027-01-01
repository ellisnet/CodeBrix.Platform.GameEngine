using System;
using System.Text.Json.Serialization;
using CodeBrix.Platform.GameEngine.Drawing.Animation;
using CodeBrix.Platform.GameEngine.Timers;
using Microsoft.Extensions.Logging;

namespace CodeBrix.Platform.GameEngine.Drawing.Sprites; //was previously: Gondwana.Drawing.Sprites;

public partial class Sprite
{
    /// <summary>
    /// Occurs when the state of the sprite has changed, by <see cref="SetState"/>, by a transition of its
    /// state machine, or by binding or taking off a state machine.
    /// </summary>
    /// <remarks>
    /// The animations of a transition play after the event. A state that a handler sets has precedence.
    /// </remarks>
    public event Action<SpriteStateChangedEventArgs>? StateChanged;

    /// <summary>
    /// Gets the state and the inputs of this sprite, or <see langword="null"/> when it is not bound to a state
    /// machine.
    /// </summary>
    [JsonIgnore]
    public SpriteStateMachine? StateMachine { get; private set; }

    /// <summary>
    /// Gets the state of the sprite, or <see langword="null"/> when it is not bound to a state machine. During
    /// a transition it is the new state.
    /// </summary>
    [JsonIgnore]
    public string? CurrentState => StateMachine?.CurrentState;

    /// <summary>
    /// Lets a state machine choose the animations of this sprite.
    /// </summary>
    /// <param name="machine">The state machine.</param>
    /// <param name="initialState">
    /// The first state, or <see langword="null"/> for <see cref="AnimationStateMachine.DefaultState"/>. No
    /// transition plays.
    /// </param>
    /// <param name="startAnimation">
    /// <see langword="false"/> to keep the frame that is showing, and to take no transition, until
    /// <see cref="Animator.StartAnimation()"/> or <see cref="SetState"/> is called.
    /// </param>
    /// <remarks>
    /// While a state machine is bound, <see cref="Cycle.NextCycle"/> and
    /// <see cref="Cycle.HideTileOnCycleEnd"/> have no effect. Playing another cycle through
    /// <see cref="Tile.TileAnimator"/> takes the state machine off.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="machine"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the state machine has no such state.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the sprite was disposed.</exception>
    public void BindStateMachine(AnimationStateMachine machine, string? initialState = null, bool startAnimation = true)
    {
        ArgumentNullException.ThrowIfNull(machine);
        ObjectDisposedException.ThrowIf(_pendingDispose, this);

        string? previousState = CurrentState;
        var bound = new SpriteStateMachine(machine, initialState, startAnimation);
        StateMachine = bound;
        TileAnimator.PlayStateChange(
            this, previousState, startAnimation ? bound.TakeNextCycle() : null, EngineSimulationClock.GetCurrentTick());
    }

    /// <summary>
    /// Takes the sprite to a state of its state machine. If there is a transition from the present state, its
    /// animations play first; its conditions do not matter.
    /// </summary>
    /// <param name="name">The name of the state.</param>
    /// <returns><see langword="false"/> when the sprite is in that state already.</returns>
    /// <remarks>
    /// Like <see cref="Animator.StartAnimation()"/>, to be called on the thread that runs the engine's cycle,
    /// for example from an event or a timer of the engine.
    /// </remarks>
    /// <exception cref="InvalidOperationException">Thrown when no state machine is bound.</exception>
    /// <exception cref="ArgumentException">Thrown when the state machine has no such state.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the sprite was disposed.</exception>
    public bool SetState(string name)
    {
        ObjectDisposedException.ThrowIf(_pendingDispose, this);

        var machine = StateMachine
            ?? throw new InvalidOperationException("The sprite is not bound to a state machine.");
        string previousState = machine.CurrentState;

        if (!machine.SelectState(name))
            return false;

        machine.Activated = true;
        TileAnimator.PlayStateChange(this, previousState, machine.TakeNextCycle(), EngineSimulationClock.GetCurrentTick());
        return true;
    }

    /// <summary>
    /// Takes the state machine off. The animation stops and the frame that is showing stays.
    /// </summary>
    public void UnbindStateMachine()
    {
        if (StateMachine is not { } machine)
            return;

        StateMachine = null;
        TileAnimator.PlayStateChange(this, machine.CurrentState, null, EngineSimulationClock.GetCurrentTick());
    }

    // Takes the state machine off and leaves the animator to the caller.
    internal void ClearStateMachine() => StateMachine = null;

    internal void RaiseStateChanged(string? previousState)
    {
        string? currentState = CurrentState;

        if (!StringComparer.OrdinalIgnoreCase.Equals(previousState, currentState))
            StateChanged?.Invoke(new SpriteStateChangedEventArgs(this, previousState, currentState));
    }

    //CodeBrix (not from Gondwana): from here to the end, saving, loading and cloning.
    #region saving

    private SpriteAnimationState? _loadedAnimationState;

    /// <summary>
    /// Gets what is saved of the state machine, or takes what was loaded until <see cref="RestoreAnimationState"/>.
    /// </summary>
    [JsonInclude]
    [JsonPropertyName("AnimationState")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    internal SpriteAnimationState? SavedAnimationState
    {
        get => StateMachine?.Capture(playing: TileAnimator.IsCycling);
        set => _loadedAnimationState = value;
    }

    /// <summary>
    /// Binds a loaded sprite to its state machine again, once the loaded cycles are registered.
    /// </summary>
    internal void RestoreAnimationState()
    {
        if (_loadedAnimationState is not { } saved)
            return;

        _loadedAnimationState = null;

        if (AnimationStateMachine.TryGet(saved.Machine, out var machine))
            RestoreAnimationState(machine, saved);
        else
            Engine.Logger.LogWarning(
                "Sprite '{Sprite}' was saved with the state machine '{Machine}', which is not registered; it has none now.",
                Nickname, saved.Machine);
    }

    private void RestoreAnimationState(AnimationStateMachine machine, SpriteAnimationState saved)
    {
        var restored = SpriteStateMachine.Restore(machine, saved);
        StateMachine = restored;
        TileAnimator.ResumeState(saved.Playing ? restored.TakeNextCycle() : null);
    }

    private void CopyAnimationStateFrom(Sprite sprite)
    {
        if (sprite.StateMachine is { } machine)
            RestoreAnimationState(machine.Definition, machine.Capture(sprite.TileAnimator.IsCycling));
    }

    #endregion saving
}
