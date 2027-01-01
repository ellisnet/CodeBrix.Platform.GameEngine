namespace CodeBrix.GameEngine.CardsAndDice.Cards;

/// <summary>What <see cref="CardDefinition.Data"/> holds for every bundled playing card.</summary>
/// <param name="Suit">The suit, or <see langword="null"/> for a joker.</param>
/// <param name="Rank">The rank, from 1 (ace) to 13 (king), or 0 for a joker.</param>
public sealed record PlayingCardData(PlayingCardSuit? Suit, int Rank)
{
    /// <summary>Whether the suit is red (hearts or diamonds).</summary>
    public bool IsRed => Suit is PlayingCardSuit.Hearts or PlayingCardSuit.Diamonds;
}
