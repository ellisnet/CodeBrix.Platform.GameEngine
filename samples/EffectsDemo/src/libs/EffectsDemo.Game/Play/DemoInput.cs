using System.Numerics;

namespace EffectsDemo.Game.Play;

/// <summary>What somebody does with keys, buttons and sticks in one step.</summary>
public readonly record struct DemoInput
{
    /// <summary>Gets how the camera is turned: X to the right and Y up, each from -1 to 1.</summary>
    public Vector2 Look { get; init; }

    /// <summary>Gets how the camera moves nearer, from -1 (farther) to 1.</summary>
    public float Nearer { get; init; }

    /// <summary>Gets how many lines further down the panel is marked.</summary>
    public int Select { get; init; }

    /// <summary>Gets how many steps the marked line changes.</summary>
    public int Change { get; init; }

    /// <summary>Gets whether the marked line is pressed.</summary>
    public bool Press { get; init; }

    /// <summary>Gets whether the panel is shown or hidden.</summary>
    public bool TogglePanel { get; init; }

    /// <summary>Gets whether the tour is asked for.</summary>
    public bool Tour { get; init; }

    /// <summary>Gets whether sparks are thrown.</summary>
    public bool Sparks { get; init; }

    /// <summary>Gets whether a burst goes off.</summary>
    public bool Burst { get; init; }

    /// <summary>Gets whether a wet log is laid on the fire.</summary>
    public bool WetLog { get; init; }

    /// <summary>Gets whether the camera begins or stops to go round.</summary>
    public bool ToggleOrbit { get; init; }

    /// <summary>Gets whether anything is done at all.</summary>
    public bool IsAnything => this != default;
}
