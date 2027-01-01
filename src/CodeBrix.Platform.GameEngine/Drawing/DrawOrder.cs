using System.Threading;
using CodeBrix.Platform.GameEngine.Drawing.Direct;

namespace CodeBrix.Platform.GameEngine.Drawing; //CodeBrix (not from Gondwana)

/// <summary>
/// The rule for things of one <see cref="Scenes.SceneLayer"/> that have the same
/// <see cref="IDrawable.ZOrder"/>: tiles and sprites first, in the order of
/// <see cref="Tile.CompareTo"/>; then the direct drawings. Whatever is still equal is drawn in the
/// order of its creation, so the newer one lies on top.
/// </summary>
/// <remarks>
/// The order of creation is a running number that a tile, a direct drawing and a view take when they are
/// constructed. The random <see cref="IDrawable.Id"/> never takes part: with it, two things that lie on each
/// other would change places from one start of a game to the next.
/// </remarks>
internal static class DrawOrder
{
    private static long _lastCreationNumber;

    /// <summary>Takes the next number of the order of creation. Safe to call from every thread.</summary>
    /// <returns>A number greater than every number given before.</returns>
    internal static long NextCreationNumber() => Interlocked.Increment(ref _lastCreationNumber);

    /// <summary>
    /// Compares two drawables of one layer that have the same z-order and that are not two tiles with a
    /// different place in the order of <see cref="Tile.CompareTo"/>.
    /// </summary>
    /// <param name="a">The first drawable; for a repeated image of a wrapped layer, its owner.</param>
    /// <param name="b">The second drawable; for a repeated image of a wrapped layer, its owner.</param>
    /// <returns>
    /// A negative value if <paramref name="a"/> is drawn first, a positive value if <paramref name="b"/> is
    /// drawn first, and zero only when both are the same object.
    /// </returns>
    internal static int CompareTies(IDrawable a, IDrawable b)
    {
        bool aIsTile = a is Tile;
        bool bIsTile = b is Tile;

        if (aIsTile != bIsTile)
            return aIsTile ? -1 : 1;

        return GetCreationNumber(a).CompareTo(GetCreationNumber(b));
    }

    private static long GetCreationNumber(IDrawable drawable) => drawable switch
    {
        Tile tile => tile.CreationNumber,
        DirectDrawingBase drawing => drawing.CreationNumber,
        _ => 0
    };
}
