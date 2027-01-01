using System;
using System.Collections.Generic;
using System.Linq;
using CodeBrix.GameEngine.CardsAndDice.Cards;
using CodeBrix.GameEngine.CardsAndDice.Dice;
using CodeBrix.GameEngine.CardsAndDice.Layout;
using CodeBrix.GameEngine.CardsAndDice.Table;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.CardsAndDice.Tests;

public class CardsAndDiceTableStepsTests
{
    private static (CardsAndDiceTable Table, Deck Deck, TableArea Draw, TableArea A, TableArea B) Setup()
    {
        var table = new CardsAndDiceTable(seed: 3);
        var deck = BuiltInDecks.PlayingCards(seed: 4);
        var draw = table.AddArea(deck.DrawPile, new(0, 0, 200, 300), CardLayout.Stack);
        var a = table.AddArea(new CardPile("A"), new(250, 0, 450, 300), CardLayout.Row);
        var b = table.AddArea(new CardPile("B"), new(500, 0, 700, 300), CardLayout.Row);
        table.AddDie(new Die(), new(800, 150));
        return (table, deck, draw, a, b);
    }

    // Plays the table in small steps until it is quiet, and returns the seconds it took.
    private static double Play(CardsAndDiceTable table, double step = 1 / 60.0, Action<double>? eachStep = null)
    {
        double time = 0;
        while (table.IsAnimating && time < 30)
        {
            time += step;
            table.Update(step);
            eachStep?.Invoke(time);
        }

        return time;
    }

    [Fact]
    public void Steps_and_deals_run_in_the_order_they_were_queued()
    {
        //Arrange
        var (table, deck, _, a, b) = Setup();
        using var cleanup = table;
        var log = new List<string>();
        var times = new Dictionary<int, double>();
        double now = 0;
        table.StepReached += id => { log.Add("step " + id); times[id] = now; };
        table.CardDealt += (_, area) => log.Add("dealt " + area.Pile.Name);
        table.DiceRolled += _ => log.Add("rolled");
        int completed = 0;
        table.AnimationsCompleted += () => completed++;

        //Act
        table.QueueShuffle(deck.DrawPile);
        table.QueueMarker(1);
        var deal = table.DealRoundRobin(deck, [a, b], 1, faceUp: false);
        table.QueueMarker(2);
        table.QueueWait(.5);
        table.QueueMarker(3);
        table.QueueRoll();
        table.QueueMarker(4);
        int queued = table.QueuedSteps.Count;
        Play(table, eachStep: t => now = t);

        //Assert
        queued.Should().Be(9);
        log.Should().Equal("step 1", "dealt A", "dealt B", "step 2", "step 3", "rolled", "step 4");
        times[1].Should().BeGreaterThanOrEqualTo(CardsAndDiceTable.ShuffleDurationSeconds - .04);
        (times[3] - times[2]).Should().BeGreaterThanOrEqualTo(.46);
        (times[4] - times[3]).Should().BeGreaterThanOrEqualTo(.96);
        deal.IsComplete.Should().BeTrue();
        deal.Requested.Should().Be(2);
        table.QueuedSteps.Should().BeEmpty();
        completed.Should().Be(1);
    }

    [Fact]
    public void A_flip_and_a_gathering_hold_the_queue_until_they_have_finished()
    {
        //Arrange
        var (table, deck, draw, a, b) = Setup();
        using var cleanup = table;
        table.DealRoundRobin(deck, [a, b], 1, faceUp: false);
        table.CompleteAnimations();
        var first = a.Pile.Cards[0];
        var second = b.Pile.Cards[0];
        bool home = false;
        table.StepReached += _ => home = table.GetCardPose(first) == table.GetCardTargetPose(first);

        //Act
        table.QueueFlip(first, true);
        table.QueueFlip(second);
        table.QueueStep(new QueuedStep.Gather(draw, [a.Pile, b.Pile], FaceUp: false));
        table.QueueMarker(9);
        table.Update(.1);

        //Assert
        first.IsFaceUp.Should().BeTrue();
        second.IsFaceUp.Should().BeFalse();
        table.Update(.25);
        table.Update(0);
        second.IsFaceUp.Should().BeTrue();
        deck.DrawPile.Count.Should().Be(50);
        table.Update(.35);
        table.Update(0);
        deck.DrawPile.Cards.TakeLast(2).Should().Equal(first, second);
        home.Should().BeFalse();
        Play(table);
        home.Should().BeTrue();
        first.IsFaceUp.Should().BeFalse();
    }

    [Fact]
    public void A_queued_decided_shuffle_takes_that_order_without_a_random_number()
    {
        //Arrange
        var (table, deck, draw, _, _) = Setup();
        using var cleanup = table;
        var before = deck.DrawPile.Cards.ToArray();
        int[] order = [.. Enumerable.Range(0, 52).Reverse()];
        int reached = 0;
        table.StepReached += id => reached = id;

        //Act
        table.QueueStep(new QueuedStep.ShuffleToOrder(deck.DrawPile, order));
        order[0] = 7; //The queue keeps its own copy.
        table.QueueMarker(5);
        table.Update(0);

        //Assert
        deck.DrawPile.Cards.Should().Equal(before.Reverse());
        draw.IsShuffling.Should().BeTrue();
        table.Update(1);
        reached.Should().Be(0);
        table.Update(CardsAndDiceTable.ShuffleDurationSeconds);
        reached.Should().Be(5);
        table.Random.Next().Should().Be(new Random(3).Next());
    }

