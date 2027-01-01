using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using CodeBrix.Platform.GameEngine.Timers;
using Microsoft.Extensions.Logging;

namespace CodeBrix.Platform.GameEngine.Drawing.Animation; //was previously: Gondwana.Drawing.Animation;

/// <summary>
/// The rules by which the animations of a kind of sprite follow each other. One state machine serves any
/// number of sprites: each has its own state and inputs, see <see cref="SpriteStateMachine"/>.
/// </summary>
/// <remarks>
/// The cycles are looked up by their keys when they are played, so one that is registered later under the
/// same key, for example by loading a game, is used from then on. If it cannot be used in its place (it has no
/// frames, or repeats where it has to end), a warning is logged and the earlier one goes on being used.
/// </remarks>
public sealed class AnimationStateMachine
{
    internal sealed record State(string Name, CycleReference? Cycle);

    internal readonly record struct Condition(int Parameter, AnimationComparison Comparison, double Value)
    {
        internal bool Matches(double input) => Comparison switch
        {
            AnimationComparison.IsTrue or AnimationComparison.Triggered => input == 1,
            AnimationComparison.IsFalse => input == 0,
            AnimationComparison.Equal => input == Value,
            AnimationComparison.NotEqual => input != Value,
            AnimationComparison.Less => input < Value,
            AnimationComparison.LessOrEqual => input <= Value,
            AnimationComparison.Greater => input > Value,
            AnimationComparison.GreaterOrEqual => input >= Value,
            _ => false
        };
    }

    internal sealed record AutomaticEdge(State Destination, Condition[] Conditions, int Priority, AnimationTransitionTiming Timing);

    //CodeBrix (not from Gondwana): the cycles are looked up again for every playback, because loading a game
    //replaces the registered cycles and disposes the tilesheets of the old ones.
    internal sealed class CycleReference
    {
        private readonly string _key;
        private readonly string _context;
        private readonly bool _mustEnd;
        private Cycle _usable;
        private Cycle _checked;

        internal CycleReference(string key, string context, bool mustEnd)
        {
            _key = key;
            _context = context;
            _mustEnd = mustEnd;

            if (!Cycle._cycles.TryGetValue(key, out var registered))
                throw new ArgumentException($"{context}: no cycle '{key}' is registered.");

            if (FindProblem(registered) is { } problem)
                throw new ArgumentException($"{context}: the cycle '{key}' {problem}.");

            _usable = _checked = registered;
        }

        internal Cycle GetForPlayback()
        {
            if (Cycle._cycles.TryGetValue(_key, out var registered) && !ReferenceEquals(registered, _checked))
            {
                _checked = registered;

                if (FindProblem(registered) is { } problem)
                    Engine.Logger.LogWarning(
                        "{Context}: the new cycle '{Key}' {Problem}; the earlier one stays in use.", _context, _key, problem);
                else
                    _usable = registered;
            }

            return (Cycle)_usable.Clone();
        }

        private string? FindProblem(Cycle cycle)
        {
            int count = cycle.Sequence.FrameCount;

            if (count == 0)
                return "has no frames";

            if (!_mustEnd)
                return null;

            if (cycle.Sequence.SequenceCycleType != CycleType.Simple)
                return "has to end, so its type must be Simple";

            for (int i = 0; i < count; i++)
            {
                double ticks = (cycle.Sequence.GetDurationSeconds(i) ?? cycle.ThrottleTime) * HighResTimer.TicksPerSecond;

                if (!double.IsFinite(ticks) || ticks < 1)
                    return $"has to end, but its frame {i} has no display time";
            }

            return null;
        }
    }

    private readonly Dictionary<string, (int Index, AnimationParameterKind Kind)> _parameters = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<State, AutomaticEdge[]> _automatic = [];
    private readonly Dictionary<string, State> _states = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<(State From, State To), CycleReference[]> _transitions = [];

