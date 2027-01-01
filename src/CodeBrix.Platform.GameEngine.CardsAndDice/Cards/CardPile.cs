using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace CodeBrix.GameEngine.CardsAndDice.Cards;

/// <summary>An ordered hand, stack, discard pile, or table area. Index zero is the top.</summary>
public sealed class CardPile
{
    private readonly List<Card> _cards = [];
    private readonly ReadOnlyCollection<Card> _view;
    /// <summary>Creates an empty named pile.</summary>
    public CardPile(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name); Name = name; _view = _cards.AsReadOnly();
    }
    /// <summary>Pile name.</summary>
    public string Name { get; }
    /// <summary>Cards in top-first order. Mutation goes through pile operations.</summary>
    public IReadOnlyList<Card> Cards => _view;
    /// <summary>Number of cards.</summary>
    public int Count => _cards.Count;
    /// <summary>Moves a card here atomically, removing it from its previous pile.</summary>
    public void Add(Card card, bool onTop = false)
    {
        ArgumentNullException.ThrowIfNull(card);
        card.Pile?._cards.Remove(card);
        if (onTop) _cards.Insert(0, card); else _cards.Add(card);
        card.Pile = this;
    }
    /// <summary>
    /// Moves a card here to a position, removing it from its previous pile. Index zero is the top; the index counts
    /// without the card itself when it lies in this pile already.
    /// </summary>
    public void Insert(Card card, int index)
    {
        ArgumentNullException.ThrowIfNull(card);
        int count = ReferenceEquals(card.Pile, this) ? Count - 1 : Count;
        if (index < 0 || index > count) throw new ArgumentOutOfRangeException(nameof(index));
        card.Pile?._cards.Remove(card);
        _cards.Insert(index, card);
        card.Pile = this;
    }
    /// <summary>Takes one card out of this pile, wherever it lies. It is then in no pile.</summary>
    /// <returns><see langword="true"/> if the card was in this pile; otherwise, <see langword="false"/>.</returns>
    public bool Remove(Card card)
    {
        ArgumentNullException.ThrowIfNull(card);
        if (!ReferenceEquals(card.Pile, this)) return false;
        _cards.Remove(card); card.Pile = null; return true;
    }
    /// <summary>Looks at the top card, returning null when empty.</summary>
    public Card? Peek() => _cards.Count == 0 ? null : _cards[0];
    /// <summary>Removes and returns the top card, or null when empty.</summary>
    public Card? Draw()
    {
        var card = Peek(); if (card is null) return null;
        _cards.RemoveAt(0); card.Pile = null; return card;
    }
    /// <summary>Shuffles this pile with Fisher–Yates and the supplied random source.</summary>
    public void Shuffle(Random random)
    {
        ArgumentNullException.ThrowIfNull(random);
        for (int i = Count - 1; i > 0; i--) { int j = random.Next(i + 1); (_cards[i], _cards[j]) = (_cards[j], _cards[i]); }
    }
    /// <summary>
    /// Puts the cards in an order decided elsewhere. Nothing changes if the order is not valid.
    /// </summary>
    /// <param name="order">Entry k is the index, in the present order, of the card that goes to position k.</param>
    /// <exception cref="ArgumentException">The order does not name every card exactly once.</exception>
    public void ApplyOrder(IReadOnlyList<int> order)
    {
        ArgumentNullException.ThrowIfNull(order);
        if (!IsPermutation(order, Count)) throw new ArgumentException("The order must name every card of the pile exactly once.", nameof(order));
        Replace(order.Select(i => _cards[i]).ToArray());
    }
    internal static bool IsPermutation(IReadOnlyList<int> order, int count)
    {
        if (order.Count != count) return false;
        var seen = new bool[count];
        foreach (int i in order) { if (i < 0 || i >= count || seen[i]) return false; seen[i] = true; }
        return true;
    }
    /// <summary>Sorts the cards by a key, smallest on top. Cards with equal keys keep their order.</summary>
    public void SortBy<TKey>(Func<Card, TKey> key)
    {
        ArgumentNullException.ThrowIfNull(key); Replace(_cards.OrderBy(key).ToArray());
    }
    /// <summary>Reverses the order: the bottom card becomes the top. The cards keep their facing.</summary>
    public void Reverse() => _cards.Reverse();
    private void Replace(Card[] cards) { _cards.Clear(); _cards.AddRange(cards); }
    /// <summary>Moves the first count cards under the rest, preserving both groups' order.</summary>
    public void Cut(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        if (count > Count) throw new ArgumentOutOfRangeException(nameof(count));
        var first = _cards.GetRange(0, count); _cards.RemoveRange(0, count); _cards.AddRange(first);
    }
    /// <summary>Moves every card here from another pile, preserving order.</summary>
    public void Collect(CardPile source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (ReferenceEquals(source, this)) return;
        foreach (var card in source.Cards.ToArray()) Add(card);
    }
}
