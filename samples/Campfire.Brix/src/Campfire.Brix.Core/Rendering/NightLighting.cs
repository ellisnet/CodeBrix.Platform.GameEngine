using CodeBrix.GraphicsCore.Graphics3D;
using System;
using System.Collections.Generic;
using System.Numerics;

namespace Campfire.Brix.Rendering;

/// <summary>
/// The lights of the night: the moon with its soft shadows, the campfire, the torches, and the lantern of the fox - a
/// glow around the fox and a beam that casts shadows. Point lights cast none.
/// </summary>
internal sealed class NightLighting : IDisposable
{
    private static readonly Color4 FireColor = new(1f, 0.52f, 0.2f);
    private static readonly Color4 LanternColor = new(1f, 0.82f, 0.55f);

    private readonly PointLight _campfire = new(Vector3.Zero, FireColor, 0f, 1f);
    private readonly PointLight _fill = new(Vector3.Zero, new Color4(1f, 0.93f, 0.85f), 2.8f, 6f);
    private readonly PointLight _lanternGlow = new(Vector3.Zero, LanternColor, 2.2f, 7f);
    private readonly SpotLight _lanternBeam = new(Vector3.Zero, Vector3.UnitZ, LanternColor, 0f, 1f, 0.2f, 0.5f) { CastsShadows = true };
    private readonly List<PointLight> _torches = [];
    private readonly EnvironmentMap _sky;

    /// <summary>Creates the lights.</summary>
    /// <param name="graphics">The context.</param>
    public NightLighting(GraphicsContext graphics)
    {
        _sky = graphics.CreateProceduralSky(new ProceduralSkyOptions
        {
            SunDirection = MoonDirection,
            SunGlow = 0.05f,
            ZenithColor = new Color4(0.018f, 0.032f, 0.085f),
            HorizonColor = new Color4(0.05f, 0.085f, 0.16f),
            GroundColor = new Color4(0.015f, 0.022f, 0.03f),
            Turbidity = 1.5f,
        });
        Lighting = new SceneLighting
        {
            LightDirection = MoonDirection,
            LightColor = new Color4(0.55f, 0.7f, 1f),
            LightIntensity = 0.24f,
            Environment = _sky,
            EnvironmentIntensity = 1f,
            SpotShadows = new SpotShadowSettings { MapSize = ShadowMapSize.Size1024, Softness = 9 },
        };
        Lighting.LocalLights.AddRange([_campfire, _fill, _lanternGlow, _lanternBeam]);
    }

    /// <summary>Gets the way the light of the moon goes.</summary>
    public static Vector3 MoonDirection { get; } = Vector3.Normalize(new Vector3(-0.5f, -0.75f, -0.45f));

    /// <summary>Gets everything the models are lit with.</summary>
    public SceneLighting Lighting { get; }

    /// <summary>Puts a light at each torch.</summary>
    /// <param name="flames">Where the flames are.</param>
    public void PlaceTorches(IReadOnlyList<Vector3> flames)
    {
        foreach (PointLight torch in _torches)
            Lighting.LocalLights.Remove(torch);
        _torches.Clear();
        foreach (Vector3 flame in flames)
            _torches.Add(new PointLight(flame, FireColor, 3f, 9f));
        Lighting.LocalLights.AddRange(_torches);
    }

    /// <summary>Sets the lights for one picture.</summary>
    /// <param name="time">The clock of the flames, in seconds.</param>
    /// <param name="fire">The strength of the campfire.</param>
    /// <param name="lantern">Where the lantern is.</param>
    /// <param name="beam">Where the lantern shines.</param>
    /// <param name="beamStrength">How far it shines, from 0 to 1.</param>
    /// <param name="fox">Where the fox is.</param>
    /// <param name="camera">The camera; a weak light on its side lets the player see the back of the fox.</param>
    public void Update(float time, float fire, Vector3 lantern, Vector3 beam, float beamStrength, Vector3 fox, Camera camera)
    {
        float flicker = 1f + (0.12f * Flicker(time, 0f));

        // High above the flames, so that the ground around the fire is not much brighter than the rest of the camp.
        _campfire.Position = new Vector3(0.15f * Flicker(time, 4f), 2.1f, 0.15f * Flicker(time, 9f));
        _campfire.Intensity = fire <= 0f ? 0f : (1.5f + (17f * fire)) * flicker;
        _campfire.Range = 7f + (17f * fire);
        for (int index = 0; index < _torches.Count; index++)
            _torches[index].Intensity = 4.5f * (1f + (0.18f * Flicker(time, 20f + (index * 7f))));

        _fill.Position = fox + (Vector3.Normalize(camera.Position - fox) * 2.3f) + new Vector3(0f, 1.7f, 0f);
        _lanternGlow.Position = lantern + new Vector3(0f, 0.9f, 0f);
        _lanternGlow.Intensity = 2.4f * (1f + (0.04f * Flicker(time, 50f)));
        _lanternBeam.Position = lantern;
        _lanternBeam.Direction = beam;
        _lanternBeam.Intensity = float.Lerp(34f, 80f, beamStrength);
        _lanternBeam.Range = float.Lerp(15f, 26f, beamStrength);

        // The box of the moon's shadows goes with the camera, in whole metres.
        Vector3 middle = new(MathF.Round(camera.Target.X), 0f, MathF.Round(camera.Target.Z));
        Lighting.SunShadows = SunShadowSettings.Covering(middle - new Vector3(24f, 0.5f, 24f), middle + new Vector3(24f, 8f, 24f));
        Lighting.SunShadows.MapSize = ShadowMapSize.Size2048;
    }

    /// <inheritdoc />
    public void Dispose() => _sky.Dispose();

    // An unsteady value around 0, from about -1 to 1.
    private static float Flicker(float time, float offset) =>
        ((MathF.Sin((time * 11.3f) + offset) * 0.5f) + (MathF.Sin((time * 7.1f) + (offset * 1.7f)) * 0.3f) + (MathF.Sin((time * 23.7f) + (offset * 0.6f)) * 0.2f));
}
