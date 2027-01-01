using System.Drawing;

namespace CodeBrix.Platform.GameEngine.Rendering.Views; //CodeBrix (not from Gondwana)

/// <summary>
/// The world-to-screen transform of one layer in one view:
/// <c>screen = offset + (world - camera) * zoom</c>, with everything that is the same for all of its content
/// worked out once.
/// </summary>
/// <param name="OffsetX">The horizontal screen offset.</param>
/// <param name="OffsetY">The vertical screen offset.</param>
/// <param name="CameraX">The horizontal camera position, with the parallax of the layer.</param>
/// <param name="CameraY">The vertical camera position, with the parallax of the layer.</param>
/// <param name="Zoom">The zoom.</param>
internal readonly record struct LayerScreenMap(float OffsetX, float OffsetY, float CameraX, float CameraY, float Zoom)
{
    /// <summary>Maps a horizontal world position.</summary>
    public float X(float world)
    {
        float local = world - CameraX;
        float scaled = local * Zoom;
        return OffsetX + scaled;
    }

    /// <summary>Maps a vertical world position.</summary>
    public float Y(float world)
    {
        float local = world - CameraY;
        float scaled = local * Zoom;
        return OffsetY + scaled;
    }

    /// <summary>Maps a world rectangle; its size is scaled by itself.</summary>
    public RectangleF Rect(RectangleF world)
        => new(X(world.Left), Y(world.Top), world.Width * Zoom, world.Height * Zoom);
}
