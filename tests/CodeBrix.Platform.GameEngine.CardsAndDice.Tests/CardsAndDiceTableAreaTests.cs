using System;
using System.Linq;
using System.Numerics;
using CodeBrix.Platform.GameEngine.CardsAndDice.Assets;
using CodeBrix.Platform.GameEngine.CardsAndDice.Cards;
using CodeBrix.Platform.GameEngine.CardsAndDice.Layout;
using CodeBrix.Platform.GameEngine.CardsAndDice.Table;
using CodeBrix.Platform.GameEngine.Drawing.Direct.DrawLists;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Platform.GameEngine.CardsAndDice.Tests;

public class CardsAndDiceTableAreaTests
{
    private static readonly Vector2 HandCenter = new(350, 150);

    private static (CardsAndDiceTable Table, Deck Deck, TableArea Draw, TableArea Hand, TableArea Other) Setup()
    {
        var table = new CardsAndDiceTable();
        var deck = BuiltInDecks.PlayingCards();
        var draw = table.AddArea(deck.DrawPile, new(0, 0, 200, 300), CardLayout.Stack);
        var hand = table.AddArea(new CardPile("Hand"), new(250, 0, 450, 300), CardLayout.Row);
        var other = table.AddArea(new CardPile("Other"), new(500, 0, 700, 300), CardLayout.Row);
        return (table, deck, draw, hand, other);
    }

    private static DrawList DrawTable(CardsAndDiceTable table)
    {
        var list = new DrawList();
        table.Draw(list);
        return list;
    }

    private static int CountImages(DrawList list) => list.Commands.Count(c => c.Kind == DrawCommandKind.Image);

    private static void Click(CardsAndDiceTable table, Vector2 point)
    {
        table.Pointer(point, pressed: true);
        table.Pointer(point, released: true);
    }

    [Fact]
    public void An_area_without_a_frame_draws_its_cards_only()
    {
        //Arrange
        var (table, deck, _, hand, _) = Setup();
        using var cleanup = table;
        table.Deal(deck, hand.Pile);
        table.CompleteAnimations();
        var before = DrawTable(table);

        //Act
        hand.ShowFrame = false;
        var after = DrawTable(table);

        //Assert
        after.Commands.Count.Should().Be(before.Commands.Count - 1);
        CountImages(after).Should().Be(CountImages(before));
    }

    [Fact]
    public void An_area_without_a_frame_is_still_highlighted_for_a_drop()
    {
        //Arrange
        var (table, deck, _, hand, other) = Setup();
        using var cleanup = table;
        table.Deal(deck, hand.Pile);
        table.CompleteAnimations();
        other.ShowFrame = false;
        DrawTable(table);
        table.Pointer(HandCenter, pressed: true);
        table.Pointer(HandCenter + new Vector2(50, 0));
        int whileOverItsOwnArea = DrawTable(table).Commands.Count;

        //Act
        table.Pointer(new(600, 150));
        int whileOverTheOther = DrawTable(table).Commands.Count;

        //Assert
        whileOverTheOther.Should().Be(whileOverItsOwnArea + 1);
    }

    [Fact]
    public void A_hidden_area_is_not_drawn_and_takes_no_clicks_and_no_drops()
    {
        //Arrange
        var (table, deck, _, hand, other) = Setup();
        using var cleanup = table;
        table.Deal(deck, hand.Pile);
        table.CompleteAnimations();
        int clicks = 0;
        table.CardClicked += _ => clicks++;
        int imagesBefore = CountImages(DrawTable(table));

        //Act
        hand.Visible = false;
        Click(table, HandCenter); //No frame is drawn between the change and the click.
        var list = DrawTable(table);
        Click(table, HandCenter);

        //Assert
        clicks.Should().Be(0);
        CountImages(list).Should().Be(imagesBefore - 1);

        //Act
        hand.Visible = true;
        other.Visible = false;
        DrawTable(table);
        table.Pointer(HandCenter, pressed: true);
        table.Pointer(new(600, 150));
        table.Pointer(new(600, 150), released: true);

        //Assert
        hand.Pile.Count.Should().Be(1);
        other.Pile.Count.Should().Be(0);
    }

