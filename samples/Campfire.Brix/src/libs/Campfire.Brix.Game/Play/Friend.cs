using System;
using System.Numerics;
using Campfire.Brix.Game.Forest;
using CodeBrix.GameEngine.Graphics3D;

namespace Campfire.Brix.Game.Play;

/// <summary>One friend while the game runs.</summary>
internal sealed class Friend
{
    // The friends sit around the fire; the side towards the fox at the start of a game stays free.
    private static readonly float[] SeatHeadings = [0.6f, 1.75f, 2.5f, -2.5f, -1.1f];
    private const float SeatDistance = 2.75f;

    // After this long on the way to its place, a friend that is held up walks straight on.
    private const float PatienceSeconds = 2.5f;

    private Vector2 _position;
    private float _heading;
    private float _speed;
    private float _secondsOnTheWay;
    private bool _isInPlace;

    /// <summary>Creates a friend that is lost.</summary>
    /// <param name="kind">Which friend it is.</param>
    /// <param name="position">Where it waits.</param>
    public Friend(AnimalKind kind, Vector2 position)
    {
        Kind = kind;
        _position = position;

        // It looks for the camp, but in vain.
        _heading = Headings.Of(-position) + 0.7f;
    }

    /// <summary>Gets which friend it is.</summary>
    public AnimalKind Kind { get; }

    /// <summary>Gets where it is in its story.</summary>
    public FriendState State { get; private set; }

    /// <summary>Gets its place in the line behind the fox, from 0.</summary>
    public int PlaceInLine { get; set; }

    /// <summary>Gets where it is.</summary>
    public Vector2 Position => _position;

    /// <summary>Gets or sets the seconds until it answers a call; negative if it has nothing to answer.</summary>
    public float SecondsToAnswer { get; set; } = -1f;

    /// <summary>Gets or sets the seconds until it may make a sound by itself.</summary>
    public float SecondsToWhimper { get; set; }

    /// <summary>Gets or sets how long the light over it is still seen.</summary>
    public float LightSeconds { get; set; }

    /// <summary>Gets how long it has been at the camp.</summary>
    public float SecondsAtHome { get; private set; }

    /// <summary>Lets it follow the fox.</summary>
    /// <param name="placeInLine">Its place in the line.</param>
    public void Follow(int placeInLine)
    {
        State = FriendState.Following;
        PlaceInLine = placeInLine;
        SecondsToAnswer = -1f;
        StartWalk();
    }

    /// <summary>Lets it go to its place at the fire.</summary>
    public void GoHome()
    {
        State = FriendState.Home;
        StartWalk();
    }

    /// <summary>Lets it look at a place.</summary>
    /// <param name="place">The place.</param>
    /// <param name="seconds">The length of the step.</param>
    public void LookAt(Vector2 place, float seconds) => TurnTo(place - _position, seconds);

    /// <summary>Walks towards its place behind the fox.</summary>
    /// <param name="place">The place.</param>
    /// <param name="forest">The forest.</param>
    /// <param name="balance">The numbers of the game.</param>
    /// <param name="seconds">The length of the step.</param>
    public void WalkInLine(Vector2 place, ForestLayout forest, GameBalance balance, float seconds) =>
        WalkTo(place, balance.RunSpeed * 1.4f, forest, balance, seconds);

    /// <summary>Walks to its place at the fire and stays there.</summary>
    /// <param name="forest">The forest.</param>
    /// <param name="balance">The numbers of the game.</param>
    /// <param name="seconds">The length of the step.</param>
    public void StayHome(ForestLayout forest, GameBalance balance, float seconds)
    {
        SecondsAtHome += seconds;
        WalkTo(Headings.Direction(SeatHeadings[(int)Kind]) * SeatDistance, balance.WalkSpeed, forest, balance, seconds);
        if (_isInPlace)
            TurnTo(-_position, seconds);
    }

    /// <summary>Gets what the friend is at the end of a step.</summary>
    /// <param name="balance">The numbers of the game.</param>
    /// <returns>The state.</returns>
    public FriendSnapshot ToSnapshot(GameBalance balance)
    {
        // The light comes quickly and goes slowly.
        float age = balance.AnswerLightSeconds - LightSeconds;
        float light = LightSeconds <= 0f ? 0f : MathF.Min(1f, MathF.Min(age * 4f, LightSeconds / 2f));
        return new FriendSnapshot(Kind, State, new GroundPose(_position, _heading, _speed), light, SecondsAtHome);
    }

    private void StartWalk()
    {
        _secondsOnTheWay = 0f;
        _isInPlace = false;
        LightSeconds = 0f;
    }

    private void WalkTo(Vector2 place, float fastest, ForestLayout forest, GameBalance balance, float seconds)
    {
        Vector2 way = place - _position;
        float distance = way.Length();
        if (distance < 0.02f)
        {
            _speed = 0f;
            _isInPlace = true;
            return;
        }

        float length = MathF.Min(distance, fastest * seconds);
        Vector2 next = _position + (way / distance * length);
        if (!_isInPlace && _secondsOnTheWay < PatienceSeconds)
        {
            // On the way to the line there can be a tree; on the way of the fox there is none.
            _secondsOnTheWay += seconds;
            next = forest.Ground.PushOut(next, balance.AnimalRadius * 0.8f);
        }

        float walked = Vector2.Distance(_position, next) / seconds;
        _speed += (walked - _speed) * MathF.Min(1f, seconds * 10f);
        _position = next;
        _isInPlace |= distance <= length;
        if (walked > 0.4f)
            TurnTo(way, seconds);
    }

    private void TurnTo(Vector2 direction, float seconds)
    {
        if (direction.LengthSquared() > 1e-4f)
            _heading = Headings.Between(_heading, Headings.Of(direction), MathF.Min(1f, seconds * 8f));
    }
}
