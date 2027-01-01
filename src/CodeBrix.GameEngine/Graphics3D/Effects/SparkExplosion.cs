using System;
using System.Numerics;

namespace CodeBrix.GameEngine.Graphics3D.Effects;

/// <summary>One explosion of a <see cref="SparkExplosionEffect"/>: where and when it is, and the settings it began with.</summary>
internal struct SparkExplosion
{
    /// <summary>How long the fire and its smoke are to be seen, in seconds.</summary>
    public const float FireballSeconds = 2.6f;

    /// <summary>The longest life of a spark that does not float.</summary>
    public const float FallingSeconds = 1.7f;

    public Vector3 Place;
    public Vector3 Blown;
    public float Age;
    public int Number;
    public int Count;
    public float Size;
    public float Reach;
    public float Force;
    public float FloatingPart;
    public float HangSeconds;
    public float RiseSpeed;
    public float Swirl;
    public float Sway;
    public float Twinkle;
    public float LifetimeMin;
    public float LifetimeMax;
    public float SparkSize;
    public float Brightness;
    public Vector3 HotColor;
    public Vector3 Color;
    public Vector3 EndColor;
    public float Fireball;
    public float FlashSeconds;
    public float LightIntensity;
    public float LightRange;

    /// <summary>How long something of it is to be seen.</summary>
    public readonly float Seconds => MathF.Max(MathF.Max(LifetimeMax, FallingSeconds), MathF.Max(FireballSeconds, FlashSeconds));

    /// <summary>What is left of the flash, from 1 to 0.</summary>
    public readonly float Flash => FlashSeconds > 0f ? MathF.Max(0f, 1f - (Age / FlashSeconds)) : 0f;
}
