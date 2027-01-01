using Campfire.Brix.Game.Play;
using Campfire.Brix.Game.Texts;
using CodeBrix.GameEngine;
using CodeBrix.GameEngine.Input.Gamepad;
using CodeBrix.GameEngine.Screens;
using System;
using System.Threading;

namespace Campfire.Brix.Hosting;

/// <summary>
/// The screens around a game: the instructions before the first one and during a pause, and the end. They only tell the
/// rules what the player chose; the rules decide, and this class shows the screen for what the game is doing then.
/// </summary>
/// <remarks>
/// No screen pauses the engine: the rules wait by themselves, and the camera goes round the campfire behind the
/// introduction and after a win.
/// </remarks>
/// <param name="controls">The controls, for their names.</param>
/// <param name="settings">What the player chose.</param>
/// <param name="applySettings">Is called on the thread of the page after the player changed a setting.</param>
internal sealed class CampfireScreens(GameControls controls, GameSettings settings, Action applySettings)
{
    private SynchronizationContext _page;
    private GamePhase _phase;
    private string _buttonNames;
    private GameScreen _shown;

    /// <summary>Gets the screens, for the page.</summary>
    public GameScreens Screens { get; } = new(Engine.Instance) { Style = new GameScreenStyle { CentersTitle = true } };

    /// <summary>Shows the first screen. Call it on the thread of the page; all screens are made there.</summary>
    /// <param name="state">The game.</param>
    public void Start(GameSnapshot state)
    {
        _page = SynchronizationContext.Current;
        _phase = state.Phase;
        _buttonNames = ButtonNames;
        Show(state);
    }

    /// <summary>
    /// Shows another screen, or none, when the game is doing something else. Another controller may have other names on
    /// its buttons: then the texts of the open screen change. Engine thread.
    /// </summary>
    /// <param name="state">The game.</param>
    public void Follow(GameSnapshot state)
    {
        string buttonNames = ButtonNames;
        if (state.Phase != _phase)
            _page.Post(_ => Show(state), null);
        else if (buttonNames != _buttonNames)
            _page.Post(_ => Rename(state), null);
        _phase = state.Phase;
        _buttonNames = buttonNames;
    }

    private string ButtonNames => controls.NameOfButton(GamepadButtons.A) + controls.NameOfButton(GamepadButtons.Start);

    private void Show(GameSnapshot state)
    {
        GameScreen before = _shown;
        _shown = Create(state);
        if (_shown is not null)
            Screens.Open(_shown);
        if (before is not null)
            Screens.Close(before);
    }

    // The screen stays the same one, so that a button which is held down at that moment still counts.
    private void Rename(GameSnapshot state)
    {
        if (_shown is null)
            return;

        GameScreen renamed = Create(state);
        _shown.ButtonsHint = renamed.ButtonsHint;
        for (int index = 0; index < _shown.Parts.Count; index++)
            _shown.Parts[index] = renamed.Parts[index];
        Screens.Refresh();
    }

    private GameScreen Create(GameSnapshot state)
    {
        GameScreen screen = state.Phase switch
        {
            GamePhase.Introduction => CreateIntroduction(),
            GamePhase.Help => CreatePause(),
            GamePhase.Won or GamePhase.Lost => CreateEnd(state),
            _ => null,
        };
        if (screen is not null)
            screen.PausesEngine = false;
        return screen;
    }

    private string StartHint => $"Click the button, press {controls.NameOfButton(GamepadButtons.A)} on the controller, or press Enter.";

    private GameScreen CreateIntroduction()
    {
        GameScreen screen = new GameScreen("Campfire") { ButtonsHint = StartHint + " 3D sound is for headphones." }
            .AddText("It is night, and you are a little fox with a lantern. Your five friends are lost in the dark forest: the cat, the dog, the pig, the bunny and the panda. Find them and lead them back to the camp before the campfire burns out.");
        screen.Buttons.Add(CreateButton("Start the game", ScreenChoice.Confirm));
        AddInstructions(screen);
        return screen;
    }

    private GameScreen CreatePause()
    {
        var screen = new GameScreen("Campfire")
        {
            Subtitle = "The game waits for you.",
            ButtonsHint = $"Go on: {controls.NameOfButton(GamepadButtons.A)} on the controller, or Enter. New game: {controls.NameOf(GameControls.Restart, true)} on the controller, or {controls.NameOf(GameControls.Restart, false)}.",
            BackButton = CreateButton("Go on", ScreenChoice.Confirm),
        };
        screen.Buttons.Add(screen.BackButton);
        screen.Buttons.Add(CreateButton("New game", ScreenChoice.Restart, isSecondary: true));
        AddInstructions(screen);
        return screen;
    }

    private GameScreen CreateEnd(GameSnapshot state)
    {
        bool isWon = state.Phase == GamePhase.Won;
        var screen = new GameScreen(isWon ? "Everyone is home!" : "The fire went out")
        {
            Placement = GameScreenPlacement.Bottom,
            MaxWidth = 640,
            ButtonsHint = StartHint,
            Style = new GameScreenStyle { TitleSize = 30 },
        };
        screen.Parts.Add(new GameScreenText(isWon ? GameTexts.Won(state) : GameTexts.Lost(state)) { IsCentered = true });
        screen.Buttons.Add(CreateButton("Play again", ScreenChoice.Confirm));
        return screen;
    }

    private void AddInstructions(GameScreen screen)
    {
        screen.AddSection(
            "How to play",
            "Friends: call, listen, and look for a pillar of light where a friend answers. Go there, and the friend follows you. Walk back to the campfire together.",
            "Wood: the fire always burns down, and only wood keeps it alive. Green fireflies show where wood lies. Pick it up, carry it to the campfire and put it on the fire. Without wood nobody can win.",
            "You win when all five friends are at the camp. You lose when the fire is out.")
            .AddControls(controls.CreateTable());

        screen.Buttons.Add(CreateSwitch("Rumble", () => settings.Rumble, isOn => settings.Rumble = isOn));
        screen.Buttons.Add(CreateSwitch("3D sound", () => settings.ThreeDSound, isOn => settings.ThreeDSound = isOn));
    }

    // A button that switches one of the settings on and off.
    private GameScreenButton CreateSwitch(string name, Func<bool> isOn, Action<bool> set)
    {
        string Text() => $"{name}: {(isOn() ? "on" : "off")}";
        GameScreenButton button = null;
        button = new GameScreenButton(Text(), () =>
        {
            set(!isOn());
            _ = settings.SaveAsync();
            applySettings();
            button.Text = Text();
        })
        { IsSecondary = true, KeepsScreenOpen = true };
        return button;
    }

    private GameScreenButton CreateButton(string text, ScreenChoice choice, bool isSecondary = false) =>
        new(text, () => controls.Choose(choice)) { IsSecondary = isSecondary, KeepsScreenOpen = true };
}
