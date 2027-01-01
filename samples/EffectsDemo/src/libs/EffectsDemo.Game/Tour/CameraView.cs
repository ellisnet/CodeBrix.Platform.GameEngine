namespace EffectsDemo.Game.Tour;

/// <summary>From where the camera looks.</summary>
/// <param name="Heading">Where it looks on the ground, in radians; 0 is along +Z and a quarter turn along +X.</param>
/// <param name="Pitch">How steeply it looks down, in radians.</param>
/// <param name="Distance">How far away it is, in metres.</param>
public readonly record struct CameraView(float Heading, float Pitch, float Distance);
