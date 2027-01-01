using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using CodeBrix.GameEngine.Input.Actions;
using CodeBrix.GameEngine.Input.Gamepad;
using CodeBrix.GameEngine.Timers;
using Microsoft.Extensions.Logging;

namespace CodeBrix.GameEngine.Screens;

/// <summary>
/// Opens and closes the screens of a game (introduction, pause, end), pauses the engine meanwhile, and lets the player
/// use them with the controller and the keyboard. The view of the Host shows them, and adds the mouse and touch.
/// </summary>
/// <remarks>
/// <para>
/// Controller: left and right select a button, A presses it, B goes back, Menu goes back or presses the first button,
/// the right stick and up and down scroll a long text. Keyboard: the arrow keys, Enter or the space bar, Escape, and
/// page up and page down. With <see cref="GameScreen.ButtonsInColumn"/> up and down select, and the right stick
/// scrolls.
/// </para>
/// <para>
/// One press never acts twice. What is held when a screen opens does not act in the screen, and a button acts when
/// the press ends, so nothing is held any more when the game goes on.
/// </para>
/// <para>
/// A screen that is opened while another one is open lies over it, and the other one is back when it closes. The
/// engine goes on when no screen needs the pause any more, but only if the pause came from here: a game the player
/// paused before stays paused. <see cref="Open"/> and <see cref="Close()"/> can be called on any thread;
/// <see cref="Changed"/> comes on the thread that made the change.
/// </para>
/// </remarks>
public sealed class GameScreens : IDisposable
{
    private const string SelectPrevious = "Previous";
    private const string SelectNext = "Next";
    private const string Up = "Up";
    private const string Down = "Down";
    private const string PageUp = "PageUp";
    private const string PageDown = "PageDown";
    private const string Confirm = "Confirm";
    private const string Back = "Back";
    private const string Menu = "Menu";

    private const double ScrollUnitsPerSecond = 700;
    private const double PageUnits = 300;
    private const double LongestStep = 0.1;

    private static readonly InputRepeat SelectionRepeat = new(0.45, 0.14);

    private readonly object _gate = new();
    private readonly Engine? _engine;
    private readonly Func<bool> _isPaused;
    private readonly Action _pause;
    private readonly Action _resume;
    private readonly Action _refreshGamepads;
    private readonly Func<InputActionMap> _createInput;
    private readonly List<GameScreen> _open = [];

    private InputActionMap? _input;
    private GameScreen? _inputFor;
    private GameScreenButton? _selected;
    private GameScreenButton? _pressed;
    private string? _pressedBy;
    private bool _pausedHere;
    private bool _running;
    private GameScreenStyle _style = new();
    private int _contentVersion;

    /// <summary>Creates the screens of a game.</summary>
    /// <param name="engine">The engine to pause while a screen is open.</param>
    public GameScreens(Engine engine)
        : this(
            () => engine.IsPaused,
            () => engine.Pause(),
            () => engine.Resume(),
            () => RefreshGamepads(engine),
            () => new InputActionMap(CreateBindings()))
    {
        ArgumentNullException.ThrowIfNull(engine);
        _engine = engine;
        engine.Resumed += OnEngineResumed;
    }

    /// <summary>Creates the screens without an engine, for tests.</summary>
    /// <param name="isPaused">Says whether the game is paused.</param>
    /// <param name="pause">Pauses it.</param>
    /// <param name="resume">Lets it go on.</param>
    /// <param name="refreshGamepads">Reads the gamepads when nobody else does.</param>
    /// <param name="createInput">Creates the map that reads the keys and buttons of the screens.</param>
    internal GameScreens(Func<bool> isPaused, Action pause, Action resume, Action refreshGamepads, Func<InputActionMap> createInput)
    {
        _isPaused = isPaused;
        _pause = pause;
        _resume = resume;
        _refreshGamepads = refreshGamepads;
        _createInput = createInput;
    }

    /// <summary>Raised when another screen is open, another button is selected or pressed, or a text changed.</summary>
    public event Action? Changed;

