using System;
using System.Diagnostics;
using System.Numerics;
using System.Threading;
using CodeBrix.GameEngine.Graphics3D;
using CodeBrix.GameEngine.Graphics3D.Effects;
using EffectsDemo.Game.Play;
using EffectsDemo.Game.Settings;

namespace EffectsDemo.Game.Scene;

/// <summary>The picture: the clearing, and every ready-made effect of the engine in it.</summary>
public sealed class EffectsScene : GameScene3D
{
    private const string Kit = "Assets/survival-kit/";

    // How quickly something that is switched on or off comes and goes: the part of the way in one second.
    private const float SwitchSpeed = 0.7f;

    // Shadows are seen in the clearing and at the edge of the forest.
    private const float ShadowReach = 17f;

    private readonly StepFeed<DemoState> _feed;
    private readonly SoftMood _mood = new();
    private readonly SceneObject _windows = new(BuiltModels.Windows);
    private readonly FireEffect _fire = FireEffect.Campfire(new Vector3(0f, 0.12f, 0f));
    private readonly FireEffect _torches;
    private readonly SmokeEffect _fireSmoke = new(new Vector3(0f, 1.1f, 0f)) { PuffsPerSecond = 5f, Opacity = 0.22f };
    private readonly SmokeEffect _smoke = new(DemoPlace.Chimney)
    {
        Color = new Vector3(0.50f, 0.50f, 0.52f), EndColor = new Vector3(0.36f, 0.37f, 0.40f), PuffsPerSecond = 18f, Opacity = 0.5f,
    };
    private readonly SmokeEffect _steam = SmokeEffect.Steam(Headings.At(DemoPlace.Spring, 0.1f));
    private readonly BurstEffect _bursts = new() { Count = 130, Size = 1.5f, SpeedMax = 6f, LifetimeMin = 0.7f, LifetimeMax = 1.6f, LightIntensity = 14f, LightRange = 14f };
    private readonly SparkExplosionEffect _explosions = new() { GroundHeight = 0.02f };
    private readonly SmokeEffect _logSteam = SmokeEffect.Steam(DemoPlace.WetLog + new Vector3(0f, 0.3f, 0f));
    private readonly SceneObject _log = new(Kit + "tree-log-small.glb") { Height = 0.5f, Tint = new Vector3(0.45f, 0.42f, 0.42f), IsVisible = false };
    private readonly DriftingLightsEffect _drifting = new();
    private readonly LightPillarEffect _pillar = new(DemoPlace.Pillar);
    private readonly RainEffect _rain = new() { GroundHeight = 0f, Strength = 0f };
    private readonly SnowEffect _snow = new() { Strength = 0f };

    private readonly Vector3 _burstColor;
    private readonly Vector3 _burstEndColor;
    private readonly Vector3 _driftingColor;
    private readonly Vector3 _pillarColor;
    private readonly float _driftingStrength;
    private readonly float _pillarStrength;

    private DemoSettings _shown;
    private EffectColor _fireColor;
    private EffectColor _torchColor;
    private int _sparks;
    private int _burstsDone;
    private int _exploded;
    private int _pops;
    private float _flare;
    private float _fireSize = 1f;
    private float _smokeAmount = 1f;
    private float _steamAmount = 1f;
    private float _driftingAmount = 1f;
    private float _pillarAmount;
    private float _wind;
    private long _countedFrom;
    private int _pictures;
    private int _frameRate;

    /// <summary>Creates the scene.</summary>
    /// <param name="feed">Where the steps of the demo come from.</param>
    public EffectsScene(StepFeed<DemoState> feed)
    {
        ArgumentNullException.ThrowIfNull(feed);
        _feed = feed;
        Mood = _mood.Mood;

        // The effects shall be seen sharply: a few pictures less in a second are no reason for fewer pixels here.
        PictureScale.LowestFrameRate = 45f;
        SunShadows.Reach = ShadowReach;
        SunShadows.Softness = 5;
        FollowCamera = new FollowCamera { LookAtHeight = 0f, NearestDistance = 1f, LowestPitch = 0f, NearClearance = 2.6f };

        // Each light makes every pixel it reaches slower. The torch that is farthest away is hardly missed.
        _torches = FireEffect.Torches([.. DemoPlace.Torches]);
        _torches.MostLights = 3;
        _drifting.Places.Set(DemoPlace.DriftingLights);
        _steam.Radius = DemoPlace.SpringRadius * 0.7f;
        _steam.PuffsPerSecond = 60f;
        _steam.PuffSize = 0.9f;
        _steam.PuffEndSize = 2.2f;
        _steam.Opacity = 0.3f;
        _logSteam.PuffsPerSecond = 34f;
        _logSteam.Radius = 0.3f;
        _logSteam.Opacity = 0.34f;
        _logSteam.SpeedMax = 2f;
        _logSteam.Strength = 0f;
        _burstColor = _bursts.Color;
        _burstEndColor = _bursts.EndColor;
        _driftingColor = _drifting.Color;
        _driftingStrength = _drifting.Strength;
        _pillarColor = _pillar.Color;
        _pillarStrength = _pillar.Strength;

        BuildPlace();
        AddEffect(new SkyLightsEffect());
        AddEffect(_pillar);
        AddEffect(_smoke);
        AddEffect(_steam);
        AddEffect(_fireSmoke);
        AddEffect(_logSteam);
        AddEffect(_fire);
        AddEffect(_torches);
        AddEffect(_drifting);
        AddEffect(_bursts);
        AddEffect(_explosions);
        AddEffect(_snow);
        AddEffect(_rain);
    }

