namespace CodeBrix.GameEngine.Assets.Tiled; //CodeBrix (not from Gondwana)
/// <summary>How the cells of a Tiled map lie.</summary>
public enum TiledOrientation
{
    /// <summary>A plain grid of rectangles.</summary>
    Orthogonal,

    /// <summary>Diamonds in a diamond: both axes run diagonally.</summary>
    Isometric,

    /// <summary>Diamonds in a rectangle: every second row (or column) is moved by half a cell.</summary>
    Staggered,

    /// <summary>Hexagons: every second row (or column) is moved by half a cell.</summary>
    Hexagonal,
}

/// <summary>The axis along which a staggered or hexagonal Tiled map moves every second line of cells.</summary>
public enum TiledStaggerAxis
{
    /// <summary>Every second row is moved. Hexagons have their point at the top.</summary>
    Y,

    /// <summary>Every second column is moved. Hexagons have a flat top.</summary>
    X,
}

/// <summary>Which lines of a staggered or hexagonal Tiled map are moved, counted from zero.</summary>
public enum TiledStaggerIndex
{
    /// <summary>The lines 1, 3, 5 and so on.</summary>
    Odd,

    /// <summary>The lines 0, 2, 4 and so on.</summary>
    Even,
}

/// <summary>The order in which Tiled draws the cells of a layer. The engine has its own order; this is information.</summary>
public enum TiledRenderOrder
{
    /// <summary>From left to right, from the top down.</summary>
    RightDown,

    /// <summary>From left to right, from the bottom up.</summary>
    RightUp,

    /// <summary>From right to left, from the top down.</summary>
    LeftDown,

    /// <summary>From right to left, from the bottom up.</summary>
    LeftUp,
}

/// <summary>What an object of a Tiled map is.</summary>
public enum TiledShape
{
    /// <summary>A rectangle; also what an object is that says nothing else.</summary>
    Rectangle,

    /// <summary>An ellipse that fills the bounds.</summary>
    Ellipse,

    /// <summary>A point.</summary>
    Point,

    /// <summary>A closed line through the points.</summary>
    Polygon,

    /// <summary>An open line through the points.</summary>
    Polyline,

    /// <summary>A piece of text in the bounds.</summary>
    Text,

    /// <summary>A tile of one of the map's tile sets.</summary>
    Tile,
}

/// <summary>The type a custom property of a Tiled map was written with.</summary>
public enum TiledPropertyType
{
    /// <summary>A text, or a type this engine does not know.</summary>
    String,

    /// <summary>A whole number.</summary>
    Int,

    /// <summary>A number.</summary>
    Float,

    /// <summary><c>true</c> or <c>false</c>.</summary>
    Bool,

    /// <summary>A colour, or none.</summary>
    Color,

    /// <summary>The path of a file.</summary>
    File,

    /// <summary>The number of an object of the map; 0 for none.</summary>
    Object,

    /// <summary>A group of properties: see <see cref="TiledProperty.Members"/>.</summary>
    Class,
}