    /// <summary>Raised when the text of the open screen should scroll by a number of units; down is positive.</summary>
    public event Action<double>? Scrolled;

    /// <summary>Gets or sets the looks of all screens that have none of their own.</summary>
    public GameScreenStyle Style
    {
        get => _style;
        set
        {
            _style = value ?? throw new ArgumentNullException(nameof(value));
            NoteContent();
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Gets the controls of the game, whose presses are forgotten when the last screen closes. Put the map of the game
    /// in here if it is read while a screen is open, which only happens when <see cref="GameScreen.PausesEngine"/> is off.
    /// </summary>
    public IList<InputActionMap> GameControls { get; } = new List<InputActionMap>();

    /// <summary>Gets the screen the player sees, or <see langword="null"/> when none is open.</summary>
    public GameScreen? Current
    {
        get
        {
            lock (_gate)
                return _open.Count == 0 ? null : _open[^1];
        }
    }

    /// <summary>Gets whether a screen is open.</summary>
    public bool IsOpen => Current is not null;

    /// <summary>Gets the button that <c>A</c> and Enter press, or <see langword="null"/> when there is none.</summary>
    public GameScreenButton? SelectedButton
    {
        get
        {
            lock (_gate)
                return _selected;
        }
    }

    /// <summary>Gets the button the player holds down with the controller or the keyboard, or <see langword="null"/>.</summary>
    public GameScreenButton? PressedButton
    {
        get
        {
            lock (_gate)
                return _pressed;
        }
    }

    /// <summary>Gets a number that changes when a view must build the open screen anew, and not when only a button is selected.</summary>
    internal int ContentVersion => Volatile.Read(ref _contentVersion);

    /// <summary>Opens a screen, over the one that is open. Nothing happens if it is open already.</summary>
    /// <param name="screen">The screen.</param>
    public void Open(GameScreen screen)
    {
        ArgumentNullException.ThrowIfNull(screen);
        lock (_gate)
        {
            if (_open.Contains(screen))
                return;

            _open.Add(screen);
            ForgetPress();
            _selected = screen.Buttons.FirstOrDefault();
        }

        NoteContent();
        UpdatePause();
        Changed?.Invoke();
    }

    /// <summary>Closes the screen the player sees. The one below it, if any, is open again.</summary>
    public void Close()
    {
        if (Current is { } screen)
            Close(screen);
    }

    /// <summary>Closes a screen, wherever it lies. Nothing happens if it is not open.</summary>
    /// <param name="screen">The screen.</param>
    public void Close(GameScreen screen)
    {
        ArgumentNullException.ThrowIfNull(screen);
        CloseWhere(open => ReferenceEquals(open, screen));
    }

    /// <summary>Closes all screens.</summary>
    public void CloseAll() => CloseWhere(_ => true);

    /// <summary>Selects a button of the open screen, as left and right do.</summary>
    /// <param name="button">The button.</param>
    public void Select(GameScreenButton button)
    {
        lock (_gate)
        {
            if (_pressed is not null || ReferenceEquals(_selected, button) || !IsInCurrent(button))
                return;
            _selected = button;
        }
        Changed?.Invoke();
    }

    /// <summary>
    /// Does what a button does, as a click on it. Nothing happens if the button is not on the open screen, so a late
    /// second click does no harm.
    /// </summary>
    /// <param name="button">The button.</param>
    public void Press(GameScreenButton button)
    {
        GameScreen screen;
        lock (_gate)
        {
            if (_running || !IsInCurrent(button))
                return;
            screen = _open[^1];
            ForgetPress();
            _selected = button;
            _running = true;
        }

        try
        {
            button.Action?.Invoke();
        }
        finally
        {
            lock (_gate)
                _running = false;
            if (button.KeepsScreenOpen)
                Changed?.Invoke();
            else
                Close(screen);
        }
    }

    /// <summary>Tells that a text or a button of the open screen was changed.</summary>
    public void Refresh()
    {
        lock (_gate)
        {
            if (!IsInCurrent(_selected))
                _selected = _open.Count == 0 ? null : _open[^1].Buttons.FirstOrDefault();
        }
        NoteContent();
        Changed?.Invoke();
    }

    /// <summary>
    /// Reads the controller and the keyboard while a screen is open. The view of the Host calls it for every frame; call
    /// it yourself only if the game shows the screens in a way of its own. Always use the same thread.
    /// </summary>
    /// <param name="elapsedSeconds">The time since the last call.</param>
    public void Poll(double elapsedSeconds)
    {
        var screen = Current;
        if (screen is null)
        {
            DropInput();
            return;
        }

        double elapsed = elapsedSeconds > 0 ? Math.Min(elapsedSeconds, LongestStep) : 0;
        _refreshGamepads();

        // A map that has just begun ignores what is held already: the press that opened the screen does nothing in it.
        if (_input is null || !ReferenceEquals(_inputFor, screen))
        {
            DropInput();
            _input = _createInput();
            _input.SetRepeat(SelectPrevious, SelectionRepeat);
            _input.SetRepeat(SelectNext, SelectionRepeat);
            _input.SetRepeat(Up, SelectionRepeat);
            _input.SetRepeat(Down, SelectionRepeat);
            _input.SetRepeat(PageUp, SelectionRepeat);
            _input.SetRepeat(PageDown, SelectionRepeat);
            _inputFor = screen;
        }

        var input = _input;
        input.Update(elapsed);
        ReadSelection(screen, input);
        ReadScrolling(screen, input, elapsed);
        ReadPresses(screen, input);
    }

    /// <summary>Closes all screens and lets go of the engine.</summary>
    public void Dispose()
    {
        CloseAll();
        DropInput();
        if (_engine is not null)
            _engine.Resumed -= OnEngineResumed;
    }

    /// <summary>Tells that the game goes on. If that happens behind an open screen, it is paused again.</summary>
    internal void OnEngineResumed() => UpdatePause();

    /// <summary>Creates the bindings of the screens. The codes of the keys are those of Windows on every system.</summary>
    /// <returns>The bindings.</returns>
    internal static InputBindingProfile CreateBindings() => new InputBindingProfile("Screens")
        .Bind(SelectPrevious, InputBinding.Key(37), InputBinding.DPad(StickDirection.Left), InputBinding.StickPush(GamepadStick.Left, StickDirection.Left))
        .Bind(SelectNext, InputBinding.Key(39), InputBinding.DPad(StickDirection.Right), InputBinding.StickPush(GamepadStick.Left, StickDirection.Right))
        .Bind(Up, InputBinding.Key(38), InputBinding.DPad(StickDirection.Up), InputBinding.StickPush(GamepadStick.Left, StickDirection.Up))
        .Bind(Down, InputBinding.Key(40), InputBinding.DPad(StickDirection.Down), InputBinding.StickPush(GamepadStick.Left, StickDirection.Down))
        .Bind(PageUp, InputBinding.Key(33))
        .Bind(PageDown, InputBinding.Key(34))
        .Bind(Confirm, InputBinding.Key(13), InputBinding.Key(32), InputBinding.GamepadButton("A"))
        .Bind(Back, InputBinding.Key(27), InputBinding.GamepadButton("B"))
        .Bind(Menu, InputBinding.GamepadButton("Start"));

    // The cycle of the engine reads the gamepads, but not before the start and not during a pause.
    private static void RefreshGamepads(Engine engine)
    {
        if (!engine.IsRunning || engine.IsPaused)
            engine.Input.UpdateGamepadState(HighResTimer.GetCurrentTick());
    }

    private void ReadSelection(GameScreen screen, InputActionMap input)
    {
        int step = (input.IsTriggered(SelectNext) ? 1 : 0) - (input.IsTriggered(SelectPrevious) ? 1 : 0);
        if (screen.ButtonsInColumn)
            step += (input.IsTriggered(Down) ? 1 : 0) - (input.IsTriggered(Up) ? 1 : 0);
        if (step == 0 || screen.Buttons.Count == 0)
            return;

        GameScreenButton? next;
        lock (_gate)
        {
            int place = _selected is null ? -1 : screen.Buttons.IndexOf(_selected);
            next = screen.Buttons[Math.Clamp(place + Math.Sign(step), 0, screen.Buttons.Count - 1)];
        }
        Select(next);
    }

    private void ReadScrolling(GameScreen screen, InputActionMap input, double elapsed)
    {
        double speed = -input.GetStick(GamepadStick.Right).Y;
        if (Math.Abs(speed) < input.StickDeadZone)
            speed = 0;
        if (!screen.ButtonsInColumn)
            speed += (input.IsHeld(Down) ? 1 : 0) - (input.IsHeld(Up) ? 1 : 0);

        double distance = Math.Clamp(speed, -1, 1) * ScrollUnitsPerSecond * elapsed;
        distance += ((input.IsTriggered(PageDown) ? 1 : 0) - (input.IsTriggered(PageUp) ? 1 : 0)) * PageUnits;
        if (distance != 0)
            Scrolled?.Invoke(distance);
    }

    private void ReadPresses(GameScreen screen, InputActionMap input)
    {
        GameScreenButton? finished = null;
        bool changed = false;
        lock (_gate)
        {
            if (!ReferenceEquals(Current, screen))
                return;

            if (_pressedBy is null)
            {
                (_pressedBy, _pressed) =
                    input.WasPressed(Confirm) ? (Confirm, _selected)
                    : input.WasPressed(Back) && screen.BackButton is not null ? (Back, screen.BackButton)
                    : input.WasPressed(Menu) ? (Menu, screen.BackButton ?? screen.Buttons.FirstOrDefault())
                    : ((string?)null, (GameScreenButton?)null);
                changed = _pressed is not null;
            }

            if (_pressedBy is not null && (!input.IsHeld(_pressedBy) || input.WasReleased(_pressedBy)))
            {
                finished = _pressed;
                ForgetPress();
            }
        }

        if (finished is not null)
            Press(finished);
        else if (changed)
            Changed?.Invoke();
    }

    private void CloseWhere(Predicate<GameScreen> isClosed)
    {
        bool closedAll;
        lock (_gate)
        {
            var seen = _open.Count == 0 ? null : _open[^1];
            if (_open.RemoveAll(isClosed) == 0)
                return;

            closedAll = _open.Count == 0;
            var current = closedAll ? null : _open[^1];
            if (!ReferenceEquals(seen, current))
            {
                ForgetPress();
                _selected = current?.Buttons.FirstOrDefault();
            }
        }

        if (closedAll)
            ForgetGamePresses();
        NoteContent();
        UpdatePause();
        Changed?.Invoke();
    }

    // Pauses or resumes outside the lock: pausing waits for the engine thread, which may be opening a screen.
    private void UpdatePause()
    {
        bool pause = false;
        bool resume = false;
        lock (_gate)
        {
            bool wanted = _open.Exists(screen => screen.PausesEngine);
            bool isPaused = _isPaused();
            if (wanted && !isPaused)
                pause = _pausedHere = true;
            else if (!wanted && _pausedHere)
            {
                _pausedHere = false;
                resume = isPaused;
            }
        }

        if (pause)
            _pause();
        if (resume)
            _resume();
    }

    // What was pressed while the screen was open must not arrive in the game now. What is still held stays held.
    private void ForgetGamePresses()
    {
        foreach (var map in GameControls)
        {
            try
            {
                map.Poll(1); // longer than the time after which the map drops presses it has missed
                map.ClearLatched();
            }
            catch (Exception failure)
            {
                Engine.Logger.LogError(failure, "The presses of the game could not be dropped when a screen closed.");
            }
        }
    }

    private bool IsInCurrent(GameScreenButton? button) => button is not null && _open.Count > 0 && _open[^1].Buttons.Contains(button);

    private void NoteContent() => Interlocked.Increment(ref _contentVersion);

    private void ForgetPress()
    {
        _pressed = null;
        _pressedBy = null;
    }

    private void DropInput()
    {
        _input?.Detach();
        _input = null;
        _inputFor = null;
    }
}
