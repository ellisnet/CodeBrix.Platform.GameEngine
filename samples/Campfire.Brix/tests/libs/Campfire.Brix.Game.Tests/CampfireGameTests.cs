using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Campfire.Brix.Game.Forest;
using CodeBrix.GameEngine.Graphics3D;
using Campfire.Brix.Game.Play;
using SilverAssertions;
using Xunit;

namespace Campfire.Brix.Game.Tests;

/// <summary>Tests for the rules of the game.</summary>
public class CampfireGameTests
{
    private const float Step = ForestWalker.StepSeconds;

    [Fact]
    public void The_game_waits_on_the_introduction_until_it_is_started()
    {
        //Arrange
        var game = new CampfireGame(GameBalance.Default, 1);

        //Act
        for (int step = 0; step < 600; step++)
            game.Step(new PlayerInput { Walk = Vector2.UnitY, Wood = true, Call = true, Help = true }, Step);
        GameSnapshot waiting = game.Current;
        game.Step(new PlayerInput { Confirm = true }, Step);

        //Assert
        waiting.Phase.Should().Be(GamePhase.Introduction);
        waiting.Fire.Should().Be(GameBalance.Default.FireAtStart);
        waiting.Fox.Position.Should().Be(ForestLayout.FoxStart);
        game.Phase.Should().Be(GamePhase.Playing);
        game.Current.Events.Select(happened => happened.Kind).Should().Contain(GameEventKind.Started);
    }

    [Fact]
    public void Everything_stands_still_while_the_instructions_are_open()
    {
        //Arrange
        (CampfireGame game, ForestWalker walker) = Start(1);
        walker.WalkTo(new Vector2(-6f, -8f), 0.5f);
        walker.Press(new PlayerInput { Help = true });
        GameSnapshot before = game.Current;

        //Act
        for (int step = 0; step < 6000; step++)
            game.Step(new PlayerInput { Walk = Vector2.UnitY, Look = Vector2.One, Wood = true, Call = true }, Step);
        GameSnapshot after = game.Current;
        game.Step(new PlayerInput { Help = true }, Step);

        //Assert
        after.Phase.Should().Be(GamePhase.Help);
        after.Fire.Should().Be(before.Fire);
        after.Fox.Should().Be(before.Fox);
        after.CameraHeading.Should().Be(before.CameraHeading);
        after.PlayedSeconds.Should().Be(before.PlayedSeconds);
        after.Friends.SequenceEqual(before.Friends).Should().BeTrue();
        game.Phase.Should().Be(GamePhase.Playing);
    }

    [Fact]
    public void ShowHelp_pauses_a_running_game_only()
    {
        //Arrange
        var waiting = new CampfireGame(GameBalance.Default, 1);
        (CampfireGame running, _) = Start(1);

        //Act
        waiting.ShowHelp();
        running.ShowHelp();

        //Assert
        waiting.Phase.Should().Be(GamePhase.Introduction);
        running.Phase.Should().Be(GamePhase.Help);
        running.Current.Phase.Should().Be(GamePhase.Help);
    }

    [Fact]
    public void The_game_can_be_started_again_from_the_instructions()
    {
        //Arrange
        (CampfireGame game, ForestWalker walker) = Start(1);
        walker.Wait(20f);
        walker.Press(new PlayerInput { Help = true });

        //Act
        walker.Press(new PlayerInput { Restart = true });

        //Assert
        game.Phase.Should().Be(GamePhase.Playing);
        game.Current.Fire.Should().Be(GameBalance.Default.FireAtStart);
        game.Current.Game.Should().Be(2);
    }

    [Fact]
    public void Without_wood_the_fire_burns_out_and_the_game_is_lost()
    {
        //Arrange
        (CampfireGame game, ForestWalker walker) = Start(1);
        GameBalance balance = GameBalance.Default;
        var kinds = new List<GameEventKind>();
        walker.Stepped = state => kinds.AddRange(state.Events.Select(happened => happened.Kind));

        //Act
        while (game.Phase == GamePhase.Playing)
            walker.Press(default);

        //Assert
        game.Phase.Should().Be(GamePhase.Lost);
        game.Current.PlayedSeconds.Should().BeApproximately(balance.FullFireSeconds * balance.FireAtStart, 0.5f);
        kinds.Count(kind => kind == GameEventKind.FireLow).Should().BeGreaterThan(5);
        kinds.Should().EndWith(GameEventKind.Lost);
    }

