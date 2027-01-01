using System;
using System.Numerics;
using EffectsDemo.Game.Scene;
using EffectsDemo.Game.Settings;
using EffectsDemo.Game.Tour;

namespace EffectsDemo.Game.Play;

/// <summary>
/// What the demo does, without a picture: the settings, the tour, the panel and the camera. It belongs to one thread, the
/// one of the engine.
/// </summary>
/// <remarks>
/// The tour runs from the start, and again when nothing was touched for <see cref="IdleSeconds"/>. Everything somebody does
/// ends it. What was on the picture stays then, to go on with it; only after a tour that began by itself the settings from
/// before come back.
/// </remarks>
public sealed class DemoRules
{
    /// <summary>After how many seconds without input the tour begins by itself.</summary>
    public const float IdleSeconds = 120f;

    private const float TurnSpeed = 1.7f;
    private const float NearerSpeed = 1f;
    private const float GlideSeconds = 4f;

    // One press reaches the demo twice, from the page and from the keys. The second one must not undo the first.
    private const float SamePressSeconds = 0.3f;

    private readonly CameraRig _camera;
    private DemoSettings _before;
    private CameraView _viewBefore;
    private float _sinceTourChange;
    private float _idle;
    private float _stepTime;
    private float _sparksIn;
    private float _burstIn;

    /// <summary>Creates the demo; the tour begins.</summary>
    public DemoRules()
    {
        Settings = TourPlan.Steps[0].Settings;
        _camera = new CameraRig(TourPlan.Steps[0].View, DemoPlace.Of(Settings.LookAt));
        BeginStep(0, 0f);
        _sinceTourChange = SamePressSeconds;
    }

    /// <summary>Gets what is on.</summary>
    public DemoSettings Settings { get; private set; }

    /// <summary>Gets the picture the tour shows; -1 without the tour.</summary>
    public int TourStep { get; private set; } = -1;

    /// <summary>Gets whether the tour runs.</summary>
    public bool IsTour => TourStep >= 0;

    /// <summary>Gets whether the panel was hidden by hand.</summary>
    public bool IsPanelHidden { get; private set; }

    /// <summary>Gets the marked line of the panel.</summary>
    public int Selected { get; private set; }

    /// <summary>Gets how many handfuls of sparks were thrown.</summary>
    public int Sparks { get; private set; }

    /// <summary>Gets how many bursts went off.</summary>
    public int Bursts { get; private set; }

    /// <summary>Gets the wet log on the campfire.</summary>
    public WetLog Log { get; private set; } = WetLog.None;

    /// <summary>Notes that somebody is there. The tour ends.</summary>
    public void Touch()
    {
        _idle = 0f;
        if (!IsTour || _sinceTourChange < SamePressSeconds)
            return;

        TourStep = -1;
        _sinceTourChange = 0f;
        if (_before is not null)
        {
            Settings = _before with { Sound = Settings.Sound };
            _before = null;
            _camera.GlideTo(_viewBefore, 1.5f);
        }
    }

    /// <summary>Begins the tour from its first picture.</summary>
    public void StartTour()
    {
        if (IsTour)
            return;
        _before = null;
        _sinceTourChange = 0f;
        BeginStep(0, GlideSeconds);
    }

    /// <summary>Gives a line of the panel a value.</summary>
    /// <param name="item">The line.</param>
    /// <param name="value">The value.</param>
    public void Set(PanelItem item, float value)
    {
        Touch();
        Settings = item.Set(Settings, value);
    }

    /// <summary>Presses a line of the panel, as a click does.</summary>
    /// <param name="item">The line.</param>
    public void Press(PanelItem item)
    {
        Touch();
        Settings = item.Press(Settings);
        Act(item.Action);
    }

    /// <summary>Shows or hides the panel.</summary>
    public void TogglePanel()
    {
        Touch();
        IsPanelHidden = !IsPanelHidden;
    }

    /// <summary>Turns the camera by hand, for a mouse or a finger.</summary>
    /// <param name="right">How far to the right, in radians.</param>
    /// <param name="down">How far down, in radians.</param>
    public void Turn(float right, float down)
    {
        Touch();
        _camera.Turn(right, down);
    }

    /// <summary>Moves the camera nearer, for the wheel of a mouse.</summary>
    /// <param name="amount">How much; below 0 it goes away.</param>
    public void MoveNearer(float amount)
    {
        Touch();
        _camera.MoveNearer(amount);
    }

