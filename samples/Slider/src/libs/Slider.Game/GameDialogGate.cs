using System;
using System.Threading.Tasks;

namespace Slider.Game; //CodeBrix (not from Gondwana)

/// <summary>
/// Lets one file picker or dialog at a time on screen, and stops the game, with its clock, while it is there.
/// </summary>
/// <remarks>
/// <para>
/// The game goes on in every way out of a dialog, but only when it was the dialog that stopped it: a game
/// that was already paused when the dialog opened stays paused when it closes.
/// </para>
/// <para>
/// What is posted to the engine thread while the game is paused waits there and runs when the game goes on.
/// So never wait for the engine thread inside a dialog. Let the player choose with
/// <see cref="ChooseAsync"/>, and do what was chosen after it: the game goes on again by then.
/// </para>
/// <para>Use this class on the UI thread.</para>
/// </remarks>
public sealed class GameDialogGate
{
    private readonly Func<bool> _isGameRunning;
    private readonly Func<bool> _isGamePaused;
    private readonly Action _pauseGame;
    private readonly Action _resumeGame;
    private bool _pausedHere;

    /// <summary>
    /// Initializes a new instance of the <see cref="GameDialogGate"/> class.
    /// </summary>
    /// <param name="isGameRunning">Tells whether the engine has started.</param>
    /// <param name="isGamePaused">Tells whether the game is paused, by whomever.</param>
    /// <param name="pauseGame">Pauses the game.</param>
    /// <param name="resumeGame">Lets the game go on.</param>
    public GameDialogGate(
        Func<bool> isGameRunning, Func<bool> isGamePaused, Action pauseGame, Action resumeGame)
    {
        ArgumentNullException.ThrowIfNull(isGameRunning);
        ArgumentNullException.ThrowIfNull(isGamePaused);
        ArgumentNullException.ThrowIfNull(pauseGame);
        ArgumentNullException.ThrowIfNull(resumeGame);

        _isGameRunning = isGameRunning;
        _isGamePaused = isGamePaused;
        _pauseGame = pauseGame;
        _resumeGame = resumeGame;
    }

    /// <summary>Gets whether a dialog is on screen.</summary>
    public bool IsOpen { get; private set; }

    /// <summary>
    /// Pauses the game, lets the player choose something, and lets the game go on.
    /// </summary>
    /// <typeparam name="T">The type of the choice.</typeparam>
    /// <param name="showDialog">Shows the picker or the dialog and returns the choice.</param>
    /// <returns>
    /// The choice, or the default value of its type if another dialog is open.
    /// </returns>
    public async Task<T> ChooseAsync<T>(Func<Task<T>> showDialog)
    {
        ArgumentNullException.ThrowIfNull(showDialog);

        T choice = default;
        await ShowAsync(async () => choice = await showDialog());
        return choice;
    }

    /// <summary>
    /// Pauses the game, shows a dialog, and lets the game go on when the dialog is gone.
    /// </summary>
    /// <param name="showDialog">Shows the dialog. The task ends when the dialog is closed.</param>
    /// <returns>
    /// <see langword="true"/> if the dialog was shown; <see langword="false"/> if another one is open.
    /// </returns>
    public async Task<bool> ShowAsync(Func<Task> showDialog)
    {
        ArgumentNullException.ThrowIfNull(showDialog);

        if (IsOpen)
            return false;

        IsOpen = true;

        try
        {
            PauseGame();
            await showDialog();
        }
        finally
        {
            IsOpen = false;

            if (_pausedHere)
            {
                _pausedHere = false;
                _resumeGame();
            }
        }

        return true;
    }

    /// <summary>
    /// Tells the gate that the game goes on. When that happens behind an open dialog, for example because a
    /// minimized window comes back, the gate pauses the game again until the dialog closes.
    /// </summary>
    public void OnGameResumed()
    {
        if (IsOpen)
            PauseGame();
    }

    private void PauseGame()
    {
        if (!_isGameRunning() || _isGamePaused())
            return;

        _pausedHere = true;
        _pauseGame();
    }
}
