using System.Drawing;
using CodeBrix.GameEngine.Input.Keyboard;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.GameEngine.Input.Mouse; //was previously: Gondwana.Input.Mouse;
/// <summary>
/// Defines an adapter interface for accessing mouse device state, including cursor position,
/// button presses, scroll wheel input, and keyboard modifier states. Implementations of this interface
/// provide abstraction over various mouse input APIs to provide unified access to mouse hardware
/// across different platforms.
/// </summary>
public interface IMouseAdapter
{
    /// <summary>
    /// Gets the current position of the mouse cursor in screen or client coordinates, depending on
    /// the implementation. This position is typically updated continuously as the user moves the mouse
    /// and represents the pixel coordinates where the cursor is currently located.
    /// </summary>
    Point CurrentPosition { get; }

    /// <summary>
    /// Gets the set of mouse buttons that are currently pressed. This collection includes identifiers
    /// for all buttons that are in the down state, such as <see cref="MouseButton.Left"/>,
    /// <see cref="MouseButton.Right"/>, <see cref="MouseButton.Middle"/>, and additional buttons
    /// if supported by the hardware. The collection is empty when no buttons are pressed.
    /// It is read on the thread that polls the input, so an implementation must not change a set it has
    /// handed out.
    /// </summary>
    HashSet<MouseButton> PressedButtons { get; }

    /// <summary>
    /// Gets the current state of keyboard modifier keys (Shift, Ctrl, Alt) at the time of mouse input.
    /// This allows mouse event handlers to respond to modified mouse actions, such as Ctrl+Click or
    /// Shift+Drag. The state can be a combination of multiple modifiers using bitwise flags.
    /// </summary>
    KeyboardModifierState CurrentKeyboardModifiers { get; }

    /// <summary>
    /// Gets the accumulated scroll wheel delta since the last poll, measured in implementation-defined units.
    /// Positive values indicate upward scrolling (scrolling away from the user), while negative values
    /// indicate downward scrolling (scrolling toward the user). The magnitude represents the distance
    /// or speed of the scroll. Reading the value uses it up: an implementation adds up the movement between
    /// two reads and starts again at zero after each one. Every value that is not zero is reported as a scroll.
    /// </summary>
    int ScrollDelta { get; }  // Positive = scroll up, negative = scroll down

    /// <summary>
    /// Gets the presses and releases since the last call, in the order in which they happened, and forgets
    /// them. With them a press and release between two polls still reaches the game.
    /// </summary>
    /// <remarks>
    /// The method is called on the thread that polls the input, usually not the one that receives the events
    /// of the pointer. An implementation notes a change here before <see cref="PressedButtons"/> shows it. The
    /// default gives nothing: such an adapter keeps working, and a press that begins and ends between two
    /// polls is lost.
    /// </remarks>
    IReadOnlyList<MouseButtonChange> ConsumeButtonChanges() => [];

    /// <summary>
    /// Gets how often a button went down since the adapter was made. An <see cref="Actions.InputActionMap"/> uses it, so
    /// that a click between two polls still reaches an action.
    /// </summary>
    /// <param name="button">The button, one only.</param>
    /// <returns>A number that grows by one with every press.</returns>
    /// <remarks>
    /// An implementation counts a press before <see cref="PressedButtons"/> shows it, and does not count those of a finger
    /// (<see cref="IsTouch"/>). It can be called from any thread. The default is always 0: such an adapter keeps working,
    /// and a click that begins and ends between two polls is lost for actions.
    /// </remarks>
    int GetPressCount(MouseButton button) => 0;

    /// <summary>
    /// Gets whether the buttons that are pressed now, or were last, are in truth a finger or a pen on the screen. The touch
    /// adapter reports those too, so bindings to a mouse button leave them alone. The default is <see langword="false"/>.
    /// </summary>
    bool IsTouch => false;
}