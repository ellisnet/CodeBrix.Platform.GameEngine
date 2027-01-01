using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Campfire.Brix.Game.Forest;

namespace Campfire.Brix.Game.Play;

/// <summary>
/// The rules of the game: the fox, its friends, the wood and the fire. It knows no screen, no device and no clock of
/// its own; somebody calls <see cref="Step"/> with what the player does and how much time went by, and reads
/// <see cref="Current"/>. It is used by one thread at a time.
/// </summary>
public sealed class CampfireGame
{
    // The end screens wait this long before a button closes them, so that nobody misses them while pressing buttons.
    private const float EndScreenSeconds = 1.2f;
    private const float PaceLength = 1.35f;

    private readonly GameBalance _balance;
    private readonly List<Friend> _friends = [];
    private readonly List<Vector2> _wood = [];
    private readonly List<GameEvent> _events = [];
    private readonly WalkedTrail _trail;
    private readonly Random _seeds;

    private ForestLayout _forest;
    private Vector2 _foxPosition;
    private Vector2 _foxVelocity;
    private float _foxHeading;
    private float _cameraHeading;
    private float _cameraPitch;
    private float _fire;
    private float _playedSeconds;
    private float _secondsToCall;
    private float _secondsSinceCall;
    private float _secondsToWarning;
    private float _secondsInPhase;
    private float _pace;
    private bool _isRunning;
    private int _woodCarried;
    private long _step;
    private int _game;

    /// <summary>Creates the game; it waits on the introductory screen.</summary>
    /// <param name="balance">The numbers to play with.</param>
    /// <param name="seed">The number of the first forest; the later ones follow from it.</param>
    public CampfireGame(GameBalance balance, int seed)
    {
        ArgumentNullException.ThrowIfNull(balance);
        _balance = balance;
        _seeds = new Random(seed);
        _trail = new WalkedTrail((Enum.GetValues<AnimalKind>().Length + 2) * balance.LineSpacing);
        Prepare(seed);
        Current = CreateSnapshot();
    }

    /// <summary>Gets what the game is doing.</summary>
    public GamePhase Phase { get; private set; } = GamePhase.Introduction;

    /// <summary>Gets the game at the end of the last step.</summary>
    public GameSnapshot Current { get; private set; }

    /// <summary>Plays one step.</summary>
    /// <param name="input">What the player does.</param>
    /// <param name="seconds">The length of the step.</param>
    /// <returns>The game at the end of the step; the same as <see cref="Current"/>.</returns>
    public GameSnapshot Step(in PlayerInput input, float seconds)
    {
        _events.Clear();
        _step++;
        _secondsInPhase += seconds;
        switch (Phase)
        {
            case GamePhase.Playing when input.Help:
                Enter(GamePhase.Help);
                break;
            case GamePhase.Playing:
                Play(input, seconds);
                break;
            case GamePhase.Introduction when input.Confirm:
                Enter(GamePhase.Playing);
                Raise(GameEventKind.Started);
                break;
            case GamePhase.Help when input.Restart:
                PlayAgain();
                break;
            case GamePhase.Help when input.Confirm || input.Help:
                Enter(GamePhase.Playing);
                break;
            case GamePhase.Won or GamePhase.Lost when input.Confirm && _secondsInPhase >= EndScreenSeconds:
                PlayAgain();
                break;
        }

        Current = CreateSnapshot();
        return Current;
    }

    /// <summary>
    /// Opens the instructions if the game is being played, as the button for them does. The window that is minimized
    /// uses it, so that the game waits for the player on the way back.
    /// </summary>
    public void ShowHelp()
    {
        if (Phase == GamePhase.Playing)
            Enter(GamePhase.Help);
        Current = CreateSnapshot();
    }

    private void PlayAgain()
    {
        Prepare(_seeds.Next());
        Enter(GamePhase.Playing);
        Raise(GameEventKind.Started);
    }

