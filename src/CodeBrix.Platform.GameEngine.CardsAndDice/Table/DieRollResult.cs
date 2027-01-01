using CodeBrix.GameEngine.CardsAndDice.Dice;

namespace CodeBrix.GameEngine.CardsAndDice.Table;

/// <summary>The outcome of one die in a roll.</summary>
/// <param name="Die">The die on the table.</param>
/// <param name="FaceIndex">The index of the face it lands on.</param>
public sealed record DieRollResult(TableDie Die, int FaceIndex)
{
    /// <summary>The face it lands on.</summary>
    public DieFace Face => Die.Die.Faces[FaceIndex];
    /// <summary>The value of that face.</summary>
    public int Value => Face.Value;
}
