using System;
using System.Collections.Generic;
using System.Linq;

namespace CodeBrix.GameEngine.CardsAndDice.Dice;

/// <summary>An n-sided die with independent logical results and optional custom faces.</summary>
public sealed class Die
{
    /// <summary>Creates a numbered die; results range from one through sides.</summary>
    public Die(int sides = 6) : this(Numbered(sides)) { }
    /// <summary>Creates a die with equally likely custom faces.</summary>
    public Die(IEnumerable<DieFace> faces)
    {
        ArgumentNullException.ThrowIfNull(faces);
        var items = faces.ToArray();
        if (items.Length < 2 || items.Any(f => f is null)) throw new ArgumentException("A die needs at least two non-null faces.", nameof(faces));
        Faces = Array.AsReadOnly(items);
    }
    private static IEnumerable<DieFace> Numbered(int sides)
    {
        if (sides < 2) throw new ArgumentOutOfRangeException(nameof(sides));
        return Enumerable.Range(1, sides).Select(i => new DieFace(i.ToString(System.Globalization.CultureInfo.InvariantCulture), i));
    }
    /// <summary>Creates a traditional six-sided die with complete dotted SVG faces.</summary>
    public static Die Traditional() => new(Enumerable.Range(1, 6).Select(i => new DieFace(i.ToString(System.Globalization.CultureInfo.InvariantCulture), i, $"dice/pips/{i}.svg"))) { HasPips = true };
    /// <summary>
    /// Whether the artwork of each face is a picture of the whole die, as on <see cref="Traditional"/>, instead of a
    /// symbol drawn on the die. Set it for custom faces of that kind: <c>new Die(faces) { HasPips = true }</c>.
    /// </summary>
    public bool HasPips { get; init; }
    /// <summary>Unique identity.</summary>
    public Guid Id { get; } = Guid.NewGuid();
    /// <summary>All equally likely faces.</summary>
    public IReadOnlyList<DieFace> Faces { get; }
    /// <summary>Most recently rolled face index, or null before the first roll.</summary>
    public int? ResultIndex { get; private set; }
    /// <summary>Most recently rolled face, or null before the first roll.</summary>
    public DieFace? Result => ResultIndex is int i ? Faces[i] : null;
    /// <summary>Held dice are skipped by group rerolls.</summary>
    public bool IsHeld { get; set; }
    /// <summary>Rolls this die even if held. Group rolls honor the hold flag.</summary>
    public DieFace Roll(Random random)
    {
        ArgumentNullException.ThrowIfNull(random); ResultIndex = random.Next(Faces.Count); return Result!;
    }
    /// <summary>
    /// Sets the result to a face the game decided itself, or clears it with <see langword="null"/>. To show it as a
    /// roll on a table, use <c>CardsAndDiceTable.RollTo</c>.
    /// </summary>
    /// <param name="faceIndex">The index in <see cref="Faces"/>, or <see langword="null"/> for "not rolled yet".</param>
    public void SetResult(int? faceIndex)
    {
        if (faceIndex < 0 || faceIndex >= Faces.Count) throw new ArgumentOutOfRangeException(nameof(faceIndex));
        ResultIndex = faceIndex;
    }
    /// <summary>The index of the first face with a value, or <see langword="null"/> when no face has it.</summary>
    public int? FaceIndexOfValue(int value)
    {
        for (int i = 0; i < Faces.Count; i++) if (Faces[i].Value == value) return i;
        return null;
    }
    /// <summary>Creates a tens die for percentile pairs, labeled 00 through 90.</summary>
    public static Die PercentileTens() => new(Enumerable.Range(0, 10).Select(i => new DieFace((i * 10).ToString("00"), i * 10)));
    /// <summary>Creates a units die for percentile pairs, labeled 0 through 9.</summary>
    public static Die PercentileUnits() => new(Enumerable.Range(0, 10).Select(i => new DieFace(i.ToString(), i)));
    /// <summary>Combines a rolled percentile pair; 00 + 0 means 100.</summary>
    public static int PercentileResult(Die tens, Die units)
    {
        ArgumentNullException.ThrowIfNull(tens); ArgumentNullException.ThrowIfNull(units);
        if (!tens.Faces.Select(f => f.Value).SequenceEqual(Enumerable.Range(0, 10).Select(i => i * 10)) ||
            !units.Faces.Select(f => f.Value).SequenceEqual(Enumerable.Range(0, 10))) throw new ArgumentException("Expected a percentile tens/units pair.");
        if (tens.Result is null || units.Result is null) throw new InvalidOperationException("Roll both dice first.");
        int value = tens.Result.Value + units.Result.Value; return value == 0 ? 100 : value;
    }
}
