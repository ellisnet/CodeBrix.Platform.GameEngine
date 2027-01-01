using System;
using System.Collections.Generic;
using System.Linq;
using CodeBrix.GameEngine.Drawing;
using CodeBrix.GameEngine.Drawing.Animation;
using CodeBrix.GameEngine.Drawing.Tilesheets;
using CodeBrix.GameEngine.Scenes;

namespace CodeBrix.GameEngine.Assets.Tiled; //CodeBrix (not from Gondwana)
/// <summary>One picture of an animated tile of an imported map.</summary>
/// <param name="Frame">The frame of the tilesheet, with the flips and the colour of the cells.</param>
/// <param name="DurationSeconds">How long it is shown.</param>
public readonly record struct TiledAnimatedFrame(Frame Frame, double DurationSeconds);

/// <summary>
/// An animated tile of an imported map and the cells that show it. The same tile with other flips or in a layer
/// with another opacity or tint is an entry of its own.
/// </summary>
public sealed record TiledAnimatedTile
{
    // Tiled writes whole milliseconds; a picture without a duration still has to end.
    private const double ShortestDuration = 0.001;

    /// <summary>Gets the tilesheet.</summary>
    public required Tilesheet Tilesheet { get; init; }

    /// <summary>Gets the number of the tile within its tile set.</summary>
    public required int LocalTileId { get; init; }

    /// <summary>Gets the pictures, in order.</summary>
    public IReadOnlyList<TiledAnimatedFrame> Frames { get; init; } = [];

    /// <summary>Gets the tiles of the scene layers that show it.</summary>
    public IReadOnlyList<SceneLayerTile> Tiles { get; init; } = [];

    /// <summary>Makes a frame sequence that repeats the pictures, each for its own time.</summary>
    /// <returns>The sequence, for a <see cref="Cycle"/> of the game.</returns>
    public FrameSequence CreateSequence()
    {
        var sequence = new FrameSequence(new List<Frame>()) { SequenceCycleType = CycleType.Repeating };
        foreach (var frame in Frames)
            sequence.AddFrame(frame.Frame, Math.Max(frame.DurationSeconds, ShortestDuration));
        return sequence;
    }

    /// <summary>
    /// Makes an animation cycle of the pictures and starts it on all <see cref="Tiles"/>, in step with each other.
    /// </summary>
    /// <param name="cycleKey">The name of the cycle. A cycle of that name that is there already is replaced.</param>
    /// <returns>The cycle.</returns>
    /// <exception cref="ArgumentException"><paramref name="cycleKey"/> is null or empty.</exception>
    public Cycle Start(string cycleKey)
    {
        ArgumentException.ThrowIfNullOrEmpty(cycleKey);
        var cycle = new Cycle(
            CreateSequence(), Frames.Select(frame => Math.Max(frame.DurationSeconds, ShortestDuration)).FirstOrDefault(1), cycleKey);
        foreach (var tile in Tiles)
        {
            tile.EnableAnimator = true;
            tile.TileAnimator.StartAnimation(cycleKey);
        }

        return cycle;
    }
}
