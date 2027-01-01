namespace CodeBrix.GameEngine.Audio;

/// <summary>How a sound at a place reaches the listener; see <see cref="SoundStage.Hear"/>.</summary>
/// <param name="Volume">What the distance leaves of the volume, 0 to 1.</param>
/// <param name="Pan">The side it is heard on, -1 (left) to 1 (right).</param>
/// <param name="Distance">The distance to the listener.</param>
public readonly record struct HeardSound(float Volume, float Pan, float Distance);
