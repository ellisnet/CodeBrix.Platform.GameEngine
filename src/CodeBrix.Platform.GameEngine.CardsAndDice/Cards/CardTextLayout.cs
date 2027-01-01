using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using CodeBrix.GraphicsCore.HarfBuzz;
using CodeBrix.GraphicsCore.Skia;
using HbBuffer = CodeBrix.GraphicsCore.HarfBuzz.Buffer;
using HbFace = CodeBrix.GraphicsCore.HarfBuzz.Face;
using HbFont = CodeBrix.GraphicsCore.HarfBuzz.Font;

namespace CodeBrix.GameEngine.CardsAndDice.Cards;

/// <summary>
/// Wraps, aligns and measures texts in one typeface, and writes their outlines. Everything is measured once in the
/// design units of the typeface and then scaled, so a text has the same proportions at every size.
/// </summary>
internal sealed class CardTextLayout : IDisposable
{
    // A line may be this much wider than the box and still fit: rounding noise.
    private const float Tolerance = 1e-3f;
    // Sizes are tried in steps of 1/64.
    private const float SizeSteps = 64;

    private readonly record struct UnitGlyph(ushort Id, float Advance, float X, float Y, int TextIndex);
    private sealed record UnitLine(UnitGlyph[] Glyphs, Rune[] Missing);
    private readonly record struct Piece(int Start, int End, bool BrokenInsideWord);

    private readonly HbFace _face;
    private readonly HbFont _shaper;
    private readonly GfxFont _font;
    private readonly float _unitsPerEm, _ascent, _descent, _lineHeight, _missingAdvance;
    private readonly Dictionary<string, UnitLine> _shaped = [];
    private readonly Dictionary<ushort, GfxPath?> _outlines = [];

    public CardTextLayout(GfxTypeface typeface)
    {
        int unitsPerEm = typeface.UnitsPerEm;
        if (unitsPerEm <= 0) throw new ArgumentException("The typeface has no outlines.", nameof(typeface));
        _unitsPerEm = unitsPerEm;
        using (var blob = typeface.OpenStream(out int index).ToHarfBuzzBlob())
            _face = new HbFace(blob, index) { Index = index, UnitsPerEm = unitsPerEm };
        _shaper = new HbFont(_face);
        _shaper.SetScale(unitsPerEm, unitsPerEm); _shaper.SetFunctionsOpenType();
        // At the size of the em square, outlines and metrics come in design units.
        _font = new GfxFont(typeface, unitsPerEm) { Hinting = GfxFontHinting.None, Subpixel = true, LinearMetrics = true };
        _font.GetFontMetrics(out var metrics);
        _ascent = -metrics.Ascent; _descent = metrics.Descent; _lineHeight = _ascent + _descent + metrics.Leading;
        _missingAdvance = MissingAdvance();
    }

    public void Dispose()
    {
        foreach (var outline in _outlines.Values) outline?.Dispose();
        _font.Dispose(); _shaper.Dispose(); _face.Dispose();
    }

    /// <summary>The text at the largest size that fits, from the size of the box down to a smallest one.</summary>
    public CardParagraph Fit(string text, float minimumSize, CardTextBox box)
    {
        int low = (int)MathF.Ceiling(minimumSize * SizeSteps), high = (int)MathF.Floor(box.Size * SizeSteps);
        if (high < low || low <= 0) return Layout(text, minimumSize, box);
        var top = Layout(text, high / SizeSteps, box);
        if (top.Fits) return top;
        var best = Layout(text, low / SizeSteps, box);
        if (!best.Fits) return best;
        while (high - low > 1)
        {
            int middle = low + (high - low) / 2;
            var tried = Layout(text, middle / SizeSteps, box);
            if (tried.Fits) { low = middle; best = tried; } else high = middle;
        }
        return best;
    }

