using System;
using System.Collections.Generic;
using System.Linq;

namespace CodeBrix.Platform.GameEngine.Drawing.Animation; //was previously: Gondwana.Drawing.Animation;

/// <summary>
/// Finds the faults of a state machine definition that can be told without its cycles.
/// </summary>
internal static class AnimationStateMachineValidator
{
    internal static IEnumerable<string> Validate(AnimationStateMachineDefinition machine)
    {
        string label = $"State machine '{machine.Key}'";
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (string.IsNullOrWhiteSpace(machine.Key))
            yield return "A state machine requires a Key.";

        foreach (var state in machine.States ?? [])
        {
            if (state is null || string.IsNullOrWhiteSpace(state.Name) || !names.Add(state.Name))
                yield return $"{label} has a missing or duplicate state name '{state?.Name}'.";

            if (state?.AnimationKey is { } key && string.IsNullOrWhiteSpace(key))
                yield return $"{label}, state '{state.Name}' requires an AnimationKey or null.";
        }

        if (!names.Contains(machine.DefaultState ?? string.Empty))
            yield return $"{label} requires a DefaultState from its States ('{machine.DefaultState}').";

        var parameters = new Dictionary<string, AnimationParameterKind>(StringComparer.OrdinalIgnoreCase);

        foreach (var parameter in machine.Parameters ?? [])
        {
            if (parameter is null || string.IsNullOrWhiteSpace(parameter.Name) || !Enum.IsDefined(parameter.Kind) ||
                !parameters.TryAdd(parameter.Name, parameter.Kind))
                yield return $"{label} has an invalid or duplicate parameter '{parameter?.Name}'.";
        }

        var edges = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var transition in machine.Transitions ?? [])
        {
            if (transition?.From is null || transition.To is null ||
                !names.Contains(transition.From) || !names.Contains(transition.To))
            {
                yield return $"{label} has an invalid transition '{transition?.From}' to '{transition?.To}'.";
                continue;
            }

            string edge = $"{label}, transition '{transition.From}' to '{transition.To}'";

            if (StringComparer.OrdinalIgnoreCase.Equals(transition.From, transition.To))
                yield return $"{edge} leads back to the state it starts from.";

            if (!edges.Add(transition.From + "\n" + transition.To))
                yield return $"{edge} is there twice.";

            if (!Enum.IsDefined(transition.Timing))
                yield return $"{edge} has an unknown timing.";

            if (transition.Timing == AnimationTransitionTiming.OnCycleEnd &&
                machine.States!.First(s => StringComparer.OrdinalIgnoreCase.Equals(s?.Name, transition.From)).AnimationKey is null)
                yield return $"{edge} waits for the end of an animation, but the state it starts from has none.";

            foreach (var condition in transition.Conditions ?? [])
            {
                if (condition?.Parameter is null || !parameters.TryGetValue(condition.Parameter, out var kind) ||
                    !Enum.IsDefined(condition.Comparison) || kind != condition.RequiredKind)
                    yield return $"{edge} has an unknown parameter or a comparison that does not fit it, '{condition?.Parameter}'.";
                else if (kind == AnimationParameterKind.Number
                    ? condition.Value is not { } value || !double.IsFinite(value)
                    : condition.Value.HasValue)
                    yield return $"{edge} compares the parameter '{condition.Parameter}' with an invalid value.";
            }

            foreach (string key in transition.AnimationKeys ?? [])
            {
                if (string.IsNullOrWhiteSpace(key))
                    yield return $"{edge} has an empty animation key.";
            }
        }
    }
}
