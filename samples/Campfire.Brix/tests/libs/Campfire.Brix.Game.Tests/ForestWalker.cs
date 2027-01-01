using System;
using System.Collections.Generic;
using System.Numerics;
using Campfire.Brix.Game.Forest;
using Campfire.Brix.Game.Play;

namespace Campfire.Brix.Game.Tests;

/// <summary>
/// Plays the game by itself, with nothing but the input a player has: it finds ways through the forest on the grid
/// and pushes the stick along them.
/// </summary>
public sealed class ForestWalker
{
    /// <summary>The length of one step, as in the running game.</summary>
    public const float StepSeconds = 1f / 60f;

    private readonly CampfireGame _game;
    private readonly GameBalance _balance;
    private ForestGrid _grid;
    private int _gridGame;

    /// <summary>Creates the walker.</summary>
    /// <param name="game">The game it plays.</param>
    /// <param name="balance">The numbers the game is played with.</param>
    public ForestWalker(CampfireGame game, GameBalance balance)
    {
        _game = game;
        _balance = balance;
    }

    /// <summary>Gets or sets whether it runs instead of walking.</summary>
    public bool Runs { get; set; } = true;

    /// <summary>Gets or sets how many friends it collects before it leads them home.</summary>
    public int FriendsPerTrip { get; set; } = 5;

    /// <summary>Gets or sets whether it looks after the fire.</summary>
    public bool GathersWood { get; set; } = true;

    /// <summary>Gets or sets how long it listens after a call before it goes on.</summary>
    public float ListeningSeconds { get; set; } = 1f;

    /// <summary>Gets or sets what is told the game after every step.</summary>
    public Action<GameSnapshot> Stepped { get; set; }

    /// <summary>Plays one step without walking.</summary>
    /// <param name="input">What is pressed.</param>
    /// <returns>The game after the step.</returns>
    public GameSnapshot Press(PlayerInput input)
    {
        GameSnapshot state = _game.Step(input, StepSeconds);
        Stepped?.Invoke(state);
        return state;
    }

    /// <summary>Waits.</summary>
    /// <param name="seconds">How long.</param>
    public void Wait(float seconds)
    {
        for (int step = 0; step < seconds / StepSeconds; step++)
            Press(default);
    }

    /// <summary>Walks to a place.</summary>
    /// <param name="target">The place.</param>
    /// <param name="near">How near is enough.</param>
    /// <returns><see langword="true"/> if it arrived; <see langword="false"/> if the game ended or there was no way.</returns>
    public bool WalkTo(Vector2 target, float near)
    {
        List<Vector2> way = FindWay(_game.Current.Fox.Position, target);
        if (way is null)
            return false;

        int next = 0;
        int patience = 60 * 120;
        while (_game.Phase == GamePhase.Playing && patience-- > 0)
        {
            Vector2 fox = _game.Current.Fox.Position;
            if (Vector2.Distance(fox, target) <= near)
                return true;
            while (next < way.Count - 1 && Vector2.Distance(fox, way[next]) < 0.6f)
                next++;

            Vector2 direction = Vector2.Normalize(way[next] - fox);
            float camera = _game.Current.CameraHeading;
            Press(new PlayerInput
            {
                Walk = new Vector2(Vector2.Dot(direction, Headings.Right(camera)), Vector2.Dot(direction, Headings.Direction(camera))),
                Run = Runs,
            });
        }

        return false;
    }

    /// <summary>Walks to the campfire, near enough to put wood on it.</summary>
    /// <returns><see langword="true"/> if it arrived.</returns>
    public bool WalkToFire() => WalkTo(new Vector2(0f, -2.4f), 0.8f);

    /// <summary>Plays the running game to its end: wood when the fire needs it, else the next friend.</summary>
    /// <returns>The game at its end.</returns>
    public GameSnapshot PlayToTheEnd()
    {
        while (_game.Phase == GamePhase.Playing)
        {
            GameSnapshot state = _game.Current;
            if (state.WoodCarried > 0 && state.Fire < 0.8f)
            {
                WalkToFire();
                Press(new PlayerInput { Wood = true });
            }
            else if (GathersWood && state.Fire < 0.7f && state.Wood.Count > 0)
            {
                WalkTo(Nearest(state.Wood, state.Fox.Position), _balance.WoodReach - 0.2f);
                Press(new PlayerInput { Wood = true });
            }
            else if (state.FriendsFollowing >= Math.Min(FriendsPerTrip, state.Friends.Count - state.FriendsHome))
            {
                WalkToFire();
                Wait(1f);
            }
            else
            {
                Press(new PlayerInput { Call = true });
                Wait(ListeningSeconds);
                WalkTo(NearestLostFriend(state), _balance.FriendFoundDistance - 0.2f);
                Press(default);
            }
        }

        return _game.Current;
    }

    private static Vector2 Nearest(IEnumerable<Vector2> places, Vector2 from)
    {
        Vector2 nearest = from;
        float best = float.MaxValue;
        foreach (Vector2 place in places)
        {
            float distance = Vector2.Distance(place, from);
            if (distance < best)
            {
                best = distance;
                nearest = place;
            }
        }

        return nearest;
    }

    private static Vector2 NearestLostFriend(GameSnapshot state)
    {
        var places = new List<Vector2>();
        foreach (FriendSnapshot friend in state.Friends)
        {
            if (friend.State == FriendState.Lost)
                places.Add(friend.Pose.Position);
        }

        return Nearest(places, state.Fox.Position);
    }

    private List<Vector2> FindWay(Vector2 from, Vector2 to)
    {
        if (_grid is null || _gridGame != _game.Current.Game)
        {
            _grid = new ForestGrid(_game.Current.Forest, _balance.AnimalRadius + 0.1f);
            _gridGame = _game.Current.Game;
        }

        // Backwards from the target: the places in front of each square then lead to it.
        int start = _grid.CellOf(from);
        int end = _grid.CellOf(to);
        var before = new Dictionary<int, int> { [end] = end };
        var open = new Queue<int>();
        open.Enqueue(end);
        while (open.TryDequeue(out int cell) && cell != start)
        {
            foreach (int next in new[] { cell - 1, cell + 1, cell - _grid.Size, cell + _grid.Size, cell - _grid.Size - 1, cell - _grid.Size + 1, cell + _grid.Size - 1, cell + _grid.Size + 1 })
            {
                if (next >= 0 && next < _grid.Size * _grid.Size && !before.ContainsKey(next) && (_grid.IsFree(next) || next == start))
                {
                    before[next] = cell;
                    open.Enqueue(next);
                }
            }
        }

        if (!before.ContainsKey(start))
            return null;

        var way = new List<Vector2>();
        for (int cell = start; cell != end; cell = before[cell])
            way.Add(_grid.PositionOf(before[cell]));
        way.Add(to);
        return way;
    }
}
