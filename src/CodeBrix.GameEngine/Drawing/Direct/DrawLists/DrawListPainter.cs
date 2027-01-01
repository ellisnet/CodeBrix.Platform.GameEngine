using System;
using System.Collections.Generic;
using System.Numerics;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.GameEngine.Drawing.Direct.DrawLists; //CodeBrix (not from Gondwana)

/// <summary>
/// Draws the commands of a list on a canvas. It works in two steps: <see cref="PaintTargets"/> draws what belongs into render
/// targets, once per list, and <see cref="Paint"/> draws the rest, as often as the list is needed on a screen.
/// </summary>
/// <remarks>Not thread-safe: one painter is used by one thread at a time.</remarks>
internal sealed class DrawListPainter : IDisposable
{
    private const int MaxCachedFonts = 64;
    private const int MaxCachedTints = 64;

    private readonly Dictionary<(GfxTypeface Typeface, float Size), GfxFont> _fonts = new();
    private readonly Dictionary<GfxColor, GfxColorFilter> _tints = new();
    private readonly GfxPaint _imagePaint = new() { IsAntialias = true };
    private readonly GfxPaint _fillPaint = new() { IsAntialias = true, Style = GfxPaintStyle.Fill };
    private readonly GfxPaint _strokePaint = new() { IsAntialias = true, Style = GfxPaintStyle.Stroke };
    private readonly GfxPaint _textPaint = new() { IsAntialias = true };
    private readonly GfxPathBuilder _path = new();

    //One per render target that is being drawn into, and one for the list itself
    private readonly List<DrawListState> _states = new() { new DrawListState() };
    private readonly List<RenderTarget> _openTargets = new();

    //The images outside render targets that show a target, while that list's targets are being drawn
    private readonly List<(int Index, RenderTarget Target, bool IsFixed)> _shown = new();

    private GfxCanvas _canvas = null!;
    private DrawListState _state = null!;
    private DrawBlendMode _blend;
    private int _level;
    private int _depth;     //how many BeginTarget commands are open
    private GfxSamplingOptions _sampling;
    private long _pass;
    private bool _isDisposed;   //a drawing may be disposed by another one in the middle of a frame, and is still called then

    /// <summary>Gets the number of fonts that are kept, for tests.</summary>
    internal int FontCount => _fonts.Count;

    /// <summary>
    /// Draws what a list draws into render targets. Only the first call for a list does anything, whoever makes it.
    /// </summary>
    public void PaintTargets(DrawListSnapshot list, ImageFilterQuality filterQuality)
    {
        if (!list.DrawsTargets || _isDisposed)
            return;

        lock (list.TargetGate)
        {
            if (list.TargetsAreDrawn)
                return;

            list.TargetsAreDrawn = true;
            _sampling = filterQuality.ToSamplingOptions();
            _pass++;
            _shown.Clear();

            var commands = list.CommandArray;
            for (var i = 0; i < commands.Length; i++)
            {
                ref readonly var command = ref commands[i];
                if (command.Kind == DrawCommandKind.BeginTarget)
                    i = PaintTarget(list, commands, i);
                else if (command.Kind == DrawCommandKind.Image && command.Target is { } target)
                    _shown.Add((i, target, false));
            }

            //What another list draws into the same target later must not change what this one shows
            for (var i = 0; i < _shown.Count; i++)
            {
                if (!_shown[i].IsFixed && _shown[i].Target.HasPictureOf(this, _pass))
                    list.FixPicture(_shown[i].Index, _shown[i].Target.CurrentPicture);
            }

            _shown.Clear();
        }
    }

    /// <summary>Draws the commands of a list that are not drawn into render targets.</summary>
    public void Paint(GfxCanvas canvas, DrawListSnapshot list, ImageFilterQuality filterQuality)
    {
        if (_isDisposed)
            return;

        _sampling = filterQuality.ToSamplingOptions();
        _canvas = canvas;
        _state = _states[0];
        _state.Reset();
        _level = canvas.SaveCount;
        SetBlend(DrawBlendMode.Alpha);

        var commands = list.CommandArray;
        for (var i = 0; i < commands.Length; i++)
        {
            if (commands[i].Kind == DrawCommandKind.BeginTarget)
                i = FindEnd(commands, i);
            else
                Execute(list, commands, i);
        }

        canvas.RestoreToCount(_level);
    }

