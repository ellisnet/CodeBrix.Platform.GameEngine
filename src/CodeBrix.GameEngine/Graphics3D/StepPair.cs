using System;
using CodeBrix.GameEngine.Timers;

namespace CodeBrix.GameEngine.Graphics3D;

/// <summary>The last two steps of a game, for a picture between them. It never changes after it was made.</summary>
/// <typeparam name="T">The state of the game at the end of a step.</typeparam>
/// <param name="Previous">The step before the last one; the last one itself when there is nothing to draw between them.</param>
/// <param name="Current">The last step.</param>
/// <param name="Tick">When the last step was due, in ticks of <see cref="HighResTimer"/>.</param>
/// <param name="StepSeconds">The length of a step.</param>
public sealed record StepPair<T>(T Previous, T Current, long Tick, double StepSeconds)
{
    /// <summary>
    /// Gets how far the picture is on the way from <see cref="Previous"/> to <see cref="Current"/>. The picture is one step
    /// behind the game, and in return every movement is smooth whatever the rate of the display.
    /// </summary>
    /// <param name="now">The present tick.</param>
    /// <returns>0 for the previous step, 1 for the last one.</returns>
    public float AmountAt(long now)
    {
        if (!(StepSeconds > 0d))
            return 1f;
        return (float)Math.Clamp((now - Tick) / (double)HighResTimer.TicksPerSecond / StepSeconds, 0d, 1d);
    }

    /// <summary>Gets how far the picture is on the way at this moment. Read it once for each picture.</summary>
    /// <returns>0 for the previous step, 1 for the last one.</returns>
    public float AmountNow() => AmountAt(HighResTimer.GetCurrentTick());
}
