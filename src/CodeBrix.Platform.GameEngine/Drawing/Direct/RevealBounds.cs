using System;
using System.Drawing;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.Platform.GameEngine.Drawing.Direct; //CodeBrix (not from Gondwana)

/// <summary>
/// Finds the part of a darkness overlay that a reveal source can change.
/// </summary>
internal static class RevealBounds
{
    /// <summary>
    /// Gets the part of the overlay under the circle of a reveal source, rounded outwards and with a pixel of margin.
    /// </summary>
    /// <remarks>
    /// The gradient of a reveal source ends with alpha 0 at its radius and keeps that value outside of it, and
    /// removing darkness with alpha 0 leaves it as it is. So nothing outside of this rectangle has to be drawn.
    /// </remarks>
    /// <param name="center">The center of the source on the screen.</param>
    /// <param name="radius">The radius of the source on the screen.</param>
    /// <param name="overlay">The rectangle the darkness covers.</param>
    /// <param name="bounds">The part to draw; its edges are those of the overlay where the circle reaches beyond it.</param>
    /// <returns>False when the source lies outside of the overlay.</returns>
    internal static bool TryGet(PointF center, float radius, GfxRect overlay, out GfxRect bounds)
    {
        bounds = new GfxRect(
            Math.Max(overlay.Left, MathF.Floor(center.X - radius) - 1f),
            Math.Max(overlay.Top, MathF.Floor(center.Y - radius) - 1f),
            Math.Min(overlay.Right, MathF.Ceiling(center.X + radius) + 1f),
            Math.Min(overlay.Bottom, MathF.Ceiling(center.Y + radius) + 1f));

        return bounds.Left < bounds.Right && bounds.Top < bounds.Bottom;
    }
}