    [Fact]
    public void An_end_screen_ignores_a_button_that_is_pressed_too_early()
    {
        //Arrange
        (CampfireGame game, ForestWalker walker) = Start(1);
        while (game.Phase == GamePhase.Playing)
            walker.Press(default);

        //Act
        walker.Press(new PlayerInput { Confirm = true });
        GamePhase early = game.Phase;
        walker.Wait(1.5f);
        walker.Press(new PlayerInput { Confirm = true });

        //Assert
        early.Should().Be(GamePhase.Lost);
        game.Phase.Should().Be(GamePhase.Playing);
        game.Current.FriendsHome.Should().Be(0);
        game.Current.Game.Should().Be(2);
    }

    [Fact]
    public void Wood_is_picked_up_carried_and_put_on_the_fire()
    {
        //Arrange
        GameBalance balance = GameBalance.Default;
        (CampfireGame game, ForestWalker walker) = Start(2);
        walker.Wait(20f);
        Vector2 wood = game.Current.Wood.OrderBy(place => place.Length()).First();

        //Act
        walker.WalkTo(wood, balance.WoodReach - 0.2f);
        GameHint atWood = game.Current.Hint;
        walker.Press(new PlayerInput { Wood = true });
        int carried = game.Current.WoodCarried;
        int lying = game.Current.Wood.Count;
        walker.WalkToFire();
        GameHint atFire = game.Current.Hint;
        float before = game.Current.Fire;
        walker.Press(new PlayerInput { Wood = true });

        //Assert
        atWood.Should().Be(GameHint.TakeWood);
        carried.Should().Be(1);
        lying.Should().Be(balance.WoodPieces - 1);
        atFire.Should().Be(GameHint.FeedFire);
        game.Current.WoodCarried.Should().Be(0);
        game.Current.Fire.Should().BeApproximately(before + balance.FirePerWood, 0.01f);
    }

    [Fact]
    public void A_strong_fire_does_not_take_wood()
    {
        //Arrange
        var balance = new GameBalance { FireAtStart = 1f, FullFireSeconds = 100000f };
        (CampfireGame game, ForestWalker walker) = Start(2, balance);
        walker.WalkTo(game.Current.Wood.OrderBy(place => place.Length()).First(), balance.WoodReach - 0.2f);
        walker.Press(new PlayerInput { Wood = true });
        walker.WalkToFire();

        //Act
        GameHint hint = game.Current.Hint;
        walker.Press(new PlayerInput { Wood = true });

        //Assert
        hint.Should().Be(GameHint.FireIsStrong);
        game.Current.WoodCarried.Should().Be(1);
    }

    [Fact]
    public void The_fox_carries_no_more_than_it_can_and_can_put_wood_down()
    {
        //Arrange
        var balance = new GameBalance { FullFireSeconds = 100000f };
        (CampfireGame game, ForestWalker walker) = Start(4, balance);
        for (int piece = 0; piece < balance.WoodCarriedAtMost; piece++)
        {
            walker.WalkTo(game.Current.Wood.OrderBy(place => Vector2.Distance(place, game.Current.Fox.Position)).First(), balance.WoodReach - 0.2f);
            walker.Press(new PlayerInput { Wood = true });
        }

        //Act
        int full = game.Current.WoodCarried;
        walker.WalkTo(game.Current.Wood.OrderBy(place => Vector2.Distance(place, game.Current.Fox.Position)).First(), balance.WoodReach - 0.2f);
        GameHint hint = game.Current.Hint;
        walker.Press(new PlayerInput { Wood = true });
        int stillFull = game.Current.WoodCarried;
        walker.WalkTo(new Vector2(0f, -6f), 0.4f);
        walker.Press(new PlayerInput { Wood = true });

        //Assert
        full.Should().Be(3);
        hint.Should().Be(GameHint.HandsFull);
        stillFull.Should().Be(3);
        game.Current.WoodCarried.Should().Be(2);
        game.Current.Wood.Min(place => Vector2.Distance(place, game.Current.Fox.Position)).Should().BeLessThan(balance.WoodReach);
        game.Current.Hint.Should().Be(GameHint.TakeWood);
    }