    /// <summary>The text at one size, wrapped and aligned in the box.</summary>
    public CardParagraph Layout(string text, float size, CardTextBox box)
    {
        float scale = size / _unitsPerEm, ascent = _ascent * scale, descent = _descent * scale, lineHeight = _lineHeight * scale;
        int maxLines = LineLimit(ascent + descent, lineHeight, box);
        var pieces = new List<Piece>();
        bool truncated = false;
        foreach (var (start, end) in HardLines(text))
        {
            foreach (var piece in Wrap(text, start, end, scale, box))
            {
                if (pieces.Count >= maxLines) { truncated = text.Length > 0; break; }
                pieces.Add(piece);
            }
            if (truncated) break;
        }
        var glyphs = new List<CardGlyph>(); var lines = new List<CardTextLine>(); var missing = new List<Rune>();
        foreach (var piece in pieces)
        {
            var line = Shape(text[piece.Start..piece.End]);
            float width = Width(line, scale), baseline = ascent + lines.Count * lineHeight, spare = Math.Max(0, box.Width - width);
            float x = box.Align switch { CardTextAlign.Right => spare, CardTextAlign.Center => spare / 2, _ => 0 }, pen = 0;
            foreach (var g in line.Glyphs)
            {
                glyphs.Add(new(g.Id, x + pen + g.X * scale, baseline - g.Y * scale, lines.Count, g.Id == 0));
                pen += g.Advance * scale;
            }
            lines.Add(new(piece.Start, piece.End, x, baseline, width, piece.BrokenInsideWord));
            foreach (var character in line.Missing) if (!missing.Contains(character)) missing.Add(character);
        }
        return new()
        {
            Size = size, Glyphs = glyphs.AsReadOnly(), Lines = lines.AsReadOnly(), Missing = missing.AsReadOnly(),
            Ascent = ascent, Descent = descent, LineHeight = lineHeight,
            Height = lines.Count == 0 ? 0 : ascent + descent + (lines.Count - 1) * lineHeight,
            ContentWidth = lines.Count == 0 ? 0 : lines.Max(l => l.Width),
            IsTruncated = truncated,
            Fits = !truncated && lines.All(l => !l.BrokenInsideWord && l.Width <= box.Width + Tolerance),
            TextEnd = !truncated ? text.Length : lines.Count == 0 ? 0 : lines[^1].TextEnd,
        };
    }

    /// <summary>The outlines of a text whose box has its top left corner at a point, as SVG path data.</summary>
    public string PathData(CardParagraph paragraph, float left, float top)
    {
        float scale = paragraph.Size / _unitsPerEm;
        var data = new StringBuilder();
        var points = new GfxPoint[4];
        foreach (var glyph in paragraph.Glyphs)
        {
            if (Outline(glyph.GlyphId) is not { } outline) continue;
            float x = left + glyph.X, y = top + glyph.Y;
            using var iterator = outline.CreateRawIterator();
            for (var verb = iterator.Next(points); verb != GfxPathVerb.Done; verb = iterator.Next(points))
                switch (verb)
                {
                    case GfxPathVerb.Move: Write('M', points.AsSpan(0, 1)); break;
                    case GfxPathVerb.Line: Write('L', points.AsSpan(1, 1)); break;
                    case GfxPathVerb.Quad: Write('Q', points.AsSpan(1, 2)); break;
                    case GfxPathVerb.Cubic: Write('C', points.AsSpan(1, 3)); break;
                    case GfxPathVerb.Conic:
                        var quads = GfxPath.ConvertConicToQuads(points[0], points[1], points[2], iterator.ConicWeight(), 2);
                        for (int i = 1; i + 1 < quads.Length; i += 2) Write('Q', quads.AsSpan(i, 2));
                        break;
                    case GfxPathVerb.Close: data.Append('Z'); break;
                }

            void Write(char command, ReadOnlySpan<GfxPoint> to)
            {
                data.Append(command);
                for (int i = 0; i < to.Length; i++)
                {
                    if (i > 0) data.Append(' ');
                    data.Append(Number(x + to[i].X * scale)).Append(' ').Append(Number(y + to[i].Y * scale));
                }
            }
        }
        return data.ToString();
    }

