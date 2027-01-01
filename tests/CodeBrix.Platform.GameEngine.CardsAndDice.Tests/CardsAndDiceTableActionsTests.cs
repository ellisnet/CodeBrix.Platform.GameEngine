using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using CodeBrix.GameEngine.CardsAndDice.Cards;
using CodeBrix.GameEngine.CardsAndDice.Dice;
using CodeBrix.GameEngine.CardsAndDice.Layout;
using CodeBrix.GameEngine.CardsAndDice.Table;
using CodeBrix.GameEngine.Drawing.Direct.DrawLists;
using CodeBrix.GraphicsCore.Skia;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.CardsAndDice.Tests;

public class CardsAndDiceTableActionsTests
{
    private static (CardsAndDiceTable Table, Deck Deck, TableArea Draw, TableArea Hand, TableArea Board) Setup()
    {
        var table = new CardsAndDiceTable(seed: 5);
        var deck = BuiltInDecks.PlayingCards(seed: 6);
        var draw = table.AddArea(deck.DrawPile, new(0, 0, 200, 300), CardLayout.Stack);
        var hand = table.AddArea(new CardPile("Hand"), new(250, 0, 450, 300), CardLayout.Row);
        var board = table.AddArea(new CardPile("Board"), new(500, 0, 900, 300), CardLayout.Manual);
        return (table, deck, draw, hand, board);
    }

    [Fact]
    public void A_decided_roll_tumbles_and_lands_on_that_face_without_a_random_number()
    {
        //Arrange
        using var table = new CardsAndDiceTable(seed: 5);
        var first = table.AddDie(new Die(), new(50, 50));
        var second = table.AddDie(new Die(20) { IsHeld = true }, new(200, 50));
        IReadOnlyList<DieFace>? faces = null;
        IReadOnlyList<DieRollResult>? decided = null;
        table.DiceRolled += f => faces = f;
        table.RollDecided += r => decided = r;

        //Act
        var results = table.RollTo([(first, first.Die.FaceIndexOfValue(4)!.Value), (second, 19)]);

        //Assert
        results.Select(r => r.Value).Should().Equal(4, 20);
        decided.Should().Equal(results);
        faces!.Select(f => f.Value).Should().Equal(4, 20);
        second.Die.Result!.Value.Should().Be(20);
        first.IsRolling.Should().BeTrue();
        table.Update(.4);
        first.RollSecondsLeft.Should().BeApproximately(.6, .001);
        table.Update(.7);
        first.IsRolling.Should().BeFalse();
        first.Die.Result!.Value.Should().Be(4);
        table.Random.Next().Should().Be(new Random(5).Next());
    }

    [Fact]
    public void A_bad_decided_roll_changes_nothing()
    {
        //Arrange
        using var table = new CardsAndDiceTable();
        using var other = new CardsAndDiceTable();
        var die = table.AddDie(new Die(), new(50, 50));
        var foreign = other.AddDie(new Die(), new(50, 50));
        int events = 0;
        table.DiceRolled += _ => events++;

        //Act
        Action outside = () => table.RollTo([(die, 2), (die, 6)]);
        Action notHere = () => table.RollTo([(die, 2), (foreign, 0)]);
        Action oneNotHere = () => table.RollDie(foreign);

        //Assert
        outside.Should().Throw<ArgumentException>();
        notHere.Should().Throw<ArgumentException>();
        oneNotHere.Should().Throw<ArgumentException>();
        die.Die.Result.Should().BeNull();
        events.Should().Be(0);
        table.IsAnimating.Should().BeFalse();
    }

    [Fact]
    public void One_die_rolls_even_when_held_and_the_others_keep_still()
    {
        //Arrange
        using var table = new CardsAndDiceTable(seed: 5);
        var still = table.AddDie(new Die(), new(50, 50));
        var held = table.AddDie(new Die() { IsHeld = true }, new(200, 50));

        //Act
        var result = table.RollDie(held);

        //Assert
        result.Die.Should().BeSameAs(held);
        result.Face.Should().BeSameAs(held.Die.Result);
        held.IsRolling.Should().BeTrue();
        still.IsRolling.Should().BeFalse();
        still.Die.Result.Should().BeNull();
    }

