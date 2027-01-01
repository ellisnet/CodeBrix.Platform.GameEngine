using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace CodeBrix.GameEngine.Input.Gamepad;

/// <summary>
/// Reports the gamepads that the code connects, for tests and demos without hardware. Assign it to
/// <see cref="EngineInputSystems.GamepadManager"/> in place of the one of the Host package, and the game reads it like any
/// other.
/// </summary>
/// <remarks>It can be used from any thread.</remarks>
public sealed class SimulatedGamepadManager : IGamepadManager<IGamepadAdapter>
{
    private readonly ConnectedGamepads _connected = new();

    /// <summary>Creates a manager.</summary>
    /// <param name="gamepads">The gamepads that are connected from the start, usually <see cref="SimulatedGamepad"/>s.</param>
    public SimulatedGamepadManager(params IGamepadAdapter[] gamepads)
    {
        ArgumentNullException.ThrowIfNull(gamepads);
        foreach (var gamepad in gamepads)
            Connect(gamepad);
    }

    /// <summary>Gets the gamepads that are connected. It is always the same object, which follows every change.</summary>
    public IReadOnlyCollection<IGamepadAdapter> ConnectedAdapters => _connected;

    /// <summary>Plugs a gamepad in. One that is connected already stays so.</summary>
    /// <param name="gamepad">The gamepad.</param>
    public void Connect(IGamepadAdapter gamepad)
    {
        ArgumentNullException.ThrowIfNull(gamepad);
        _connected.Change(all => all.Contains(gamepad) ? all : [.. all, gamepad]);
    }

    /// <summary>Unplugs a gamepad. What was pressed on it counts as released.</summary>
    /// <param name="gamepad">The gamepad.</param>
    public void Disconnect(IGamepadAdapter gamepad) =>
        _connected.Change(all => all.Where(other => !ReferenceEquals(other, gamepad)).ToArray());

    /// <summary>Does nothing: a simulated gamepad changes at once.</summary>
    public void Update()
    {
    }

    /// <summary>A list that can be read while it changes: a reader goes through the one there was when it began.</summary>
    private sealed class ConnectedGamepads : IReadOnlyCollection<IGamepadAdapter>
    {
        private readonly object _gate = new();
        private volatile IGamepadAdapter[] _all = [];

        public int Count => _all.Length;

        public void Change(Func<IGamepadAdapter[], IGamepadAdapter[]> change)
        {
            lock (_gate)
                _all = change(_all);
        }

        public IEnumerator<IGamepadAdapter> GetEnumerator() => ((IEnumerable<IGamepadAdapter>)_all).GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
