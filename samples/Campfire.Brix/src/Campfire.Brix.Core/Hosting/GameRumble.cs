using Campfire.Brix.Game;
using Campfire.Brix.Game.Play;
using CodeBrix.GameEngine;

namespace Campfire.Brix.Hosting;

/// <summary>Lets the controller feel what matters, and only that: short, and never for the steps. Engine thread.</summary>
/// <param name="balance">The numbers of the game.</param>
internal sealed class GameRumble(GameBalance balance)
{
    private const float SecondsBetweenBeats = 0.3f;

    private float _secondsToBeat;
    private bool _isFireLow;

    /// <summary>Plays the rumble of one step.</summary>
    /// <param name="state">The game at the end of the step.</param>
    /// <param name="seconds">The length of the step.</param>
    public void Follow(GameSnapshot state, float seconds)
    {
        if (_secondsToBeat > 0f && (_secondsToBeat -= seconds) <= 0f && _isFireLow)
            Beat();
        foreach (GameEvent happened in state.Events)
            Play(happened.Kind);

        // The sound warns again and again while the fire is low, the controller only once.
        bool isFireLow = state.Phase is GamePhase.Playing or GamePhase.Help && state.Fire < balance.LowFire;
        if (isFireLow && !_isFireLow)
        {
            // Two soft beats, as of a heart.
            Beat();
            _secondsToBeat = SecondsBetweenBeats;
        }

        _isFireLow = isFireLow;
    }

    private void Play(GameEventKind happened)
    {
        switch (happened)
        {
            case GameEventKind.FireFed:
                Rumble(0.35f, 0.15f, 0.18);
                break;
            case GameEventKind.Found:
                Rumble(0.2f, 0.4f, 0.25);
                break;
            case GameEventKind.CameHome:
                Rumble(0.4f, 0.4f, 0.4);
                break;
            case GameEventKind.Won:
                Rumble(0.5f, 0.6f, 0.8);
                break;
            case GameEventKind.Lost:
                Rumble(0.6f, 0.1f, 0.7);
                break;
        }
    }

    private static void Beat() => Rumble(0.4f, 0f, 0.12);

    private static void Rumble(float low, float high, double seconds) => Engine.Instance.Input.Rumble(low, high, seconds);
}