    [Fact]
    public void A_decided_shuffle_applies_also_while_the_pile_is_being_shuffled()
    {
        //Arrange
        var (table, deck, draw, _, _) = Setup();
        using var cleanup = table;
        table.Shuffle(deck.DrawPile);
        table.Update(1);
        var before = deck.DrawPile.Cards.ToArray();

        //Act
        table.ShuffleToOrder(deck.DrawPile, [.. Enumerable.Range(0, 52).Reverse()]);

        //Assert
        deck.DrawPile.Cards.Should().Equal(before.Reverse());
        draw.ShuffleSecondsLeft.Should().BeApproximately(CardsAndDiceTable.ShuffleDurationSeconds - 1, .001);
        table.Update(2.1);
        table.IsAnimating.Should().BeFalse();
    }

    [Fact]
    public void Gathering_moves_piles_to_the_bottom_of_the_target_in_order()
    {
        //Arrange
        var (table, deck, draw, hand, board) = Setup();
        using var cleanup = table;
        table.Deal(deck, hand.Pile, 3);
        table.Deal(deck, board.Pile, 2);
        table.CompleteAnimations();
        Card[] expected = [.. hand.Pile.Cards, .. board.Pile.Cards];
        var start = table.GetCardPose(expected[0]);

        //Act
        var moved = table.Gather(draw, [hand.Pile, draw.Pile, board.Pile, hand.Pile], faceUp: false);

        //Assert
        moved.Should().Equal(expected);
        deck.DrawPile.Count.Should().Be(52);
        deck.DrawPile.Cards.TakeLast(5).Should().Equal(expected);
        expected.Any(c => c.IsFaceUp).Should().BeFalse();
        table.GetCardPose(expected[0]).Should().Be(start);
        table.IsAnimating.Should().BeTrue();
        table.CompleteAnimations();
        table.GetCardPose(expected[0]).Should().Be(table.GetCardTargetPose(expected[0]));
        using var other = new CardsAndDiceTable();
        Action foreign = () => other.Gather(draw, [hand.Pile]);
        foreign.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Gathering_a_deck_brings_every_card_home_and_leaves_other_decks_alone()
    {
        //Arrange
        var (table, deck, _, hand, _) = Setup();
        using var cleanup = table;
        var other = BuiltInDecks.PlayingCards(back: "backs/crimson.svg");
        other.Draw(hand.Pile);
        table.Deal(deck, hand.Pile, 3);
        table.CompleteAnimations();
        var card = hand.Pile.Cards[1];
        card.IsSelected = true;
        table.Rotate(card, 90);

        //Act
        table.GatherDeck(deck);

        //Assert
        deck.DrawPile.Cards.Should().Equal(deck.Cards);
        hand.Pile.Cards.Should().ContainSingle().Which.Deck.Should().BeSameAs(other);
        (card.IsFaceUp || card.IsSelected || card.Rotation != 0).Should().BeFalse();
        table.IsAnimating.Should().BeTrue();
        table.Update(5);
        table.IsAnimating.Should().BeFalse();
    }

    [Theory]
    [InlineData(.2)]
    [InlineData(.5)]
    public void Gathering_a_deck_in_the_middle_of_a_deal_cancels_it_and_keeps_every_card_face_down(double after)
    {
        //Arrange
        var (table, deck, _, hand, _) = Setup();
        using var cleanup = table;
        var deal = table.DealRoundRobin(deck, [hand], 3);
        table.Update(after);
        var flying = table.CardInFlight!;
        var inTheAir = table.GetCardPose(flying);

        //Act
        table.GatherDeck(deck);

        //Assert
        table.GetCardPose(flying).Should().Be(inTheAir);
        deal.IsCanceled.Should().BeTrue();
        deal.IsComplete.Should().BeTrue();
        table.IsDealing.Should().BeFalse();
        table.Update(3);
        deck.DrawPile.Count.Should().Be(52);
        deck.Cards.Any(c => c.IsFaceUp).Should().BeFalse();
        table.IsAnimating.Should().BeFalse();
    }

    [Fact]
    public void A_card_is_placed_freely_at_a_pose_and_glides_there()
    {
        //Arrange
        var (table, deck, draw, hand, board) = Setup();
        using var cleanup = table;
        var card = deck.DrawPile.Cards[7];
        board.CanDrop = _ => false; //Drop rules are for the player.
        var start = table.GetCardPose(card);

        //Act
        table.PlaceCard(card, board, new CardPose(new(640, 90), -15));
        var atOnce = table.GetCardPose(card);
        table.CompleteAnimations();

        //Assert
        atOnce.Should().Be(start);
        card.Pile.Should().BeSameAs(board.Pile);
        table.GetCardPose(card).Should().Be(new CardPose(new(640, 90), -15));
        Action noManualArea = () => table.PlaceCard(card, hand, new CardPose(new(1, 1)));
        Action notFinite = () => table.PlaceCard(card, board, new CardPose(new(float.NaN, 1)));
        noManualArea.Should().Throw<ArgumentException>();
        notFinite.Should().Throw<ArgumentException>();
        card.Pile.Should().BeSameAs(board.Pile);
        table.PlaceCard(card, draw);
        deck.DrawPile.Peek().Should().BeSameAs(card);
        deck.DrawPile.Remove(card);
        table.PlaceCard(card, hand);
        hand.Pile.Cards.Should().Equal(card);
    }

    [Fact]
    public void The_game_can_ask_what_lies_at_a_point()
    {
        //Arrange
        var (table, deck, draw, hand, board) = Setup();
        using var cleanup = table;
        var die = table.AddDie(new Die(), new(1000, 150));
        table.PlaceCard(deck.Cards[3], board, new CardPose(new(700, 150), 90));
        table.PlaceCard(deck.Cards[4], board, new CardPose(new(720, 150)));
        table.CompleteAnimations();

        //Assert
        table.CardAt(new(100, 150)).Should().BeSameAs(deck.DrawPile.Peek());
        table.CardAt(new(720, 150)).Should().BeSameAs(deck.Cards[4]);
        table.CardAt(new(625, 150)).Should().BeSameAs(deck.Cards[3]); //Turned by 90 degrees.
        table.CardAt(new(700, 80)).Should().BeSameAs(deck.Cards[4]);
        table.CardAt(new(350, 150)).Should().BeNull();
        table.AreaAt(new(350, 150)).Should().BeSameAs(hand);
        table.AreaAt(new(470, 150)).Should().BeNull();
        table.AreaOf(deck.DrawPile).Should().BeSameAs(draw);
        table.AreaOf(deck.DiscardPile).Should().BeNull();
        table.DieAt(new(1040, 110)).Should().BeSameAs(die);
        table.DieAt(new(1060, 110)).Should().BeNull();

        //Act
        board.Visible = false;
        table.Shuffle(deck.DrawPile);

        //Assert
        table.CardAt(new(720, 150)).Should().BeNull();
        table.AreaAt(new(720, 150)).Should().BeNull();
        table.CardAt(new(100, 150)).Should().BeNull();
    }

    [Fact]
    public void The_game_can_follow_the_pointer_the_drag_and_the_drop_target()
    {
        //Arrange
        var (table, deck, _, hand, board) = Setup();
        using var cleanup = table;
        table.PlaceCard(deck.Cards[3], board, new CardPose(new(700, 150)));
        table.CompleteAnimations();
        table.Draw(new DrawList());
        var card = deck.Cards[3];

        //Assert
        table.PointerPosition.Should().BeNull();
        table.HoveredCard.Should().BeNull();

        //Act
        table.Pointer(new(700, 150));

        //Assert
        table.HoveredCard.Should().BeSameAs(card);
        table.DraggedCard.Should().BeNull();

        //Act
        card.IsSelected = true;
        table.Pointer(new(700, 80), pressed: true);

        //Assert
        table.DraggedCard.Should().BeSameAs(card);
        table.IsDragging.Should().BeFalse();
        table.DropTarget.Should().BeNull();

        //Act
        table.Pointer(new(350, 80));

        //Assert
        table.IsDragging.Should().BeTrue();
        table.DropTarget.Should().BeSameAs(hand);
        table.HoveredCard.Should().BeSameAs(card);
        table.PointerPosition.Should().Be(new Vector2(350, 80));

        //Act
        table.Pointer(new(350, 80), released: true);
        table.PointerLeave();

        //Assert
        card.Pile.Should().BeSameAs(hand.Pile);
        table.DraggedCard.Should().BeNull();
        table.IsDragging.Should().BeFalse();
        table.DropTarget.Should().BeNull();
        table.HoveredCard.Should().BeNull();
    }

    [Fact]
    public void Gathering_or_placing_a_card_ends_the_drag_of_it()
    {
        //Arrange
        var (table, deck, _, hand, board) = Setup();
        using var cleanup = table;
        table.PlaceCard(deck.Cards[3], board, new CardPose(new(700, 150)));
        table.CompleteAnimations();
        table.Draw(new DrawList());
        table.Pointer(new(700, 150), pressed: true);

        //Act
        table.Gather(hand, [board.Pile]);

        //Assert
        table.DraggedCard.Should().BeNull();
        hand.Pile.Cards.Should().Equal(deck.Cards[3]);
    }

    [Fact]
    public void Sizes_and_places_are_checked_when_they_are_set()
    {
        //Arrange
        var (table, _, draw, _, _) = Setup();
        using var cleanup = table;
        var die = table.AddDie(new Die(), new(1000, 150));
        Action[] bad =
        [
            () => draw.Bounds = new GfxRect(10, 0, 10, 50),
            () => draw.Bounds = new GfxRect(0, 0, float.NaN, 50),
            () => draw.CardWidth = 0,
            () => draw.CardHeight = float.PositiveInfinity,
            () => draw.Layout = (CardLayout)99,
            () => die.Size = -1,
            () => die.Center = new(float.NaN, 0),
        ];

        //Act
        foreach (var action in bad) action.Should().Throw<ArgumentOutOfRangeException>();

        //Assert
        draw.Bounds.Should().Be(new GfxRect(0, 0, 200, 300));
        draw.CardWidth.Should().Be(110);
        die.Size.Should().Be(100);
        table.Update(1);
    }

    [Fact]
    public void The_style_changes_what_is_drawn_around_the_artwork()
    {
        //Arrange
        using var table = new CardsAndDiceTable();
        table.AddArea(new CardPile("empty"), new(0, 0, 200, 300));
        table.AddDie(new Die() { IsHeld = true }, new(300, 100));

        //Act
        table.Style.AreaFill = GfxColors.Red;
        table.Style.HeldLabel = "KEPT";
        var list = new DrawList();
        table.Draw(list);
        table.Style.HeldLabel = "";
        var without = new DrawList();
        table.Draw(without);

        //Assert
        list.Commands.Should().Contain(c => c.Kind == DrawCommandKind.Rectangle && c.Color == GfxColors.Red);
        list.Commands.Should().Contain(c => c.Text == "KEPT");
        without.Commands.Count.Should().Be(list.Commands.Count - 1);
    }

    [Theory]
    [InlineData(.2, false)]
    [InlineData(.5, false)]
    [InlineData(.2, true)]
    public void A_deck_reset_in_the_middle_of_a_deal_leaves_every_card_face_down(double after, bool whileShuffling)
    {
        //Arrange
        var (table, deck, _, hand, board) = Setup();
        using var cleanup = table;
        table.Deal(deck, board.Pile, 2);
        var deal = table.DealRoundRobin(deck, [hand], 3);
        table.Update(after);
        var flying = table.CardInFlight!;
        if (whileShuffling) table.Shuffle(board.Pile);

        //Act
        deck.Reset();
        table.Update(.01);

        //Assert
        flying.Pile.Should().BeSameAs(deck.DrawPile);
        deck.Cards.Any(c => c.IsFaceUp).Should().BeFalse();
        deal.IsCanceled.Should().BeTrue();
        table.IsDealing.Should().BeFalse();
        table.CardInFlight.Should().BeNull();
    }

    [Fact]
    public void Canceling_the_deals_leaves_a_card_alone_that_the_game_has_taken()
    {
        //Arrange
        var (table, deck, draw, hand, _) = Setup();
        using var cleanup = table;
        table.DealTo(deck, hand);
        table.Update(.2);
        var flying = table.CardInFlight!;

        //Act
        draw.Pile.Add(flying);
        table.CancelDeals();

        //Assert
        flying.IsFaceUp.Should().BeFalse();
        flying.Pile.Should().BeSameAs(draw.Pile);
        table.CompleteAnimations();
        table.GetCardPose(flying).Should().Be(table.GetCardTargetPose(flying));
    }

    [Fact]
    public void A_queued_deal_ends_the_drag_of_the_card_it_takes()
    {
        //Arrange
        var (table, deck, _, hand, _) = Setup();
        using var cleanup = table;
        table.Draw(new DrawList());
        var top = deck.DrawPile.Peek()!;
        table.Pointer(new(100, 150), pressed: true);
        table.Pointer(new(140, 150));

        //Act
        var deal = table.DealTo(deck, hand);
        table.Update(.1);

        //Assert
        table.CardInFlight.Should().BeSameAs(top);
        table.DraggedCard.Should().BeNull();
        table.IsDragging.Should().BeFalse();
        table.DropTarget.Should().BeNull();
        table.Update(2);
        deal.Cards.Should().Equal(top);
        deal.IsCanceled.Should().BeFalse();
        top.Pile.Should().BeSameAs(hand.Pile);
    }

    [Fact]
    public void A_queued_deal_leaves_the_drag_of_another_card_alone()
    {
        //Arrange
        var (table, deck, _, hand, board) = Setup();
        using var cleanup = table;
        table.PlaceCard(deck.Cards[3], board, new CardPose(new(700, 150)));
        table.CompleteAnimations();
        table.Draw(new DrawList());
        table.Pointer(new(700, 150), pressed: true);

        //Act
        table.DealTo(deck, hand);
        table.Update(.1);

        //Assert
        table.DraggedCard.Should().BeSameAs(deck.Cards[3]);
    }

    [Fact]
    public void Only_the_topmost_card_under_the_pointer_is_outlined()
    {
        //Arrange
        var (table, deck, _, _, board) = Setup();
        using var cleanup = table;
        table.Style.CardHighlight = GfxColors.Lime;
        table.PlaceCard(deck.Cards[3], board, new CardPose(new(700, 150)));
        table.PlaceCard(deck.Cards[4], board, new CardPose(new(720, 150)));
        table.CompleteAnimations();
        DrawCommand[] Outlines()
        {
            var list = new DrawList();
            table.Draw(list);
            return list.Commands.Where(c => c.Kind == DrawCommandKind.Rectangle && c.StrokeColor == GfxColors.Lime).ToArray();
        }

        //Act
        table.Pointer(new(710, 150));
        var overBoth = Outlines();
        deck.Cards[3].IsSelected = true;
        var withSelection = Outlines();

        //Assert
        overBoth.Should().ContainSingle();
        overBoth[0].X.Should().BeApproximately(720, .01f);
        withSelection.Length.Should().Be(2);
    }

    [Fact]
    public void Turning_the_input_off_ends_a_drag_at_once()
    {
        //Arrange
        var (table, _, _, _, _) = Setup();
        using var cleanup = table;
        table.Draw(new DrawList());
        table.Pointer(new(100, 150), pressed: true);
        table.Pointer(new(350, 150));

        //Act
        table.InputEnabled = false;

        //Assert
        table.DraggedCard.Should().BeNull();
        table.DropTarget.Should().BeNull();
        table.InputEnabled.Should().BeFalse();
        table.InputEnabled = true;
        table.Pointer(new(350, 150), released: true).Should().BeFalse();
    }
}
