using Campfire.Brix.Game.Play;
using System.Threading;

namespace Campfire.Brix.Rendering;

/// <summary>
/// The way from the engine thread to the thread that draws. The engine thread publishes each finished step; the
/// renderer reads the newest pair. Nothing that was published is ever changed, so there is no lock.
/// </summary>
public sealed class SceneFeed
{
    private SceneStates _states;

    /// <summary>Gets the newest two steps; <see langword="null"/> before the first one.</summary>
    public SceneStates Newest => Volatile.Read(ref _states);

    /// <summary>Publishes a finished step. Engine thread.</summary>
    /// <param name="state">The game at the end of the step.</param>
    /// <param name="tick">When the step was due.</param>
    /// <param name="stepSeconds">The length of the step.</param>
    public void Publish(GameSnapshot state, long tick, double stepSeconds)
    {
        GameSnapshot previous = Newest?.Current;

        // Between two games everything is somewhere else: there is nothing to draw between them.
        if (previous is null || previous.Game != state.Game)
            previous = state;
        Volatile.Write(ref _states, new SceneStates(previous, state, tick, stepSeconds));
    }
}
