using System;

namespace CodeBrix.Platform.GameEngine.Drawing.Sprites; //was previously: Gondwana.Drawing.Sprites;

/// <summary>
/// Describes a change of the state of a sprite.
/// </summary>
public sealed class SpriteStateChangedEventArgs : EventArgs
{
    internal SpriteStateChangedEventArgs(Sprite sprite, string? previousState, string? currentState)
    {
        Sprite = sprite;
        PreviousState = previousState;
        CurrentState = currentState;
    }

    /// <summary>
    /// Gets the sprite.
    /// </summary>
    public Sprite Sprite { get; }

    /// <summary>
    /// Gets the state before, or <see langword="null"/> when the sprite had no state machine.
    /// </summary>
    public string? PreviousState { get; }

    /// <summary>
    /// Gets the new state, or <see langword="null"/> when the state machine was taken off.
    /// </summary>
    public string? CurrentState { get; }
}
