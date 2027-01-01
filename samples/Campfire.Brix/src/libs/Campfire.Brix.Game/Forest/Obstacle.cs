using System.Numerics;

namespace Campfire.Brix.Game.Forest;

/// <summary>One thing that stands in the way: a circle on the ground that no animal walks through.</summary>
/// <param name="Kind">What it is.</param>
/// <param name="Position">Where its middle is.</param>
/// <param name="Radius">The radius of the circle.</param>
/// <param name="Height">How high it is.</param>
/// <param name="Heading">How it is turned.</param>
public readonly record struct Obstacle(ObstacleKind Kind, Vector2 Position, float Radius, float Height, float Heading);
