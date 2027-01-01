using System.Numerics;

namespace StarSiege.Brix.Game; //was previously: Gondwana.Demos.StarSiege;

/// <summary>
/// Decides which enemies come, when and where, and when the next wave begins. A wave is over when all of its
/// ships have been destroyed or have left the playfield.
/// </summary>
public sealed class WaveSchedule
{
    /// <summary>The number of waves before the Dreadnought.</summary>
    public const int WaveCount = 5;

    private const float SecondsBeforeFirstWave = 1.5f;
    private const float SecondsBetweenWaves = 2f;

    private float _time;
    private int _spawned;

    /// <summary>
    /// Gets the present wave, counted from one: zero before the first mission, and one more than
    /// <see cref="WaveCount"/> when the waves are over.
    /// </summary>
    public int Wave { get; private set; }

    /// <summary>Gets whether all the waves are over.</summary>
    public bool IsOver => Wave > WaveCount;

    /// <summary>Gets whether a wave has been announced and has not begun.</summary>
    public bool IsIncoming => _time < 0 && !IsOver;

    /// <summary>Gets the number of enemies the present wave has already sent.</summary>
    public int SpawnedCount => _spawned;

    /// <summary>
    /// Goes back to the first wave.
    /// </summary>
    public void Restart()
    {
        Wave = 1;
        _spawned = 0;
        _time = -SecondsBeforeFirstWave;
    }

    /// <summary>
    /// Lets time pass.
    /// </summary>
    /// <param name="seconds">How much time.</param>
    /// <param name="enemiesLeft">The number of enemies on the playfield.</param>
    /// <param name="index">For an enemy that appears, its number in the wave, counted from zero.</param>
    /// <returns>What has to happen now.</returns>
    public WaveEvent Advance(float seconds, int enemiesLeft, out int index)
    {
        index = _spawned;

        if (IsOver)
            return WaveEvent.None;

        _time += seconds;

        if (_time < 0)
            return WaveEvent.None;

        int count = EnemyCount(Wave);

        if (_spawned < count && _time >= _spawned * SpawnInterval(Wave))
        {
            _spawned++;
            return WaveEvent.SpawnEnemy;
        }

        if (_spawned != count || enemiesLeft != 0)
            return WaveEvent.None;

        Wave++;
        _spawned = 0;
        _time = -SecondsBetweenWaves;
        return IsOver ? WaveEvent.SpawnBoss : WaveEvent.None;
    }

    /// <summary>
    /// Gets the number of enemies in a wave.
    /// </summary>
    /// <param name="wave">The wave, counted from one.</param>
    /// <returns>The number of enemies.</returns>
    public static int EnemyCount(int wave) => 8 + wave * 2;

    /// <summary>
    /// Gets the time between two enemies of a wave.
    /// </summary>
    /// <param name="wave">The wave, counted from one.</param>
    /// <returns>The time in seconds.</returns>
    public static float SpawnInterval(int wave) => wave == 5 ? 0.34f : 0.55f;

    /// <summary>
    /// Gets the kind of an enemy.
    /// </summary>
    /// <param name="wave">The wave, counted from one.</param>
    /// <param name="index">The number of the enemy in the wave, counted from zero.</param>
    /// <returns>1, 2 or 3; see <see cref="Enemy.Kind"/>.</returns>
    public static int EnemyKind(int wave, int index) => wave switch
    {
        1 => 1,
        2 => 2,
        3 => index % 2 == 0 ? 1 : 3,
        4 => index % 3 == 0 ? 3 : 2,
        _ => 1 + index % 3
    };

    /// <summary>
    /// Gets where an enemy appears, above the upper edge of the playfield.
    /// </summary>
    /// <param name="wave">The wave, counted from one.</param>
    /// <param name="index">The number of the enemy in the wave, counted from zero.</param>
    /// <returns>The position of its centre.</returns>
    public static Vector2 EnemyOrigin(int wave, int index)
    {
        float x = 90 + (index % 7) * 90;

        if (wave is 2 or 4)
            x = index % 2 == 0 ? 125 : Playfield.Width - 125;

        return new Vector2(x, -45);
    }
}