    [Fact]
    public void The_result_does_not_depend_on_frame_steps_or_reduced_motion()
    {
        //Arrange
        static string Run(double step, bool reduced)
        {
            var (table, deck, _, a, b) = Setup();
            using var cleanup = table;
            table.ReducedMotion = reduced;
            var log = new List<string>();
            table.StepReached += id =>
            {
                if (id == 1) { table.Shuffle(deck.DrawPile); table.Roll(); }
                if (id == 2) { table.QueueStep(new QueuedStep.GatherDeck(deck)); table.QueueShuffle(deck.DrawPile); table.DealTo(deck, b); table.QueueRoll(); }
            };
            table.CardDealt += (card, area) => log.Add(area.Pile.Name + card.Definition.Key);
            table.DiceRolled += faces => log.Add(faces[0].Label);
            table.QueueShuffle(deck.DrawPile);
            table.QueueRoll();
            table.QueueMarker(1);
            table.DealRoundRobin(deck, [a, b], 3);
            table.QueueMarker(2);
            Play(table, step);
            return string.Join(' ', log);
        }

        //Act
        string small = Run(1 / 60.0, false);

        //Assert
        small.Split(' ').Length.Should().Be(10);
        Run(.37, false).Should().Be(small);
        Run(2, false).Should().Be(small);
        Run(1 / 60.0, true).Should().Be(small);
    }

    [Fact]
    public void A_handler_that_queues_another_round_for_ever_does_not_hang_reduced_motion()
    {
        //Arrange
        var (table, _, _, _, _) = Setup();
        using var cleanup = table;
        table.ReducedMotion = true;
        int rounds = 0;
        table.StepReached += _ => { rounds++; table.QueueWait(1); table.QueueMarker(1); };
        table.QueueMarker(1);

        //Act
        table.Update(.01);
        int afterOne = rounds;
        table.Update(.01);
        table.CompleteAnimations();

        //Assert
        afterOne.Should().Be(1);
        rounds.Should().Be(3);
        table.CancelSteps();
        table.IsAnimating.Should().BeFalse();
    }

    [Fact]
    public void Canceling_deals_keeps_other_steps_and_canceling_steps_ends_everything()
    {
        //Arrange
        var (table, deck, _, a, _) = Setup();
        using var cleanup = table;
        var reached = new List<int>();
        table.StepReached += reached.Add;

        //Act
        var first = table.DealTo(deck, a);
        table.QueueMarker(1);
        table.Update(.1);
        var flying = table.CardInFlight;
        table.CancelDeals();
        table.CompleteAnimations();

        //Assert
        flying.Should().BeSameAs(a.Pile.Cards[0]);
        first.IsCanceled.Should().BeTrue();
        reached.Should().Equal(1);

        //Act
        table.QueueWait(5);
        table.QueueMarker(2);
        var second = table.DealTo(deck, a);
        table.Update(.1);
        bool dealing = table.IsDealing;
        table.CancelSteps();
        table.CompleteAnimations();

        //Assert
        dealing.Should().BeTrue();
        second.IsCanceled.Should().BeTrue();
        second.Cards.Should().BeEmpty();
        reached.Should().Equal(1);
        table.IsAnimating.Should().BeFalse();
    }

    [Fact]
    public void Bad_steps_are_refused_and_steps_that_became_impossible_are_skipped()
    {
        //Arrange
        var (table, deck, draw, a, b) = Setup();
        using var cleanup = table;
        using var other = new CardsAndDiceTable();
        var foreignDie = other.AddDie(new Die(), new(0, 0));
        table.DealTo(deck, a);
        var deal = table.QueuedSteps[0];
        table.CancelSteps();
        QueuedStep[] bad =
        [
            deal,
            new QueuedStep.Wait(-1),
            new QueuedStep.Wait(double.NaN),
            new QueuedStep.Rotate(deck.Cards[0], float.NaN),
            new QueuedStep.ShuffleToOrder(deck.DrawPile, [0, 0]),
            new QueuedStep.RollTo([(table.Dice[0], 6)]),
            new QueuedStep.RollTo([(foreignDie, 0)]),
            new QueuedStep.Gather(other.AddArea(new CardPile("x"), new(0, 0, 9, 9)), [a.Pile]),
        ];

        //Act
        foreach (var step in bad)
        {
            Action queue = () => table.QueueStep(step);
            queue.Should().Throw<ArgumentException>();
        }

        //Assert
        table.QueuedSteps.Should().BeEmpty();

        //Act
        int reached = 0;
        table.StepReached += _ => reached++;
        table.QueueStep(new QueuedStep.Gather(b, [draw.Pile]));
        table.QueueStep(new QueuedStep.RollTo([(table.Dice[0], 2)]));
        table.QueueMarker(1);
        table.RemoveArea(b);
        var die = table.Dice[0];
        table.RemoveDie(die).Should().BeTrue();
        table.RemoveDie(die).Should().BeFalse();
        table.CompleteAnimations();

        //Assert
        deck.DrawPile.Count.Should().Be(52);
        die.Die.Result.Should().BeNull();
        reached.Should().Be(1);
    }
}
