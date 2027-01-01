using System;

namespace CodeBrix.GameEngine.Screens;

/// <summary>A button of a <see cref="GameScreen"/>.</summary>
public sealed class GameScreenButton
{
    /// <summary>Creates a button.</summary>
    /// <param name="text">The text.</param>
    /// <param name="action">
    /// What the button does; <see langword="null"/> if it only closes the screen. It runs on the thread of the page,
    /// before the screen closes, so the engine is still paused: do not wait for the engine thread in it.
    /// </param>
    public GameScreenButton(string text, Action? action = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        Text = text;
        Action = action;
    }

    /// <summary>Gets or sets the text.</summary>
    public string Text { get; set; }

    /// <summary>Gets what the button does; <see langword="null"/> if it only closes the screen.</summary>
    public Action? Action { get; }

    /// <summary>
    /// Gets or sets whether the screen stays open when the button was pressed, for a button that opens another screen
    /// over this one. The default is <see langword="false"/>.
    /// </summary>
    public bool KeepsScreenOpen { get; set; }

    /// <summary>Gets or sets whether the button has the quieter colour, for what is not the usual choice.</summary>
    public bool IsSecondary { get; set; }
}