    /// <summary>Does one step.</summary>
    /// <param name="input">What somebody does.</param>
    /// <param name="seconds">The length of the step.</param>
    /// <returns>The state after the step.</returns>
    public DemoState Step(DemoInput input, float seconds)
    {
        _sinceTourChange += seconds;
        Log = Log.After(seconds);
        if (input.IsAnything)
            Use(input, seconds);
        else
            _idle += seconds;

        if (IsTour)
        {
            GoOn(seconds);
        }
        else if (_idle >= IdleSeconds)
        {
            DemoSettings own = Settings;
            CameraView view = _camera.View;
            StartTour();
            _before = own;
            _viewBefore = view;
        }

        _camera.Step(seconds, Settings.Orbits, DemoPlace.Of(Settings.LookAt) + (Vector3.UnitY * (IsTour ? TourPlan.Steps[TourStep].LooksUp(_stepTime) : 0f)));
        return new DemoState(Settings, _camera.View, _camera.Target, Sparks, Bursts, Log);
    }

    private void Use(DemoInput input, float seconds)
    {
        // The press that ends the tour does nothing else with the panel: its line was not to be seen.
        bool wasTour = IsTour;
        Touch();
        if (input.Look != default)
            _camera.Turn(input.Look.X * TurnSpeed * seconds, -input.Look.Y * TurnSpeed * 0.6f * seconds);
        if (input.Nearer != 0f)
            _camera.MoveNearer(input.Nearer * NearerSpeed * seconds);
        if (input.Sparks)
            Act(DemoAction.Sparks);
        if (input.Burst)
            Act(DemoAction.Burst);
        if (input.WetLog)
            Act(DemoAction.WetLog);
        if (wasTour)
            return;

        if (input.ToggleOrbit)
            Settings = Settings with { Orbits = !Settings.Orbits };
        if (input.TogglePanel)
            IsPanelHidden = !IsPanelHidden;
        if (!IsPanelHidden)
        {
            int count = Panel.Items.Count;
            Selected = (((Selected + input.Select) % count) + count) % count;
            if (input.Change != 0)
                Settings = Panel.Items[Selected].Change(Settings, input.Change);
            if (input.Press)
            {
                Settings = Panel.Items[Selected].Press(Settings);
                Act(Panel.Items[Selected].Action);
            }
        }

        if (input.Tour)
            Act(DemoAction.Tour);
    }

    private void Act(DemoAction action)
    {
        switch (action)
        {
            case DemoAction.Sparks:
                Sparks++;
                break;
            case DemoAction.Burst:
                Bursts++;
                break;
            case DemoAction.WetLog:
                // It needs a fire to lie on.
                Settings = Settings with { Fire = true };
                Log = Log.Lay();
                break;
            case DemoAction.Tour when _sinceTourChange >= SamePressSeconds:
                StartTour();
                break;
        }
    }

    private void GoOn(float seconds)
    {
        TourStep step = TourPlan.Steps[TourStep];
        _stepTime += seconds;
        if (_stepTime >= step.Seconds)
        {
            BeginStep((TourStep + 1) % TourPlan.Steps.Count, GlideSeconds);
            return;
        }

        Settings = step.SettingsAt(_stepTime) with { Sound = Settings.Sound };
        if (step.WetLogAt > 0f && _stepTime >= step.WetLogAt && _stepTime - seconds < step.WetLogAt)
            Log = Log.Lay();
        if (IsTime(ref _sparksIn, step.SparksEvery, seconds))
            Sparks++;
        if (IsTime(ref _burstIn, step.BurstsEvery, seconds))
            Bursts++;
    }

    private void BeginStep(int number, float glideSeconds)
    {
        TourStep step = TourPlan.Steps[number];
        TourStep = number;
        Settings = step.Settings with { Sound = Settings.Sound };
        _stepTime = 0f;
        _sparksIn = MathF.Min(step.SparksEvery, 1.5f);
        _burstIn = MathF.Min(step.BurstsEvery, 1.5f);
        _camera.GlideTo(step.View, glideSeconds);
    }

    private static bool IsTime(ref float left, float every, float seconds)
    {
        if (every <= 0f)
            return false;
        left -= seconds;
        if (left > 0f)
            return false;
        left += every;
        return true;
    }
}
