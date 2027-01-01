using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.GameEngine.Input.Gamepad; //was previously: Gondwana.Input.Gamepad;
/// <summary>
/// Interface to track a collection of <see cref="IGamepadAdapter" /> gamepad adapters."/>
/// </summary>
public interface IGamepadManager<out T> where T : IGamepadAdapter
{
    /// <summary>
    /// Gets the list of currently connected gamepad adapters.
    /// </summary>
    IReadOnlyCollection<T> ConnectedAdapters { get; }

    /// <summary>
    /// Updates the <see cref="ConnectedAdapters" /> of all connected gamepads.
    /// This will be called every frame to ensure the gamepad state is up-to-date.
    /// </summary>
    /// <remarks>*** DO NOT CALL THIS WITHOUT THROTTLING; LIMIT TO ENGINE FRAMERATE ***</remarks>
    void Update();

    /// <summary>
    /// Stops the rumble of every gamepad. The engine calls it when it pauses and when it ends; by default it asks each of
    /// the <see cref="ConnectedAdapters"/>.
    /// </summary>
    void StopRumble()
    {
        foreach (var adapter in ConnectedAdapters)
            adapter.Rumble(0f, 0f, 0.0);
    }
}
