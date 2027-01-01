namespace CodeBrix.GameEngine.CardsAndDice.Cards;

/// <summary>One line of a text on a card.</summary>
/// <param name="TextStart">The index of its first character in the text.</param>
/// <param name="TextEnd">One past its last character. Spaces at its end and the line break do not belong to it.</param>
/// <param name="X">Where it starts, to the right of the box's left edge.</param>
/// <param name="Baseline">Its baseline, down from the box's top.</param>
/// <param name="Width">Its width without the spaces at its end.</param>
/// <param name="BrokenInsideWord">Whether it ends inside a word, because the word alone is wider than the box.</param>
public readonly record struct CardTextLine(int TextStart, int TextEnd, float X, float Baseline, float Width, bool BrokenInsideWord);