    /// <summary>Gets how many pictures were drawn in the last second. Any thread.</summary>
    public int FrameRate => Volatile.Read(ref _frameRate);

    /// <inheritdoc />
    protected override void OnUpdate(float seconds)
    {
        CountPictures();
        if (_feed.Newest is not { } steps)
            return;

        float amount = steps.AmountNow();
        DemoState state = steps.Current;
        var view = CameraRig.Between(steps.Previous.View, state.View, amount);
        FollowCamera.Target = Vector3.Lerp(steps.Previous.Target, state.Target, amount);
        FollowCamera.Heading = view.Heading;
        FollowCamera.Pitch = view.Pitch;
        FollowCamera.Distance = view.Distance;
        Show(state, seconds);
        ShowLog(steps.Previous.Log, state.Log, amount, seconds);
    }

    private void BuildPlace()
    {
        Objects.Add(new SceneObject(BuiltModels.Ground) { IsBackground = true, NeverCull = true, CastsShadows = false });
        Objects.Add(new SceneObject(BuiltModels.Water) { Position = Headings.At(DemoPlace.Spring, 0.06f), CastsShadows = false });
        Objects.Add(new SceneObject(BuiltModels.Cabin) { Place = DemoPlace.Cabin, Heading = DemoPlace.CabinHeading, Clearance = CameraClearance.Fade });
        _windows.Transform = Matrix4x4.CreateRotationY(DemoPlace.CabinHeading) * Matrix4x4.CreateTranslation(Headings.At(DemoPlace.Cabin));
        _windows.CastsShadows = false;
        _windows.Clearance = CameraClearance.Fade;
        Objects.Add(_windows);
        foreach (Vector3 flame in DemoPlace.Torches)
            Objects.Add(new SceneObject(BuiltModels.Torch) { Place = Headings.Under(flame) });
        Objects.Add(_log);
        foreach (PlacedThing thing in DemoPlace.Things())
        {
            Objects.Add(new SceneObject(Kit + thing.Model + ".glb")
            {
                Place = thing.Place,
                Height = thing.Height,
                Heading = thing.Heading,
                Clearance = thing.Clearance,
                CastsShadows = thing.Clearance != CameraClearance.HideWhenNear && thing.Place.Length() < ShadowReach + 6f,
            });
        }
    }

    private void Show(DemoState state, float seconds)
    {
        DemoSettings settings = state.Settings;
        _mood.Update(settings, seconds);

        // Lamps are bright only when the day is not.
        _windows.GlowStrength = Math.Clamp(1.25f - (_mood.Mood.LightIntensity * 0.55f), 0.25f, 1f);

        // The moon and a grey sky throw shadows that are hardly seen but cost as much as those of the sun: they go out
        // together with its light.
        SunShadows.Strength = GroundModel.SmoothStep(0.36f, 0.6f, _mood.Mood.LightIntensity);
        SunShadows.IsEnabled = SunShadows.Strength > 0f;

        // A fire changes softly by itself.
        // The wet log keeps it low, and it flares up when the log has gone off.
        _flare *= MathF.Exp(-1.6f * seconds);
        _fire.Strength = settings.Fire ? Math.Min(1f, settings.FireStrength * (state.Log.IsThere ? 0.45f : 1f) + _flare) : 0f;
        _torches.Strength = settings.Torches ? 1f : 0f;
        _fireSize = Toward(_fireSize, settings.FireSize, seconds);
        _fire.Size = _fireSize * (1f + (0.55f * _flare));
        _fireSmoke.Strength = _fire.CurrentStrength;
        _fireSmoke.Size = _fire.Size;

        _smokeAmount = Toward(_smokeAmount, settings.Smoke ? settings.SmokeStrength : 0f, seconds);
        _steamAmount = Toward(_steamAmount, settings.Steam ? settings.SteamStrength : 0f, seconds);
        _driftingAmount = Toward(_driftingAmount, settings.Drifting ? 1f : 0f, seconds);
        _pillarAmount = Toward(_pillarAmount, settings.Pillar ? 1f : 0f, seconds);
        _smoke.Strength = _smokeAmount;
        _steam.Strength = _steamAmount;
        _drifting.Strength = _driftingStrength * _driftingAmount;
        _drifting.GroundGlowStrength = 0.12f * _driftingAmount;
        _pillar.Strength = _pillarStrength * _pillarAmount;
        _pillar.IsEnabled = _pillarAmount > 0f;
        _rain.Strength = Toward(_rain.Strength, settings.Rain ? settings.RainStrength : 0f, seconds);
        _snow.Strength = Toward(_snow.Strength, settings.Snow ? settings.SnowStrength : 0f, seconds);

        _wind = Toward(_wind, settings.Wind, seconds);
        Vector3 wind = new Vector3(0.94f, 0f, 0.34f) * _wind;
        _fire.Wind = _torches.Wind = wind * 1.6f;
        _fireSmoke.Wind = _smoke.Wind = _steam.Wind = _logSteam.Wind = wind * 3f;
        _explosions.Wind = wind * 1.5f;
        _rain.Wind = wind * 7f;
        _snow.Wind = wind * 4f;

        if (!ReferenceEquals(settings, _shown))
            ShowColors(settings);
        _shown = settings;
        Happen(state);
    }

