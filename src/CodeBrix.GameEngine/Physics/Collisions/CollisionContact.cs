using System.Numerics;
using CodeBrix.GameEngine.Scenes;

namespace CodeBrix.GameEngine.Physics.Collisions;

/// <summary>
/// Two colliders that touched, as the collision step of the engine found them. The game reads them from
/// <see cref="CollisionManager.TakeContacts()"/>.
/// </summary>
/// <param name="Layer">The layer it happened on.</param>
/// <param name="First">The moving side, the one that was being resolved: a sprite, as a rule.</param>
/// <param name="Second">What it touched: a tile of the layer, another sprite, or something of the game's own.</param>
/// <param name="FirstCollider">The collider of <paramref name="First"/>.</param>
/// <param name="SecondCollider">The collider of <paramref name="Second"/>.</param>
/// <param name="Kind">Whether <paramref name="First"/> was pushed out, or the contact only reported.</param>
/// <param name="Push">
/// How far <paramref name="First"/> was pushed out of <paramref name="Second"/>, in world pixels; zero for a
/// trigger. A negative Y means that it was pushed up: it stands on <paramref name="Second"/>.
/// </param>
public readonly record struct CollisionContact(
    SceneLayer Layer,
    ICollisionEntity First,
    ICollisionEntity Second,
    ICollider FirstCollider,
    ICollider SecondCollider,
    ContactKind Kind,
    Vector2 Push);
