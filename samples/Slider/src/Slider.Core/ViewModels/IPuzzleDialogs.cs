using System.Threading.Tasks;

namespace Slider.ViewModels;

/// <summary>
/// Implemented by the page that can put the file pickers and the dialogs of this sample on screen. The view
/// model decides what happens with the answers; the page owns the XAML.
/// </summary>
public interface IPuzzleDialogs
{
    /// <summary>
    /// Lets the player pick a picture file.
    /// </summary>
    /// <returns>The full path, or <see langword="null"/> when the player cancelled.</returns>
    Task<string> PickPictureAsync();

    /// <summary>
    /// Lets the player pick a saved puzzle.
    /// </summary>
    /// <returns>The full path, or <see langword="null"/> when the player cancelled.</returns>
    Task<string> PickSavedPuzzleAsync();

    /// <summary>
    /// Lets the player choose where to save the puzzle.
    /// </summary>
    /// <param name="suggestedName">The file name to suggest, without an extension.</param>
    /// <returns>The full path, or <see langword="null"/> when the player cancelled.</returns>
    Task<string> PickSaveFileAsync(string suggestedName);

    /// <summary>
    /// Shows the best times and waits until the player closes them.
    /// </summary>
    /// <param name="viewModel">The best times.</param>
    /// <returns>A task that ends when the dialog is closed.</returns>
    Task ShowBestTimesAsync(BestTimesViewModel viewModel);

    /// <summary>
    /// Gives the keyboard back to the game, after a picker or a dialog has taken it.
    /// </summary>
    void FocusGame();
}