    private void ShowColors(DemoSettings settings)
    {
        UseColor(_fire, ref _fireColor, settings.FireColor);
        UseColor(_torches, ref _torchColor, settings.TorchColor);

        // The explosion has the colour of the fire the log lies on.
        var natural = new SparkExplosionEffect();
        if (settings.FireColor == EffectColor.Natural)
            (_explosions.HotColor, _explosions.Color, _explosions.EndColor) = (natural.HotColor, natural.Color, natural.EndColor);
        else
            _explosions.SetColor(EffectColors.Linear(settings.FireColor, Vector3.One));
        _bursts.Color = Vector3.Lerp(EffectColors.Linear(settings.BurstColor, _burstColor), Vector3.One, settings.BurstColor == EffectColor.Natural ? 0f : 0.25f);
        _bursts.EndColor = EffectColors.Linear(settings.BurstColor, _burstEndColor);
        _drifting.Color = EffectColors.Linear(settings.DriftingColor, _driftingColor);
        _pillar.Color = EffectColors.Linear(settings.PillarColor, _pillarColor);
    }

    private static void UseColor(FireEffect fire, ref EffectColor before, EffectColor color)
    {
        if (color == before)
            return;

        before = color;
        if (color != EffectColor.Natural)
        {
            fire.SetColor(EffectColors.Linear(color, Vector3.One));
            return;
        }

        var natural = new FireEffect();
        fire.FlameColor = natural.FlameColor;
        fire.FlameEndColor = natural.FlameEndColor;
        fire.SparkColor = natural.SparkColor;
        fire.SparkEndColor = natural.SparkEndColor;
        fire.LightColor = natural.LightColor;
        fire.GlowColor = natural.GlowColor;
    }

    // The state says how often something happened: nothing is lost when a picture comes late.
    private void Happen(DemoState state)
    {
        for (int late = Math.Min(state.Sparks - _sparks, 3); late > 0; late--)
            _fire.ThrowSparks();
        _sparks = state.Sparks;

        for (int number = Math.Max(_burstsDone, state.Bursts - 3); number < state.Bursts; number++)
            _bursts.Burst(DemoPlace.Bursts[number % DemoPlace.Bursts.Count]);
        _burstsDone = state.Bursts;
    }

    private void ShowLog(WetLog before, WetLog log, float amount, float seconds)
    {
        _log.IsVisible = log.IsThere;
        if (log.IsThere)
        {
            float age = before.IsThere ? float.Lerp(before.Age, log.Age, amount) : log.Age;
            _log.Position = DemoPlace.WetLog + new Vector3(0f, HeightOfFall(age), 0f);

            // It trembles just before it goes off.
            float tremble = MathF.Max(0f, (age - (WetLog.Seconds - 1.2f)) / 1.2f);
            _log.Heading = 1.7f + (0.05f * tremble * MathF.Sin(age * 61f));
        }

        _logSteam.Strength = log.IsThere ? GroundModel.SmoothStep(0.4f, 1.4f, log.Age) : MathF.Max(0f, _logSteam.Strength - (4f * seconds));

        int pops = log.PopCount;
        if (pops > _pops)
            _fire.ThrowSparks(6 + (pops * 3));
        _pops = pops;

        if (log.Exploded > _exploded)
        {
            _explosions.Explode(DemoPlace.WetLog + new Vector3(0f, 0.3f, 0f));
            _fire.ThrowSparks(160);
            _flare = 1f;
        }

        _exploded = log.Exploded;
    }

    // It is dropped from above the flames, and bounces once.
    private static float HeightOfFall(float age)
    {
        const float fall = 0.42f;
        const float bounce = 0.2f;
        if (age < fall)
            return 1.5f * (1f - (age * age / (fall * fall)));
        float part = (age - fall) / bounce;
        return part < 1f ? 0.4f * part * (1f - part) : 0f;
    }

    private void CountPictures()
    {
        long now = Stopwatch.GetTimestamp();
        _pictures++;
        double passed = Stopwatch.GetElapsedTime(_countedFrom, now).TotalSeconds;
        if (passed < 1d)
            return;
        Volatile.Write(ref _frameRate, passed > 5d ? 0 : (int)Math.Round(_pictures / passed));
        _pictures = 0;
        _countedFrom = now;
    }

    private static float Toward(float value, float wanted, float seconds) =>
        value + Math.Clamp(wanted - value, -SwitchSpeed * seconds, SwitchSpeed * seconds);
}
