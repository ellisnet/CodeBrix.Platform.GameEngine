using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using System.Threading;
using CodeBrix.GameEngine.Rendering.Text;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.GameEngine.Drawing.Direct.DrawLists; //CodeBrix (not from Gondwana)

/// <summary>
/// A paragraph laid out in a box: its lines, its size, and whether it was cut or made smaller to fit. Every position is
/// measured from the top-left corner of the box. <c>DrawList.TextBox</c> makes one and returns it; make one yourself to know
/// the height of a text before it is drawn. It never changes, so any thread may read it.
/// </summary>
/// <remarks>
/// <para>
/// The text breaks at line breaks and wraps after spaces (never after a no-break space), or between any two characters when
/// that is asked for. Spaces at the end of a line count neither for its width nor for its alignment. A word wider than the box is
/// broken inside itself. Words are not hyphenated, and there is no fallback font: a character the typeface lacks is drawn as
/// its "missing" sign and is listed in <see cref="MissingCharacters"/>.
/// </para>
/// <para>
/// The layouts made last are remembered: a list that is built every frame with the same text costs one look-up per box.
/// </para>
/// </remarks>
public sealed class TextBoxLayout
{
    //A line may be this much wider than the box and still fit: rounding
    private const float Tolerance = 1e-3f;
    private const int MaxRemembered = 256;

    private static readonly Dictionary<Request, TextBoxLayout> Remembered = new();
    private static readonly Lock RememberedGate = new();

    private readonly string[] _lineTexts;
    private readonly TextBoxLine[] _lines;

    private TextBoxLayout(in Request request, Measured measured, List<TextBoxLine> lines, bool truncated)
    {
        Text = request.Text;
        Typeface = request.Typeface;
        Align = request.Align;
        Size = measured.Size;
        Width = request.Width;
        Ascent = measured.Ascent;
        Descent = measured.Descent;
        LineHeight = measured.LineHeight;
        Truncated = truncated;

        var broken = false;
        foreach (var line in lines)
        {
            ContentWidth = Math.Max(ContentWidth, line.Width);
            broken |= line.BrokenInsideWord;
        }

        Fits = !truncated && !broken && ContentWidth <= Width + Tolerance;
        Height = lines.Count == 0 ? 0f : Ascent + Descent + ((lines.Count - 1) * LineHeight);
        TextEnd = !truncated ? Text.Length : lines.Count == 0 ? 0 : lines[^1].TextEnd;

        var room = float.IsFinite(Width) ? Width : ContentWidth;
        _lines = new TextBoxLine[lines.Count];
        _lineTexts = new string[lines.Count];
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            var spare = Math.Max(0f, room - line.Width);
            var x = Align switch { GfxTextAlign.Right => spare, GfxTextAlign.Center => spare / 2f, _ => 0f };
            _lines[i] = line with { X = x, Baseline = Ascent + (i * LineHeight) };
            _lineTexts[i] = Text[line.TextStart..line.TextEnd];
        }

