using System;
using System.Collections.Generic;
using System.Linq;
using CodeBrix.GameEngine.CardsAndDice.Assets;

namespace CodeBrix.GameEngine.CardsAndDice.Cards;

/// <summary>Bundled deck definitions; each call to a deck factory creates independent physical cards.</summary>
public static class BuiltInDecks
{
    /// <summary>Creates a standard deck, with optional jokers and repeated packs.</summary>
    public static Deck PlayingCards(bool jokers = false, int copies = 1, int? seed = null, string theme = "traditional", string back = "backs/royal.svg") =>
        new(PlayingCardDefinitions(jokers, theme, back), "Playing cards", copies, seed);
    /// <summary>
    /// The definitions of a standard deck, for a deck of your own with fewer or other cards: spades, hearts,
    /// diamonds, clubs, each from ace to king, then the jokers. Each has <see cref="PlayingCardData"/> as its Data.
    /// </summary>
    public static IReadOnlyList<CardDefinition> PlayingCardDefinitions(bool jokers = false, string theme = "traditional", string back = "backs/royal.svg")
    {
        if (theme is not ("traditional" or "simple")) throw new ArgumentException("Theme must be traditional or simple.", nameof(theme));
        var cards = new List<CardDefinition>();
        foreach (var suit in Enum.GetValues<PlayingCardSuit>())
            for (int value = 1; value <= 13; value++)
            {
                string rank = value switch { 1 => "A", 11 => "J", 12 => "Q", 13 => "K", _ => value.ToString() };
                string name = suit.ToString();
                cards.Add(new(rank + name[0], rank + " of " + name, $"playing/{theme}/{rank}{name[0]}.svg", back: back, value: value) { Data = new PlayingCardData(suit, value) });
            }
        if (jokers) for (int i = 1; i <= 2; i++) cards.Add(new("joker" + i, "Joker", $"playing/simple/joker{i}.svg", back: back, value: 0) { Data = new PlayingCardData(null, 0) });
        return cards.AsReadOnly();
    }
    /// <summary>Creates the 78-card historical tarot deck. Values are illustrative game values, not divinatory meanings.</summary>
    public static Deck Tarot(int? seed = null, string back = "backs/celestial.svg") => new(TarotDefinitions(back), "Tarot", seed: seed);
    /// <summary>The definitions of the tarot deck, in catalog order, for a deck of your own.</summary>
    public static IReadOnlyList<CardDefinition> TarotDefinitions(string back = "backs/celestial.svg")
    {
        var assets = AssetCatalog.All.Where(a => a.Category == "tarot").ToArray();
        if (assets.Length != 78) throw new InvalidOperationException("The embedded tarot catalog must contain 78 cards.");
        return Array.AsReadOnly(assets.Select((a, i) => new CardDefinition(a.Key, a.Name, a.Key, back, i % 13 + 1)).ToArray());
    }
}
