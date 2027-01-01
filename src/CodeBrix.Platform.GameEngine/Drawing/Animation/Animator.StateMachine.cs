using CodeBrix.Platform.GameEngine.Drawing.Sprites;
using CodeBrix.Platform.GameEngine.Timers;

namespace CodeBrix.Platform.GameEngine.Drawing.Animation; //was previously: Gondwana.Drawing.Animation;

// The playback of a sprite that is bound to a state machine. Nothing here runs for any other tile.
public partial class Animator
{
    private SpriteStateMachine? StateMachine => (parent as Sprite)?.StateMachine;

    private bool CanContinuePlayback(int version) => _playbackVersion == version && !IsParentGone;

    // Another cycle was asked for: takes the state machine off. False when a handler of the event has
    // started something else or removed the sprite, which has precedence.
    private bool ReleaseStateMachine()
    {
        if (parent is not Sprite { StateMachine: { } machine } sprite)
            return true;

        int version = _playbackVersion;
        sprite.ClearStateMachine();
        UpdateRegistration();
        sprite.RaiseStateChanged(machine.CurrentState);

        return CanContinuePlayback(version);
    }

    private void RestartState(SpriteStateMachine machine)
    {
        machine.Activated = true;
        machine.CancelTransition();
        PlayStateCycle(machine.TakeNextCycle(), EngineSimulationClock.GetCurrentTick());
    }

    internal void ResumeState(Cycle? cycle) => PlayStateCycle(cycle, EngineSimulationClock.GetCurrentTick());

    // The state has changed already: tells it, then plays what belongs to it.
    internal bool PlayStateChange(Sprite sprite, string? previousState, Cycle? cycle, long tick)
    {
        int version = _playbackVersion;
        bool playing = false;

        try
        {
            sprite.RaiseStateChanged(previousState);
        }
        finally
        {
            // A handler can select another state, replace what is playing, or dispose the sprite.
            if (CanContinuePlayback(version))
                playing = PlayStateCycle(cycle, tick);
        }

        return playing;
    }

    private bool PlayStateCycle(Cycle? cycle, long tick)
    {
        try
        {
            if (cycling && !NotifyStopped(AnimationStopReason.Interrupted))
                return false;

            _currentCycle = cycle!;
            _firstFramePending = false;
            _playbackVersion++;

            return cycle is not null && StartCurrentCycle(tick);
        }
        finally
        {
            UpdateRegistration();
        }
    }

    // True when another cycle has begun, which goes on from the time the last one ended at.
    private bool EndStateCycle(Sprite sprite, SpriteStateMachine machine, bool completed)
    {
        try
        {
            if (!completed)
                machine.CancelTransition();

            if (!NotifyStopped(completed ? AnimationStopReason.Completed : AnimationStopReason.Stopped) || !completed)
                return false;

            if (machine.IsTransitioning)
                return PlayStateCycle(machine.TakeNextCycle(), LastTick);

            string previousState = machine.CurrentState;

            return machine.CompleteStateCycle()
                && PlayStateChange(sprite, previousState, machine.TakeNextCycle(), LastTick);
        }
        finally
        {
            UpdateRegistration();
        }
    }

    // A sprite whose state can change by itself is looked at in every update, also while nothing plays.
    private void UpdateRegistration()
    {
        bool isRegistered = Tile.TilesAnimating.Contains(parent);
        bool isNeeded = !IsParentGone && (cycling || StateMachine is { EvaluatesAutomatically: true });

        if (isNeeded && !isRegistered)
            Tile.TilesAnimating.Add(parent);
        else if (!isNeeded && isRegistered)
            Tile.TilesAnimating.Remove(parent);
    }
}