    [Fact]
    public void All_lost_friends_answer_a_call_the_nearest_first()
    {
        //Arrange
        (CampfireGame game, ForestWalker walker) = Start(5);
        var answers = new List<GameEvent>();
        walker.Stepped = state => answers.AddRange(state.Events.Where(happened => happened.Kind == GameEventKind.Answered));

        //Act
        walker.Press(new PlayerInput { Call = true });
        walker.Wait(4f);

        //Assert
        answers.Count.Should().Be(5);
        answers.Select(answer => Vector2.Distance(game.Current.Friends[(int)answer.Friend].Pose.Position, game.Current.Fox.Position)).Should().BeInAscendingOrder();
        game.Current.Friends.Count(friend => friend.Light > 0f).Should().BeGreaterThan(3);
    }

    [Fact]
    public void Calls_need_a_pause_between_them()
    {
        //Arrange
        (_, ForestWalker walker) = Start(5);
        int calls = 0;
        walker.Stepped = state => calls += state.Events.Count(happened => happened.Kind == GameEventKind.Called);

        //Act
        for (int step = 0; step < 120; step++)
            walker.Press(new PlayerInput { Call = true });

        //Assert
        calls.Should().Be(1);
    }

    [Fact]
    public void A_found_friend_follows_the_fox_and_stays_at_the_camp()
    {
        //Arrange
        var balance = new GameBalance { FullFireSeconds = 100000f, FireAtStart = 0.5f };
        (CampfireGame game, ForestWalker walker) = Start(6, balance);
        Vector2 cat = game.Current.Friends[0].Pose.Position;

        //Act
        walker.WalkTo(cat, balance.FriendFoundDistance - 0.2f);
        walker.Press(default);
        FriendState found = game.Current.Friends[0].State;
        float farthest = 0f;
        walker.Stepped = state =>
        {
            if (state.Friends[0].State == FriendState.Following)
                farthest = MathF.Max(farthest, Vector2.Distance(state.Friends[0].Pose.Position, state.Fox.Position));
        };
        walker.WalkTo(new Vector2(0f, -3f), 0.5f);
        walker.Wait(6f);
        FriendSnapshot home = game.Current.Friends[0];

        //Assert
        found.Should().Be(FriendState.Following);
        farthest.Should().BeLessThan(5f);
        home.State.Should().Be(FriendState.Home);
        home.Pose.Position.Length().Should().BeApproximately(2.75f, 0.1f);
        home.Pose.Speed.Should().BeLessThan(0.1f);
        game.Current.FriendsHome.Should().Be(1);
    }

    [Fact]
    public void Friends_walk_in_a_line_and_not_through_trees()
    {
        //Arrange
        var balance = new GameBalance { FullFireSeconds = 100000f };
        (CampfireGame game, ForestWalker walker) = Start(9, balance);
        float deepest = 0f;
        float nearestPair = float.MaxValue;
        walker.Stepped = state =>
        {
            foreach (FriendSnapshot friend in state.Friends.Where(friend => friend.State == FriendState.Following))
            {
                foreach (Obstacle obstacle in state.Forest.Obstacles)
                    deepest = MathF.Max(deepest, obstacle.Radius - Vector2.Distance(obstacle.Position, friend.Pose.Position));
            }
        };

        //Act
        foreach (Vector2 place in game.Current.Friends.Select(friend => friend.Pose.Position).OrderBy(Headings.Of).ToArray())
            walker.WalkTo(place, balance.FriendFoundDistance - 0.2f);
        walker.Press(default);
        Vector2[] line = game.Current.Friends.Select(friend => friend.Pose.Position).ToArray();
        int following = game.Current.FriendsFollowing;
        walker.WalkTo(new Vector2(0f, -12f), 1f);
        line = game.Current.Friends.Select(friend => friend.Pose.Position).ToArray();
        for (int first = 0; first < line.Length; first++)
        {
            for (int second = first + 1; second < line.Length; second++)
                nearestPair = MathF.Min(nearestPair, Vector2.Distance(line[first], line[second]));
        }

        //Assert
        following.Should().Be(5);
        deepest.Should().BeLessThanOrEqualTo(0f);
        nearestPair.Should().BeGreaterThan(0.7f);
    }

