using Campfire.Brix.Game.Play;
using CodeBrix.Platform.GameEngine.Timers;
using System;

namespace Campfire.Brix.Rendering;

/// <summary>
/// The last two steps of the game, for a picture between them. It never changes after it was made.
/// </summary>
/// <param name="Previous">The step before the last one.</param>
/// <param name="Current">The last step.</param>
/// <param name="Tick">When the last step was due, in ticks of <see cref="HighResTimer"/>.</param>
/// <param name="StepSeconds">The length of a step.</param>
public sealed record SceneStates(GameSnapshot Previous, GameSnapshot Current, long Tick, double StepSeconds)
{
    /// <summary>
    /// Gets how far the picture is on the way from <see cref="Previous"/> to <see cref="Current"/>. The picture is
    /// one step behind the game, and in return every movement is smooth whatever the rate of the display.
    /// </summary>
    /// <param name="now">The present tick.</param>
    /// <returns>0 for the previous step, 1 for the last one.</returns>
    public float AmountAt(long now) =>
        (float)Math.Clamp((now - Tick) / (double)HighResTimer.TicksPerSecond / StepSeconds, 0d, 1d);
}
