using System;
using System.Collections.Generic;
using System.Linq;
using CodeBrix.GameEngine.CardsAndDice.Cards;

namespace CodeBrix.GameEngine.CardsAndDice.Table;

public sealed partial class CardsAndDiceTable
{
    private readonly Queue<QueuedStep> _steps = new();
    // What the running step waits for before the next one starts: a time, a condition, or nothing.
    private double _waitSeconds;
    private Func<bool>? _waitFor;
    // Counts the steps other than deals ever queued, so that the queue sees when an event handler added one.
    private int _stepsAdded;
    private bool IsStepWaiting => _waitSeconds > 0 || _waitFor != null;
    private bool IsRiffling => !ReducedMotion && _areas.Any(a => a.IsShuffling);

    /// <summary>
    /// Raised when the queue reaches a marker, with the number of the marker. Steps the handler queues start with
    /// the next Update, so a handler can queue a round again and again, also under ReducedMotion.
    /// </summary>
    public event Action<int>? StepReached;
    /// <summary>The steps that have not started yet, queued deals included, in order.</summary>
    public IReadOnlyList<QueuedStep> QueuedSteps => Array.AsReadOnly(_steps.ToArray());
    /// <summary>The card of a queued deal that is on its way, or <see langword="null"/>.</summary>
    public Card? CardInFlight => _flight?.Visual.Card;

    /// <summary>
    /// Queues a step behind the deals and steps queued before it. Deals are queued with <see cref="DealTo"/>,
    /// <see cref="DealRoundRobin"/> and <see cref="DealCard"/>. Every step waits for a running shuffle and holds the
    /// queue until it has finished; ReducedMotion runs the whole queue at once. A step that has become impossible
    /// when its turn comes, for example because its area was removed, is skipped.
    /// </summary>
    /// <param name="step">The step.</param>
    /// <exception cref="ArgumentException">The step is a deal, or names something that is not on this table or not valid.</exception>
    public void QueueStep(QueuedStep step)
    {
        Check(); ArgumentNullException.ThrowIfNull(step);
        if (FindProblem(step) is { } problem) throw new ArgumentException(problem, nameof(step));
        // Lists are copied: a change after this call must not reach the queue. Artwork is prepared now, so that
        // drawing it does not delay an animation.
        switch (step)
        {
            case QueuedStep.Shuffle s: PrepareCards(s.Pile.Cards); break;
            case QueuedStep.ShuffleToOrder s: PrepareCards(s.Pile.Cards); step = s with { Order = [.. s.Order] }; break;
            case QueuedStep.Flip s: PrepareCards([s.Card]); break;
            case QueuedStep.RollTo s: step = s with { Results = [.. s.Results] }; break;
            case QueuedStep.Gather s: step = s with { Sources = [.. s.Sources] }; break;
            case QueuedStep.GatherDeck s: PrepareBacks(s.Deck); break;
        }
        _steps.Enqueue(step); _stepsAdded++; _wasBusy = true;
    }
    /// <summary>Queues a wait, in seconds before applying AnimationSpeed.</summary>
    public void QueueWait(double seconds) => QueueStep(new QueuedStep.Wait(seconds));
    /// <summary>Queues a shuffle of a pile, with the random source of the table or another one.</summary>
    public void QueueShuffle(CardPile pile, Random? random = null) => QueueStep(new QueuedStep.Shuffle(pile, random));
    /// <summary>Queues a flip of a card, to one side or over.</summary>
    public void QueueFlip(Card card, bool? faceUp = null) => QueueStep(new QueuedStep.Flip(card, faceUp));
    /// <summary>Queues a roll of all dice that are not held.</summary>
    public void QueueRoll() => QueueStep(new QueuedStep.Roll());
    /// <summary>Queues a marker: <see cref="StepReached"/> is raised with this number when the queue gets there.</summary>
    public void QueueMarker(int id) => QueueStep(new QueuedStep.Marker(id));
    /// <summary>
    /// Cancels every queued step, deals included (see <see cref="CancelDeals()"/>). A shuffle, flip, roll or
    /// gathering that has started finishes on its own.
    /// </summary>
    public void CancelSteps()
    {
        CancelDeals(); _steps.Clear(); _waitSeconds = 0; _waitFor = null;
    }

    private string? FindProblem(QueuedStep step) => step switch
    {
        QueuedStep.Deal => "Queue deals with DealTo, DealRoundRobin or DealCard.",
        QueuedStep.Wait s => double.IsFinite(s.Seconds) && s.Seconds >= 0 ? null : "A wait must be finite and not negative.",
        QueuedStep.Shuffle s => s.Pile is null ? "The step needs a pile." : null,
        QueuedStep.ShuffleToOrder s => s.Pile is null || s.Order is null ? "The step needs a pile and an order."
            : CardPile.IsPermutation(s.Order, s.Pile.Count) ? null : "The order must name every card of the pile exactly once.",
        QueuedStep.Flip s => s.Card is null ? "The step needs a card." : null,
        QueuedStep.Rotate s => s.Card is null ? "The step needs a card." : float.IsFinite(s.Degrees) ? null : "Degrees must be finite.",
        QueuedStep.RollTo s => FindRollProblem(s.Results),
        QueuedStep.Gather s => FindGatherProblem(s.Target, s.Sources),
        QueuedStep.GatherDeck s => s.Deck is null ? "The step needs a deck." : null,
        QueuedStep.Roll or QueuedStep.Marker => null,
        _ => "Unknown kind of step."
    };
    private void StartStep(QueuedStep step)
    {
        // The table may have changed since the step was queued: what is no longer possible is skipped.
        if (FindProblem(step) != null) return;
        switch (step)
        {
            case QueuedStep.Wait s: _waitSeconds = s.Seconds; break;
            case QueuedStep.Shuffle s: Shuffle(s.Pile, s.Random); break;
            case QueuedStep.ShuffleToOrder s: ShuffleToOrder(s.Pile, s.Order); break;
            case QueuedStep.Flip s:
                Flip(s.Card, s.FaceUp);
                _waitFor = () => _visuals.TryGetValue(s.Card.Id, out var v) && v.FlipLeft > 0;
                break;
            case QueuedStep.Rotate s: Rotate(s.Card, s.Degrees); Synchronize(false); WaitUntilSettled([s.Card]); break;
            // Rolling raises events, and a handler may cancel the steps: set the wait first.
            case QueuedStep.Roll: _waitFor = AnyDieRolling; Roll(); break;
            case QueuedStep.RollTo s: _waitFor = AnyDieRolling; RollTo(s.Results); break;
            case QueuedStep.Gather s: WaitUntilSettled(Gather(s.Target, s.Sources, s.FaceUp)); break;
            case QueuedStep.GatherDeck s: GatherDeck(s.Deck); WaitUntilSettled(s.Deck.Cards); break;
            case QueuedStep.Marker s: StepReached?.Invoke(s.Id); break;
        }
    }
    private bool AnyDieRolling() => _dice.Any(d => d.IsRolling);
    private void WaitUntilSettled(IReadOnlyList<Card> cards) =>
        _waitFor = () => cards.Any(c => _visuals.TryGetValue(c.Id, out var v) && !v.IsSettled);
}
