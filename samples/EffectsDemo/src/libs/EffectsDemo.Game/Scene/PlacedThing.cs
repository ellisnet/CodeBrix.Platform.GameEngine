using System.Numerics;
using CodeBrix.GameEngine.Graphics3D;

namespace EffectsDemo.Game.Scene;

/// <summary>A model of the kit in its place.</summary>
/// <param name="Model">The name of the model in the kit.</param>
/// <param name="Place">Where it stands on the ground.</param>
/// <param name="Height">How high it is, in metres.</param>
/// <param name="Heading">Where it looks.</param>
/// <param name="Clearance">What it does when it hides what the camera looks at.</param>
public sealed record PlacedThing(string Model, Vector2 Place, float Height, float Heading, CameraClearance Clearance);
