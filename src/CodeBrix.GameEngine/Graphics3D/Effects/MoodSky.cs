using System;
using System.Numerics;
using CodeBrix.GraphicsCore.Graphics3D;

namespace CodeBrix.GameEngine.Graphics3D.Effects;

/// <summary>
/// The sky of a <see cref="LightMood"/>, which is seen and lights the scene. It belongs to a graphics device: make a new
/// one after the device was lost.
/// </summary>
public sealed class MoodSky : IDisposable
{
    private readonly GraphicsContext _graphics;
    private readonly int _size;
    private readonly ProceduralSkyOptions _options = new();
    private LightMood? _built;
    private float _secondsSinceBuild;

    /// <summary>Creates a sky. It is made with the first call of <see cref="Update"/>.</summary>
    /// <param name="graphics">The context of the device.</param>
    /// <param name="size">The fineness of the sky, in pixels for each side of a cube. The sky is smooth, so the default is enough.</param>
    public MoodSky(GraphicsContext graphics, int size = 256)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        _graphics = graphics;
        _size = Math.Clamp(size, 16, 2048);
    }

    /// <summary>Gets the sky, for <see cref="SceneLighting.Environment"/>; null before the first <see cref="Update"/>.</summary>
    public EnvironmentMap? Environment { get; private set; }

    /// <summary>Gets how often the sky was made.</summary>
    public int BuildCount { get; private set; }

    /// <summary>
    /// Gets or sets the shortest time between two skies while the mood changes, in seconds. Making a sky is far more work
    /// than drawing it. Default 0.1.
    /// </summary>
    public float SecondsBetweenBuilds { get; set; } = 0.1f;

    /// <summary>
    /// Makes the sky anew if the mood has changed enough to be seen. Call it once for each picture, before its passes, and
    /// give the scene the <see cref="Environment"/> again afterwards.
    /// </summary>
    /// <param name="mood">The mood.</param>
    /// <param name="seconds">The real time since the last picture, also while the game stands still.</param>
    /// <returns>True if the sky is a new one.</returns>
    public bool Update(LightMood mood, float seconds)
    {
        ArgumentNullException.ThrowIfNull(mood);
        _secondsSinceBuild += EffectMath.Positive(seconds);
        if (_built is not null && (_secondsSinceBuild < EffectMath.Positive(SecondsBetweenBuilds) || !IsDifferent(mood, _built)))
            return false;

        EnvironmentMap? old = Environment;
        _options.SunDirection = EffectMath.Direction(mood.LightDirection, -Vector3.UnitY);
        _options.SunGlow = EffectMath.Positive(mood.SkyGlow);
        _options.SunColor = EffectMath.ToColor4(mood.SkyGlowColor);
        _options.ZenithColor = EffectMath.ToColor4(mood.ZenithColor);
        _options.HorizonColor = EffectMath.ToColor4(mood.HorizonColor);
        _options.GroundColor = EffectMath.ToColor4(mood.GroundColor);
        _options.Turbidity = Math.Clamp(EffectMath.Positive(mood.Haze), 1f, 10f);
        Environment = _graphics.CreateProceduralSky(_options, new EnvironmentOptions { CubeSize = _size, PrefilteredSize = Math.Min(_size, 64), SpecularSampleCount = 64, IrradianceSize = 16, IrradianceSourceSize = 16, Label = "mood sky" });
        old?.Dispose();
        _built ??= new LightMood();
        _built.SetBetween(mood, mood, 0f);
        _secondsSinceBuild = 0f;
        BuildCount++;
        return true;
    }

    /// <summary>Releases the sky.</summary>
    public void Dispose()
    {
        Environment?.Dispose();
        Environment = null;
        _built = null;
    }

    private static bool IsDifferent(LightMood first, LightMood second) =>
        IsDifferent(first.ZenithColor, second.ZenithColor)
        || IsDifferent(first.HorizonColor, second.HorizonColor)
        || IsDifferent(first.GroundColor, second.GroundColor)
        || IsDifferent(first.SkyGlowColor * first.SkyGlow, second.SkyGlowColor * second.SkyGlow)
        || MathF.Abs(first.Haze - second.Haze) > 0.03f
        || Vector3.DistanceSquared(first.LightDirection, second.LightDirection) > 1e-5f;

    private static bool IsDifferent(Vector3 first, Vector3 second)
    {
        Vector3 change = Vector3.Abs(first - second);
        float brightest = MathF.Max(second.X, MathF.Max(second.Y, second.Z));
        return MathF.Max(change.X, MathF.Max(change.Y, change.Z)) > (brightest * 0.01f) + 1e-5f;
    }
}
