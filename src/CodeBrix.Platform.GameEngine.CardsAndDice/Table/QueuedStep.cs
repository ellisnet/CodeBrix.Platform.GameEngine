using System;
using System.Collections.Generic;
using CodeBrix.GameEngine.CardsAndDice.Cards;
using CodeBrix.GameEngine.CardsAndDice.Layout;

namespace CodeBrix.GameEngine.CardsAndDice.Table;

/// <summary>
/// One step in the queue of a table. Steps run in order, each after the one before it has finished. Queue them
/// with <see cref="CardsAndDiceTable.QueueStep"/>; read what is waiting in <see cref="CardsAndDiceTable.QueuedSteps"/>.
/// </summary>
public abstract record QueuedStep
{
    private protected QueuedStep() { }

    /// <summary>
    /// One card of a queued deal. Only the table makes these, in <see cref="CardsAndDiceTable.DealTo"/>,
    /// <see cref="CardsAndDiceTable.DealRoundRobin"/> and <see cref="CardsAndDiceTable.DealCard"/>.
    /// </summary>
    public sealed record Deal : QueuedStep
    {
        internal Deal(TableArea destination, CardPose? pose, bool faceUp, DealAnimation animation,
            DealSequence sequence, CardPile source, Card? card = null)
        {
            Destination = destination; Pose = pose; FaceUp = faceUp; Animation = animation;
            Sequence = sequence; Source = source; Card = card;
        }
        /// <summary>The area that receives the card.</summary>
        public TableArea Destination { get; }
        /// <summary>The center and angle to land on in a Manual area, if one was given.</summary>
        public CardPose? Pose { get; }
        /// <summary>Whether the card is turned face up after it has landed.</summary>
        public bool FaceUp { get; }
        /// <summary>The timing and the way of travel.</summary>
        public DealAnimation Animation { get; }
        /// <summary>The deal this card belongs to.</summary>
        public DealSequence Sequence { get; }
        /// <summary>The pile the card is taken from.</summary>
        public CardPile Source { get; }
        /// <summary>The particular card to deal, or <see langword="null"/> for the top card at the moment of departure.</summary>
        public Card? Card { get; }
        internal bool Uses(TableArea area) => ReferenceEquals(Destination, area) || ReferenceEquals(Source, area.Pile);
    }
    /// <summary>Holds the queue for some time.</summary>
    /// <param name="Seconds">Seconds before applying AnimationSpeed; zero or more.</param>
    public sealed record Wait(double Seconds) : QueuedStep;
    /// <summary>Shuffles a pile and holds the queue until the riffle ends.</summary>
    /// <param name="Pile">The pile.</param>
    /// <param name="Random">The random source, or <see langword="null"/> for the one of the table.</param>
    public sealed record Shuffle(CardPile Pile, Random? Random = null) : QueuedStep;
    /// <summary>
    /// Shows a shuffle the game decided, as <see cref="CardsAndDiceTable.ShuffleToOrder"/> does, and holds the queue
    /// until the riffle ends. If the pile has another number of cards when its turn comes, the step is skipped.
    /// </summary>
    /// <param name="Pile">The pile.</param>
    /// <param name="Order">Entry k is the index of the card that goes to position k.</param>
    public sealed record ShuffleToOrder(CardPile Pile, IReadOnlyList<int> Order) : QueuedStep;
    /// <summary>Flips a card and holds the queue until the flip ends.</summary>
    /// <param name="Card">The card.</param>
    /// <param name="FaceUp">The side to show, or <see langword="null"/> to turn the card over.</param>
    public sealed record Flip(Card Card, bool? FaceUp = null) : QueuedStep;
    /// <summary>Rotates a card and holds the queue until it has turned.</summary>
    /// <param name="Card">The card.</param>
    /// <param name="Degrees">Degrees, clockwise.</param>
    public sealed record Rotate(Card Card, float Degrees = 180) : QueuedStep;
    /// <summary>Rolls all dice that are not held, and holds the queue until they have settled.</summary>
    public sealed record Roll : QueuedStep;
    /// <summary>
    /// Shows a roll the game decided, as <see cref="CardsAndDiceTable.RollTo"/> does, and holds the queue until the
    /// dice have settled.
    /// </summary>
    /// <param name="Results">Each die and the index of the face it lands on.</param>
    public sealed record RollTo(IReadOnlyList<(TableDie Die, int FaceIndex)> Results) : QueuedStep;
    /// <summary>
    /// Gathers piles into an area, as <see cref="CardsAndDiceTable.Gather"/> does, and holds the queue until the cards
    /// are in place.
    /// </summary>
    /// <param name="Target">The area that receives the cards.</param>
    /// <param name="Sources">The piles emptied into it.</param>
    /// <param name="FaceUp">The side the gathered cards turn to, or <see langword="null"/> to leave them as they are.</param>
    public sealed record Gather(TableArea Target, IReadOnlyList<CardPile> Sources, bool? FaceUp = null) : QueuedStep;
    /// <summary>
    /// Brings all cards of a deck back to its draw pile, as <see cref="CardsAndDiceTable.GatherDeck"/> does, and holds
    /// the queue until they are in place.
    /// </summary>
    /// <param name="Deck">The deck.</param>
    public sealed record GatherDeck(Deck Deck) : QueuedStep;
    /// <summary>Raises <see cref="CardsAndDiceTable.StepReached"/>, so that the game can follow the queue.</summary>
    /// <param name="Id">A number the game chooses.</param>
    public sealed record Marker(int Id) : QueuedStep;
}
