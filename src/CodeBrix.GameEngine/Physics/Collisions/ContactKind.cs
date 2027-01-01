namespace CodeBrix.GameEngine.Physics.Collisions;

/// <summary>Tells how the engine handled two colliders that touched.</summary>
public enum ContactKind
{
    /// <summary>Both are solid: the moving one was pushed out.</summary>
    Solid,

    /// <summary>At least one of them is a trigger: the contact is reported and nothing moved.</summary>
    Trigger
}