    private void Enter(GamePhase phase)
    {
        Phase = phase;
        _secondsInPhase = 0f;
        Raise(GameEventKind.ScreenChanged);
    }

    private void Prepare(int seed)
    {
        _forest = ForestGenerator.Create(seed, _balance);
        _friends.Clear();
        foreach (AnimalKind kind in Enum.GetValues<AnimalKind>())
            _friends.Add(new Friend(kind, _forest.Friends[(int)kind]) { SecondsToWhimper = 1f });
        _wood.Clear();
        _wood.AddRange(_forest.Wood);
        _foxPosition = ForestLayout.FoxStart;
        _foxVelocity = Vector2.Zero;
        _foxHeading = 0f;
        _trail.Restart(_foxPosition);
        _cameraHeading = 0f;
        _cameraPitch = 0.35f;
        _fire = _balance.FireAtStart;
        _playedSeconds = 0f;
        _secondsToCall = 0f;
        _secondsSinceCall = 8f;
        _secondsToWarning = 0f;
        _woodCarried = 0;
        _isRunning = false;
        _pace = 0f;
        _game++;
    }

    private void Play(in PlayerInput input, float seconds)
    {
        _playedSeconds += seconds;
        MoveCamera(input, seconds);
        MoveFox(input, seconds);
        if (input.Wood)
            UseWood();
        CallFriends(input.Call, seconds);
        foreach (Friend friend in _friends)
            MoveFriend(friend, seconds);
        BurnFire(seconds);
        CheckTheEnd();
    }

    private void MoveCamera(in PlayerInput input, float seconds)
    {
        // To the right on the stick is a turn to the right, which is a smaller heading.
        _cameraHeading -= Math.Clamp(input.Look.X, -1f, 1f) * _balance.CameraTurnSpeed * seconds;
        _cameraPitch = Math.Clamp(_cameraPitch - (Math.Clamp(input.Look.Y, -1f, 1f) * seconds), 0.2f, 0.95f);

        // Without the stick the camera swings slowly behind a walking fox. A fox that walks towards the camera does
        // not turn it: the sine is zero there.
        if (MathF.Abs(input.Look.X) < 0.05f && input.Walk.LengthSquared() > 0.04f)
        {
            float turn = MathF.Sin(Headings.Turn(_cameraHeading, _foxHeading));
            _cameraHeading += turn * _balance.CameraFollowSpeed * seconds;
        }
    }

    private void MoveFox(in PlayerInput input, float seconds)
    {
        Vector2 walk = input.Walk;
        if (walk.LengthSquared() > 1f)
            walk = Vector2.Normalize(walk);
        _isRunning = input.Run && walk.LengthSquared() > 0.04f;

        int following = _friends.Count(friend => friend.State == FriendState.Following);
        float speed = (_isRunning ? _balance.RunSpeed : _balance.WalkSpeed)
            * (1f - (_woodCarried * _balance.SlowdownPerWood))
            * (1f - (following * _balance.SlowdownPerFriend));
        Vector2 wanted = ((Headings.Right(_cameraHeading) * walk.X) + (Headings.Direction(_cameraHeading) * walk.Y)) * speed;
        _foxVelocity += (wanted - _foxVelocity) * MathF.Min(1f, seconds * _balance.SpeedResponse);
        if (wanted == Vector2.Zero && _foxVelocity.LengthSquared() < 0.01f)
            _foxVelocity = Vector2.Zero;
        if (walk.LengthSquared() > 0.01f)
            _foxHeading = Headings.Between(_foxHeading, Headings.Of(wanted), MathF.Min(1f, seconds * _balance.TurnResponse));

        Vector2 before = _foxPosition;
        _foxPosition = _forest.PushOut(_foxPosition + (_foxVelocity * seconds), _balance.AnimalRadius);

        // Against a tree the fox is slower than it wants to be, and its legs show that.
        _foxVelocity = (_foxPosition - before) / seconds;
        _trail.Add(_foxPosition);
        _pace += Vector2.Distance(before, _foxPosition);
        if (_pace >= PaceLength)
        {
            _pace = 0f;
            Raise(GameEventKind.Step);
        }
    }

