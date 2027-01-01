namespace Slider.Game; //CodeBrix (not from Gondwana)

/// <summary>
/// What is going on with a puzzle.
/// </summary>
public enum SliderPhase
{
    /// <summary>The puzzle has not been shuffled. Pieces can be moved, but there is nothing to solve.</summary>
    Ready,

    /// <summary>The puzzle is being shuffled, and the player waits.</summary>
    Shuffling,

    /// <summary>The player is solving the puzzle, and the clock runs.</summary>
    Playing,

    /// <summary>The player has solved the puzzle.</summary>
    Solved
}
