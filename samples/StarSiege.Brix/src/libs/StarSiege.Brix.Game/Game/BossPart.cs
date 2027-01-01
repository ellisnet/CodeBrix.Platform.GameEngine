using System.Numerics;
using CodeBrix.Platform.GameEngine.Drawing.Sprites;

namespace StarSiege.Brix.Game; //was previously: Gondwana.Demos.StarSiege;

/// <summary>
/// One part of the <see cref="Dreadnought"/>, with its own place, health and hit circle.
/// </summary>
/// <param name="frame">Its picture on the sheet of the game.</param>
/// <param name="offset">Its centre, seen from the centre of the ship.</param>
/// <param name="health">The number of hits it can take.</param>
/// <param name="size">The width and height of its picture.</param>
/// <param name="radius">The radius of the circle in which it can be hit.</param>
/// <param name="core">Whether it is the reactor.</param>
public sealed class BossPart(int frame, Vector2 offset, int health, int size, float radius, bool core)
{
    /// <summary>Gets its picture on the sheet of the game.</summary>
    public int Frame { get; } = frame;

    /// <summary>Gets its centre, seen from the centre of the ship.</summary>
    public Vector2 Offset { get; } = offset;

    /// <summary>Gets the number of hits it can still take.</summary>
    public int Health { get; internal set; } = health;

    /// <summary>Gets the width and height of its picture.</summary>
    public int Size { get; } = size;

    /// <summary>Gets the radius of the circle in which it can be hit.</summary>
    public float Radius { get; } = radius;

    /// <summary>Gets whether it is the reactor in the middle of the ship.</summary>
    public bool Core { get; } = core;

    /// <summary>Gets the score for destroying it.</summary>
    public int Score => Core ? 1500 : 500;

    /// <summary>Gets or sets the sprite that shows it.</summary>
    internal Sprite Sprite { get; set; } = null!;
}
