using System.Drawing;
using CodeBrix.GameEngine.Drawing.Animation;
using CodeBrix.GameEngine.Navigation;
using CodeBrix.GameEngine.Physics.Collisions;
using CodeBrix.GameEngine.Scenes;

namespace CodeBrix.GameEngine.Drawing.Sprites; //was previously: Gondwana.Drawing.Sprites;

/// <summary>
/// The values a kind of sprite begins with, for
/// <see cref="SpriteManager.CreateSprite(SpriteTemplate, SceneLayer, System.Numerics.Vector2, string)"/>.
/// </summary>
/// <remarks>
/// A template belongs to no scene and is never drawn. The values are copied to each new sprite, so changing
/// the template has no effect on sprites that exist already. A property that is not set leaves the sprite
/// with the value every new sprite has. Use a <c>with</c> expression for a variant of a template.
/// </remarks>
public sealed record SpriteTemplate
{
    /// <summary>Gets or sets the frame.</summary>
    public Frame Frame { get; set; }

    /// <summary>
    /// Gets or sets the size in world pixels, or <see langword="null"/> to follow
    /// <see cref="SpriteManager.SizeNewSpritesToSceneLayer"/>.
    /// </summary>
    public Size? RenderSize { get; set; }

    /// <summary>Gets or sets whether the sprite is visible. Like every new sprite it is not, by default.</summary>
    public bool Visible { get; set; }

    /// <summary>Gets or sets the depth, see <see cref="Tile.ZOrder"/>.</summary>
    public int ZOrder { get; set; } = 1;

    /// <summary>Gets or sets the rotation in degrees, see <see cref="Sprite.Rotation"/>.</summary>
    public float Rotation { get; set; }

    /// <summary>Gets or sets the horizontal alignment to the position.</summary>
    public HorizontalAlignment HorizAlign { get; set; } = HorizontalAlignment.Center;

    /// <summary>Gets or sets the vertical alignment to the position.</summary>
    public VerticalAlignment VertAlign { get; set; } = VerticalAlignment.Bottom;

    /// <summary>Gets or sets the horizontal offset in pixels.</summary>
    public int NudgeX { get; set; }

    /// <summary>Gets or sets the vertical offset in pixels.</summary>
    public int NudgeY { get; set; }

    /// <summary>Gets or sets whether fog is drawn on the sprite.</summary>
    public bool EnableFog { get; set; }

    /// <summary>
    /// Gets or sets the key of the registered <see cref="Cycle"/> the sprite plays. Not together with
    /// <see cref="StateMachine"/>.
    /// </summary>
    public string? AnimationKey { get; set; }

    /// <summary>
    /// Gets or sets the state machine the sprite is bound to. Not together with <see cref="AnimationKey"/>.
    /// </summary>
    public AnimationStateMachine? StateMachine { get; set; }

    /// <summary>
    /// Gets or sets the first state, or <see langword="null"/> for the default state of
    /// <see cref="StateMachine"/>.
    /// </summary>
    public string? InitialState { get; set; }

    /// <summary>
    /// Gets or sets whether the animation starts at once, if there is one. Otherwise it is only selected.
    /// </summary>
    public bool StartAnimation { get; set; } = true;

    /// <summary>
    /// Gets or sets the name of the collision profile, or <see langword="null"/> for
    /// <see cref="SpriteManager.DefaultCollisionProfile"/>.
    /// </summary>
    public string? CollisionProfileName { get; set; }

    /// <summary>
    /// Gets or sets the name of the <see cref="NavigationProfile"/>, or <see langword="null"/> for the rules
    /// of the map alone.
    /// </summary>
    public string? NavigationProfileName { get; set; }

    /// <summary>
    /// Gets or sets the insets of the collision area, or <see langword="null"/> for those of the frame.
    /// </summary>
    public CollisionAdjust? AdjustCollisionArea { get; set; }

    /// <summary>Gets or sets whether the collision area follows the frame that is showing.</summary>
    public bool AdjustCollisionAreaByFrame { get; set; }

    /// <summary>
    /// Gets or sets how the sprite collides, or <see langword="null"/> for the collision type of the frame.
    /// </summary>
    public TileCollisionType? CollisionType { get; set; }

    /// <summary>
    /// Gets or sets whether the sprite is stopped by every wall on its way, see
    /// <see cref="Sprite.SweepFastMovement"/>.
    /// </summary>
    public bool? SweepFastMovement { get; set; }

    /// <summary>Gets or sets whether the collision type follows the frame that is showing.</summary>
    public bool CollisionTypeByFrame { get; set; }
}
