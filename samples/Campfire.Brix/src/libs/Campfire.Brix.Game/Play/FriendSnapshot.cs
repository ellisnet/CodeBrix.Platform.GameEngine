using CodeBrix.GameEngine.Graphics3D;

namespace Campfire.Brix.Game.Play;

/// <summary>One friend at the end of a step.</summary>
/// <param name="Kind">Which friend it is.</param>
/// <param name="State">Where it is in its story.</param>
/// <param name="Pose">Where it is and what it is doing.</param>
/// <param name="Light">The strength of the light that shows where it is after an answer, from 0 to 1.</param>
/// <param name="SecondsAtHome">How long it has been at the camp.</param>
public readonly record struct FriendSnapshot(AnimalKind Kind, FriendState State, GroundPose Pose, float Light, float SecondsAtHome);