    /// <summary>A number of the path data: rounded to a hundredth, without trailing zeros.</summary>
    internal static string Number(float value)
    {
        float rounded = float.IsFinite(value) ? MathF.Round(value * 100, MidpointRounding.AwayFromZero) / 100 : 0;
        return (rounded == 0 ? 0 : rounded).ToString("0.##", CultureInfo.InvariantCulture);
    }

    private GfxPath? Outline(ushort glyph)
    {
        if (!_outlines.TryGetValue(glyph, out var outline)) _outlines.Add(glyph, outline = _font.GetGlyphPath(glyph));
        return outline;
    }

    private float MissingAdvance()
    {
        int sign = _shaper.GetHorizontalGlyphAdvance(0);
        if (sign > 0) return sign;
        int space = _font.GetGlyph(' ') is var glyph and not 0 ? _shaper.GetHorizontalGlyphAdvance(glyph) : 0;
        return space > 0 ? space : _unitsPerEm / 2;
    }

    // How many lines the limits of lines and height allow.
    private static int LineLimit(float firstLine, float lineHeight, CardTextBox box)
    {
        int limit = box.MaxLines ?? int.MaxValue;
        if (box.Height is not { } height) return limit;
        if (height + Tolerance < firstLine) return 0;
        if (lineHeight <= 0) return limit;
        double more = Math.Max(0, Math.Floor((height - firstLine + Tolerance) / lineHeight));
        return more < limit ? Math.Min(limit, 1 + (int)more) : limit;
    }

    // The lines the text itself breaks, without their line breaks.
    private static IEnumerable<(int Start, int End)> HardLines(string text)
    {
        int start = 0;
        while (true)
        {
            int at = text.IndexOf('\n', start), end = at < 0 ? text.Length : at;
            yield return (start, end > start && text[end - 1] == '\r' ? end - 1 : end);
            if (at < 0) yield break;
            start = at + 1;
        }
    }

    // Wraps one hard line, [from, to) of the text, into pieces that are not wider than the box. Only as many pieces
    // are worked out as the caller takes.
    private IEnumerable<Piece> Wrap(string text, int from, int to, float scale, CardTextBox box)
    {
        if (from == to) { yield return new(from, to, false); yield break; }
        float limit = box.Width + Tolerance;
        // Where a line can be parted at all (between characters, but not inside a ligature or before a mark), with
        // the width up to there as an estimate; every choice is then measured for itself.
        var whole = Shape(text[from..to]);
        var advances = new SortedDictionary<int, float> { [from] = 0 };
        foreach (var g in whole.Glyphs)
            advances[from + g.TextIndex] = advances.GetValueOrDefault(from + g.TextIndex) + g.Advance * scale;
        int[] starts = [.. advances.Keys, to];
        var before = new float[starts.Length];
        for (int i = 1; i < starts.Length; i++) before[i] = before[i - 1] + advances[starts[i - 1]];
        float WidthUpTo(int index)
        {
            int at = Array.BinarySearch(starts, index);
            return before[at < 0 ? Math.Min(~at, before.Length - 1) : at];
        }
        bool Fits(int start, int end) => Width(Shape(text[start..end]), scale) <= limit;

        int[] breaks = [.. starts.Where((b, i) => i > 0 && (b == to || box.BreakAnywhere || EndsSpaces(text, from, to, b)))];
        int start = from, next = 0;
        bool any = false;
        while (start < to)
        {
            while (breaks[next] <= start) next++;
            int chosen = -1, last = next - 1;
            while (last + 1 < breaks.Length && WidthUpTo(TrimEnd(text, start, breaks[last + 1])) - WidthUpTo(start) <= limit) last++;
            for (int i = Math.Max(last, next); i >= next && chosen < 0; i--)
                if (Fits(start, TrimEnd(text, start, breaks[i]))) chosen = i;
            // A later break can fit too, because of the kerning across it.
            while (chosen >= 0 && chosen + 1 < breaks.Length && Fits(start, TrimEnd(text, start, breaks[chosen + 1]))) chosen++;
            int end, contentEnd; bool broken = false;
            if (chosen >= 0) { end = breaks[chosen]; contentEnd = TrimEnd(text, start, end); }
            else
            {
                // The last resort: inside the word, after as many characters as fit, but at least one.
                int at = Array.FindIndex(starts, b => b > start);
                while (at + 1 < starts.Length && Fits(start, starts[at + 1])) at++;
                end = contentEnd = starts[at]; broken = end != to && !box.BreakAnywhere;
            }
            yield return new(start, contentEnd, broken);
            any = true;
            start = end;
            while (start < to && IsBreakSpace(text[start])) start++;
        }
        if (!any) yield return new(from, from, false);
    }

