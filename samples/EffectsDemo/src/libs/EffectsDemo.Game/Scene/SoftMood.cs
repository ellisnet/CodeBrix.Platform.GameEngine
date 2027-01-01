using System;
using CodeBrix.GameEngine.Graphics3D;
using CodeBrix.GameEngine.Graphics3D.Effects;
using EffectsDemo.Game.Settings;

namespace EffectsDemo.Game.Scene;

/// <summary>
/// The light of the scene. It follows the blend of two moods, and goes softly to another mood when one is chosen, from
/// whatever light there is at that moment.
/// </summary>
public sealed class SoftMood
{
    private const float ChangeSeconds = 2.5f;
    private const float BlendSpeed = 1.5f;

    private readonly LightMood _from = LightMood.Night;
    private readonly LightMood _to = LightMood.Night;
    private HourOfDay _first;
    private HourOfDay _second;
    private float _blend;
    private float _change = 1f;
    private bool _isPlaced;

    /// <summary>Gets the light now. It is always the same object, with changing values.</summary>
    public LightMood Mood { get; } = LightMood.Night;

    /// <summary>Gets a ready-made mood.</summary>
    /// <param name="hour">Which one.</param>
    /// <returns>The mood.</returns>
    public static LightMood Of(HourOfDay hour) => hour switch
    {
        HourOfDay.Day => DayMood,
        HourOfDay.Sunset => SunsetMood,
        HourOfDay.Overcast => OvercastMood,
        _ => NightMood,
    };

    // Each of them is made once; the demo only reads them.
    private static LightMood DayMood { get; } = LightMood.Day;

    private static LightMood SunsetMood { get; } = LightMood.Sunset;

    private static LightMood NightMood { get; } = LightMood.Night;

    private static LightMood OvercastMood { get; } = LightMood.Overcast;

    /// <summary>Goes on to what the settings say.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="seconds">The time since the last call.</param>
    public void Update(DemoSettings settings, float seconds)
    {
        // With no blend the second mood does not matter, and choosing another one changes nothing.
        HourOfDay second = settings.Blend > 0f || settings.BlendTo == _second ? settings.BlendTo : settings.Mood;
        if (!_isPlaced)
        {
            _isPlaced = true;
            _first = settings.Mood;
            _second = second;
            _blend = settings.Blend;
        }
        else if (settings.Mood != _first || second != _second)
        {
            bool isSeen = settings.Mood != _first || _blend > 0f;
            _first = settings.Mood;
            _second = second;
            _blend = isSeen ? settings.Blend : 0f;
            if (isSeen)
            {
                _from.SetBetween(Mood, Mood, 0f);
                _change = 0f;
            }
        }

        float way = settings.Blend - _blend;
        _blend += Math.Clamp(way, -BlendSpeed * seconds, BlendSpeed * seconds);
        _change = MathF.Min(1f, _change + (seconds / ChangeSeconds));
        _to.SetBetween(Of(_first), Of(_second), _blend);
        Mood.SetBetween(_from, _to, GroundModel.SmoothStep(0f, 1f, _change));
    }
}
