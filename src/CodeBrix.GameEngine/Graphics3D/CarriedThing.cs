using System.Numerics;

namespace CodeBrix.GameEngine.Graphics3D;

/// <summary>A thing that a <see cref="Character3D"/> carries, and where it has it.</summary>
public sealed class CarriedThing
{
    internal CarriedThing(SceneObject thing, Vector3 offset, float heading)
    {
        Thing = thing;
        Offset = offset;
        Heading = heading;
    }

    /// <summary>Gets the thing.</summary>
    public SceneObject Thing { get; }

    /// <summary>Gets or sets the way from the foot of the character to that of the thing: X to its right, Y up, Z ahead.</summary>
    public Vector3 Offset { get; set; }

    /// <summary>Gets or sets how the thing is turned against the character.</summary>
    public float Heading { get; set; }
}