    /// <summary>Draws the commands of a list that are not drawn into render targets of their own into one.</summary>
    /// <returns>False when something else is drawing into the target, or it was disposed.</returns>
    public bool PaintInto(RenderTarget target, DrawListSnapshot list, GfxColor? clear, ImageFilterQuality filterQuality)
    {
        _pass++;
        var canvas = target.BeginDrawing(this, _pass, clear);
        if (canvas is null)
            return false;

        _openTargets.Add(target);
        try
        {
            Paint(canvas, list, filterQuality);
        }
        finally
        {
            _openTargets.Clear();
            target.EndDrawing();
        }

        return true;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_isDisposed)
            return;

        _isDisposed = true;
        _imagePaint.ColorFilter = null;
        _imagePaint.Dispose();
        _fillPaint.Dispose();
        _strokePaint.Dispose();
        _textPaint.Dispose();
        _path.Dispose();
        ClearFonts();
        ClearTints();
    }

    //The index of the EndTarget that belongs to a BeginTarget, or of the last command when there is none
    private static int FindEnd(DrawCommand[] commands, int begin)
    {
        var open = 0;
        for (var i = begin; i < commands.Length; i++)
        {
            if (commands[i].Kind == DrawCommandKind.BeginTarget)
                open++;
            else if (commands[i].Kind == DrawCommandKind.EndTarget && --open == 0)
                return i;
        }

        return commands.Length - 1;
    }

    //Carries out the commands from a BeginTarget to its EndTarget and returns the index of the latter
    private int PaintTarget(DrawListSnapshot list, DrawCommand[] commands, int begin)
    {
        var target = commands[begin].Target!;

        //An image before this point, outside the targets, shows what the target holds now
        for (var i = 0; i < _shown.Count; i++)
        {
            if (!_shown[i].IsFixed && ReferenceEquals(_shown[i].Target, target))
            {
                list.FixPicture(_shown[i].Index, target.CurrentPicture);
                _shown[i] = _shown[i] with { IsFixed = true };
            }
        }

        var canvas = target.BeginDrawing(this, _pass, commands[begin].ClearColor);
        if (canvas is null)
        {
            DrawListWarnings.Once(target.IsDisposed
                ? "A draw list draws into a render target that was disposed: that part of the list is left out."
                : "A draw list draws into a render target that is being drawn into already: that part of the list is left out.");
            return FindEnd(commands, begin);
        }

        var (outerCanvas, outerState, outerBlend, outerLevel) = (_canvas, _state, _blend, _level);
        _openTargets.Add(target);
        _depth++;
        if (_states.Count <= _depth)
            _states.Add(new DrawListState());
        _canvas = canvas;
        _state = _states[_depth];
        _state.Reset();
        canvas.Save();
        _level = canvas.SaveCount;
        SetBlend(DrawBlendMode.Alpha);

        var at = begin + 1;
        try
        {
            for (; at < commands.Length; at++)
            {
                if (commands[at].Kind == DrawCommandKind.EndTarget)
                    break;
                if (commands[at].Kind == DrawCommandKind.BeginTarget)
                    at = PaintTarget(list, commands, at);
                else
                    Execute(list, commands, at);
            }
        }
        finally
        {
            canvas.RestoreToCount(1);
            _openTargets.RemoveAt(_openTargets.Count - 1);
            _depth--;
            target.EndDrawing();
            (_canvas, _state, _level) = (outerCanvas, outerState, outerLevel);
            SetBlend(outerBlend);
        }

        return Math.Min(at, commands.Length - 1);
    }

    private void Execute(DrawListSnapshot list, DrawCommand[] commands, int index)
    {
        ref readonly var command = ref commands[index];
        if (command.Kind >= DrawCommandKind.PushTransform)
        {
            if (command.Kind == DrawCommandKind.SetBlend)
                SetBlend(command.Blend);
            else if (_state.Apply(command))
                ApplyState();
            return;
        }

        if (command.Alpha <= 0 || _state.ShowsNothing)
            return;

        var canvas = _canvas;
        var rotated = command.Rotation != 0;
        if (rotated)
        {
            canvas.Save();
            canvas.RotateDegrees(command.Rotation, command.X, command.Y);
        }

        switch (command.Kind)
        {
            case DrawCommandKind.Image:
                DrawImage(canvas, command, list, index);
                break;
            case DrawCommandKind.Rectangle:
                DrawRectangle(canvas, command);
                break;
            case DrawCommandKind.Circle:
                DrawCircle(canvas, command);
                break;
            case DrawCommandKind.Text:
                DrawText(canvas, command);
                break;
            case DrawCommandKind.Ellipse:
                DrawEllipse(canvas, command);
                break;
            case DrawCommandKind.Line:
                if (SetStroke(command.Color, command.StrokeWidth, command.Alpha))
                    canvas.DrawLine(command.X, command.Y, command.EndX, command.EndY, _strokePaint);
                break;
            case DrawCommandKind.Polyline:
            case DrawCommandKind.Polygon:
                DrawPoints(canvas, command);
                break;
            case DrawCommandKind.TextBox:
                DrawTextBox(canvas, command);
                break;
        }

        if (rotated)
            canvas.Restore();
    }

    //Puts the pushed transforms and clips on the canvas, over the state it had when the list began
    private void ApplyState()
    {
        _canvas.RestoreToCount(_level);
        _canvas.Save();
        if (_state.HasClip)
            _canvas.ClipRect(_state.Clip);
        if (_state.HasTransform)
            _canvas.Concat(ToGfxMatrix(_state.Transform));
    }

    private static GfxMatrix ToGfxMatrix(in Matrix3x2 m) => new(m.M11, m.M21, m.M31, m.M12, m.M22, m.M32, 0, 0, 1);

    private void SetBlend(DrawBlendMode blend)
    {
        if (blend == _blend)
            return;

        _blend = blend;
        var mode = blend switch
        {
            DrawBlendMode.Additive => GfxBlendMode.Plus,
            DrawBlendMode.Multiply => GfxBlendMode.Multiply,
            _ => GfxBlendMode.SrcOver,
        };
        _imagePaint.BlendMode = mode;
        _fillPaint.BlendMode = mode;
        _strokePaint.BlendMode = mode;
        _textPaint.BlendMode = mode;
    }

    //The alpha of a color does not weaken a multiplication
    private GfxColor WithAlpha(GfxColor color, float alpha) =>
        _blend == DrawBlendMode.Multiply ? color.WithAlpha(255)
        : alpha >= 1f ? color
        : color.WithAlpha((byte)Math.Clamp(color.Alpha * alpha, 0f, 255f));

    private bool SetFill(GfxColor color, float alpha)
    {
        if (color.Alpha == 0)
            return false;

        _fillPaint.Color = WithAlpha(color, alpha);
        return true;
    }

    private bool SetStroke(GfxColor color, float width, float alpha)
    {
        if (color.Alpha == 0 || !(width > 0))
            return false;

        _strokePaint.Color = WithAlpha(color, alpha);
        _strokePaint.StrokeWidth = width;
        return true;
    }

    private static GfxRect BoxOf(in DrawCommand command) =>
        new(command.X - (command.Width / 2), command.Y - (command.Height / 2), command.X + (command.Width / 2),
            command.Y + (command.Height / 2));

    private void DrawImage(GfxCanvas canvas, in DrawCommand command, DrawListSnapshot list, int index)
    {
        var target = command.Target;
        var image = command.Image;
        var source = command.Source;
        float imageWidth, imageHeight;
        if (target is not null)
            (imageWidth, imageHeight) = (target.Width, target.Height);
        else if (source is { } part)
            (imageWidth, imageHeight) = (part.Width, part.Height);
        else if (image is not null)
            (imageWidth, imageHeight) = (image.Width, image.Height);
        else
            return;

        if (!(imageWidth > 0 && imageHeight > 0))
            return;

        GfxRect box;
        if (command.Fit == DrawImageFit.Stretch)
        {
            box = BoxOf(command);
        }
        else
        {
            var scale = Math.Min(command.Width / imageWidth, command.Height / imageHeight);
            var halfWidth = imageWidth * scale / 2f;
            var halfHeight = imageHeight * scale / 2f;
            box = new GfxRect(command.X - halfWidth, command.Y - halfHeight, command.X + halfWidth, command.Y + halfHeight);
        }

        var multiplies = _blend == DrawBlendMode.Multiply;
        _imagePaint.Color = multiplies ? GfxColors.White : GfxColors.White.WithAlpha((byte)(255 * command.Alpha));
        var tint = multiplies ? command.Color.WithAlpha(255) : command.Color;
        var tinted = tint != GfxColors.White;
        if (tinted)
            _imagePaint.ColorFilter = TintFor(tint);

        if (source is { } region)
            canvas.DrawImage(image!, region, box, _sampling, _imagePaint);
        else if (target is null)
            canvas.DrawImage(image!, box, _sampling, _imagePaint);
        else
            DrawTarget(canvas, target, list, index, box);

        if (tinted)
            _imagePaint.ColorFilter = null;
    }

    private void DrawTarget(GfxCanvas canvas, RenderTarget target, DrawListSnapshot list, int index, GfxRect box)
    {
        if (_openTargets.Count > 0 && ReferenceEquals(_openTargets[^1], target))
        {
            DrawListWarnings.Once("A render target was drawn into itself: that image is left out.");
            return;
        }

        GfxImage? wanted = null;
        if (_depth > 0)
        {
            //One that is not finished yet, further out: what it holds so far
            if (_openTargets.Contains(target))
                target.ShowDrawing();
        }
        else if (list.TryGetFixedPicture(index, out wanted) && wanted is null)
        {
            return;     //it held nothing then
        }

        target.DrawOn(canvas, wanted, box, _sampling, _imagePaint);
    }

    private void DrawRectangle(GfxCanvas canvas, in DrawCommand command)
    {
        var rect = BoxOf(command);
        if (SetFill(command.Color, command.Alpha))
            canvas.DrawRoundRect(rect, command.CornerRadius, command.CornerRadius, _fillPaint);
        if (SetStroke(command.StrokeColor, command.StrokeWidth, command.Alpha))
            canvas.DrawRoundRect(rect, command.CornerRadius, command.CornerRadius, _strokePaint);
    }

    private void DrawCircle(GfxCanvas canvas, in DrawCommand command)
    {
        var radius = command.Width / 2;
        if (SetFill(command.Color, command.Alpha))
            canvas.DrawCircle(command.X, command.Y, radius, _fillPaint);
        if (SetStroke(command.StrokeColor, command.StrokeWidth, command.Alpha))
            canvas.DrawCircle(command.X, command.Y, radius, _strokePaint);
    }

    private void DrawEllipse(GfxCanvas canvas, in DrawCommand command)
    {
        var box = BoxOf(command);
        if (SetFill(command.Color, command.Alpha))
            canvas.DrawOval(box, _fillPaint);
        if (SetStroke(command.StrokeColor, command.StrokeWidth, command.Alpha))
            canvas.DrawOval(box, _strokePaint);
    }

    private void DrawPoints(GfxCanvas canvas, in DrawCommand command)
    {
        var closed = command.Kind == DrawCommandKind.Polygon;
        _path.Reset();
        _path.AddPoly(command.Points, closed);
        using var path = _path.Detach();
        if (closed && SetFill(command.Color, command.Alpha))
            canvas.DrawPath(path, _fillPaint);
        if (SetStroke(closed ? command.StrokeColor : command.Color, command.StrokeWidth, command.Alpha))
            canvas.DrawPath(path, _strokePaint);
    }

    private void DrawText(GfxCanvas canvas, in DrawCommand command)
    {
        if (string.IsNullOrEmpty(command.Text) || command.Typeface == null || command.FontSize <= 0)
            return;

        var font = FontFor(command.Typeface, command.FontSize);
        var metrics = font.Metrics;
        var baseline = command.Y - ((metrics.Ascent + metrics.Descent) / 2f);
        _textPaint.Color = WithAlpha(command.Color, command.Alpha);
        canvas.DrawText(command.Text, command.X, baseline, command.TextAlign, font, _textPaint);
    }

    private void DrawTextBox(GfxCanvas canvas, in DrawCommand command)
    {
        var layout = command.TextBox;
        if (layout is null || layout.Size <= 0 || command.Color.Alpha == 0)
            return;

        var font = FontFor(layout.Typeface, layout.Size);
        _textPaint.Color = WithAlpha(command.Color, command.Alpha);
        var lines = layout.LineArray;
        for (var i = 0; i < lines.Length; i++)
        {
            if (layout.LineTexts[i].Length > 0)
                canvas.DrawText(layout.LineTexts[i], command.X + lines[i].X, command.Y + lines[i].Baseline, GfxTextAlign.Left,
                    font, _textPaint);
        }
    }

    //Painting is done by one thread at a time, so the font cache needs no lock; it is emptied when a game animates through many sizes
    private GfxFont FontFor(GfxTypeface typeface, float size)
    {
        var key = (typeface, size);
        if (_fonts.TryGetValue(key, out var font))
            return font;

        if (_fonts.Count >= MaxCachedFonts)
            ClearFonts();

        font = TextBoxLayout.NewFont(typeface, size);
        _fonts[key] = font;
        return font;
    }

    private GfxColorFilter TintFor(GfxColor tint)
    {
        if (_tints.TryGetValue(tint, out var filter))
            return filter;

        if (_tints.Count >= MaxCachedTints)
            ClearTints();

        filter = GfxColorFilter.CreateBlendMode(tint, GfxBlendMode.Modulate);
        _tints[tint] = filter;
        return filter;
    }

    private void ClearFonts()
    {
        foreach (var font in _fonts.Values)
            font.Dispose();

        _fonts.Clear();
    }

    private void ClearTints()
    {
        foreach (var filter in _tints.Values)
            filter.Dispose();

        _tints.Clear();
    }
}