    private void UseWood()
    {
        if (_woodCarried > 0 && IsAtFire)
        {
            if (!FireTakesWood)
            {
                Raise(GameEventKind.NothingToDo);
                return;
            }

            while (_woodCarried > 0 && FireTakesWood)
            {
                _woodCarried--;
                _fire = MathF.Min(1f, _fire + _balance.FirePerWood);
            }

            Raise(GameEventKind.FireFed);
            return;
        }

        int nearest = FindWoodInReach();
        if (nearest >= 0 && _woodCarried < _balance.WoodCarriedAtMost)
        {
            _wood.RemoveAt(nearest);
            _woodCarried++;
            Raise(GameEventKind.WoodTaken);
        }
        else if (nearest < 0 && _woodCarried > 0)
        {
            _woodCarried--;
            _wood.Add(_forest.PushOut(_foxPosition + (Headings.Direction(_foxHeading) * 0.9f), 0.3f));
            Raise(GameEventKind.WoodDropped);
        }
        else
        {
            Raise(GameEventKind.NothingToDo);
        }
    }

    private void CallFriends(bool isCalling, float seconds)
    {
        _secondsToCall -= seconds;
        _secondsSinceCall += seconds;
        if (!isCalling || _secondsToCall > 0f)
            return;

        _secondsToCall = _balance.CallPauseSeconds;
        _secondsSinceCall = 0f;
        Raise(GameEventKind.Called);

        // The nearest friend answers first; they do not talk all at once.
        float wait = 0.6f;
        foreach (Friend friend in _friends.Where(friend => friend.State == FriendState.Lost).OrderBy(friend => Vector2.Distance(friend.Position, _foxPosition)))
        {
            friend.SecondsToAnswer = wait;
            friend.SecondsToWhimper = _balance.FriendSoundSeconds;
            wait += _balance.AnswerPauseSeconds;
        }
    }

    private void MoveFriend(Friend friend, float seconds)
    {
        friend.LightSeconds = MathF.Max(0f, friend.LightSeconds - seconds);
        switch (friend.State)
        {
            case FriendState.Lost:
                Wait(friend, seconds);
                break;
            case FriendState.Following:
                Vector2 place = _trail.Behind(_foxPosition, (friend.PlaceInLine + 1) * _balance.LineSpacing);
                friend.WalkInLine(place, _forest, _balance, seconds);
                if (friend.Position.Length() < _balance.CampRadius)
                    ComeHome(friend);
                break;
            case FriendState.Home:
                friend.StayHome(_forest, _balance, seconds);
                break;
        }
    }

    private void Wait(Friend friend, float seconds)
    {
        float distance = Vector2.Distance(friend.Position, _foxPosition);
        if (distance <= _balance.FriendFoundDistance)
        {
            friend.Follow(_friends.Count(other => other.State == FriendState.Following));
            Raise(GameEventKind.Found, friend);
            return;
        }

        if (friend.SecondsToAnswer >= 0f)
        {
            friend.SecondsToAnswer -= seconds;
            if (friend.SecondsToAnswer < 0f)
            {
                friend.LightSeconds = _balance.AnswerLightSeconds;
                Raise(GameEventKind.Answered, friend);
            }
        }

        friend.SecondsToWhimper -= seconds;
        if (distance < _balance.FriendHearsDistance)
        {
            friend.LookAt(_foxPosition, seconds);
            if (friend.SecondsToWhimper <= 0f)
            {
                friend.SecondsToWhimper = _balance.FriendSoundSeconds;
                Raise(GameEventKind.Whimpered, friend);
            }
        }
    }