    private static int TrimEnd(string text, int start, int end)
    {
        while (end > start && IsBreakSpace(text[end - 1])) end--;
        return end;
    }
    private static bool EndsSpaces(string text, int from, int to, int at) =>
        at > from && IsBreakSpace(text[at - 1]) && (at >= to || !IsBreakSpace(text[at]));
    // A space a line may end after. No-break spaces are none.
    private static bool IsBreakSpace(char c) => char.IsWhiteSpace(c) && c is not ('\u00A0' or '\u2007' or '\u202F');

    private static float Width(UnitLine line, float scale)
    {
        float width = 0;
        foreach (var g in line.Glyphs) width += g.Advance * scale;
        return width;
    }

    // One line in design units, with the kerning, the ligatures and the marks of the typeface.
    private UnitLine Shape(string text)
    {
        if (_shaped.TryGetValue(text, out var known)) return known;
        var glyphs = Array.Empty<UnitGlyph>();
        if (text.Length > 0)
        {
            using var buffer = new HbBuffer();
            buffer.AddUtf16(text); buffer.GuessSegmentProperties(); _shaper.Shape(buffer);
            var infos = buffer.GetGlyphInfoSpan(); var positions = buffer.GetGlyphPositionSpan();
            glyphs = new UnitGlyph[infos.Length];
            for (int i = 0; i < glyphs.Length; i++)
            {
                ushort id = (ushort)infos[i].Codepoint;
                glyphs[i] = new(id, id == 0 ? _missingAdvance : positions[i].XAdvance, positions[i].XOffset, positions[i].YOffset, (int)infos[i].Cluster);
            }
        }
        var line = new UnitLine(glyphs, FindMissing(text, glyphs));
        _shaped.Add(text, line);
        return line;
    }

    // The characters behind the glyphs 0, in the order of the text.
    private Rune[] FindMissing(string text, UnitGlyph[] glyphs)
    {
        if (!glyphs.Any(g => g.Id == 0)) return [];
        var missing = new List<Rune>();
        int[] starts = [.. glyphs.Select(g => g.TextIndex).Distinct().Order(), text.Length];
        foreach (int start in glyphs.Where(g => g.Id == 0).Select(g => g.TextIndex).Distinct().Order())
        {
            var cluster = text[start..starts[Array.IndexOf(starts, start) + 1]].EnumerateRunes().ToArray();
            var lacking = cluster.Where(r => !_font.ContainsGlyph(r.Value) && !IsIgnorable(r.Value)).ToArray();
            missing.AddRange(lacking.Length > 0 ? lacking : cluster.Take(1));
        }
        return [.. missing];
    }

    // Characters that are not meant to be seen, such as joiners and variation selectors.
    private static bool IsIgnorable(int c) => c is 0x00AD or 0x034F or 0x061C or 0x115F or 0x1160 or 0x17B4 or 0x17B5
        or (>= 0x180B and <= 0x180F) or (>= 0x200B and <= 0x200F) or (>= 0x202A and <= 0x202E) or (>= 0x2060 and <= 0x206F)
        or 0x3164 or (>= 0xFE00 and <= 0xFE0F) or 0xFEFF or 0xFFA0 or (>= 0xFFF0 and <= 0xFFF8)
        or (>= 0x1BCA0 and <= 0x1BCA3) or (>= 0x1D173 and <= 0x1D17A) or (>= 0xE0000 and <= 0xE0FFF);
}
