using System;
using System.Collections.Concurrent;
using System.Threading;
using CodeBrix.GameEngine;
using CodeBrix.GameEngine.Graphics3D;
using CodeBrix.GameEngine.Timers;
using EffectsDemo.Game.Play;
using EffectsDemo.Game.Scene;

namespace EffectsDemo.Game.Hosting;

/// <summary>
/// Runs the demo on the engine: the rules in its fixed steps, on its thread. Each finished step goes to the scene, and to the
/// page when it has something new to show. The platform gives the engine its keyboard and its controllers before.
/// </summary>
public sealed class DemoSession
{
    private const int StepsPerSecond = 60;

    private readonly Engine _engine = Engine.Instance;
    private readonly DemoRules _rules = new();
    private readonly DemoControls _controls = new();
    private readonly DemoSounds _sounds = new();
    private readonly StepFeed<DemoState> _feed = new();
    private readonly ConcurrentQueue<Action<DemoRules>> _wishes = new();
    private readonly Action<DemoDisplay> _show;
    private DemoDisplay _shown;

    /// <summary>Creates the session.</summary>
    /// <param name="show">Shows a new display; it is called on the thread of the page.</param>
    public DemoSession(Action<DemoDisplay> show)
    {
        ArgumentNullException.ThrowIfNull(show);
        _show = show;
        _feed.Show(_rules.Step(default, 0f));
        Scene = new EffectsScene(_feed);
    }

    /// <summary>Gets the picture.</summary>
    public EffectsScene Scene { get; }

    /// <summary>Starts the engine. Call it on the thread of the page, after the engine has its keyboard and its controllers.</summary>
    public void Start()
    {
        _engine.Initialize();
        _engine.Configuration.FixedUpdateRate = StepsPerSecond;
        _sounds.Load();
        _controls.Attach(_engine);
        _engine.FixedUpdate += OnFixedUpdate;
        _engine.Start(SynchronizationContext.Current);
    }

    /// <summary>Does something with the rules before the next step. Any thread.</summary>
    /// <param name="wish">What to do.</param>
    public void Do(Action<DemoRules> wish) => _wishes.Enqueue(wish);

    private void OnFixedUpdate(FixedUpdateStep step)
    {
        while (_wishes.TryDequeue(out Action<DemoRules> wish))
            wish(_rules);
        DemoState state = _rules.Step(_controls.Read(step.DeltaSeconds), (float)step.DeltaSeconds);
        _feed.Publish(state, step);
        _sounds.Follow(state);

        var display = new DemoDisplay(_rules.Settings, _rules.Selected, !_rules.IsTour && !_rules.IsPanelHidden, _rules.TourStep, Scene.FrameRate, _controls.Help);
        if (display == _shown)
            return;
        _shown = display;
        _engine.UiDispatcher?.Post(() => _show(display));
    }
}
