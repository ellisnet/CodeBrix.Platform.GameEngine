using System;
using System.Collections.Generic;
using System.Linq;
using CodeBrix.GameEngine.CardsAndDice.Dice;

namespace CodeBrix.GameEngine.CardsAndDice.Table;

public sealed partial class CardsAndDiceTable
{
    private const double RollSeconds = 1.0;
    /// <summary>Raised after rolling, with the logical faces already chosen.</summary>
    public event Action<IReadOnlyList<DieFace>>? DiceRolled;
    /// <summary>Raised together with <see cref="DiceRolled"/>; it also tells which dice were rolled.</summary>
    public event Action<IReadOnlyList<DieRollResult>>? RollDecided;

    /// <summary>Rolls all unheld dice and starts their visual tumbling.</summary>
    public IReadOnlyList<DieFace> Roll()
    {
        Check();
        return ShowRoll(_dice.Where(d => !d.Die.IsHeld).Select(RollLogically).ToArray());
    }
    /// <summary>Rolls one die, even if it is held, and starts its visual tumbling.</summary>
    /// <param name="die">A die of this table.</param>
    /// <returns>The face it lands on.</returns>
    public DieRollResult RollDie(TableDie die)
    {
        Check(); ArgumentNullException.ThrowIfNull(die);
        if (!_dice.Contains(die)) throw new ArgumentException("The die is not on this table.", nameof(die));
        var result = RollLogically(die); ShowRoll([result]); return result;
    }
    /// <summary>
    /// Shows a roll the game decided itself: each die tumbles and lands on the given face, held or not. No random
    /// number is drawn. <see cref="Die.FaceIndexOfValue"/> finds the face for a value.
    /// </summary>
    /// <param name="results">Each die and the index of the face it lands on. Nothing changes if one is not valid.</param>
    /// <returns>The results.</returns>
    public IReadOnlyList<DieRollResult> RollTo(IEnumerable<(TableDie Die, int FaceIndex)> results)
    {
        Check(); ArgumentNullException.ThrowIfNull(results);
        var decided = results.ToArray();
        if (FindRollProblem(decided) is { } problem) throw new ArgumentException(problem, nameof(results));
        var rolled = decided.Select(r => new DieRollResult(r.Die, r.FaceIndex)).ToArray();
        foreach (var r in rolled) r.Die.Die.SetResult(r.FaceIndex);
        ShowRoll(rolled); return Array.AsReadOnly(rolled);
    }

    private DieRollResult RollLogically(TableDie die)
    {
        die.Die.Roll(Random); return new(die, die.Die.ResultIndex!.Value);
    }
    private string? FindRollProblem(IReadOnlyList<(TableDie Die, int FaceIndex)>? results)
    {
        if (results is null) return "The step needs results.";
        foreach (var (die, face) in results)
        {
            if (die is null || !_dice.Contains(die)) return "The die is not on this table.";
            if (face < 0 || face >= die.Die.Faces.Count) return $"Face {face} of a die with {die.Die.Faces.Count} faces.";
        }
        return null;
    }
    private IReadOnlyList<DieFace> ShowRoll(DieRollResult[] results)
    {
        foreach (var r in results) r.Die.RollLeft = ReducedMotion ? 0 : RollSeconds;
        _wasBusy |= IsAnimating; if (results.Length > 0) Play("dice-shake-1.ogg");
        var faces = Array.AsReadOnly(results.Select(r => r.Face).ToArray());
        DiceRolled?.Invoke(faces); RollDecided?.Invoke(Array.AsReadOnly(results)); return faces;
    }
}