    [Fact]
    public void Hiding_an_area_ends_a_drag_from_it()
    {
        //Arrange
        var (table, deck, _, hand, other) = Setup();
        using var cleanup = table;
        table.Deal(deck, hand.Pile);
        table.CompleteAnimations();
        DrawTable(table);
        table.Pointer(HandCenter, pressed: true);
        table.Pointer(HandCenter + new Vector2(50, 0));

        //Act
        hand.Visible = false;
        var list = DrawTable(table);
        table.Pointer(new(600, 150), released: true);

        //Assert
        other.Pile.Count.Should().Be(0);
        CountImages(list).Should().Be(4); //The top of the draw pile.
    }

    [Fact]
    public void Cards_can_be_dealt_from_and_to_hidden_areas()
    {
        //Arrange
        var (table, deck, draw, hand, _) = Setup();
        using var cleanup = table;
        draw.Visible = false;
        hand.Visible = false;

        //Act
        var sequence = table.DealTo(deck, hand);
        table.CompleteAnimations();

        //Assert
        sequence.IsComplete.Should().BeTrue();
        hand.Pile.Cards.Should().Equal(sequence.Cards);
        CountImages(DrawTable(table)).Should().Be(0);
    }

    [Fact]
    public void A_removed_area_keeps_its_cards_and_can_be_added_again()
    {
        //Arrange
        var (table, deck, _, hand, _) = Setup();
        using var cleanup = table;
        table.Deal(deck, hand.Pile, 2);
        table.CompleteAnimations();
        int clicks = 0;
        table.CardClicked += _ => clicks++;
        DrawTable(table);

        //Act
        bool removed = table.RemoveArea(hand);
        Click(table, HandCenter); //No frame is drawn between the removal and the click.

        //Assert
        removed.Should().BeTrue();
        clicks.Should().Be(0);
        table.Areas.Should().NotContain(hand);
        table.RemoveArea(hand).Should().BeFalse();
        hand.Pile.Count.Should().Be(2);
        CountImages(DrawTable(table)).Should().Be(4);

        //Act
        table.AddArea(hand.Pile, hand.Bounds, CardLayout.Row);

        //Assert
        CountImages(DrawTable(table)).Should().Be(6);
    }

    [Fact]
    public void Removing_an_area_ends_a_drag_from_it()
    {
        //Arrange
        var (table, deck, _, hand, other) = Setup();
        using var cleanup = table;
        table.Deal(deck, hand.Pile);
        table.CompleteAnimations();
        DrawTable(table);
        table.Pointer(HandCenter, pressed: true);
        table.Pointer(new(600, 150));

        //Act
        table.RemoveArea(hand);
        table.Pointer(new(600, 150), released: true);

        //Assert
        hand.Pile.Count.Should().Be(1);
        other.Pile.Count.Should().Be(0);
    }

    [Fact]
    public void Removing_an_area_cancels_only_the_deals_that_need_it()
    {
        //Arrange
        var (table, deck, _, hand, other) = Setup();
        using var cleanup = table;
        var toHand = table.DealTo(deck, hand);
        var toOther = table.DealTo(deck, other);
        var toBoth = table.DealRoundRobin(deck, new[] { hand, other }, 1);
        table.Update(.1);

        //Act
        table.RemoveArea(hand);
        table.CompleteAnimations();

        //Assert
        toHand.IsCanceled.Should().BeTrue();
        toHand.Cards.Should().ContainSingle(); //It was in the air already, so it stays in the hand.
        hand.Pile.Cards.Should().Equal(toHand.Cards);
        hand.Pile.Cards[0].IsFaceUp.Should().BeTrue();
        toBoth.IsCanceled.Should().BeTrue();
        toBoth.Cards.Should().BeEmpty();
        toOther.IsCanceled.Should().BeFalse();
        toOther.IsComplete.Should().BeTrue();
        other.Pile.Cards.Should().Equal(toOther.Cards);
        table.IsDealing.Should().BeFalse();
    }

    [Fact]
    public void A_card_in_the_air_lands_when_the_area_it_left_is_removed()
    {
        //Arrange
        var (table, deck, draw, hand, other) = Setup();
        using var cleanup = table;
        var launched = table.DealTo(deck, hand);
        var waiting = table.DealTo(deck, other);
        table.Update(.1);

        //Act
        table.RemoveArea(draw);
        table.CompleteAnimations();

        //Assert
        launched.IsCanceled.Should().BeFalse();
        launched.IsComplete.Should().BeTrue();
        hand.Pile.Count.Should().Be(1);
        waiting.IsCanceled.Should().BeTrue();
        deck.DrawPile.Count.Should().Be(51);
    }

