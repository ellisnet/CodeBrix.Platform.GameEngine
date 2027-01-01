using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using CodeBrix.GameEngine.Logging;
using Microsoft.Extensions.Logging;

namespace CodeBrix.GameEngine.Physics.Collisions;

/// <summary>
/// The contacts of the collision step, for a game that wants to know what touched what. They wait in a queue
/// until the game takes them; no game code runs during the step.
/// </summary>
/// <remarks>
/// <para>
/// Nothing is collected, and the step does no extra work, until <see cref="CollectContacts"/> is set. Then call
/// <see cref="TakeContacts()"/> in every step of the game.
/// </para>
/// <para>
/// The engine resolves collisions in every cycle, and there can be many cycles between two steps of the game. Two
/// colliders that keep touching are therefore listed once, with the data of their first contact, until the game
/// takes the contacts; after that they are listed again if they still touch.
/// </para>
/// <para>All members can be used from any thread.</para>
/// </remarks>
public sealed class CollisionManager
{
    /// <summary>The value of <see cref="MaxPendingContacts"/> at the start.</summary>
    public const int DefaultMaxPendingContacts = 4096;

    private readonly Lock _sync = new();
    private readonly Queue<CollisionContact> _contacts = new();
    private readonly HashSet<ColliderPair> _pairs = [];
    private int _maxPendingContacts = DefaultMaxPendingContacts;
    private long _droppedContacts;
    private volatile bool _collectContacts;
    private bool _warnedOfDropping;

    private CollisionManager()
    {
    }

    /// <summary>Gets the one instance, the same as <see cref="EngineManagers.Collisions"/>.</summary>
    public static CollisionManager Instance { get; } = new();

    /// <summary>
    /// Gets or sets whether the contacts of the collision step are collected. The default is
    /// <see langword="false"/>. Setting it to <see langword="false"/> also removes the waiting contacts.
    /// </summary>
    public bool CollectContacts
    {
        get => _collectContacts;
        set
        {
            _collectContacts = value;

            if (!value)
                Clear();
        }
    }

    /// <summary>
    /// Gets or sets how many contacts wait to be taken. Beyond that the oldest are dropped, so a game that never
    /// takes them does not grow without end. Zero keeps none.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is negative.</exception>
    public int MaxPendingContacts
    {
        get
        {
            lock (_sync)
                return _maxPendingContacts;
        }
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);

            lock (_sync)
            {
                _maxPendingContacts = value;
                DropBeyond(value);
            }
        }
    }

    /// <summary>Gets how many contacts were dropped without having been taken.</summary>
    public long DroppedContacts
    {
        get
        {
            lock (_sync)
                return _droppedContacts;
        }
    }

    /// <summary>Gets a copy of the waiting contacts, the oldest first, and leaves them in the queue.</summary>
    public IReadOnlyList<CollisionContact> PendingContacts
    {
        get
        {
            lock (_sync)
                return _contacts.ToArray();
        }
    }

    /// <summary>Takes every contact since the last call, the oldest first.</summary>
    /// <returns>The contacts; empty when nothing touched or <see cref="CollectContacts"/> is not set.</returns>
    public IReadOnlyList<CollisionContact> TakeContacts()
    {
        lock (_sync)
        {
            CollisionContact[] taken = _contacts.ToArray();
            Forget();
            return taken;
        }
    }

    /// <summary>
    /// Takes every contact since the last call into a list of the caller, which allocates nothing once the list is
    /// large enough.
    /// </summary>
    /// <param name="results">The list to fill. It is cleared first.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="results"/> is null.</exception>
    public void TakeContacts(List<CollisionContact> results)
    {
        ArgumentNullException.ThrowIfNull(results);
        results.Clear();

        lock (_sync)
        {
            results.AddRange(_contacts);
            Forget();
        }
    }

    /// <summary>Removes the waiting contacts.</summary>
    public void Clear()
    {
        lock (_sync)
            Forget();
    }

    internal void Add(in CollisionContact contact)
    {
        lock (_sync)
        {
            if (!_collectContacts)
                return;

            var pair = new ColliderPair(contact.FirstCollider, contact.SecondCollider);
            if (_pairs.Contains(pair))
                return;

            if (_maxPendingContacts == 0)
            {
                _droppedContacts++;
                return;
            }

            DropBeyond(_maxPendingContacts - 1);
            _contacts.Enqueue(contact);
            _pairs.Add(pair);
        }
    }

    private void DropBeyond(int count)
    {
        while (_contacts.Count > count)
        {
            CollisionContact dropped = _contacts.Dequeue();
            _pairs.Remove(new ColliderPair(dropped.FirstCollider, dropped.SecondCollider));
            _droppedContacts++;

            if (_warnedOfDropping)
                continue;

            _warnedOfDropping = true;
            Engine.Logger.LogWarning(
                "Collision contacts are collected but not taken (CollisionManager.TakeContacts); the oldest are being dropped.");
        }
    }

    private void Forget()
    {
        _contacts.Clear();
        _pairs.Clear();
    }

    /// <summary>Two colliders in any order.</summary>
    internal readonly struct ColliderPair(ICollider first, ICollider second) : IEquatable<ColliderPair>
    {
        private readonly ICollider _first = first;
        private readonly ICollider _second = second;

        /// <inheritdoc />
        public bool Equals(ColliderPair other) =>
            (ReferenceEquals(_first, other._first) && ReferenceEquals(_second, other._second)) ||
            (ReferenceEquals(_first, other._second) && ReferenceEquals(_second, other._first));

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is ColliderPair other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => RuntimeHelpers.GetHashCode(_first) ^ RuntimeHelpers.GetHashCode(_second);
    }
}
