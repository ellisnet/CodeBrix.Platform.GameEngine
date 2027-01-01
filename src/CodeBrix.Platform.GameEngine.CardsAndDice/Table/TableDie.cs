using System;
using System.Numerics;
using CodeBrix.GameEngine.CardsAndDice.Dice;

namespace CodeBrix.GameEngine.CardsAndDice.Table;

/// <summary>A die's table placement.</summary>
public sealed class TableDie
{
    private Vector2 _center;
    private float _size;
    internal TableDie(Die die, Vector2 center, float size) { Die = die; Center = center; Size = size; }
    /// <summary>The logical die.</summary>
    public Die Die { get; }
    /// <summary>Center in table coordinates; finite.</summary>
    public Vector2 Center { get => _center; set { if (!float.IsFinite(value.X) || !float.IsFinite(value.Y)) throw new ArgumentOutOfRangeException(nameof(value)); _center = value; } }
    /// <summary>Drawing size in pixels; finite and positive.</summary>
    public float Size { get => _size; set => _size = TableArea.CheckSize(value); }
    /// <summary>Whether the die is tumbling. Its result is decided already.</summary>
    public bool IsRolling => RollLeft > 0;
    /// <summary>Seconds left of the tumbling, before applying AnimationSpeed; zero when settled.</summary>
    public double RollSecondsLeft => RollLeft;
    internal double RollLeft;
}