    [Fact]
    public void DealCard_deals_the_given_card_from_the_middle_of_the_pile()
    {
        //Arrange
        var (table, deck, _, hand, _) = Setup();
        using var cleanup = table;
        var wanted = deck.DrawPile.Cards[30];
        var top = deck.DrawPile.Cards[0];
        var dealt = 0;
        table.CardDealt += (card, area) => { if (card == wanted && area == hand) dealt++; };

        //Act
        var sequence = table.DealCard(wanted, hand);
        table.Update(.1);
        bool faceUpInTheAir = wanted.IsFaceUp;
        table.CompleteAnimations();

        //Assert
        faceUpInTheAir.Should().BeFalse();
        sequence.Cards.Should().Equal(wanted);
        sequence.IsComplete.Should().BeTrue();
        dealt.Should().Be(1);
        hand.Pile.Cards.Should().Equal(wanted);
        wanted.IsFaceUp.Should().BeTrue();
        deck.DrawPile.Peek().Should().BeSameAs(top);
        deck.DrawPile.Count.Should().Be(51);
    }

    [Fact]
    public void DealCard_moves_a_card_between_two_hands()
    {
        //Arrange
        var (table, deck, _, hand, other) = Setup();
        using var cleanup = table;
        table.Deal(deck, hand.Pile, 3);
        table.CompleteAnimations();
        var wanted = hand.Pile.Cards[1];

        //Act
        table.DealCard(wanted, other, faceUp: false);
        table.CompleteAnimations();

        //Assert
        other.Pile.Cards.Should().Equal(wanted);
        wanted.IsFaceUp.Should().BeFalse();
        hand.Pile.Count.Should().Be(2);
    }

    [Fact]
    public void DealCard_leaves_a_card_alone_that_an_earlier_deal_took()
    {
        //Arrange
        var (table, deck, _, hand, other) = Setup();
        using var cleanup = table;
        var top = deck.DrawPile.Cards[0];

        //Act
        table.DealTo(deck, hand);
        var late = table.DealCard(top, other);
        var next = table.DealTo(deck, other);
        table.CompleteAnimations();

        //Assert
        hand.Pile.Cards.Should().Equal(top);
        late.IsComplete.Should().BeTrue();
        late.IsCanceled.Should().BeFalse();
        late.Cards.Should().BeEmpty();
        other.Pile.Cards.Should().Equal(next.Cards);
        next.Cards.Should().ContainSingle();
    }

    [Fact]
    public void DealCard_refuses_a_card_or_an_area_that_is_not_on_the_table()
    {
        //Arrange
        var (table, deck, draw, hand, _) = Setup();
        using var cleanup = table;
        var card = deck.DrawPile.Cards[5];
        var foreign = BuiltInDecks.PlayingCards().DrawPile.Cards[0];
        var loose = deck.DrawPile.Draw();

        //Act
        Action sameArea = () => table.DealCard(card, draw);
        Action foreignCard = () => table.DealCard(foreign, hand);
        Action looseCard = () => table.DealCard(loose!, hand);
        table.RemoveArea(hand);
        Action removedArea = () => table.DealCard(card, hand);

        //Assert
        sameArea.Should().Throw<ArgumentException>();
        foreignCard.Should().Throw<ArgumentException>();
        looseCard.Should().Throw<ArgumentException>();
        removedArea.Should().Throw<ArgumentException>();
        table.IsDealing.Should().BeFalse();
    }

    [Fact]
    public void PlaySound_knows_every_bundled_sound_and_refuses_everything_else()
    {
        //Arrange
        using var table = new CardsAndDiceTable(); //Sound is off, so nothing is heard.
        var sounds = AssetCatalog.All.Where(a => a.Category == "sounds").ToArray();

        //Act
        Action all = () => { foreach (var sound in sounds) table.PlaySound(sound.Key); };
        Action unknown = () => table.PlaySound("sounds/no-such-sound.ogg");
        Action picture = () => table.PlaySound(AssetCatalog.All.First(a => a.Category == "dice").Key);
        Action tooLoud = () => table.PlaySound(sounds[0].Key, 1.5f);

        //Assert
        sounds.Should().NotBeEmpty();
        all.Should().NotThrow();
        unknown.Should().Throw<ArgumentException>();
        picture.Should().Throw<ArgumentException>();
        tooLoud.Should().Throw<ArgumentOutOfRangeException>();
    }
}
