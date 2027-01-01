using System;
using System.Numerics;
using CodeBrix.GraphicsCore.Graphics3D;

namespace CodeBrix.GameEngine.Graphics3D.Effects;

/// <summary>
/// Snow that falls around the camera, wherever it goes. It is lit by the scene, so it shines near a lamp or a fire.
/// </summary>
/// <remarks>The snow has no place and no end. It falls everywhere, under a roof too, and does not stay on the ground.</remarks>
public sealed class SnowEffect : SceneEffect
{
    private readonly FallingDrawing _drawing = new();

    /// <summary>Gets or sets how hard it snows, from 0 (not at all) to 1, the default. It may change softly while it snows.</summary>
    public float Strength { get; set; } = 1f;

    /// <summary>Gets or sets how many flakes there are at strength 1, at most 200,000. Default 12000.</summary>
    public int Count { get; set; } = 12_000;

    /// <summary>Gets or sets the wind, in metres per second.</summary>
    public Vector3 Wind { get; set; } = new(0.5f, 0f, 0.2f);

    /// <summary>Gets or sets how fast the snow falls, in metres per second. Default 1.2.</summary>
    public float FallSpeed { get; set; } = 1.2f;

    /// <summary>Gets or sets the colour, for white light.</summary>
    public Vector3 Color { get; set; } = new(0.95f, 0.97f, 1f);

    /// <summary>Gets or sets how much a flake covers, from 0 to 1. Default 0.9.</summary>
    public float Opacity { get; set; } = 0.9f;

    /// <summary>Gets or sets the width of a flake, in metres; some are smaller and some larger. Default 0.05.</summary>
    public float Size { get; set; } = 0.05f;

    /// <summary>Gets or sets how far the flakes sway to the sides while they fall, in metres. Default 0.25.</summary>
    public float Sway { get; set; } = 0.25f;

    /// <summary>Gets or sets how far from the camera it snows, in metres. Default 30.</summary>
    public float Radius { get; set; } = 30f;

    /// <summary>Gets or sets the seed of the places of the flakes.</summary>
    public int Seed { get; set; } = 2;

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
            IsSnow = true,
            Count = Math.Clamp(Count, 0, 200_000),
            Strength = EffectMath.Unit(Strength),
            Velocity = Velocity(),
            Width = EffectMath.Positive(Size),
            Opacity = EffectMath.Unit(Opacity),
            Color = EffectMath.Color(Color),
            Radius = Math.Clamp(EffectMath.Positive(Radius), 1f, 1000f),
            Sway = EffectMath.Finite(Sway),
            Seed = Seed,
        };
        _drawing.Draw(pass, camera, lighting, look);
    }

    private Vector3 Velocity() => EffectMath.Finite(Wind) - new Vector3(0f, EffectMath.Positive(FallSpeed), 0f);
}