    private void ComeHome(Friend friend)
    {
        friend.GoHome();
        int place = 0;
        foreach (Friend other in _friends.Where(other => other.State == FriendState.Following).OrderBy(other => other.PlaceInLine))
            other.PlaceInLine = place++;
        Raise(GameEventKind.CameHome, friend);
    }

    private void BurnFire(float seconds)
    {
        _fire = MathF.Max(0f, _fire - (seconds / _balance.FullFireSeconds));
        if (_fire >= _balance.LowFire)
        {
            _secondsToWarning = 0f;
            return;
        }

        _secondsToWarning -= seconds;
        if (_secondsToWarning <= 0f)
        {
            _secondsToWarning = _fire < _balance.VeryLowFire ? _balance.VeryLowFireWarningSeconds : _balance.LowFireWarningSeconds;
            Raise(GameEventKind.FireLow);
        }
    }

    private void CheckTheEnd()
    {
        if (_friends.TrueForAll(friend => friend.State == FriendState.Home))
        {
            Enter(GamePhase.Won);
            Raise(GameEventKind.Won);
        }
        else if (_fire <= 0f)
        {
            Enter(GamePhase.Lost);
            Raise(GameEventKind.Lost);
        }
    }

    private bool IsAtFire => _foxPosition.Length() < _balance.FireReach;

    // A piece of wood of which most would be wasted stays with the fox.
    private bool FireTakesWood => _fire + (_balance.FirePerWood * 0.5f) <= 1f;

    private int FindWoodInReach()
    {
        int nearest = -1;
        float best = _balance.WoodReach;
        for (int index = 0; index < _wood.Count; index++)
        {
            float distance = Vector2.Distance(_wood[index], _foxPosition);
            if (distance <= best)
            {
                best = distance;
                nearest = index;
            }
        }

        return nearest;
    }

    private GameHint FindHint(int following)
    {
        if (Phase != GamePhase.Playing)
            return GameHint.None;
        if (IsAtFire && _woodCarried > 0)
            return FireTakesWood ? GameHint.FeedFire : GameHint.FireIsStrong;
        if (FindWoodInReach() >= 0)
            return _woodCarried < _balance.WoodCarriedAtMost ? GameHint.TakeWood : GameHint.HandsFull;
        if (_fire < _balance.LowFire)
            return _woodCarried > 0 ? GameHint.BringWood : GameHint.FindWood;
        if (following > 0)
            return GameHint.LeadHome;
        return _secondsSinceCall > (_playedSeconds < 30f ? 9f : 20f) ? GameHint.CallFriends : GameHint.None;
    }

    private void Raise(GameEventKind kind) => _events.Add(new GameEvent(kind));

    private void Raise(GameEventKind kind, Friend friend)
    {
        Vector2 way = friend.Position - _foxPosition;
        float distance = way.Length();
        float side = distance > 0.01f ? Vector2.Dot(way / distance, Headings.Right(_cameraHeading)) : 0f;
        _events.Add(new GameEvent(kind, friend.Kind, distance, side));
    }

    private GameSnapshot CreateSnapshot()
    {
        int following = _friends.Count(friend => friend.State == FriendState.Following);
        return new GameSnapshot
        {
            Step = _step,
            Game = _game,
            Phase = Phase,
            Forest = _forest,
            PlayedSeconds = _playedSeconds,
            Fox = new AnimalPose(_foxPosition, _foxHeading, _foxVelocity.Length()),
            IsRunning = _isRunning,
            CameraHeading = _cameraHeading,
            CameraPitch = _cameraPitch,
            Fire = _fire,
            WoodCarried = _woodCarried,
            Wood = _wood.ToArray(),
            Friends = _friends.Select(friend => friend.ToSnapshot(_balance)).ToArray(),
            FriendsHome = _friends.Count(friend => friend.State == FriendState.Home),
            FriendsFollowing = following,
            Hint = FindHint(following),
            Events = _events.ToArray(),
        };
    }
}
