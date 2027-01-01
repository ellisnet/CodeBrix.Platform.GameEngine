using System.Threading;
using CodeBrix.Platform.GameEngine.Timers;

namespace CodeBrix.Platform.GameEngine.Input; //CodeBrix (not from Gondwana)

/// <summary>
/// Tells a reader of input when presses it has not read yet are too old: after the engine was paused, and
/// after nothing read the input for a while. Such presses are dropped instead of arriving late.
/// </summary>
internal sealed class MissedInput
{
    private const double MaximumSecondsBetweenReads = 0.5;

    private static int _pauses;

    private int _pausesSeen = Volatile.Read(ref _pauses);
    private long _lastRead;
    private bool _started;

    /// <summary>Notes that the engine goes on after a pause.</summary>
    internal static void NotePauseEnded() => Interlocked.Increment(ref _pauses);

    /// <summary>
    /// Tells whether what happened since the last read must be dropped. Call it once for every read.
    /// </summary>
    /// <param name="tick">The tick of this read.</param>
    internal bool IsStale(long tick)
    {
        double seconds = HighResTimer.GetDuration(_lastRead, tick);
        _lastRead = tick;

        return IsStale(seconds);
    }

    /// <summary>
    /// Tells whether what happened since the last read must be dropped. Call it once for every read.
    /// </summary>
    /// <param name="secondsSinceLastRead">The time since the last read, in seconds.</param>
    internal bool IsStale(double secondsSinceLastRead)
    {
        int pauses = Volatile.Read(ref _pauses);
        bool stale = !_started || pauses != _pausesSeen || secondsSinceLastRead > MaximumSecondsBetweenReads;
        _started = true;
        _pausesSeen = pauses;

        return stale;
    }
}
