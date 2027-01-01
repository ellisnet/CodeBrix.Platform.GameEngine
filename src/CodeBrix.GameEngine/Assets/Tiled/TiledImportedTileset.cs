using System.Collections.Generic;
using CodeBrix.GameEngine.Drawing.Tilesheets;

namespace CodeBrix.GameEngine.Assets.Tiled; //CodeBrix (not from Gondwana)
/// <summary>A tile set of a map with the registered sheet that shows it.</summary>
/// <param name="Name">The name the import gave it, different from that of every other tile set of the map.</param>
/// <param name="Sheet">The sheet.</param>
/// <param name="Columns">The number of tiles in a row.</param>
/// <param name="TileCount">The number of tiles.</param>
/// <param name="Regions">The names of the regions, by variant.</param>
internal sealed record TiledImportedTileset(
    string Name, Tilesheet Sheet, int Columns, int TileCount, IReadOnlyDictionary<TiledTileVariant, string> Regions)
{
    /// <summary>Tells whether the sheet has a tile.</summary>
    /// <param name="tileId">The number within the tile set.</param>
    /// <returns>Whether it has.</returns>
    public bool Contains(int tileId) => tileId >= 0 && tileId < TileCount;
}