    /// <summary>
    /// Makes a state machine from its description. All cycles it names must be registered.
    /// </summary>
    /// <param name="definition">The description.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="definition"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// Thrown when the description has faults or a cycle is missing or cannot be used in its place. The
    /// message names them.
    /// </exception>
    public AnimationStateMachine(AnimationStateMachineDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        var errors = AnimationStateMachineValidator.Validate(definition).ToArray();

        if (errors.Length > 0)
            throw new ArgumentException(string.Join(Environment.NewLine, errors), nameof(definition));

        Key = definition.Key;
        var transitions = definition.Transitions ?? [];

        foreach (var state in definition.States)
        {
            bool mustEnd = transitions.Any(transition => transition.Timing == AnimationTransitionTiming.OnCycleEnd &&
                StringComparer.OrdinalIgnoreCase.Equals(transition.From, state.Name));
            var cycle = state.AnimationKey is null
                ? null
                : new CycleReference(state.AnimationKey, $"State machine '{Key}', state '{state.Name}'", mustEnd);
            _states.Add(state.Name, new(state.Name, cycle));
        }

        DefaultState = _states[definition.DefaultState].Name;
        ValidStates = Array.AsReadOnly(definition.States.Select(state => state.Name).ToArray());

        foreach (var parameter in definition.Parameters ?? [])
            _parameters.Add(parameter.Name, (_parameters.Count, parameter.Kind));

        var automatic = new List<(State From, AutomaticEdge Edge)>();

        foreach (var edge in transitions)
        {
            string context = $"State machine '{Key}', transition '{edge.From}' to '{edge.To}'";
            var from = _states[edge.From];
            var to = _states[edge.To];
            _transitions.Add((from, to),
                (edge.AnimationKeys ?? []).Select(key => new CycleReference(key, context, mustEnd: true)).ToArray());

            if (edge.Timing == AnimationTransitionTiming.Conditional && edge.Conditions is not { Count: > 0 })
                continue;

            var conditions = (edge.Conditions ?? []).Select(condition =>
                new Condition(_parameters[condition.Parameter].Index, condition.Comparison, condition.Value ?? 0)).ToArray();
            automatic.Add((from, new(to, conditions, edge.Priority, edge.Timing)));
        }

        foreach (var group in automatic.GroupBy(pair => pair.From))
            _automatic.Add(group.Key, group.Select(pair => pair.Edge).OrderByDescending(edge => edge.Priority).ToArray());
    }

    /// <summary>
    /// Gets the name of the state machine.
    /// </summary>
    public string Key { get; }

    /// <summary>
    /// Gets the state a sprite begins with when no other is asked for.
    /// </summary>
    public string DefaultState { get; }

    /// <summary>
    /// Gets the names of the states in the order of the description.
    /// </summary>
    public IReadOnlyList<string> ValidStates { get; }

    internal bool HasAutomaticTransitions => _automatic.Count != 0;

    internal IReadOnlyDictionary<string, (int Index, AnimationParameterKind Kind)> Parameters => _parameters;

    internal int ParameterIndex(string name, AnimationParameterKind kind) =>
        name is not null && _parameters.TryGetValue(name, out var parameter) && parameter.Kind == kind ? parameter.Index :
            throw new ArgumentException($"State machine '{Key}' has no {kind} parameter '{name}'.", nameof(name));

    internal AutomaticEdge[] AutomaticEdges(State state) => _automatic.GetValueOrDefault(state) ?? [];

    internal bool HasState(string? name) => name is not null && _states.ContainsKey(name);

    internal State GetState(string name) =>
        name is not null && _states.TryGetValue(name, out var state) ? state :
            throw new ArgumentException($"State machine '{Key}' has no state '{name}'.", nameof(name));

    internal CycleReference[] Transition(State from, State to) => _transitions.GetValueOrDefault((from, to)) ?? [];

    #region registry

    private static readonly Dictionary<string, AnimationStateMachine> _registered = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Makes a state machine known under its key. A loaded game finds the state machines of its sprites this
    /// way, so register them before loading; loading and clearing cycles leave them registered.
    /// </summary>
    /// <param name="machine">
    /// The state machine. It replaces one of the same key; sprites that are bound to that one keep it.
    /// </param>
    /// <returns>The same state machine.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="machine"/> is null.</exception>
    public static AnimationStateMachine Register(AnimationStateMachine machine)
    {
        ArgumentNullException.ThrowIfNull(machine);
        _registered[machine.Key] = machine;
        return machine;
    }

    /// <summary>
    /// Gets a registered state machine.
    /// </summary>
    /// <param name="key">The key, without regard to upper and lower case.</param>
    /// <returns>The state machine.</returns>
    /// <exception cref="KeyNotFoundException">Thrown when no state machine is registered under the key.</exception>
    public static AnimationStateMachine Get(string key) => TryGet(key, out var machine)
        ? machine
        : throw new KeyNotFoundException($"No state machine '{key}' is registered.");

    /// <summary>
    /// Looks for a registered state machine.
    /// </summary>
    /// <param name="key">The key, without regard to upper and lower case.</param>
    /// <param name="machine">The state machine, or <see langword="null"/> when there is none.</param>
    /// <returns><see langword="true"/> when there is one.</returns>
    public static bool TryGet(string? key, [NotNullWhen(true)] out AnimationStateMachine? machine)
    {
        machine = null;
        return key is not null && _registered.TryGetValue(key, out machine);
    }

    /// <summary>
    /// Removes a state machine from the registry. Sprites that are bound to it keep it.
    /// </summary>
    /// <param name="key">The key, without regard to upper and lower case.</param>
    /// <returns><see langword="true"/> when there was one.</returns>
    public static bool Unregister(string key) => key is not null && _registered.Remove(key);

    #endregion registry
}
