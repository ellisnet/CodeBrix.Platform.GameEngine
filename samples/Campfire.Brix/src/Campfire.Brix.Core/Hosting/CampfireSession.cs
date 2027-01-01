using Campfire.Brix.Audio;
using Campfire.Brix.Game;
using Campfire.Brix.Game.Forest;
using Campfire.Brix.Game.Play;
using Campfire.Brix.Game.Texts;
using Campfire.Brix.Rendering;
using CodeBrix.Platform.GameEngine;
using CodeBrix.Platform.GameEngine.Host;
using CodeBrix.Platform.GameEngine.Host.Input.Gamepad;
using CodeBrix.Platform.GameEngine.Timers;
using Microsoft.UI.Xaml;
using System;
using System.IO;
using System.Numerics;
using System.Threading;

namespace Campfire.Brix.Hosting;

/// <summary>
/// Runs the game on the engine. The engine has no render surface here: it gives the game its clock, its input, its
/// sound and its pause, and the picture is drawn elsewhere from the steps this class publishes.
/// </summary>
/// <remarks>
/// The rules run in the engine's fixed steps, on the engine thread. After each step the finished state goes to the
/// <see cref="SceneFeed"/>, and to the page when the display looks different.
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
    private readonly SceneFeed _feed;
    private readonly Action<GameDisplay> _show;

    private GameDisplay _shown;
    private string _message = string.Empty;
    private float _messageSeconds;
    private bool _isAnswer;

    /// <summary>Creates the session.</summary>
    /// <param name="feed">Where the renderer reads the steps from.</param>
    /// <param name="show">Shows a new display; it is called on the thread of the page.</param>
    public CampfireSession(SceneFeed feed, Action<GameDisplay> show)
    {
        ArgumentNullException.ThrowIfNull(feed);
        ArgumentNullException.ThrowIfNull(show);
        _feed = feed;
        _show = show;
        Game = new CampfireGame(_balance, Environment.TickCount);
        _feed.Publish(Game.Current, HighResTimer.GetCurrentTick(), 1d / StepsPerSecond);
    }

    /// <summary>Gets the rules. They belong to the engine thread.</summary>
    public CampfireGame Game { get; }

    /// <summary>Starts the engine. Call it on the thread of the page.</summary>
    /// <param name="keyboard">The element that has the keyboard focus while the game is played.</param>
    public void Start(UIElement keyboard)
    {
        _engine.InitializeCodeBrixKeyboardAdapter(keyboard);
        _engine.InitializeSdlGamepadManager();
        _engine.Initialize();
        _engine.Configuration.FixedUpdateRate = StepsPerSecond;
        _sounds.Load(Path.Combine(AppContext.BaseDirectory, "Assets", "sounds"));
        _controls.Attach(_engine);
        _engine.FixedUpdate += OnFixedUpdate;
        _engine.Paused += OnPaused;
        _engine.Start(SynchronizationContext.Current);
    }

    /// <summary>Does what the button for starting and continuing does. Any thread.</summary>
    public void PressConfirm() => _controls.Press(GameControls.Confirm);

    /// <summary>Does what the button for a new game does. Any thread.</summary>
    public void PressRestart() => _controls.Press(GameControls.Restart);

    private void OnFixedUpdate(FixedUpdateStep step)
    {
        float seconds = (float)step.DeltaSeconds;
        GameSnapshot state = Game.Step(_controls.Read(step.DeltaSeconds), seconds);
        _feed.Publish(state, step.Tick, step.DeltaSeconds);
        _sounds.Follow(state);
        ReadMessages(state, seconds);
        if (state.Step % StepsPerDisplay == 0)
            Show(state);
    }

    // The engine pauses when the window is minimized. The player comes back to the instructions, not into the game.
    private void OnPaused()
    {
        Game.ShowHelp();
        _feed.Publish(Game.Current, HighResTimer.GetCurrentTick(), 1d / StepsPerSecond);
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
            GameTexts.Hint(state.Hint, _controls.Device),
            _message,
            (int)MathF.Round(toCamp.Length()),
            (int)MathF.Round(-turn * 180f / MathF.PI),
            state.Phase switch
            {
                GamePhase.Won => $"All five friends are safe at the campfire. You needed {GameTexts.Duration(state.PlayedSeconds)}.",
                GamePhase.Lost => $"It is dark now, and {GameTexts.StillMissing(state)} {(state.FriendsHome == 4 ? "is" : "are")} still out there. Bring wood to the fire before you walk far, and again when it is low.",
                _ => string.Empty,
            });
    }
}
