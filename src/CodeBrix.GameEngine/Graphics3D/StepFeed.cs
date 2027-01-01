using System.Threading;
using CodeBrix.GameEngine.Timers;

namespace CodeBrix.GameEngine.Graphics3D;

/// <summary>
/// The way of the finished steps from the engine thread to the thread that draws. The engine thread publishes each step; the
/// scene reads the newest two and draws between them. There is no lock: a state that was published must never be changed
/// afterwards.
/// </summary>
/// <typeparam name="T">The state of the game at the end of a step: an immutable type.</typeparam>
public sealed class StepFeed<T>
{
    private StepPair<T>? _newest;

    /// <summary>Gets the newest two steps; <see langword="null"/> before the first one. Any thread.</summary>
    public StepPair<T>? Newest => Volatile.Read(ref _newest);

    /// <summary>Publishes a finished step. Only one thread at a time publishes.</summary>
    /// <param name="state">The game at the end of the step.</param>
    /// <param name="tick">When the step was due, in ticks of <see cref="HighResTimer"/>.</param>
    /// <param name="stepSeconds">The length of the step.</param>
    /// <param name="isJump">
    /// <see langword="true"/> when everything may be somewhere else now, as in a new game: nothing is drawn between the step
    /// before and this one.
    /// </param>
    public void Publish(T state, long tick, double stepSeconds, bool isJump = false)
    {
        StepPair<T>? before = Newest;
        T previous = isJump || before is null ? state : before.Current;
        Volatile.Write(ref _newest, new StepPair<T>(previous, state, tick, stepSeconds));
    }

    /// <summary>Publishes a finished step of <see cref="Engine.FixedUpdate"/>.</summary>
    /// <param name="state">The game at the end of the step.</param>
    /// <param name="step">The step, as the engine gave it.</param>
    /// <param name="isJump">Whether nothing is to be drawn between the step before and this one.</param>
    public void Publish(T state, FixedUpdateStep step, bool isJump = false) => Publish(state, step.Tick, step.DeltaSeconds, isJump);

    /// <summary>Publishes a state outside the steps, for example the first one or the one when the game was paused.</summary>
    /// <param name="state">The state. It is shown at once.</param>
    public void Show(T state) => Publish(state, HighResTimer.GetCurrentTick(), 0d, true);
}
