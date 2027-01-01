using System;
using System.Collections.Generic;
using System.Linq;
using CodeBrix.GameEngine.CardsAndDice.Cards;
using CodeBrix.GameEngine.CardsAndDice.Layout;

namespace CodeBrix.GameEngine.CardsAndDice.Table;

public sealed partial class CardsAndDiceTable
{
    /// <summary>
    /// Moves every card of some piles to the bottom of the pile of an area, in their order. The cards glide there,
    /// and turn to one side when <paramref name="faceUp"/> is given. Drop rules are not asked. Moving the card of a
    /// queued deal that is on its way cancels the queued deals.
    /// </summary>
    /// <param name="target">The area that receives the cards.</param>
    /// <param name="sources">The piles to empty. The pile of the area itself is left as it is.</param>
    /// <param name="faceUp">The side to show, or <see langword="null"/> to leave every card as it is.</param>
    /// <returns>The cards that were moved.</returns>
    public IReadOnlyList<Card> Gather(TableArea target, IEnumerable<CardPile> sources, bool? faceUp = null)
    {
        Check(); ArgumentNullException.ThrowIfNull(target); ArgumentNullException.ThrowIfNull(sources);
        var piles = sources.ToArray();
        if (FindGatherProblem(target, piles) is { } problem) throw new ArgumentException(problem, nameof(target));
        var moved = piles.Where(p => !ReferenceEquals(p, target.Pile)).Distinct().SelectMany(p => p.Cards).ToArray();
        if (faceUp != null) PrepareCards(moved);
        Synchronize(false); LetGoOf(moved);
        foreach (var card in moved) target.Pile.Add(card);
        Synchronize(false);
        if (faceUp != null) foreach (var card in moved) Flip(card, faceUp);
        if (moved.Length > 0) Play("card-slide-1.ogg");
        _wasBusy |= IsAnimating; return Array.AsReadOnly(moved);
    }
    /// <summary>
    /// Brings all cards of a deck back to its draw pile, wherever they are: face down, not selected and not rotated,
    /// as <see cref="Deck.Reset"/> without the shuffle does. The cards glide home, and face-up cards flip over. Cards
    /// of other decks stay where they are. Queued deals are canceled when a card of this deck is on its way.
    /// </summary>
    /// <param name="deck">The deck. Cards are seen gliding home when its draw pile has an area.</param>
    public void GatherDeck(Deck deck)
    {
        Check(); ArgumentNullException.ThrowIfNull(deck);
        PrepareBacks(deck); Synchronize(false); LetGoOf(deck.Cards);
        var faceUp = deck.Cards.Where(c => c.IsFaceUp).ToArray();
        deck.Reset(shuffle: false); Synchronize(false);
        foreach (var card in faceUp)
            if (_visuals.TryGetValue(card.Id, out var v) && v.Face)
            {
                v.FlipLeft = ReducedMotion ? 0 : FlipSeconds;
                if (ReducedMotion) v.Face = false;
            }
        Play("card-slide-1.ogg"); _wasBusy |= IsAnimating;
    }
    /// <summary>
    /// Puts a card into the pile of an area, from wherever it is, and in a Manual area at a pose. The card glides
    /// there. Drop rules are not asked and no event is raised. A Stack takes the card on top, other layouts at the
    /// end; a card that lies in that pile already keeps its place in it.
    /// </summary>
    /// <param name="card">The card. It may lie in no pile.</param>
    /// <param name="area">The area that receives it.</param>
    /// <param name="pose">The center and angle in a Manual area, or <see langword="null"/>.</param>
    public void PlaceCard(Card card, TableArea area, CardPose? pose = null)
    {
        Check(); ArgumentNullException.ThrowIfNull(card); ArgumentNullException.ThrowIfNull(area);
        if (!_areas.Contains(area)) throw new ArgumentException("The area is not on this table.", nameof(area));
        ValidatePose(area, pose); PrepareCards([card]); Synchronize(false);
        if (ReferenceEquals(_drag?.Card, card)) CancelDrag();
        if (!ReferenceEquals(card.Pile, area.Pile))
        {
            LetGoOf([card]); area.Pile.Add(card, onTop: area.Layout == CardLayout.Stack);
        }
        if (pose is { } p) area.ManualPoses[card.Id] = p;
        Synchronize(false); _wasBusy |= IsAnimating;
    }
    /// <summary>The center and angle a card is drawn at now, or <see langword="null"/> for a card in no area.</summary>
    public CardPose? GetCardPose(Card card)
    {
        ArgumentNullException.ThrowIfNull(card);
        return _visuals.TryGetValue(card.Id, out var v) ? new(v.Position, v.Angle) : null;
    }
    /// <summary>The center and angle a card moves to or rests at, or <see langword="null"/> for a card in no area.</summary>
    public CardPose? GetCardTargetPose(Card card)
    {
        ArgumentNullException.ThrowIfNull(card);
        return _visuals.TryGetValue(card.Id, out var v) ? new(v.Target, v.TargetAngle) : null;
    }

    private string? FindGatherProblem(TableArea? target, IReadOnlyList<CardPile>? sources) =>
        target is null || !_areas.Contains(target) ? "The area is not on this table."
        : sources is null || sources.Any(s => s is null) ? "The piles cannot contain null." : null;
    // The game takes these cards away: the player lets go of them, and a flight ends where it is, leaving the
    // card's position and facing to the move that follows.
    private void LetGoOf(IReadOnlyList<Card> cards)
    {
        if (_drag != null && cards.Contains(_drag.Card)) CancelDrag();
        if (_flight is not { } flight || !cards.Contains(flight.Visual.Card)) return;
        flight.Request.Sequence.IsCanceled = true; flight.Request.Sequence.Remaining = 0;
        _flight = null; CancelDeals();
    }
    private void PrepareBacks(Deck deck)
    {
        foreach (var card in deck.Cards) Image(card.Definition.Back);
    }
}
