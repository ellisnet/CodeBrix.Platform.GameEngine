namespace Campfire.Brix.Game.Play;

/// <summary>Something that happened in a step.</summary>
/// <param name="Kind">What happened.</param>
/// <param name="Friend">The friend it is about; meaningless for the kinds that are about none.</param>
/// <param name="Distance">How far away it happened, seen from the fox, in metres.</param>
/// <param name="Side">On which side it happened, seen from the camera: -1 is left, 1 is right.</param>
public readonly record struct GameEvent(GameEventKind Kind, AnimalKind Friend = default, float Distance = 0f, float Side = 0f);
