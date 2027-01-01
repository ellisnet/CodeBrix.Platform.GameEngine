namespace StarSiege.Brix.Game; //CodeBrix (not from Gondwana)

/// <summary>
/// What <see cref="WaveSchedule"/> asks for.
/// </summary>
public enum WaveEvent
{
    /// <summary>Nothing new.</summary>
    None,

    /// <summary>The next enemy of the wave appears.</summary>
    SpawnEnemy,

    /// <summary>The last wave is over and the Dreadnought appears.</summary>
    SpawnBoss
}
