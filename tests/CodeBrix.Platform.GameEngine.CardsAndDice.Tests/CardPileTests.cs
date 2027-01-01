using System;
using System.Linq;
using CodeBrix.GameEngine.CardsAndDice.Cards;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.CardsAndDice.Tests;

public class CardPileTests
{
    [Fact]
    public void Random_transfers_never_duplicate_or_lose_cards()
    {
        var deck = BuiltInDecks.PlayingCards(jokers: true);
        CardPile[] piles = [deck.DrawPile, deck.DiscardPile, new("hand"), new("table")];
        var rng = new Random(725);
        for (int i = 0; i < 3000; i++)
        {
            var card = deck.Cards[rng.Next(deck.Cards.Count)];
            piles[rng.Next(piles.Length)].Add(card, rng.Next(2) == 0);
            if (i % 17 == 0) piles[rng.Next(piles.Length)].Shuffle(rng);
            var all = piles.SelectMany(p => p.Cards).ToArray();
            all.Length.Should().Be(54);
            all.Select(c => c.Id).Distinct().Count().Should().Be(54);
            // Plain loops rather than AllSatisfy: a pile may legitimately be empty.
            foreach (var pile in piles)
                foreach (var c in pile.Cards) c.Pile.Should().BeSameAs(pile);
        }
    }

    [Fact]
    public void An_order_is_applied_only_when_it_names_every_card_once()
    {
        //Arrange
        var deck = BuiltInDecks.PlayingCards();
        var before = deck.DrawPile.Cards.ToArray();
        int[] twice = [.. Enumerable.Range(0, 51), 0];

        //Act
        Action repeated = () => deck.DrawPile.ApplyOrder(twice);
        Action tooShort = () => deck.DrawPile.ApplyOrder([0, 1]);
        Action outside = () => deck.DrawPile.ApplyOrder([.. Enumerable.Range(1, 52)]);

        //Assert
        repeated.Should().Throw<ArgumentException>();
        tooShort.Should().Throw<ArgumentException>();
        outside.Should().Throw<ArgumentException>();
        deck.DrawPile.Cards.Should().Equal(before);
        deck.DrawPile.ApplyOrder([2, 0, 1, .. Enumerable.Range(3, 49)]);
        deck.DrawPile.Cards.Take(4).Should().Equal(before[2], before[0], before[1], before[3]);
    }

    [Fact]
    public void Cards_can_be_inserted_removed_sorted_and_reversed()
    {
        //Arrange
        var deck = BuiltInDecks.PlayingCards();
        var hand = new CardPile("hand");
        var cards = deck.Cards.Take(4).ToArray();

        //Act
        hand.Insert(cards[0], 0);
        hand.Insert(cards[1], 1);
        hand.Insert(cards[2], 1);
        hand.Insert(cards[0], 2); //Within the pile.
        Action outside = () => hand.Insert(cards[3], 4);

        //Assert
        hand.Cards.Should().Equal(cards[2], cards[1], cards[0]);
        outside.Should().Throw<ArgumentOutOfRangeException>();
        cards[3].Pile.Should().BeSameAs(deck.DrawPile);
        hand.SortBy(c => c.Definition.Value);
        hand.Cards.Should().Equal(cards[0], cards[1], cards[2]);
        hand.Reverse();
        hand.Cards.Should().Equal(cards[2], cards[1], cards[0]);
        hand.Remove(cards[1]).Should().BeTrue();
        hand.Remove(cards[1]).Should().BeFalse();
        cards[1].Pile.Should().BeNull();
        hand.Cards.Should().Equal(cards[2], cards[0]);
        deck.DrawPile.Count.Should().Be(49);
    }
}
