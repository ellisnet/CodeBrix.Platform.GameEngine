using System;
using System.Collections.Generic;
using System.Numerics;

namespace Campfire.Brix.Game.Forest;

/// <summary>
/// The forest as a grid of small squares, each free or not for an animal. It answers what can be reached from the
/// camp on foot.
/// </summary>
public sealed class ForestGrid
{
    /// <summary>The side of one square, in metres.</summary>
    public const float CellSize = 0.5f;

    private readonly bool[] _reachable;
    private readonly bool[] _free;
    private readonly float _radius;

    /// <summary>Creates the grid of a forest.</summary>
    /// <param name="forest">The forest.</param>
    /// <param name="animalRadius">The radius of the animal that walks.</param>
    public ForestGrid(ForestLayout forest, float animalRadius)
    {
        ArgumentNullException.ThrowIfNull(forest);
        _radius = forest.Radius;
        Size = ((int)MathF.Ceiling(_radius / CellSize) * 2) + 1;
        _free = new bool[Size * Size];
        Array.Fill(_free, true);
        MarkEdge(animalRadius);
        foreach (Obstacle obstacle in forest.Obstacles)
            MarkObstacle(obstacle, animalRadius);

        _reachable = new bool[Size * Size];
        Flood(CellOf(ForestLayout.FoxStart));
    }

    /// <summary>Gets the number of squares along one side of the grid.</summary>
    public int Size { get; }

    /// <summary>Gets the square a position is in.</summary>
    /// <param name="position">The position.</param>
    /// <returns>The number of the square.</returns>
    public int CellOf(Vector2 position)
    {
        int column = Math.Clamp((int)MathF.Round(position.X / CellSize) + (Size / 2), 0, Size - 1);
        int row = Math.Clamp((int)MathF.Round(position.Y / CellSize) + (Size / 2), 0, Size - 1);
        return (row * Size) + column;
    }

    /// <summary>Gets the middle of a square.</summary>
    /// <param name="cell">The number of the square.</param>
    /// <returns>The position.</returns>
    public Vector2 PositionOf(int cell) =>
        new(((cell % Size) - (Size / 2)) * CellSize, ((cell / Size) - (Size / 2)) * CellSize);

    /// <summary>Gets whether an animal can stand in a square.</summary>
    /// <param name="cell">The number of the square.</param>
    /// <returns><see langword="true"/> if nothing is in the way.</returns>
    public bool IsFree(int cell) => _free[cell];

    /// <summary>Gets whether an animal can walk from the start of the game to a place.</summary>
    /// <param name="position">The place.</param>
    /// <returns><see langword="true"/> if there is a way.</returns>
    public bool IsReachable(Vector2 position) => _reachable[CellOf(position)];

    private void MarkEdge(float animalRadius)
    {
        float edge = _radius - animalRadius;
        for (int cell = 0; cell < _free.Length; cell++)
        {
            if (PositionOf(cell).LengthSquared() > edge * edge)
                _free[cell] = false;
        }
    }

    private void MarkObstacle(Obstacle obstacle, float animalRadius)
    {
        float reach = obstacle.Radius + animalRadius;
        int steps = (int)MathF.Ceiling(reach / CellSize) + 1;
        for (int row = -steps; row <= steps; row++)
        {
            for (int column = -steps; column <= steps; column++)
            {
                int cell = CellOf(obstacle.Position + new Vector2(column * CellSize, row * CellSize));
                if (Vector2.DistanceSquared(PositionOf(cell), obstacle.Position) < reach * reach)
                    _free[cell] = false;
            }
        }
    }

    private void Flood(int start)
    {
        var open = new Queue<int>();
        _reachable[start] = true;
        open.Enqueue(start);
        while (open.TryDequeue(out int cell))
        {
            // The edge of the forest is never free, so a free square has all four neighbours.
            foreach (int next in new[] { cell - 1, cell + 1, cell - Size, cell + Size })
            {
                if (_free[next] && !_reachable[next])
                {
                    _reachable[next] = true;
                    open.Enqueue(next);
                }
            }
        }
    }
}
