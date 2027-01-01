namespace CodeBrix.GameEngine.Drawing.Direct.DrawLists; //CodeBrix (not from Gondwana)

/// <summary>One line of a <see cref="TextBoxLayout"/>.</summary>
/// <param name="TextStart">The index of the line's first character in the text.</param>
/// <param name="TextEnd">
/// The index after its last character. The spaces at the end of the line and the line break are not part of it.
/// </param>
/// <param name="X">How far the line starts from the left edge of the box, as the alignment says; never negative.</param>
/// <param name="Baseline">How far its baseline is below the top of the box.</param>
/// <param name="Width">Its width, without the spaces at its end.</param>
/// <param name="BrokenInsideWord">
/// Whether the line was broken inside a word, because the word alone is wider than the box.
/// </param>
public readonly record struct TextBoxLine(int TextStart, int TextEnd, float X, float Baseline, float Width, bool BrokenInsideWord);
