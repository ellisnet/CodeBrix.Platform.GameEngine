using System;

namespace CodeBrix.GameEngine.Graphics3D;

/// <summary>
/// Chooses the animation of a <see cref="Character3D"/> from its speed, so that a game need not. The names are those of the
/// clips in the model; a clip that a model does not have is replaced by the next slower one.
/// </summary>
/// <param name="Idle">The clip for standing.</param>
/// <param name="Walk">The clip for walking.</param>
/// <param name="Run">The clip for running.</param>
public sealed record CharacterMoves(string Idle = "idle", string Walk = "walk", string Run = "run")
{
    /// <summary>Gets the speed from which somebody walks, in metres per second.</summary>
    public float WalkFrom { get; init; } = 0.3f;

    /// <summary>Gets the speed from which somebody runs, in metres per second.</summary>
    public float RunFrom { get; init; } = 3.6f;

    /// <summary>Gets the speed at which the feet of the walking clip stay on the ground, for a clip at its own pace.</summary>
    public float WalkStride { get; init; } = 2.4f;

    /// <summary>Gets the speed at which the feet of the running clip stay on the ground, for a clip at its own pace.</summary>
    public float RunStride { get; init; } = 4.4f;

    /// <summary>Gets the slowest pace of the walking clip: nobody walks in slow motion.</summary>
    public float SlowestWalk { get; init; } = 0.6f;

    /// <summary>Gets the slowest pace of the running clip.</summary>
    public float SlowestRun { get; init; } = 0.7f;

    /// <summary>Gets what somebody does at a speed.</summary>
    /// <param name="speed">The speed, in metres per second.</param>
    /// <param name="isRunning">Whether somebody runs; <see langword="null"/> to take it from the speed.</param>
    /// <returns>0 for standing, 1 for walking, 2 for running.</returns>
    internal int MoveAt(float speed, bool? isRunning)
    {
        if (!(speed >= WalkFrom))
            return 0;
        return isRunning ?? speed > RunFrom ? 2 : 1;
    }

    /// <summary>Gets the clip of a move.</summary>
    /// <param name="move">The move.</param>
    /// <returns>The name.</returns>
    internal string ClipOf(int move) => move switch { 0 => Idle, 1 => Walk, _ => Run };

    /// <summary>Gets how fast the clip of a move is played.</summary>
    /// <param name="move">The move.</param>
    /// <param name="speed">The speed, in metres per second.</param>
    /// <returns>1 for the pace of the clip itself.</returns>
    internal float PaceOf(int move, float speed) => move switch
    {
        1 => MathF.Max(SlowestWalk, speed / WalkStride),
        2 => MathF.Max(SlowestRun, speed / RunStride),
        _ => 1f,
    };
}
