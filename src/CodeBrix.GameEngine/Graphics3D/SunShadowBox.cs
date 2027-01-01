using System;
using System.Numerics;
using CodeBrix.GraphicsCore.Graphics3D;

namespace CodeBrix.GameEngine.Graphics3D;

/// <summary>
/// The part of a <see cref="GameScene3D"/> in which the main light - the sun or the moon - casts shadows: a box that goes
/// with the camera's target. The smaller it is, the finer are the shadows.
/// </summary>
public sealed class SunShadowBox
{
    private readonly SunShadowSettings _settings = new() { Enabled = true };

    /// <summary>
    /// Gets or sets whether the scene sets the shadows of the main light; <see langword="true"/> by default. Without it the
    /// scene leaves <see cref="SceneLighting.SunShadows"/> as the game sets it, and by itself that is no shadow.
    /// </summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>Gets or sets how far the box goes to each side, in metres.</summary>
    public float Reach { get; set; } = 24f;

    /// <summary>Gets or sets the height of the bottom of the box: a little under the ground.</summary>
    public float Bottom { get; set; } = -0.5f;

    /// <summary>Gets or sets the height of the top of the box: that of the highest thing that casts a shadow.</summary>
    public float Top { get; set; } = 8f;

    /// <summary>Gets or sets how fine the shadows are.</summary>
    public ShadowMapSize MapSize { get; set; } = ShadowMapSize.Size2048;

    /// <summary>Gets or sets how soft the edges are: 1, 4, 9, 16 or 25.</summary>
    public int Softness { get; set; } = 9;

    /// <summary>Gets or sets how dark the shadows are, from 0 to 1.</summary>
    public float Strength { get; set; } = 1f;

    /// <summary>Puts the box around the place the camera looks at.</summary>
    /// <param name="lighting">The light of the scene.</param>
    /// <param name="target">What the camera looks at.</param>
    internal void Apply(SceneLighting lighting, Vector3 target)
    {
        if (!IsEnabled)
        {
            if (ReferenceEquals(lighting.SunShadows, _settings))
                lighting.SunShadows = new SunShadowSettings();
            return;
        }

        // In whole metres, so that the edges of the shadows do not crawl while the camera moves.
        float x = MathF.Round(target.X);
        float z = MathF.Round(target.Z);
        _settings.RegionMin = new Vector3(x - Reach, Bottom, z - Reach);
        _settings.RegionMax = new Vector3(x + Reach, Top, z + Reach);
        _settings.MapSize = MapSize;
        _settings.Softness = Softness;
        _settings.Strength = Strength;
        lighting.SunShadows = _settings;
    }
}
