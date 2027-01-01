namespace Campfire.Brix.Game.Play;

/// <summary>Something that happened in a step.</summary>
/// <param name="Kind">What happened.</param>
/// <param name="Friend">The friend it is about; meaningless for the kinds that are about none.</param>
public readonly record struct GameEvent(GameEventKind Kind, AnimalKind Friend = default);
