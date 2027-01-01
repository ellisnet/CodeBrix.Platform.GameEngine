using System.Text;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.GameEngine.Assets.Tiled; //CodeBrix (not from Gondwana)
/// <summary>
/// How a cell of a Tiled map changes the tile it shows: its flips and rotations, and the colour its layer
/// multiplies it with (the tint, with the opacity in it).
/// </summary>
/// <param name="Flips">The flags of <see cref="TiledGid"/>.</param>
/// <param name="Color">The colour as 0xAARRGGBB; <see cref="NoColor"/> changes nothing.</param>
/// <remarks>
/// A frame of a tilesheet has no flip and no colour of its own, so every variant a map uses is drawn into the
/// sheet as a region of its own.
/// </remarks>
internal readonly record struct TiledTileVariant(uint Flips, uint Color)
{
    /// <summary>The colour that changes nothing: opaque white.</summary>
    public const uint NoColor = 0xFFFFFFFFu;

    /// <summary>The tile as it is in the picture.</summary>
    public static readonly TiledTileVariant Plain = new(0u, NoColor);

    /// <summary>Gets the name of the region that holds the variant.</summary>
    public string RegionName
    {
        get
        {
            if (this == Plain)
                return TiledMap.TilesRegionName;

            var name = new StringBuilder(TiledMap.TilesRegionName);
            if (Flips != 0u)
            {
                name.Append("-f");
                if ((Flips & TiledGid.FlipHorizontallyFlag) != 0u)
                    name.Append('h');
                if ((Flips & TiledGid.FlipVerticallyFlag) != 0u)
                    name.Append('v');
                if ((Flips & TiledGid.FlipDiagonallyFlag) != 0u)
                    name.Append('d');
                if ((Flips & TiledGid.RotateHexagonal120Flag) != 0u)
                    name.Append('r');
            }

            if (Color != NoColor)
                name.Append("-c").Append(Color.ToString("X8", System.Globalization.CultureInfo.InvariantCulture));
            return name.ToString();
        }
    }

    /// <summary>
    /// Gives the matrix that draws a tile, centred on the origin, as this variant round a point.
    /// </summary>
    /// <param name="hexagonal">Whether the map is hexagonal: the diagonal flag is a turn by 60 degrees then.</param>
    /// <param name="centerX">The point.</param>
    /// <param name="centerY">The point.</param>
    /// <returns>The matrix.</returns>
    public GfxMatrix Matrix(bool hexagonal, float centerX, float centerY)
    {
        var flips = GfxMatrix.CreateScale(
            (Flips & TiledGid.FlipHorizontallyFlag) != 0u ? -1f : 1f,
            (Flips & TiledGid.FlipVerticallyFlag) != 0u ? -1f : 1f);
        var place = GfxMatrix.CreateTranslation(centerX, centerY);
        bool diagonal = (Flips & TiledGid.FlipDiagonallyFlag) != 0u;

        if (!hexagonal)
        {
            // The diagonal flip comes first. It is written as the exchange of x and y and not as a turn by 90
            // degrees, so that every number is exact and no tile lands half a pixel off its place.
            var exchange = new GfxMatrix(0f, 1f, 0f, 1f, 0f, 0f, 0f, 0f, 1f);
            return GfxMatrix.Concat(place, diagonal ? GfxMatrix.Concat(flips, exchange) : flips);
        }

        // Tiled flips first and turns then.
        float degrees = (diagonal ? 60f : 0f) + ((Flips & TiledGid.RotateHexagonal120Flag) != 0u ? 120f : 0f);
        return GfxMatrix.Concat(place, degrees == 0f ? flips : GfxMatrix.Concat(GfxMatrix.CreateRotationDegrees(degrees), flips));
    }
}
