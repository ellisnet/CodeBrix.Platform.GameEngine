using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.GameEngine.Graphics3D;

/// <summary>
/// Something flat that is drawn over a finished picture, such as the on-screen sticks and buttons.
/// </summary>
public interface ISceneOverlay
{
    /// <summary>Draws the overlay. It is called on the thread that draws.</summary>
    /// <param name="canvas">The canvas over the picture.</param>
    /// <param name="size">The size of the picture, in the units of the canvas.</param>
    void Draw(GfxCanvas canvas, GfxSize size);
}
