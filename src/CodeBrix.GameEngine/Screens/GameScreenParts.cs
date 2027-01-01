using System;
using System.Collections.Generic;

namespace CodeBrix.GameEngine.Screens;

/// <summary>A part of the texts of a <see cref="GameScreen"/>.</summary>
public abstract class GameScreenPart
{
    private protected GameScreenPart()
    {
    }
}

/// <summary>A paragraph.</summary>
public sealed class GameScreenText : GameScreenPart
{
    /// <summary>Creates a paragraph.</summary>
    /// <param name="text">The text.</param>
    public GameScreenText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        Text = text;
    }

    /// <summary>Gets or sets the text.</summary>
    public string Text { get; set; }

    /// <summary>Gets or sets whether the text is larger and in the middle of the line.</summary>
    public bool IsCentered { get; set; }
}

/// <summary>A heading with paragraphs below it.</summary>
public sealed class GameScreenSection : GameScreenPart
{
    /// <summary>Creates a section.</summary>
    /// <param name="heading">The heading.</param>
    /// <param name="paragraphs">The paragraphs.</param>
    public GameScreenSection(string heading, params string[] paragraphs)
    {
        ArgumentNullException.ThrowIfNull(heading);
        ArgumentNullException.ThrowIfNull(paragraphs);
        Heading = heading;
        Paragraphs = new List<string>(paragraphs);
    }

    /// <summary>Gets or sets the heading.</summary>
    public string Heading { get; set; }

    /// <summary>Gets the paragraphs.</summary>
    public IList<string> Paragraphs { get; }
}
