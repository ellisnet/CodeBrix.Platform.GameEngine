using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using StarSiege.Brix.Art;

namespace StarSiege.Brix.Game; //was previously: Gondwana.Demos.StarSiege;

/// <summary>
/// The ship at the end of the mission: a reactor behind a shield, two gun turrets and two outer modules.
/// </summary>
/// <remarks>
/// The shield fails when the turrets and the modules have been destroyed. From then on the reactor can be
/// damaged, and it moves and fires faster. With the reactor the ship is destroyed.
/// </remarks>
public sealed class Dreadnought
{
    private const float EntrySeconds = 3f;
    private const float StartY = -145f;

    //The outer parts come after the reactor, and a shot is tested against the last part first, so the
    //outer parts protect the reactor also where the circles lie over each other.
    private readonly List<BossPart> _parts =
    [
        new(StarSiegeArt.ReactorFrame, Vector2.Zero, 56, 136, 50, core: true),
        new(StarSiegeArt.TurretFrame, new Vector2(-104, 21), 24, 80, 31, core: false),
        new(StarSiegeArt.TurretFrame, new Vector2(104, 21), 24, 80, 31, core: false),
        new(StarSiegeArt.OuterModuleFrame, new Vector2(-170, -22), 18, 92, 34, core: false),
        new(StarSiegeArt.OuterModuleFrame, new Vector2(170, -22), 18, 92, 34, core: false)
    ];

    private float _fireTimer = 2.5f;

    /// <summary>Gets the parts that are left. The reactor is the first one.</summary>
    public IReadOnlyList<BossPart> Parts => _parts;

    /// <summary>Gets the position of the centre of the ship.</summary>
    public Vector2 Position { get; private set; } = new(Playfield.Width / 2f, StartY);

    /// <summary>Gets how long the ship has been there, in seconds.</summary>
    public float Age { get; private set; }

    /// <summary>Gets the number of hits all the parts together can still take.</summary>
    public int Health => _parts.Sum(part => part.Health);

    /// <summary>Gets whether only the reactor is left, without its shield.</summary>
    public bool IsCoreExposed => _parts.Count == 1;

    /// <summary>Gets whether nothing is left of the ship.</summary>
    public bool IsDestroyed => _parts.Count == 0;

    /// <summary>
    /// Flies on: first down into the playfield, then from side to side.
    /// </summary>
    /// <param name="seconds">For how long.</param>
    /// <returns>How far the ship has moved.</returns>
    public Vector2 Advance(float seconds)
    {
        Age += seconds;
        float entry = Math.Min(Age / EntrySeconds, 1);
        var target = new Vector2(
            Playfield.Width / 2f + MathF.Sin(Age * (IsCoreExposed ? 1.25f : 0.75f)) * 138 * entry,
            StartY + 350 * entry + MathF.Sin(Age * 1.15f) * 27 * entry);

        Vector2 movement = target - Position;
        Position = target;
        _fireTimer -= seconds;
        return movement;
    }

    /// <summary>
    /// Fires, if the ship has arrived and is ready.
    /// </summary>
    /// <returns><see langword="true"/> if it fires now; otherwise, <see langword="false"/>.</returns>
    public bool TryFire()
    {
        if (Age <= EntrySeconds || _fireTimer > 0)
            return false;

        _fireTimer = IsCoreExposed ? 0.52f : 0.95f;
        return true;
    }

    /// <summary>
    /// Gets the parts that fire: the reactor only when nothing else is left.
    /// </summary>
    /// <returns>The parts.</returns>
    public IEnumerable<BossPart> GunParts() => _parts.Where(part => !part.Core || IsCoreExposed);

    /// <summary>
    /// Gets the position of the centre of a part.
    /// </summary>
    /// <param name="part">The part.</param>
    /// <returns>The position.</returns>
    public Vector2 PositionOf(BossPart part) => Position + part.Offset;

    /// <summary>
    /// Lets a shot hit the ship, if it touches it.
    /// </summary>
    /// <param name="position">The centre of the shot.</param>
    /// <param name="radius">The radius of the shot.</param>
    /// <param name="part">The part that was hit, if there is one.</param>
    /// <returns>What the shot has done. A part that is destroyed is no longer one of the parts.</returns>
    public BossHit Hit(Vector2 position, float radius, out BossPart? part)
    {
        for (int i = _parts.Count - 1; i >= 0; i--)
        {
            part = _parts[i];

            if (!Playfield.Touches(position, radius, PositionOf(part), part.Radius))
                continue;

            if (part.Core && !IsCoreExposed)
                return BossHit.Shielded;

            part.Health--;

            if (part.Health > 0)
                return BossHit.Damaged;

            _parts.RemoveAt(i);
            return BossHit.Destroyed;
        }

        part = null;
        return BossHit.None;
    }
}
