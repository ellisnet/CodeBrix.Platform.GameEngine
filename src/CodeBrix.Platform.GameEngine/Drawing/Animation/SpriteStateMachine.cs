using System;
using System.Collections.Generic;
using System.Threading;
using Microsoft.Extensions.Logging;

namespace CodeBrix.Platform.GameEngine.Drawing.Animation; //was previously: Gondwana.Drawing.Animation;

/// <summary>
/// The state and the inputs of one sprite that is bound to an <see cref="AnimationStateMachine"/>.
/// </summary>
/// <remarks>
/// The inputs may be set from any thread. They are looked at once in every update of the animations.
/// </remarks>
public sealed class SpriteStateMachine
{
    private AnimationStateMachine.State _state;
    private AnimationStateMachine.State _transitionFrom;
    private AnimationStateMachine.CycleReference[] _clips = [];
    private int _nextClip;

    // Numbers as they were set; a boolean or a trigger is 0 or 1.
    private readonly double[] _parameters;
    private long? _evaluatedTick;
    private bool _stateCycleEnded;

    internal SpriteStateMachine(AnimationStateMachine definition, string? initialState, bool activated)
    {
        Activated = activated;
        Definition = definition;
        _parameters = new double[definition.Parameters.Count];
        _state = _transitionFrom = definition.GetState(initialState ?? definition.DefaultState);
    }

    // False while a binding waits for StartAnimation or SetState: nothing changes by itself until then.
    internal bool Activated { get; set; }

    internal bool EvaluatesAutomatically => Activated && Definition.HasAutomaticTransitions;

    /// <summary>
    /// Gets the state machine the sprite is bound to.
    /// </summary>
    public AnimationStateMachine Definition { get; }

    /// <summary>
    /// Gets the state of the sprite. During a transition it is the new one.
    /// </summary>
    public string CurrentState => _state.Name;

    /// <summary>
    /// Gets a value indicating whether an animation of a transition is playing, before that of the state.
    /// </summary>
    public bool IsTransitioning => _clips.Length != 0;

    /// <summary>
    /// Sets an input of the kind <see cref="AnimationParameterKind.Boolean"/>.
    /// </summary>
    /// <param name="name">The name of the input.</param>
    /// <param name="value">The value, which stays until it is set again.</param>
    /// <exception cref="ArgumentException">Thrown when there is no such input of this kind.</exception>
    public void SetBoolean(string name, bool value) => SetInput(name, AnimationParameterKind.Boolean, value ? 1 : 0);

    /// <summary>
    /// Sets an input of the kind <see cref="AnimationParameterKind.Number"/>.
    /// </summary>
    /// <param name="name">The name of the input.</param>
    /// <param name="value">The finite value, which stays until it is set again.</param>
    /// <exception cref="ArgumentException">Thrown when there is no such input of this kind.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not finite.</exception>
    public void SetNumber(string name, double value)
    {
        if (!double.IsFinite(value))
            throw new ArgumentOutOfRangeException(nameof(value));

        SetInput(name, AnimationParameterKind.Number, value);
    }

    /// <summary>
    /// Sets an input of the kind <see cref="AnimationParameterKind.Trigger"/>. It stands until a transition
    /// with a condition on it is taken, also when that is in another state and much later.
    /// </summary>
    /// <param name="name">The name of the input.</param>
    /// <exception cref="ArgumentException">Thrown when there is no such input of this kind.</exception>
    public void Trigger(string name) => SetInput(name, AnimationParameterKind.Trigger, 1);

    private void SetInput(string name, AnimationParameterKind kind, double value)
        => Volatile.Write(ref _parameters[Definition.ParameterIndex(name, kind)], value);

    internal bool Evaluate(long tick)
    {
        if (_evaluatedTick == tick)
            return false;

        _evaluatedTick = tick;

        return Advance(onlyCompletion: false);
    }

    internal bool CompleteStateCycle()
    {
        _stateCycleEnded = true;
        return Advance(onlyCompletion: true);
    }

    private bool Advance(bool onlyCompletion)
    {
        if (!Activated)
            return false;

        foreach (var edge in Definition.AutomaticEdges(_state))
        {
            bool atEnd = edge.Timing == AnimationTransitionTiming.OnCycleEnd;

            if ((onlyCompletion && !atEnd) || (atEnd && !_stateCycleEnded) || !Matches(edge))
                continue;

            foreach (var condition in edge.Conditions)
            {
                if (condition.Comparison == AnimationComparison.Triggered)
                    Volatile.Write(ref _parameters[condition.Parameter], 0);
            }

            return SelectState(edge.Destination.Name);
        }

        return false;
    }

    private bool Matches(AnimationStateMachine.AutomaticEdge edge)
    {
        foreach (var condition in edge.Conditions)
        {
            if (!condition.Matches(Volatile.Read(ref _parameters[condition.Parameter])))
                return false;
        }

        return true;
    }

    internal bool SelectState(string name)
    {
        var next = Definition.GetState(name);

        if (ReferenceEquals(next, _state))
            return false;

        _stateCycleEnded = false;
        _clips = Definition.Transition(_state, next);
        _nextClip = 0;
        _transitionFrom = _state;
        _state = next;
        return true;
    }

    internal Cycle? TakeNextCycle()
    {
        if (_nextClip < _clips.Length)
            return _clips[_nextClip++].GetForPlayback();

        CancelTransition();
        _stateCycleEnded = false;
        return _state.Cycle?.GetForPlayback();
    }

    internal void CancelTransition()
    {
        _clips = [];
        _nextClip = 0;
    }

    //CodeBrix (not from Gondwana): from here to the end, saving, loading and cloning.
    #region saving

    internal SpriteAnimationState Capture(bool playing)
    {
        var inputs = new Dictionary<string, double>();

        foreach (var (name, parameter) in Definition.Parameters)
        {
            double value = Volatile.Read(ref _parameters[parameter.Index]);

            if (value != 0)
                inputs.Add(name, value);
        }

        return new SpriteAnimationState
        {
            Machine = Definition.Key,
            State = _state.Name,
            TransitionFrom = IsTransitioning ? _transitionFrom.Name : null,
            Activated = Activated,
            Playing = playing,
            CycleEnded = _stateCycleEnded,
            Inputs = inputs
        };
    }

    /// <summary>
    /// Makes the state of a sprite again. A state machine that has changed since then is no error: what it no
    /// longer knows is left out, and an unknown state becomes the default one.
    /// </summary>
    internal static SpriteStateMachine Restore(AnimationStateMachine definition, SpriteAnimationState saved)
    {
        SpriteStateMachine restored;

        if (!definition.HasState(saved.State))
        {
            Engine.Logger.LogWarning("State machine '{Machine}' has no state '{State}'; the sprite begins with '{Default}'.",
                definition.Key, saved.State, definition.DefaultState);
            restored = new(definition, null, saved.Activated);
            saved.Playing = saved.Activated;
        }
        else if (saved.Playing && definition.HasState(saved.TransitionFrom))
        {
            restored = new(definition, saved.TransitionFrom, saved.Activated);
            restored.SelectState(saved.State);
        }
        else
        {
            restored = new(definition, saved.State, saved.Activated) { _stateCycleEnded = saved.CycleEnded };
        }

        foreach (var (name, value) in saved.Inputs ?? [])
        {
            if (!double.IsFinite(value) || !definition.Parameters.TryGetValue(name, out var parameter))
                continue;

            restored._parameters[parameter.Index] =
                parameter.Kind == AnimationParameterKind.Number || value == 0 ? value : 1;
        }

        return restored;
    }

    #endregion saving
}
