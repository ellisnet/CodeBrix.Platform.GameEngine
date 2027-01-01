using System;
using CodeBrix.GameEngine.Input.Gamepad;
using CodeBrix.GameEngine.Input.Keyboard;

namespace CodeBrix.GameEngine.Input.Actions;

/// <summary>What a binding is called on the screen, the same for hints and for a table of the controls.</summary>
internal static class InputBindingLabels
{
    /// <summary>Returns the words for a binding; its <see cref="InputBinding.DisplayName"/> is up to the caller.</summary>
    /// <param name="binding">The binding.</param>
    /// <param name="buttonLabel">Gives what is printed on a button of the gamepad.</param>
    public static string GetLabel(InputBinding binding, Func<string, string> buttonLabel) => binding.Kind switch
    {
        InputBindingKind.Key => KeyNames.GetName(binding.KeyCode),
        InputBindingKind.MouseButton => KeyNames.GetName(binding.Mouse),
        InputBindingKind.GamepadButton => buttonLabel(binding.Button!),
        InputBindingKind.VirtualButton => binding.Button!,
        InputBindingKind.Gesture => binding.SwipeDirection is { } swipe ? "Swipe " + swipe.ToString().ToLowerInvariant() : "Tap",
        InputBindingKind.DPadDiagonal => "D-pad " + StickDirectionNames.GetWords(binding.Direction),
        _ => GamepadLabels.GetLabel(binding.Stick, binding.Direction),
    };
}
