using System;
using System.Drawing;
using CodeBrix.GameEngine.Assets.Providers;
using CodeBrix.GameEngine.Drawing.Coordinates;

namespace CodeBrix.GameEngine.Assets.Tiled; //CodeBrix (not from Gondwana)
/// <summary>
/// How the cells of a Tiled layer lie in the grid of a scene layer, so that every tile is drawn at the pixel
/// where Tiled draws it.
/// </summary>
/// <param name="System">The coordinate system of the scene layer.</param>
/// <param name="ExtraColumns">The columns the scene layer needs beside those of the map.</param>
/// <param name="ExtraRows">The rows the scene layer needs beside those of the map.</param>
/// <param name="OriginX">Where the grid of the engine begins, in pixels from the corner of the map, without the offset of the layer.</param>
/// <param name="OriginY">The same, downwards.</param>
internal sealed record TiledGridPlan(
    CoordinateSystemTypes System, int ExtraColumns, int ExtraRows, double OriginX, double OriginY)
{
    private Func<int, int, Point> _cell = (column, row) => new Point(column, row);

    /// <summary>Gives the cell of the scene layer for a cell of the map.</summary>
    /// <param name="column">The column in the layer of the map.</param>
    /// <param name="row">The row in the layer of the map.</param>
    /// <returns>The cell.</returns>
    public Point Cell(int column, int row) => _cell(column, row);

    /// <summary>Gives the plan of a layer.</summary>
    /// <param name="map">The map.</param>
    /// <param name="layer">The layer.</param>
    /// <returns>The plan.</returns>
    public static TiledGridPlan For(TiledMap map, TiledTileLayer layer)
    {
        double width = map.TileWidth;
        double height = map.TileHeight;

        if (map.Infinite && map.Orientation != TiledOrientation.Orthogonal)
        {
            throw Refused(
                map,
                $"is infinite and {NameOf(map.Orientation)}; infinite maps can be imported only if they are orthogonal. " +
                "Save the map with a fixed size.");
        }

        switch (map.Orientation)
        {
            case TiledOrientation.Isometric:
                // The top corner of the cell 0,0 is half the height of the map to the right, and the engine
                // counts from that corner.
                return new TiledGridPlan(CoordinateSystemTypes.IsometricRhombic, 0, 0, map.Height * width / 2, 0);

            case TiledOrientation.Staggered:
                return Staggered(map, layer);

            case TiledOrientation.Hexagonal:
                return Hexagonal(map);

            default:
                return new TiledGridPlan(
                    CoordinateSystemTypes.Orthogonal, 0, 0, layer.StartColumn * width, layer.StartRow * height);
        }
    }

    /// <summary>Gives the size of the whole map in pixels.</summary>
    /// <param name="map">The map.</param>
    /// <returns>The size.</returns>
    public static Size MapSize(TiledMap map)
    {
        double columns = map.Width;
        double rows = map.Height;
        double width = map.TileWidth;
        double height = map.TileHeight;
        var (x, y) = (map.Orientation, map.StaggerAxis) switch
        {
            (TiledOrientation.Isometric, _) => ((columns + rows) * width / 2, (columns + rows) * height / 2),
            (TiledOrientation.Staggered, TiledStaggerAxis.Y) => ((columns + 0.5) * width, (rows + 1) * height / 2),
            (TiledOrientation.Staggered, _) => ((columns + 1) * width / 2, (rows + 0.5) * height),
            (TiledOrientation.Hexagonal, TiledStaggerAxis.X) => (((columns * 0.75) + 0.25) * width, (rows + 0.5) * height),
            (TiledOrientation.Hexagonal, _) => ((columns + 0.5) * width, ((rows * 0.75) + 0.25) * height),
            _ => (columns * width, rows * height),
        };
        return new Size((int)Math.Min(Math.Round(x), int.MaxValue), (int)Math.Min(Math.Round(y), int.MaxValue));
    }

    /// <summary>Gives the coordinate system for a map that has no layer to ask.</summary>
    /// <param name="map">The map.</param>
    /// <returns>The coordinate system.</returns>
    public static CoordinateSystemTypes SystemOf(TiledMap map) => map.Orientation switch
    {
        TiledOrientation.Isometric => CoordinateSystemTypes.IsometricRhombic,
        TiledOrientation.Staggered => CoordinateSystemTypes.IsometricAxial,
        TiledOrientation.Hexagonal => map.StaggerAxis == TiledStaggerAxis.X
            ? CoordinateSystemTypes.HexAxialFlatTop
            : CoordinateSystemTypes.HexAxialPointedTop,
        _ => CoordinateSystemTypes.Orthogonal,
    };

    // Tiled moves every second row by half a cell; the engine moves every row by half a cell and the next one
    // further. So the columns of the engine begin further left with every second row.
    private static TiledGridPlan Staggered(TiledMap map, TiledTileLayer layer)
    {
        if (map.StaggerAxis == TiledStaggerAxis.X)
        {
            throw Refused(
                map,
                "is a staggered map that moves every second COLUMN; the engine's staggered layers move rows. " +
                "Save the map with the stagger axis y.");
        }

        bool even = map.StaggerIndex == TiledStaggerIndex.Even;
        int lastRow = Math.Max(layer.Height, 1) - 1;
        int extra = even ? (lastRow + 1) / 2 : lastRow / 2;
        double originX = ((0.5 - extra) * map.TileWidth) + (even ? map.TileWidth / 2d : 0);
        return new TiledGridPlan(CoordinateSystemTypes.IsometricAxial, extra, 0, originX, 0)
        {
            _cell = (column, row) => new Point(column - (even ? (row + 1) / 2 : row / 2) + extra, row),
        };
    }

    // The engine moves the odd lines. For a map that moves the even ones, everything goes one line further.
    private static TiledGridPlan Hexagonal(TiledMap map)
    {
        int side = map.HexSideLength ?? throw new TiledMapException(
            $"{LabelOf(map)} is hexagonal and has no hexsidelength.", map.DocumentPath);
        bool flatTop = map.StaggerAxis == TiledStaggerAxis.X;
        int across = flatTop ? map.TileWidth : map.TileHeight;
        if (side * 2L != across)
        {
            throw Refused(
                map,
                $"has hexagons with a side of {side} pixels; the side of the engine's hexagons is half the tile " +
                $"{(flatTop ? "width" : "height")}, here {across / 2d:0.#}.");
        }

        bool even = map.StaggerIndex == TiledStaggerIndex.Even;
        if (flatTop)
        {
            return even
                ? new TiledGridPlan(CoordinateSystemTypes.HexAxialFlatTop, 1, 0, -0.75 * map.TileWidth, 0)
                {
                    _cell = (column, row) => new Point(column + 1, row),
                }
                : new TiledGridPlan(CoordinateSystemTypes.HexAxialFlatTop, 0, 0, 0, 0);
        }

        return even
            ? new TiledGridPlan(CoordinateSystemTypes.HexAxialPointedTop, 0, 1, 0, -0.75 * map.TileHeight)
            {
                _cell = (column, row) => new Point(column, row + 1),
            }
            : new TiledGridPlan(CoordinateSystemTypes.HexAxialPointedTop, 0, 0, 0, 0);
    }

    private static string NameOf(TiledOrientation orientation) => orientation.ToString().ToLowerInvariant();

    private static string LabelOf(TiledMap map) =>
        map.DocumentPath.Length == 0 ? "The Tiled map" : $"Tiled map '{map.DocumentPath}'";

    private static UnsupportedGameAssetException Refused(TiledMap map, string why) => new($"{LabelOf(map)} {why}");
}
