namespace StarSiege.Brix.Game; //CodeBrix (not from Gondwana)

/// <summary>
/// What a shot has done to the <see cref="Dreadnought"/>.
/// </summary>
public enum BossHit
{
    /// <summary>It has missed.</summary>
    None,

    /// <summary>It has hit the reactor, but the shield holds as long as there are other parts.</summary>
    Shielded,

    /// <summary>It has damaged a part.</summary>
    Damaged,

    /// <summary>It has destroyed a part.</summary>
    Destroyed
}
