using System;
using System.Collections.Generic;
using System.Drawing;
using System.Numerics;
using Torchlight.Brix.Art;

namespace Torchlight.Brix.Game; //was previously: Gondwana.Torchlight;

/// <summary>
/// The plan of the dungeon: several rooms with gaps in the walls between them, so that the lights and the
/// camera have to follow the explorer from room to room. Positions are in tiles.
/// </summary>
public sealed class DungeonMap
{
    /// <summary>The number of columns.</summary>
    public const int Columns = 40;

    /// <summary>The number of rows.</summary>
    public const int Rows = 26;

    /// <summary>What <see cref="GetObject"/> returns for a tile where only the floor is.</summary>
    public const int NoObject = -1;

    //The explorer is a little narrower than a tile, to get through the gaps with ease.
    private const float ExplorerRadius = 0.29f;

    //The last one hangs on the wall between two rooms.
    private static readonly Point[] _sconces =
        [new(6, 5), new(10, 19), new(19, 13), new(24, 5), new(34, 18), new(18, 8)];
    private static readonly Point[] _pillars = [new(5, 9), new(11, 16), new(20, 19), new(34, 12)];
    private static readonly Point[] _runes = [new(9, 6), new(25, 14), new(34, 21)];
    private static readonly Point[] _stones = [new(4, 16), new(18, 4), new(36, 23)];

    private readonly int[,] _objects = new int[Columns, Rows];

    /// <summary>
    /// Initializes a new instance of the <see cref="DungeonMap"/> class.
    /// </summary>
    public DungeonMap()
    {
        for (int y = 0; y < Rows; y++)
        {
            for (int x = 0; x < Columns; x++)
                _objects[x, y] = IsOuterWall(x, y) || IsDividingWall(x, y) ? DungeonArt.Wall : NoObject;
        }

        Put(_pillars, DungeonArt.Pillar);

        foreach (Point place in _sconces)
            _objects[place.X, place.Y] = IsWall(place.X, place.Y) ? DungeonArt.WallSconce : DungeonArt.Sconce;

        Put(_runes, DungeonArt.Rune);
        Put(_stones, DungeonArt.Stones);
    }

    /// <summary>Gets where the explorer starts, in the first room.</summary>
    public static Vector2 Spawn => new(8, 12);

    /// <summary>Gets the tiles with a burning torch. A torch on a wall tile hangs on the lower side of the wall.</summary>
    public static IReadOnlyList<Point> Sconces => _sconces;

    /// <summary>
    /// Says whether a tile is a wall. A pillar counts as one, and so does everything outside the dungeon.
    /// </summary>
    /// <remarks>
    /// This is the one rule for walls: they stop the explorer, and they block the light.
    /// </remarks>
    /// <param name="column">The column of the tile.</param>
    /// <param name="row">The row of the tile.</param>
    /// <returns><see langword="true"/> for a wall; otherwise, <see langword="false"/>.</returns>
    public bool IsWall(int column, int row) =>
        column < 0 || column >= Columns || row < 0 || row >= Rows ||
        _objects[column, row] is DungeonArt.Wall or DungeonArt.Pillar or DungeonArt.WallSconce;

    /// <summary>
    /// Gets what stands on a tile of the dungeon.
    /// </summary>
    /// <param name="column">The column of the tile.</param>
    /// <param name="row">The row of the tile.</param>
    /// <returns>A frame of <see cref="DungeonArt"/>, or <see cref="NoObject"/>.</returns>
    public int GetObject(int column, int row) => _objects[column, row];

    /// <summary>
    /// Gets the floor of a tile.
    /// </summary>
    /// <param name="column">The column of the tile.</param>
    /// <param name="row">The row of the tile.</param>
    /// <returns>A frame of <see cref="DungeonArt"/>.</returns>
    public static int GetFloor(int column, int row) =>
        (column * 17 + row * 13) % 9 == 0 ? DungeonArt.FloorCracked : DungeonArt.Floor;

    /// <summary>
    /// Moves the explorer. A wall stops only the part of the way that leads into it, so the explorer walks
    /// along a wall that is met at an angle.
    /// </summary>
    /// <param name="position">Where the explorer is.</param>
    /// <param name="step">How far to go.</param>
    /// <returns>Where the explorer is now.</returns>
    public Vector2 Walk(Vector2 position, Vector2 step)
    {
        var horizontal = new Vector2(position.X + step.X, position.Y);

        if (CanStand(horizontal))
            position = horizontal;

        var vertical = new Vector2(position.X, position.Y + step.Y);

        return CanStand(vertical) ? vertical : position;
    }

    private bool CanStand(Vector2 position)
    {
        //A position names the upper left corner of the tile that the explorer is in the middle of.
        float x = position.X + 0.5f;
        float y = position.Y + 0.5f;

        return !IsWall(Tile(x - ExplorerRadius), Tile(y - ExplorerRadius))
            && !IsWall(Tile(x + ExplorerRadius), Tile(y - ExplorerRadius))
            && !IsWall(Tile(x - ExplorerRadius), Tile(y + ExplorerRadius))
            && !IsWall(Tile(x + ExplorerRadius), Tile(y + ExplorerRadius));
    }

    private static int Tile(float coordinate) => (int)MathF.Floor(coordinate);

    private static bool IsOuterWall(int x, int y) => x is 0 or Columns - 1 || y is 0 or Rows - 1;

    //Every wall between two rooms has a gap to walk through.
    private static bool IsDividingWall(int x, int y) =>
        (x == 14 && y is >= 2 and < 23 and not (>= 11 and <= 14)) ||
        (y == 8 && x is >= 15 and < 38 and not (>= 22 and <= 26)) ||
        (x == 29 && y is >= 9 and < Rows - 1 and not (>= 17 and <= 20));

    private void Put(Point[] places, int frame)
    {
        foreach (Point place in places)
            _objects[place.X, place.Y] = frame;
    }
}
