using System.Numerics;
using EffectsDemo.Game.Settings;
using EffectsDemo.Game.Tour;

namespace EffectsDemo.Game.Play;

/// <summary>What the scene draws: the demo after one step. It never changes.</summary>
/// <param name="Settings">What is on.</param>
/// <param name="View">From where the camera looks.</param>
/// <param name="Target">What it looks at.</param>
/// <param name="Sparks">How many handfuls of sparks were thrown until now.</param>
/// <param name="Bursts">How many bursts went off until now.</param>
/// <param name="Log">The wet log on the campfire.</param>
public sealed record DemoState(DemoSettings Settings, CameraView View, Vector3 Target, int Sparks, int Bursts, WetLog Log);
