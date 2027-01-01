using System;
using System.Numerics;
using CodeBrix.Platform.GameEngine.Drawing.Sprites;

namespace StarSiege.Brix.Game; //was previously: Gondwana.Demos.StarSiege;

/// <summary>
/// One enemy ship of a wave: where it flies and how much it can take.
/// </summary>
public sealed class Enemy
{
    private readonly int _wave;
    private float _age;

    /// <summary>
    /// Initializes a new instance of the <see cref="Enemy"/> class.
    /// </summary>
    /// <param name="wave">The wave it belongs to, counted from one.</param>
    /// <param name="index">Its number in the wave, counted from zero.</param>
    /// <param name="secondsToFirstShot">The time until it may fire for the first time.</param>
    public Enemy(int wave, int index, float secondsToFirstShot)
    {
        _wave = wave;
        Origin = WaveSchedule.EnemyOrigin(wave, index);
        Position = Origin;
        Kind = WaveSchedule.EnemyKind(wave, index);
        Health = Kind == 3 ? 5 : Kind;
        FireTimer = secondsToFirstShot;
    }

    /// <summary>
    /// Gets the kind: 1 is a scout, 2 swings widely from side to side, and 3 is a slow gunship that takes
    /// the most hits and fires three shots at once.
    /// </summary>
    public int Kind { get; }

    /// <summary>Gets where it appeared.</summary>
    public Vector2 Origin { get; }

    /// <summary>Gets the position of its centre.</summary>
    public Vector2 Position { get; private set; }

    /// <summary>Gets or sets the number of hits it can still take.</summary>
    public int Health { get; set; }

    /// <summary>Gets or sets the time until it may fire again, in seconds.</summary>
    public float FireTimer { get; set; }

    /// <summary>Gets the radius of the circle in which it can be hit.</summary>
    public float Radius => Kind == 3 ? 23 : 17;

    /// <summary>Gets the width and height of its picture.</summary>
    public int Size => Kind == 3 ? 58 : 44;

    /// <summary>Gets the score for destroying it.</summary>
    public int Score => 100 * Kind;

    /// <summary>Gets whether it has flown past the lower edge of the playfield.</summary>
    public bool HasLeft => Position.Y > Playfield.Height + 50;

    /// <summary>Gets or sets the sprite that shows it.</summary>
    internal Sprite Sprite { get; set; } = null!;

    /// <summary>
    /// Flies on.
    /// </summary>
    /// <param name="seconds">For how long.</param>
    public void Advance(float seconds)
    {
        _age += seconds;
        float amplitude = Kind == 2 ? 100 : 45;
        float descent = Kind == 3 ? 78 : 115 + _wave * 12;
        float x = Origin.X + MathF.Sin(_age * (Kind == 2 ? 2.4f : 1.45f)) * amplitude;

        if (_wave == 4)
            x += MathF.Sin(_age * 0.8f) * 95 * (Origin.X < Playfield.Width / 2 ? 1 : -1);

        Position = new Vector2(Math.Clamp(x, 30, Playfield.Width - 30), Origin.Y + _age * descent);
        FireTimer -= seconds;
    }

    /// <summary>
    /// Fires, if it is ready and neither too high nor too low on the playfield.
    /// </summary>
    /// <returns><see langword="true"/> if it fires now; otherwise, <see langword="false"/>.</returns>
    public bool TryFire()
    {
        if (FireTimer > 0 || Position.Y <= 100 || Position.Y >= Playfield.Height - 110)
            return false;

        FireTimer = Kind == 3 ? 1.5f : 2.25f;
        return true;
    }
}