    [Fact]
    public void The_fox_never_stands_in_a_tree_and_never_leaves_the_forest()
    {
        //Arrange
        var balance = new GameBalance { FullFireSeconds = 100000f };
        (CampfireGame game, ForestWalker walker) = Start(10, balance);
        var random = new Random(1);
        float deepest = 0f;
        float farthest = 0f;
        walker.Stepped = state =>
        {
            farthest = MathF.Max(farthest, state.Fox.Position.Length());
            foreach (Obstacle obstacle in state.Forest.Obstacles)
                deepest = MathF.Max(deepest, obstacle.Radius + balance.AnimalRadius - Vector2.Distance(obstacle.Position, state.Fox.Position));
        };

        //Act
        for (int turn = 0; turn < 60; turn++)
        {
            float heading = random.NextSingle() * MathF.Tau;
            for (int step = 0; step < 240 && game.Phase == GamePhase.Playing; step++)
                walker.Press(new PlayerInput { Walk = Headings.Direction(heading), Run = true });
        }

        //Assert
        farthest.Should().BeLessThanOrEqualTo(balance.ForestRadius);
        deepest.Should().BeLessThan(0.1f);
    }

    [Fact]
    public void The_fox_walks_where_the_camera_looks()
    {
        //Arrange
        (CampfireGame game, ForestWalker walker) = Start(1);
        for (int step = 0; step < 40; step++)
            walker.Press(new PlayerInput { Look = Vector2.UnitX });
        float camera = game.Current.CameraHeading;
        Vector2 from = game.Current.Fox.Position;

        //Act
        for (int step = 0; step < 20; step++)
            walker.Press(new PlayerInput { Walk = Vector2.UnitX, Look = new Vector2(0.06f, 0f) });
        Vector2 way = Vector2.Normalize(game.Current.Fox.Position - from);

        //Assert
        camera.Should().BeLessThan(-1f);
        Vector2.Dot(way, Headings.Right(camera)).Should().BeGreaterThan(0.95f);
    }

    [Theory]
    [InlineData(true, 5)]
    [InlineData(true, 1)]
    [InlineData(false, 2)]
    public void A_player_who_calls_and_gathers_wood_wins_in_every_forest(bool runs, int friendsPerTrip)
    {
        for (int seed = 0; seed < 20; seed++)
        {
            //Arrange
            (_, ForestWalker walker) = Start(seed);
            walker.Runs = runs;
            walker.FriendsPerTrip = friendsPerTrip;

            //Act
            GameSnapshot end = walker.PlayToTheEnd();

            //Assert
            end.Phase.Should().Be(GamePhase.Won, $"forest {seed}");
            end.FriendsHome.Should().Be(5);
            TestContext.Current.TestOutputHelper?.WriteLine($"forest {seed}: {end.PlayedSeconds:0} s, fire {end.Fire:0.00}, wood left {end.Wood.Count}");
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(5)]
    public void A_player_who_never_brings_wood_loses_however_fast(int friendsPerTrip)
    {
        for (int seed = 0; seed < 20; seed++)
        {
            //Arrange
            (_, ForestWalker walker) = Start(seed);
            walker.FriendsPerTrip = friendsPerTrip;
            walker.GathersWood = false;

            //Act
            GameSnapshot end = walker.PlayToTheEnd();

            //Assert
            end.Phase.Should().Be(GamePhase.Lost, $"forest {seed}");
            end.FriendsHome.Should().BeLessThan(5);
        }
    }

    [Fact]
    public void A_player_who_listens_long_and_walks_wins_with_wood()
    {
        for (int seed = 0; seed < 20; seed++)
        {
            //Arrange
            (_, ForestWalker walker) = Start(seed);
            walker.Runs = false;
            walker.FriendsPerTrip = 1;
            walker.ListeningSeconds = 15f;

            //Act
            GameSnapshot end = walker.PlayToTheEnd();

            //Assert
            end.Phase.Should().Be(GamePhase.Won, $"forest {seed}");
            TestContext.Current.TestOutputHelper?.WriteLine($"forest {seed}: {end.PlayedSeconds:0} s, fire {end.Fire:0.00}, wood left {end.Wood.Count}");
        }
    }

    private static (CampfireGame Game, ForestWalker Walker) Start(int seed, GameBalance balance = null)
    {
        balance ??= GameBalance.Default;
        var game = new CampfireGame(balance, seed);
        var walker = new ForestWalker(game, balance);
        walker.Press(new PlayerInput { Confirm = true });
        return (game, walker);
    }
}
