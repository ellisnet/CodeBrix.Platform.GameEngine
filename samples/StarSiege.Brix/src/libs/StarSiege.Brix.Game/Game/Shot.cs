using System.Numerics;
using CodeBrix.Platform.GameEngine.Drawing.Sprites;

namespace StarSiege.Brix.Game; //was previously: Gondwana.Demos.StarSiege;

/// <summary>
/// One shot on its way.
/// </summary>
/// <param name="sprite">The sprite that shows it.</param>
/// <param name="position">The position of its centre.</param>
/// <param name="velocity">How far it flies in a second.</param>
/// <param name="friendly">Whether the player fired it.</param>
internal sealed class Shot(Sprite sprite, Vector2 position, Vector2 velocity, bool friendly)
{
    /// <summary>Gets the sprite that shows it.</summary>
    internal Sprite Sprite { get; } = sprite;

    /// <summary>Gets or sets the position of its centre.</summary>
    internal Vector2 Position { get; set; } = position;

    /// <summary>Gets how far it flies in a second.</summary>
    internal Vector2 Velocity { get; } = velocity;

    /// <summary>Gets whether the player fired it.</summary>
    internal bool Friendly { get; } = friendly;
}
