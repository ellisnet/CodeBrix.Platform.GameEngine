using CodeBrix.Platform.GameEngine.Drawing.Sprites;
using CodeBrix.Platform.GameEngine.Timers;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.Platform.GameEngine.Drawing.Animation; //was previously: Gondwana.Drawing.Animation;
/// <summary>
/// Manages animation playback for a <see cref="Tile"/>, controlling animation cycles, frame timing, and raising events during the animation lifecycle.
/// </summary>
public partial class Animator : IDisposable
{
    #region events

    /// <summary>
    /// Occurs when an animation starts playing.
    /// </summary>
    public event Action<AnimatorEventArgs> Started;

    /// <summary>
    /// Occurs when an animation stops playing. The stopped cycle is still current during the event,
    /// and an animation a handler starts from here is kept. <see cref="AnimatorEventArgs.StopReason"/>
    /// tells why it stopped.
    /// </summary>
    public event Action<AnimatorEventArgs> Stopped;

    /// <summary>
    /// Occurs each time the animation advances to the next frame in the cycle.
    /// </summary>
    public event Action<AnimatorEventArgs> Cycled;

    #endregion events

    #region private/internal fields

    private readonly Tile parent;
    private bool cycling = false;
    private long LastTick = EngineSimulationClock.GetCurrentTick();
    private Cycle _currentCycle;
    private bool _disposed;

    // The animation was started while the tile's animation was paused, so its first frame is still to be shown.
    private bool _firstFramePending;

    // Changes with every start, stop and change of cycle, so code that has just called an event handler
    // can tell whether the handler replaced what was playing.
    private int _playbackVersion;

    // A host that was suspended, or a very short frame time, must not turn one update into an endless
    // run of frames and events; the clock is set to the present after this many.
    private const int MaxFramesPerUpdate = 256;

    private bool IsParentGone => _disposed || parent is Sprite { _pendingDispose: true };

    #endregion private/internal fields

    #region constructors / finalizer

    /// <summary>
    /// Initializes a new instance of the <see cref="Animator"/> class for the specified tile.
    /// </summary>
    /// <param name="tile">The tile that owns this animator.</param>
    protected internal Animator(Tile tile)
    {
        parent = tile;
    }

    /// <summary>
    /// Finalizer that ensures proper cleanup of the animator resources.
    /// </summary>
    ~Animator()
    {
        ReleaseHandlers();
    }

    #endregion constructors / finalizer

    #region properties

    /// <summary>
    /// Gets the tile that owns this animator.
    /// </summary>
    public Tile Parent
    {
        get { return parent; }
    }