        Lines = Array.AsReadOnly(_lines);
        MissingCharacters = measured.FindMissing(TextEnd);
    }

    /// <summary>Gets the whole text.</summary>
    public string Text { get; }

    /// <summary>Gets the typeface.</summary>
    public GfxTypeface Typeface { get; }

    /// <summary>Gets the font size of the layout: smaller than the one asked for when the text was made smaller to fit.</summary>
    public float Size { get; }

    /// <summary>Gets the width of the box.</summary>
    public float Width { get; }

    /// <summary>Gets how each line sits in the width of the box.</summary>
    public GfxTextAlign Align { get; }

    /// <summary>Gets the lines; an empty text has one empty line.</summary>
    public ReadOnlyCollection<TextBoxLine> Lines { get; }

    /// <summary>Gets how far the font rises above a baseline.</summary>
    public float Ascent { get; }

    /// <summary>Gets how far the font falls below a baseline (positive).</summary>
    public float Descent { get; }

    /// <summary>Gets the distance from one baseline to the next.</summary>
    public float LineHeight { get; }

    /// <summary>Gets the height from the top of the box to the bottom of the last line; 0 when no line fitted.</summary>
    public float Height { get; }

    /// <summary>Gets the width of the widest line.</summary>
    public float ContentWidth { get; }

    /// <summary>Gets whether text was cut because of the limit of lines or height.</summary>
    public bool Truncated { get; }

    /// <summary>
    /// Gets whether the whole text is in the box: nothing was cut, no word was broken and no line is wider than the box.
    /// </summary>
    public bool Fits { get; }

    /// <summary>Gets the index after the last character that was laid out; the length of the text unless it was cut.</summary>
    public int TextEnd { get; }

    /// <summary>Gets the characters that the typeface lacks, each once, in the order of the text; empty when it has them all.</summary>
    public string MissingCharacters { get; }

    //The text of each line, so that drawing makes no strings
    internal string[] LineTexts => _lineTexts;

    internal TextBoxLine[] LineArray => _lines;

    /// <summary>Lays a paragraph out in a box, with a typeface registered with <see cref="FontManager"/>.</summary>
    /// <param name="text">The text.</param>
    /// <param name="width">The width of the box.</param>
    /// <param name="typefaceKey">The <see cref="FontManager"/> key of the typeface.</param>
    /// <param name="size">The font size; the largest one when <paramref name="shrinkToFit"/> is given.</param>
    /// <param name="align">How each line sits in the width.</param>
    /// <param name="breakAnywhere">Whether a line may break between any two characters, for scripts written without spaces.</param>
    /// <param name="maxLines">The most lines; the rest of the text is cut. Null for no limit.</param>
    /// <param name="maxHeight">The most height; a line that would end below it is cut, with the rest. Null for no limit.</param>
    /// <param name="shrinkToFit">
    /// The smallest font size, to make the text as large as possible while all of it fits; null keeps the size as given. A text
    /// that does not fit at the smallest size is laid out at that size and cut.
    /// </param>
    /// <param name="lineSpacing">The distance between the lines, as a multiple of the font's own.</param>
    /// <returns>The layout.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="typefaceKey"/> is null or whitespace.</exception>
    /// <exception cref="KeyNotFoundException">Thrown when no font is registered under <paramref name="typefaceKey"/>.</exception>
    public static TextBoxLayout Create(string? text, double width, string typefaceKey, double size,
        GfxTextAlign align = GfxTextAlign.Left, bool breakAnywhere = false, int? maxLines = null, double? maxHeight = null,
        double? shrinkToFit = null, double lineSpacing = 1) =>
        Create(text, width, FontManager.Instance.Get(typefaceKey), size, align, breakAnywhere, maxLines, maxHeight, shrinkToFit,
            lineSpacing);

    /// <summary>Lays a paragraph out in a box, with a typeface the caller holds.</summary>
    /// <param name="text">The text.</param>
    /// <param name="width">The width of the box.</param>
    /// <param name="typeface">The typeface.</param>
    /// <param name="size">The font size; the largest one when <paramref name="shrinkToFit"/> is given.</param>
    /// <param name="align">How each line sits in the width.</param>
    /// <param name="breakAnywhere">Whether a line may break between any two characters, for scripts written without spaces.</param>
    /// <param name="maxLines">The most lines; the rest of the text is cut. Null for no limit.</param>
    /// <param name="maxHeight">The most height; a line that would end below it is cut, with the rest. Null for no limit.</param>
    /// <param name="shrinkToFit">
    /// The smallest font size, to make the text as large as possible while all of it fits; null keeps the size as given. A text
    /// that does not fit at the smallest size is laid out at that size and cut.
    /// </param>
    /// <param name="lineSpacing">The distance between the lines, as a multiple of the font's own.</param>
    /// <returns>The layout.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="typeface"/> is null.</exception>
    public static TextBoxLayout Create(string? text, double width, GfxTypeface typeface, double size,
        GfxTextAlign align = GfxTextAlign.Left, bool breakAnywhere = false, int? maxLines = null, double? maxHeight = null,
        double? shrinkToFit = null, double lineSpacing = 1)
    {
        ArgumentNullException.ThrowIfNull(typeface);

        var request = new Request(
            text ?? string.Empty,
            typeface,
            double.IsFinite(size) && size > 0 ? (float)size : 0f,
            width > 0 ? (float)width : 0f,      //not a number becomes 0 too
            align,
            breakAnywhere,
            maxLines is { } lines ? Math.Max(0, lines) : int.MaxValue,
            maxHeight is { } height ? (height > 0 ? (float)height : 0f) : float.PositiveInfinity,
            shrinkToFit is { } smallest && double.IsFinite(smallest) ? (float)Math.Max(0, smallest) : -1f,
            double.IsFinite(lineSpacing) && lineSpacing > 0 ? (float)lineSpacing : 1f);

        lock (RememberedGate)
        {
            if (Remembered.TryGetValue(request, out var known))
                return known;
        }

        var layout = Make(request);
        lock (RememberedGate)
        {
            if (Remembered.Count >= MaxRemembered)
                Remembered.Clear();
            Remembered[request] = layout;
        }

        return layout;
    }

    /// <summary>Gets the rectangle of the box: its width and the height of the text, for example for a hit region.</summary>
    /// <param name="x">The left edge of the box.</param>
    /// <param name="y">The top edge of the box.</param>
    /// <returns>The rectangle.</returns>
    public GfxRect Bounds(double x, double y) => GfxRect.Create((float)x, (float)y, Width, Height);

    /// <summary>Gets the rectangle of one line, from the top to the bottom of its font.</summary>
    /// <param name="line">The index of the line.</param>
    /// <param name="x">The left edge of the box.</param>
    /// <param name="y">The top edge of the box.</param>
    /// <returns>The rectangle, or null when there is no such line.</returns>
    public GfxRect? LineBounds(int line, double x, double y)
    {
        if (line < 0 || line >= _lines.Length)
            return null;

        ref readonly var found = ref _lines[line];
        return GfxRect.Create((float)x + found.X, (float)y + found.Baseline - Ascent, found.Width, Ascent + Descent);
    }

    /// <summary>Gets the smallest rectangle around what is really drawn.</summary>
    /// <param name="x">The left edge of the box.</param>
    /// <param name="y">The top edge of the box.</param>
    /// <returns>The rectangle, or null when nothing is drawn.</returns>
    public GfxRect? InkBounds(double x, double y)
    {
        if (Size <= 0)
            return null;

        GfxRect? ink = null;
        using var font = NewFont(Typeface, Size);
        for (var i = 0; i < _lines.Length; i++)
        {
            font.MeasureText(_lineTexts[i], out var bounds);
            if (bounds.IsEmpty)
                continue;

            bounds.Offset((float)x + _lines[i].X, (float)y + _lines[i].Baseline);
            ink = ink is { } before ? GfxRect.Union(before, bounds) : bounds;
        }

        return ink;
    }

    //One place for the settings of the fonts that lists measure and draw with
    internal static GfxFont NewFont(GfxTypeface typeface, float size) =>
        new(typeface, size) { Subpixel = true, Edging = GfxFontEdging.Antialias };

    private static TextBoxLayout Make(in Request request)
    {
        var measured = new Measured(request);
        if (request.SmallestSize < 0 || request.Size <= 0)
            return LayOut(request, measured, request.Size);

        //The largest size, in steps of 1/64, at which everything fits
        var low = (int)Math.Ceiling(Math.Min(request.SmallestSize, request.Size) * 64.0);
        var high = (int)Math.Floor(Math.Min(request.Size * 64.0, int.MaxValue / 2));
        if (low <= 0 || high < low)
            return LayOut(request, measured, request.Size);

        var best = LayOut(request, measured, high / 64f);
        if (best.Fits)
            return best;

        best = LayOut(request, measured, low / 64f);
        if (!best.Fits)
            return best;

        while (high - low > 1)
        {
            var middle = low + ((high - low) / 2);
            var tried = LayOut(request, measured, middle / 64f);
            if (tried.Fits)
            {
                low = middle;
                best = tried;
            }
            else
            {
                high = middle;
            }
        }

        return best;
    }

    private static TextBoxLayout LayOut(in Request request, Measured measured, float size)
    {
        measured.Measure(size);
        var lines = new List<TextBoxLine>();
        if (size <= 0)
            return new TextBoxLayout(request, measured, lines, request.Text.Length > 0);

        var limit = request.MaxLines;
        if (float.IsFinite(request.MaxHeight))
        {
            var first = measured.Ascent + measured.Descent;
            if (request.MaxHeight + Tolerance < first)
                limit = 0;
            else if (measured.LineHeight > 0)
                limit = (int)Math.Min(limit, 1 + Math.Floor((request.MaxHeight - first + Tolerance) / (double)measured.LineHeight));
        }

        var text = request.Text;
        var start = 0;
        while (true)
        {
            var found = text.IndexOf('\n', start);
            var end = found < 0 ? text.Length : found;
            var next = end + 1;
            if (found >= 0 && end > start && text[end - 1] == '\r')
                end--;

            if (!Wrap(request, measured, start, end, limit, lines))
                return new TextBoxLayout(request, measured, lines, text.Length > 0);
            if (found < 0)
                return new TextBoxLayout(request, measured, lines, false);

            start = next;
        }
    }

    //Adds the lines of text without a line break in it; false when there is no room for all of them
    private static bool Wrap(in Request request, Measured measured, int start, int end, int limit, List<TextBoxLine> lines)
    {
        var text = request.Text;
        var width = request.Width;
        if (start == end || float.IsPositiveInfinity(width))
        {
            if (lines.Count >= limit)
                return false;

            var contentEnd = TrimEnd(text, start, end);
            lines.Add(new TextBoxLine(start, contentEnd, 0, 0, measured.Width(start, contentEnd), false));
            return true;
        }

        while (start < end)
        {
            if (lines.Count >= limit)
                return false;

            var stop = -1;
            var contentEnd = start;
            for (var at = measured.NextCharacter(start); ; at = measured.NextCharacter(at))
            {
                at = Math.Min(at, end);
                if (at == end || request.BreakAnywhere || (IsBreakSpace(text[at - 1]) && !IsBreakSpace(text[at])))
                {
                    var trimmed = TrimEnd(text, start, at);
                    if (measured.Width(start, trimmed) > width + Tolerance)
                        break;

                    stop = at;
                    contentEnd = trimmed;
                }

                if (at == end)
                    break;
            }

            var inside = false;
            if (stop < 0)
            {
                //The last resort: inside the word, as many characters as fit, but at least one
                stop = Math.Min(measured.NextCharacter(start), end);
                while (stop < end)
                {
                    var further = Math.Min(measured.NextCharacter(stop), end);
                    if (measured.Width(start, further) > width + Tolerance)
                        break;
                    stop = further;
                }

                contentEnd = stop;
                inside = stop != end && !request.BreakAnywhere;
            }

            lines.Add(new TextBoxLine(start, contentEnd, 0, 0, measured.Width(start, contentEnd), inside));
            start = stop;
            while (start < end && IsBreakSpace(text[start]))
                start++;
        }

        return true;
    }

    private static int TrimEnd(string text, int start, int end)
    {
        while (end > start && IsBreakSpace(text[end - 1]))
            end--;
        return end;
    }

    private static bool IsBreakSpace(char c) =>
        char.IsWhiteSpace(c) && c is not ('\u00A0' or '\u2007' or '\u202F' or '\uFEFF');

    private readonly record struct Request(string Text, GfxTypeface Typeface, float Size, float Width, GfxTextAlign Align,
        bool BreakAnywhere, int MaxLines, float MaxHeight, float SmallestSize, float LineSpacing);

    //The advances of the whole text at one size. The glyphs do not depend on the size and are looked up once.
    private sealed class Measured
    {
        private readonly string _text;
        private readonly GfxTypeface _typeface;
        private readonly float _lineSpacing;
        private readonly int[] _runeStarts;
        private readonly ushort[] _glyphs;
        private readonly int[] _nextCharacter;
        private readonly double[] _advances;    //to the left of each index

        public Measured(in Request request)
        {
            _text = request.Text;
            _typeface = request.Typeface;
            _lineSpacing = request.LineSpacing;
            _advances = new double[_text.Length + 1];
            _nextCharacter = new int[_text.Length];

            var runes = new List<int>(_text.Length);
            var starts = new List<int>(_text.Length);
            for (var i = 0; i < _text.Length;)
            {
                //Half of a surrogate pair counts as the replacement character
                Rune.DecodeFromUtf16(_text.AsSpan(i), out var rune, out var consumed);
                runes.Add(rune.Value);
                starts.Add(i);
                i += consumed;
            }

            _runeStarts = starts.ToArray();
            _glyphs = new ushort[runes.Count];
            if (_glyphs.Length > 0)
            {
                using var font = NewFont(_typeface, 16f);
                font.GetGlyphs(runes.ToArray(), _glyphs);
            }

            for (var i = 0; i < _text.Length;)
            {
                var next = i + Math.Max(1, StringInfo.GetNextTextElementLength(_text.AsSpan(i)));
                while (i < next)
                    _nextCharacter[i++] = next;
            }
        }

        public float Size { get; private set; }

        public float Ascent { get; private set; }

        public float Descent { get; private set; }

        public float LineHeight { get; private set; }

        public void Measure(float size)
        {
            Size = size;
            if (size <= 0)
                return;

            using var font = NewFont(_typeface, size);
            LineHeight = font.GetFontMetrics(out var metrics) * _lineSpacing;
            Ascent = -metrics.Ascent;
            Descent = metrics.Descent;
            if (_glyphs.Length == 0)
                return;

            var widths = font.GetGlyphWidths(_glyphs.AsSpan());
            var sum = 0.0;
            for (var i = 0; i < widths.Length; i++)
            {
                var end = i + 1 < widths.Length ? _runeStarts[i + 1] : _text.Length;
                sum += widths[i];
                for (var at = _runeStarts[i] + 1; at <= end; at++)
                    _advances[at] = sum;
            }
        }

        public float Width(int start, int end) => (float)(_advances[end] - _advances[start]);

        //The index after the character (with its accents and the like) that starts at an index
        public int NextCharacter(int index) => _nextCharacter[index];

        public string FindMissing(int textEnd)
        {
            StringBuilder? missing = null;
            for (var i = 0; i < _glyphs.Length && _runeStarts[i] < textEnd; i++)
            {
                if (_glyphs[i] != 0 || char.IsControl(_text[_runeStarts[i]]))
                    continue;

                var end = i + 1 < _glyphs.Length ? _runeStarts[i + 1] : _text.Length;
                var character = _text[_runeStarts[i]..end];
                missing ??= new StringBuilder();
                if (!missing.ToString().Contains(character, StringComparison.Ordinal))
                    missing.Append(character);
            }

            return missing?.ToString() ?? string.Empty;
        }
    }
}
