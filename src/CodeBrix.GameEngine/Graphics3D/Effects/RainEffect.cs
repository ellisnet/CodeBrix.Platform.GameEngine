using System;
using System.Numerics;
using CodeBrix.GraphicsCore.Graphics3D;

namespace CodeBrix.GameEngine.Graphics3D.Effects;

/// <summary>
/// Rain around the camera, wherever it goes. It is lit by the scene, so it shines near a lamp or a fire.
/// </summary>
/// <remarks>
/// The rain has no place and no end. It falls everywhere, under a roof too; set <see cref="Strength"/> to 0 while the
/// camera is in a house.
/// </remarks>
public sealed class RainEffect : SceneEffect
{
    private readonly FallingDrawing _drawing = new();

    /// <summary>Gets or sets how hard it rains, from 0 (not at all) to 1, the default. It may change softly while it rains.</summary>
    public float Strength { get; set; } = 1f;

    /// <summary>Gets or sets how many drops there are at strength 1, at most 200,000. Default 9000.</summary>
    public int Count { get; set; } = 9_000;

    /// <summary>Gets or sets the wind, in metres per second. The rain falls aslant with it.</summary>
    public Vector3 Wind { get; set; } = new(1.2f, 0f, 0.4f);

    /// <summary>Gets or sets how fast the rain falls, in metres per second. Default 11.</summary>
    public float FallSpeed { get; set; } = 11f;

    /// <summary>Gets or sets the colour, for white light.</summary>
    public Vector3 Color { get; set; } = new(0.85f, 0.92f, 1f);

    /// <summary>Gets or sets how much a drop covers, from 0 to 1. Default 0.4.</summary>
    public float Opacity { get; set; } = 0.4f;

    /// <summary>Gets or sets the width of a drop, in metres. Default 0.008.</summary>
    public float Size { get; set; } = 0.008f;

    /// <summary>Gets or sets how long the streak of a drop is, as the time of its fall that it shows, in seconds. Default 0.045.</summary>
    public float StreakSeconds { get; set; } = 0.045f;

    /// <summary>Gets or sets how far from the camera it rains, in metres. Default 30.</summary>
    public float Radius { get; set; } = 30f;

    /// <summary>
    /// Gets or sets the height of the ground, for the splashes of the drops; null, the default, for no splashes. Use it
    /// where the ground is flat.
    /// </summary>
    public float? GroundHeight { get; set; }

    /// <summary>Gets or sets the width of a splash, in metres. Default 0.07.</summary>
    public float SplashSize { get; set; } = 0.07f;

    /// <summary>Gets or sets the seed of the places of the drops.</summary>
    public int Seed { get; set; } = 1;

    /// <inheritdoc />
    protected override void OnLoad(GraphicsContext graphics) => _drawing.Load(graphics);

    /// <inheritdoc />
    protected override void OnUnload() => _drawing.Unload();

    /// <inheritdoc />
    public override void Update(GraphicsFrame frame, Camera camera, float seconds) => _drawing.Update(Velocity(), EffectMath.Seconds(seconds));

    /// <inheritdoc />
    public override void Draw(RenderPass pass, Camera camera, SceneLighting lighting)
    {
        var look = new FallingLook
        {
            Count = Math.Clamp(Count, 0, 200_000),
            Strength = EffectMath.Unit(Strength),
            Velocity = Velocity(),
            Width = EffectMath.Positive(Size),
            StreakSeconds = EffectMath.Positive(StreakSeconds),
            Opacity = EffectMath.Unit(Opacity),
            Color = EffectMath.Color(Color),
            Radius = Math.Clamp(EffectMath.Positive(Radius), 1f, 1000f),
            GroundHeight = GroundHeight is float ground && float.IsFinite(ground) ? ground : null,
            SplashSize = EffectMath.Positive(SplashSize),
            Seed = Seed,
        };
        _drawing.Draw(pass, camera, lighting, look);
    }

    private Vector3 Velocity() => EffectMath.Finite(Wind) - new Vector3(0f, EffectMath.Positive(FallSpeed), 0f);
}
