using System;
using System.Collections.Generic;

namespace CodeBrix.GameEngine.Screens;

/// <summary>Where a screen stands in the window.</summary>
public enum GameScreenPlacement
{
    /// <summary>In the middle.</summary>
    Center,

    /// <summary>At the lower edge, so that the picture of the game above it can be seen.</summary>
    Bottom,
}

/// <summary>
/// One screen over the game: a title, texts that scroll when they are long, and buttons that always stay in view.
/// <see cref="GameScreens"/> opens it.
/// </summary>
/// <remarks>
/// Build a screen once and open it as often as needed, or build it anew each time. Change a screen only while it is
/// closed, or call <see cref="GameScreens.Refresh"/> afterwards.
/// </remarks>
/// <example>
/// <code>
/// var introduction = new GameScreen("My Game") { ButtonsHint = "Click the button, press A, or press Enter." }
///     .AddText("It is night, and you are a little fox with a lantern.")
///     .AddSection("How to play", "Find your friends.", "Keep the fire alive.")
///     .AddButton("Start the game", game.Begin);
/// </code>
/// </example>
public sealed class GameScreen
{
    /// <summary>Creates a screen.</summary>
    /// <param name="title">The title.</param>
    public GameScreen(string title)
    {
        ArgumentNullException.ThrowIfNull(title);
        Title = title;
    }

    /// <summary>Gets or sets the title.</summary>
    public string Title { get; set; }

    /// <summary>Gets or sets the line below the title; <see langword="null"/> for none.</summary>
    public string? Subtitle { get; set; }

    /// <summary>Gets the texts and tables, from top to bottom.</summary>
    public IList<GameScreenPart> Parts { get; } = new List<GameScreenPart>();

    /// <summary>Gets the buttons, from left to right.</summary>
    public IList<GameScreenButton> Buttons { get; } = new List<GameScreenButton>();

    /// <summary>Gets or sets the line below the buttons, which says what to press; <see langword="null"/> for none.</summary>
    public string? ButtonsHint { get; set; }

    /// <summary>
    /// Gets or sets the button that B, Escape and the Menu button press; <see langword="null"/> if these do not leave
    /// the screen. Menu then presses the first button.
    /// </summary>
    public GameScreenButton? BackButton { get; set; }

    /// <summary>Gets or sets whether the engine is paused while the screen is open. The default is <see langword="true"/>.</summary>
    public bool PausesEngine { get; set; } = true;

    /// <summary>Gets or sets whether the buttons are below each other and not in a row.</summary>
    public bool ButtonsInColumn { get; set; }

    /// <summary>Gets or sets where the screen stands in the window.</summary>
    public GameScreenPlacement Placement { get; set; }

    /// <summary>Gets or sets the greatest width, in the units of the page. In a smaller window the screen is narrower.</summary>
    public double MaxWidth { get; set; } = 820;

    /// <summary>Gets or sets the looks of this screen; <see langword="null"/> for <see cref="GameScreens.Style"/>.</summary>
    public GameScreenStyle? Style { get; set; }

    /// <summary>Creates a pause screen: "go on", which B, Escape and Menu press as well, and "new game".</summary>
    /// <param name="title">The title, such as the name of the game.</param>
    /// <param name="newGame">Starts a new game; <see langword="null"/> for no such button.</param>
    /// <param name="goOnText">The text of the first button.</param>
    /// <param name="newGameText">The text of the second button.</param>
    /// <returns>The screen; add texts and buttons to it as needed.</returns>
    public static GameScreen CreatePause(string title, Action? newGame = null, string goOnText = "Go on", string newGameText = "New game")
    {
        var screen = new GameScreen(title).AddButton(goOnText);
        screen.BackButton = screen.Buttons[0];
        if (newGame is not null)
            screen.Buttons.Add(new GameScreenButton(newGameText, newGame) { IsSecondary = true });
        return screen;
    }

    /// <summary>Creates a screen for the end of a game: it stands at the lower edge and has one button.</summary>
    /// <param name="title">What happened, such as "Everyone is home!".</param>
    /// <param name="text">More about it, in the middle of the line.</param>
    /// <param name="playAgain">Starts the next game.</param>
    /// <param name="playAgainText">The text of the button.</param>
    /// <returns>The screen; add texts and buttons to it as needed.</returns>
    public static GameScreen CreateEnd(string title, string text, Action playAgain, string playAgainText = "Play again")
    {
        ArgumentNullException.ThrowIfNull(playAgain);
        var screen = new GameScreen(title) { Placement = GameScreenPlacement.Bottom, MaxWidth = 640 };
        screen.Parts.Add(new GameScreenText(text) { IsCentered = true });
        return screen.AddButton(playAgainText, playAgain);
    }

    /// <summary>Adds a paragraph.</summary>
    /// <param name="text">The text.</param>
    /// <returns>This screen.</returns>
    public GameScreen AddText(string text)
    {
        Parts.Add(new GameScreenText(text));
        return this;
    }

    /// <summary>Adds a heading with paragraphs below it.</summary>
    /// <param name="heading">The heading.</param>
    /// <param name="paragraphs">The paragraphs.</param>
    /// <returns>This screen.</returns>
    public GameScreen AddSection(string heading, params string[] paragraphs)
    {
        Parts.Add(new GameScreenSection(heading, paragraphs));
        return this;
    }

    /// <summary>Adds a table of the controls.</summary>
    /// <param name="table">The table.</param>
    /// <returns>This screen.</returns>
    public GameScreen AddControls(GameControlsTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        Parts.Add(table);
        return this;
    }

    /// <summary>Adds a button that closes the screen.</summary>
    /// <param name="text">The text of the button.</param>
    /// <param name="action">What it does, before the screen closes; <see langword="null"/> if it only closes the screen.</param>
    /// <returns>This screen.</returns>
    public GameScreen AddButton(string text, Action? action = null)
    {
        Buttons.Add(new GameScreenButton(text, action));
        return this;
    }
}