    /// <summary>
    /// Gets or sets the current animation cycle.
    /// </summary>
    /// <remarks>
    /// Setting another cycle while the animation plays goes on with the first frame of that cycle; setting
    /// <see langword="null"/> ends playback without a <see cref="Stopped"/> event. Neither starts an
    /// animation that is not playing. A state machine the sprite is bound to is taken off.
    /// </remarks>
    public Cycle CurrentCycle
    {
        get { return _currentCycle; }
        set
        {
            if (ReferenceEquals(_currentCycle, value))
                return;

            if (!ReleaseStateMachine())
                return;

            _currentCycle = value;
            _firstFramePending = false;
            _playbackVersion++;

            if (!cycling)
                return;

            if (value is null || value.Sequence.FrameCount == 0)
            {
                cycling = false;
                Tile.TilesAnimating.Remove(parent);
                return;
            }

            RewindCurrentCycle(EngineSimulationClock.GetCurrentTick());
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether the animation is currently cycling.
    /// Setting this property to <c>true</c> starts the animation; setting it to <c>false</c> stops it.
    /// </summary>
    public bool IsCycling
    {
        get { return cycling; }
        set
        {
            if (cycling != value)
            {
                if (value == true)
                    StartAnimation();
                else
                    StopAnimation();
            }
        }
    }

    #endregion properties

    #region public methods

    /// <summary>
    /// Sets the current animation cycle using the specified cycle key.
    /// </summary>
    /// <param name="cycleKey">The key identifying the animation cycle to set as current.</param>
    /// <returns>The cycle that was set as the current cycle.</returns>
    public Cycle SetCurrentCycle(string cycleKey)
    {
        CurrentCycle = Cycle.GetAnimationCycle(cycleKey);
        return CurrentCycle;
    }

    /// <summary>
    /// Starts playing the current animation cycle from its first frame, which is shown at once.
    /// If no cycle is set, or the cycle has no frames, this method has no effect.
    /// Raises the <see cref="Started"/> event when the animation begins.
    /// </summary>
    /// <remarks>
    /// Every call starts the cycle again, also while it plays. Test <see cref="IsCycling"/> first to
    /// leave a running animation alone. For a sprite that is bound to a state machine this plays the
    /// animation of its state.
    /// </remarks>
    public void StartAnimation()
    {
        if (StateMachine is { } machine && !IsParentGone)
            RestartState(machine);
        else
            StartCurrentCycle(EngineSimulationClock.GetCurrentTick());
    }

    // True when the cycle is playing and no event handler has replaced it.
    private bool StartCurrentCycle(long tick)
    {
        if (IsParentGone || _currentCycle is null || _currentCycle.Sequence.FrameCount == 0)
            return false;

        cycling = true;
        int version = ++_playbackVersion;

        if (Tile.TilesAnimating.IndexOf(parent) == -1)
            Tile.TilesAnimating.Add(parent);

        RewindCurrentCycle(tick);

        if (StateMachine is null || CanContinuePlayback(version))
            Started?.Invoke(new AnimatorEventArgs(parent, this));

        return CanContinuePlayback(version);
    }

    private void RewindCurrentCycle(long tick)
    {
        LastTick = tick;
        _currentCycle.Sequence.Reset();

        _firstFramePending = parent.PauseAnimation;
        if (!_firstFramePending)
            parent.CurrentFrame = _currentCycle.Sequence.CurrentFrame;
    }

    /// <summary>
    /// Sets the current animation cycle and starts playing it.
    /// </summary>
    /// <param name="cycleKey">The key identifying the animation cycle to play.</param>
    /// <remarks>
    /// A state machine the sprite is bound to is taken off.
    /// </remarks>
    public void StartAnimation(string cycleKey)
    {
        var cycle = Cycle.GetAnimationCycle(cycleKey);

        if (!ReleaseStateMachine())
            return;

        CurrentCycle = cycle;

        // a handler may have bound a state machine, which has begun to play then
        if (StateMachine is null)
            StartAnimation();
    }

    /// <summary>
    /// Stops the current animation cycle.
    /// Raises the <see cref="Stopped"/> event and selects the next cycle if one is configured.
    /// If the cycle is configured to hide the tile and has no next cycle, the parent tile is hidden.
    /// </summary>
    /// <remarks>
    /// A cycle that ends by itself hides the tile, when it is configured to, also if it is its own next
    /// cycle, which is what a new <see cref="Cycle"/> starts with. A sprite that is bound to a state machine
    /// keeps its state and is never hidden; its state can still change by itself.
    /// </remarks>
    public void StopAnimation() => EndCycle(completed: false);

    // True when a state machine has begun another cycle, which goes on without a break.
    private bool EndCycle(bool completed)
    {
        // only perform action if actually cycling
        if (!cycling)
            return false;

        if (parent is Sprite { StateMachine: { } machine } sprite)
            return EndStateCycle(sprite, machine, completed);

        var stoppedCycle = _currentCycle;

        // a handler that started something else, or removed the tile, has the last word
        if (!NotifyStopped(completed ? AnimationStopReason.Completed : AnimationStopReason.Stopped) || stoppedCycle is null)
            return false;

        var nextCycle = stoppedCycle.NextCycle;

        if (nextCycle is not null && !ReferenceEquals(nextCycle, stoppedCycle))
            // a cycle fetched by key goes on with a copy too, so tiles that play it do not share a position
            _currentCycle = stoppedCycle._isClone ? (Cycle)nextCycle.Clone() : nextCycle;
        else if (stoppedCycle.HideTileOnCycleEnd && (completed || nextCycle is null))
            parent.Visible = false;

        return false;
    }

    // True when no handler started something else or removed the tile.
    private bool NotifyStopped(AnimationStopReason reason)
    {
        cycling = false;
        _firstFramePending = false;
        int version = ++_playbackVersion;

        _currentCycle?.Sequence.StopCycle();

        // with a state machine another cycle often follows at once, see UpdateRegistration
        if (StateMachine is null)
            Tile.TilesAnimating.Remove(parent);

        Stopped?.Invoke(new AnimatorEventArgs(parent, this, reason));

        return CanContinuePlayback(version);
    }

    /// <summary>
    /// Shifts the animation schedule forward after a global engine pause, so the animator does
    /// not churn through every frame "missed" during the pause on the first resumed cycle. The
    /// sub-frame phase the animation had when the pause began is preserved.
    /// </summary>
    /// <param name="pausedTicks">The duration of the pause, in ticks.</param>
    /// <param name="resumeTick">The current tick at the moment of resume.</param>
    internal void ShiftTimeBaselineForResume(long pausedTicks, long resumeTick)
    {
        LastTick = HighResTimer.ShiftBaselineForResume(LastTick, pausedTicks, resumeTick);
    }

    /// <summary>
    /// Restarts the clock at the present, so the time the tile's animation was paused does not count.
    /// </summary>
    internal void ResumeClock() => LastTick = EngineSimulationClock.GetCurrentTick();

    internal void CycleAnimation(long currentTick)
    {
        if (IsParentGone)
            return;

        if (parent is Sprite { StateMachine: { EvaluatesAutomatically: true } machine } sprite)
        {
            string previousState = machine.CurrentState;

            if (machine.Evaluate(currentTick))
            {
                PlayStateChange(sprite, previousState, machine.TakeNextCycle(), currentTick);
                return;
            }
        }

        if (!cycling || _currentCycle is null)
            return;

        // do not change image if animation is paused
        if (parent.PauseAnimation)
            return;

        if (_firstFramePending)
        {
            _firstFramePending = false;
            LastTick = currentTick;
            parent.CurrentFrame = _currentCycle.Sequence.CurrentFrame;
            return;
        }

        var throttle = _currentCycle.CurrentFrameThrottle;

        // if throttle is 0 or negative, stop the animation so loop doesn't hang
        if (throttle <= 0)
        {
            StopAnimation();
            return;
        }

        int version = _playbackVersion;
        int advanced = 0;

        //if "throttle" time has passed
        while (currentTick - LastTick >= throttle)
        {
            if (parent.PauseAnimation || advanced++ == MaxFramesPerUpdate)
            {
                LastTick = currentTick;
                return;
            }

            // capture the LastTick value
            LastTick += throttle;

            // cycle the frame and set the sprite image; this will add it to RefreshQueue
            parent.CurrentFrame = _currentCycle.Sequence.AdvanceFrame();

            // raise the event
            Cycled?.Invoke(new AnimatorEventArgs(parent, this));

            // a handler stopped or replaced the animation, or removed the tile
            if (_playbackVersion != version || IsParentGone)
                return;

            // if terminating cycle is done, stop the animation
            if (_currentCycle.Sequence.CycleFinished)
            {
                if (!EndCycle(completed: true))
                    return;

                version = _playbackVersion;
            }

            // recalculate throttle for the new current frame
            throttle = _currentCycle.CurrentFrameThrottle;
            if (throttle <= 0)
            {
                StopAnimation();
                return;
            }
        }
    }

    #endregion public methods

    #region IDisposable Members

    /// <summary>
    /// Ends playback, releases all event handlers and suppresses finalization.
    /// *** DO NOT CALL DIRECTLY! ***
    /// </summary>
    public void Dispose()
    {
        cycling = false;
        _playbackVersion++;
        Tile.TilesAnimating.Remove(parent);
        ReleaseHandlers();
        GC.SuppressFinalize(this);
    }

    private void ReleaseHandlers()
    {
        _disposed = true;
        Started = null;
        Stopped = null;
        Cycled = null;
    }

    #endregion IDisposable Members
}