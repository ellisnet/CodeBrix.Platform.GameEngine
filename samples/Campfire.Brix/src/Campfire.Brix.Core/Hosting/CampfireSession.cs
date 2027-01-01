using Campfire.Brix.Audio;
using Campfire.Brix.Game;
using Campfire.Brix.Game.Play;
using Campfire.Brix.Game.Texts;
using CodeBrix.GameEngine;
using CodeBrix.GameEngine.Graphics3D;
using CodeBrix.GameEngine.Screens;
using CodeBrix.GameEngine.Timers;
using System;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;

namespace Campfire.Brix.Hosting;

/// <summary>
/// Runs the game on the engine. The engine has no render surface here: it gives the game its clock, its input, its
/// sound and its pause, and the picture is drawn elsewhere from the steps this class publishes.
/// </summary>
/// <remarks>
/// The rules run in the engine's fixed steps, on the engine thread. After each step the finished state goes to the
/// <see cref="StepFeed{T}"/>, and to the page when the display looks different.
/// </remarks>
public sealed class CampfireSession
{
    private const int StepsPerSecond = 60;
    private const int StepsPerDisplay = 4;
    private const float MessageSeconds = 4f;
    private const float AnswerSeconds = 3.2f;

    private readonly Engine _engine = Engine.Instance;
    private readonly GameBalance _balance = GameBalance.Default;
    private readonly GameControls _controls = new();
    private readonly GameSounds _sounds = new();
    private readonly GameRumble _rumble;
    private readonly GameSettings _settings = new();
    private readonly CampfireScreens _screens;
    private readonly StepFeed<GameSnapshot> _feed;
    private readonly Action<GameDisplay> _show;

    private GameDisplay _shown;
    private string _message = string.Empty;
    private float _messageSeconds;
    private bool _isAnswer;

    /// <summary>Creates the session.</summary>
    /// <param name="feed">Where the scene reads the steps from.</param>
    /// <param name="show">Shows a new display; it is called on the thread of the page.</param>
    public CampfireSession(StepFeed<GameSnapshot> feed, Action<GameDisplay> show)
    {
        ArgumentNullException.ThrowIfNull(feed);
        ArgumentNullException.ThrowIfNull(show);
        _feed = feed;
        _show = show;
        _rumble = new GameRumble(_balance);
        _screens = new CampfireScreens(_controls, _settings, ApplySettings);
        Game = new CampfireGame(_balance, Environment.TickCount);
        _feed.Show(Game.Current);
    }

    /// <summary>Gets the rules. They belong to the engine thread.</summary>
    public CampfireGame Game { get; }

    /// <summary>Gets the screens before, between and after the games.</summary>
    public GameScreens Screens => _screens.Screens;

    /// <summary>
    /// Reads the settings and starts the engine, which has its keyboard and its controllers already. Call it on the thread of
    /// the page.
    /// </summary>
    /// <returns>A task that ends when the engine runs.</returns>
    public async Task StartAsync()
    {
        await _settings.LoadAsync();
        _engine.Initialize();
        _engine.Configuration.FixedUpdateRate = StepsPerSecond;
        _sounds.Load();
        ApplySettings();
        _controls.Attach(_engine);
        _engine.FixedUpdate += OnFixedUpdate;
        _engine.Paused += OnPaused;
        _screens.Start(Game.Current);
        _engine.Start(SynchronizationContext.Current);
    }

    private void ApplySettings() => _sounds.Apply(_settings);

    private void OnFixedUpdate(FixedUpdateStep step)
    {
        float seconds = (float)step.DeltaSeconds;
        int before = Game.Current.Game;
        GameSnapshot state = Game.Step(_controls.Read(step.DeltaSeconds), seconds);

        // Between two games everything is somewhere else: there is nothing to draw between them.
        _feed.Publish(state, step, isJump: state.Game != before);
        _sounds.Follow(state);
        if (_settings.Rumble && _controls.IsController)
            _rumble.Follow(state, seconds);
        _screens.Follow(state);
        ReadMessages(state, seconds);
        if (state.Step % StepsPerDisplay == 0)
            Show(state);
    }

    // The engine pauses when the window is minimized. The player comes back to the instructions, not into the game.
    private void OnPaused()
    {
        if (Game.Phase != GamePhase.Playing)
            return;

        Game.ShowHelp();
        _feed.Show(Game.Current);
        _screens.Follow(Game.Current);
        Show(Game.Current);
    }

    private void ReadMessages(GameSnapshot state, float seconds)
    {
        if (state.Phase == GamePhase.Playing)
            _messageSeconds -= seconds;
        if (_messageSeconds <= 0f)
            _message = string.Empty;
        foreach (GameEvent happened in state.Events)
        {
            if (happened.Kind == GameEventKind.Started)
                _message = string.Empty;

            // The nearest friend answers first, and its answer is the one to read. The others are there to be heard and seen.
            string text = GameTexts.Message(happened, state);
            bool isAnswer = happened.Kind == GameEventKind.Answered;
            if (text.Length == 0 || (isAnswer && _isAnswer && _messageSeconds > 0f))
                continue;

            _message = text;
            _messageSeconds = isAnswer ? AnswerSeconds : MessageSeconds;
            _isAnswer = isAnswer;
        }
    }

    private void Show(GameSnapshot state)
    {
        GameDisplay display = CreateDisplay(state);
        if (display == _shown)
            return;

        _shown = display;
        _engine.UiDispatcher?.Post(() => _show(display));
    }

    private GameDisplay CreateDisplay(GameSnapshot state)
    {
        int friends = 0;
        foreach (FriendSnapshot friend in state.Friends)
            friends |= (int)friend.State << ((int)friend.Kind * 2);

        Vector2 toCamp = -state.Fox.Position;
        float turn = Headings.Turn(state.CameraHeading, Headings.Of(toCamp));
        return new GameDisplay(
            state.Phase,
            (int)MathF.Ceiling(state.Fire * 100f),
            GameTexts.Fire(state.Fire, _balance),
            state.Fire < _balance.LowFire,
            state.WoodCarried,
            friends,
            state.FriendsHome,
            GameTexts.Hint(state.Hint, _controls.NameOf(GameControls.Wood), _controls.NameOf(GameControls.Call)),
            _message,
            $"Help and pause: {_controls.NameOf(GameControls.Help, false)}, or {_controls.NameOf(GameControls.Help, true)} on the controller",
            (int)MathF.Round(toCamp.Length()),
            (int)MathF.Round(-turn * 180f / MathF.PI));
    }
}
