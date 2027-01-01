using System.Drawing;
using CodeBrix.Platform.GameEngine.Input.Keyboard;

namespace CodeBrix.Platform.GameEngine.Input.Mouse; //CodeBrix (not from Gondwana)

/// <summary>
/// One press or release of a mouse button, as <see cref="IMouseAdapter.ConsumeButtonChanges"/> reports it.
/// </summary>
/// <param name="Button">The button, one only.</param>
/// <param name="Kind">What happened to it.</param>
/// <param name="Position">
/// Where the pointer was, in the same space as <see cref="IMouseAdapter.CurrentPosition"/>.
/// </param>
/// <param name="Modifiers">The modifier keys that were held.</param>
public readonly record struct MouseButtonChange(
    MouseButton Button,
    MouseButtonChangeKind Kind,
    Point Position,
    KeyboardModifierState Modifiers);

/// <summary>What happened to a mouse button.</summary>
public enum MouseButtonChangeKind
{
    /// <summary>The button went down.</summary>
    Pressed,

    /// <summary>The button came up.</summary>
    Released,

    /// <summary>
    /// The press ended without a release, because the pointer was taken away from the game. A press the
    /// game has not been told of yet is forgotten; one it knows ends as released.
    /// </summary>
    Canceled
}
