using System;
using System.Numerics;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.GameEngine.Drawing.Direct.DrawLists; //CodeBrix (not from Gondwana)

/// <summary>
/// One instruction on a <see cref="DrawList"/>: a shape (an image, a rectangle, a circle, an ellipse, a line, a polyline, a
/// polygon, a line of text or a box of text) with its position, size, rotation and opacity, or a change of how the
/// commands after it are drawn (a transform, a clip, a blend mode, a render target). A command holds only values and
/// references to objects that do not change (the <see cref="GfxImage"/>, the <see cref="GfxTypeface"/> and the
/// <see cref="TextBoxLayout"/> were resolved when it was made), so a published list can be drawn on another thread while
/// the next one is being built. The one exception is a <see cref="RenderTarget"/>, whose picture is meant to change.
/// </summary>
/// <remarks>
/// Positions are the centre of the shape (images, rectangles, circles, ellipses), the anchor point of a text line, the
/// top-left corner of a text box or the points of a line or polygon, in the coordinates of the drawing that paints the
/// list: world pixels for a scene-layer drawing, screen pixels for a view drawing, the target's pixels between
/// <see cref="BeginTarget"/> and <see cref="EndTarget"/>. Rotation is clockwise degrees about that point. Create commands
/// with the static factories here or with the matching <see cref="DrawList"/> methods. A property that a kind does not use
/// has no meaning there.
/// </remarks>
public readonly struct DrawCommand
{
    //A list copies its commands at every publish, so the struct stays small: what only one kind needs shares a field.
    private readonly object? _resource;     // GfxImage, RenderTarget, GfxPoint[] or TextBoxLayout
    private readonly float _width;
    private readonly float _height;
    private readonly int _option;           // DrawImageFit (and HasSource), DrawBlendMode, or 1 for a target that is cleared

    private const int HasSource = 0x100;    // The part of an image is in StrokeWidth, CornerRadius, FontSize and StrokeColor

    private DrawCommand(DrawCommandKind kind, float x, float y, float width, float height, float rotation, float alpha,
        object? resource = null, int option = 0, GfxColor color = default, GfxColor strokeColor = default,
        float strokeWidth = 0, float cornerRadius = 0, string? text = null, GfxTypeface? typeface = null, float fontSize = 0,
        GfxTextAlign textAlign = GfxTextAlign.Center)
    {
        Kind = kind;
        X = x;
        Y = y;
        _width = width;
        _height = height;
        Rotation = rotation;
        Alpha = alpha;
        _resource = resource;
        _option = option;
        Color = color;
        StrokeColor = strokeColor;
        StrokeWidth = strokeWidth;
        CornerRadius = cornerRadius;
        Text = text;
        Typeface = typeface;
        FontSize = fontSize;
        TextAlign = textAlign;
    }

    /// <summary>Gets what the command draws.</summary>
    public DrawCommandKind Kind { get; }

    /// <summary>
    /// Gets the centre X (images, rectangles, circles, ellipses), the anchor X of a text line, the left edge of a text box or
    /// the X of a line's first end.
    /// </summary>
    public float X { get; }

    /// <summary>
    /// Gets the centre Y (images, rectangles, circles, ellipses), the middle of a text line, the top edge of a text box or the
    /// Y of a line's first end.
    /// </summary>
    public float Y { get; }

    /// <summary>
    /// Gets the box width (images, rectangles, ellipses, text boxes) or the diameter (circles); 0 for the other kinds.
    /// </summary>
    public float Width => HasBox(Kind) ? _width : 0f;

    /// <summary>
    /// Gets the box height (images, rectangles, ellipses), the height of the text in a text box or the diameter (circles); 0
    /// for the other kinds.
    /// </summary>
    public float Height => HasBox(Kind) ? _height : 0f;

    /// <summary>Gets the X of a line's second end; 0 for the other kinds.</summary>
    public float EndX => Kind == DrawCommandKind.Line ? _width : 0f;

    /// <summary>Gets the Y of a line's second end; 0 for the other kinds.</summary>
    public float EndY => Kind == DrawCommandKind.Line ? _height : 0f;

    /// <summary>Gets the clockwise rotation in degrees about (<see cref="X"/>, <see cref="Y"/>).</summary>
    public float Rotation { get; }

    /// <summary>Gets the opacity, 0 to 1, applied on top of the colors' own alpha.</summary>
    public float Alpha { get; }

    /// <summary>
    /// Gets the picture of an image command; <see langword="null"/> for the other kinds and for an image command that shows a
    /// render target (see <see cref="Target"/>).
    /// </summary>
    public GfxImage? Image => _resource as GfxImage;

    /// <summary>
    /// Gets the render target that an image command shows or that a <see cref="DrawCommandKind.BeginTarget"/> command draws
    /// into; otherwise <see langword="null"/>.
    /// </summary>
    public RenderTarget? Target => _resource as RenderTarget;

    /// <summary>Gets the points of a polyline or polygon; empty for the other kinds.</summary>
    public ReadOnlySpan<GfxPoint> Points => _resource as GfxPoint[];

    /// <summary>Gets the finished layout of a text box; <see langword="null"/> for the other kinds.</summary>
    public TextBoxLayout? TextBox => _resource as TextBoxLayout;

    /// <summary>Gets how an image command fills its box.</summary>
    public DrawImageFit Fit => Kind == DrawCommandKind.Image
        ? (DrawImageFit)(_option & ~HasSource)
        : DrawImageFit.Contain;

    /// <summary>
    /// Gets the part of the picture that an image command draws, in the picture's pixels; <see langword="null"/> for the whole
    /// picture.
    /// </summary>
    public GfxRect? Source => Kind == DrawCommandKind.Image && (_option & HasSource) != 0
        ? new GfxRect(StrokeWidth, CornerRadius, FontSize, BitConverter.UInt32BitsToSingle((uint)StrokeColor))
        : null;

    /// <summary>Gets the blend mode that a <see cref="DrawCommandKind.SetBlend"/> command sets.</summary>
    public DrawBlendMode Blend => Kind == DrawCommandKind.SetBlend ? (DrawBlendMode)_option : DrawBlendMode.Alpha;

    /// <summary>Gets the transform of a <see cref="DrawCommandKind.PushTransform"/> command; otherwise the identity.</summary>
    public Matrix3x2 Transform => Kind == DrawCommandKind.PushTransform
        ? new Matrix3x2(_width, StrokeWidth, CornerRadius, _height, X, Y)
        : Matrix3x2.Identity;

    /// <summary>Gets the rectangle of a <see cref="DrawCommandKind.PushClip"/> command; otherwise an empty one.</summary>
    public GfxRect Clip => Kind == DrawCommandKind.PushClip ? new GfxRect(X, Y, _width, _height) : GfxRect.Empty;

    /// <summary>
    /// Gets the color a <see cref="DrawCommandKind.BeginTarget"/> command clears its target to, or <see langword="null"/> when
    /// the target keeps what it holds.
    /// </summary>
    public GfxColor? ClearColor => Kind == DrawCommandKind.BeginTarget && _option != 0 ? Color : null;

    /// <summary>
    /// Gets the fill color (rectangles, circles, ellipses, polygons), the color of a line, polyline or text, or the color an
    /// image is multiplied by (white leaves it unchanged). A fully transparent fill draws no fill.
    /// </summary>
    public GfxColor Color { get; }

    /// <summary>Gets the outline color (rectangles, circles, ellipses, polygons). A fully transparent color draws no outline.</summary>
    public GfxColor StrokeColor { get; }

    /// <summary>
    /// Gets the outline width (rectangles, circles, ellipses, polygons) or the thickness of a line or polyline; 0 draws no
    /// outline or line.
    /// </summary>
    public float StrokeWidth { get; }

    /// <summary>Gets the corner radius of a rectangle.</summary>
    public float CornerRadius { get; }

    /// <summary>Gets the text of a text or text box command; <see langword="null"/> for the other kinds.</summary>
    public string? Text { get; }

    /// <summary>Gets the typeface of a text or text box command; <see langword="null"/> for the other kinds.</summary>
    public GfxTypeface? Typeface { get; }

    /// <summary>Gets the font size of a text command, or the size a text box was laid out at.</summary>
    public float FontSize { get; }

    /// <summary>Gets where <see cref="X"/> sits on a text line: its left edge, centre or right edge. In a text box: how each line sits in the width.</summary>
    public GfxTextAlign TextAlign { get; }

    /// <summary>Creates an image command: a picture fitted into a box centred on a point.</summary>
    /// <param name="image">The picture. It stays owned by the caller and must outlive every list that uses it.</param>
    /// <param name="x">The centre X.</param>
    /// <param name="y">The centre Y.</param>
    /// <param name="width">The box width.</param>
    /// <param name="height">The box height.</param>
    /// <param name="rotation">Clockwise degrees about the centre.</param>
    /// <param name="alpha">Opacity, 0 to 1 (clamped).</param>
    /// <param name="fit">How the picture fills the box.</param>
    /// <param name="tint">A color the picture is multiplied by; null (the default) or white leaves it unchanged.</param>
    /// <returns>The command.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="image"/> is null.</exception>
    public static DrawCommand ForImage(GfxImage image, double x, double y, double width, double height, double rotation = 0,
        double alpha = 1, DrawImageFit fit = DrawImageFit.Contain, GfxColor? tint = null)
    {
        ArgumentNullException.ThrowIfNull(image);
        return new DrawCommand(DrawCommandKind.Image, (float)x, (float)y, (float)width, (float)height, (float)rotation,
            Clamp01(alpha), image, (int)fit, tint ?? GfxColors.White);
    }

    /// <summary>Creates an image command for a part of a picture, fitted into a box centred on a point.</summary>
    /// <param name="image">The picture. It stays owned by the caller and must outlive every list that uses it.</param>
    /// <param name="source">
    /// The part that is drawn, in the picture's pixels. Smooth scaling mixes the pixels beside the part into its edge: leave a gap
    /// between the pictures of one sheet.
    /// </param>
    /// <param name="x">The centre X.</param>
    /// <param name="y">The centre Y.</param>
    /// <param name="width">The box width.</param>
    /// <param name="height">The box height.</param>
    /// <param name="rotation">Clockwise degrees about the centre.</param>
    /// <param name="alpha">Opacity, 0 to 1 (clamped).</param>
    /// <param name="fit">How the part fills the box.</param>
    /// <param name="tint">A color the picture is multiplied by; null (the default) or white leaves it unchanged.</param>
    /// <returns>The command.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="image"/> is null.</exception>
    public static DrawCommand ForImageRegion(GfxImage image, GfxRect source, double x, double y, double width, double height,
        double rotation = 0, double alpha = 1, DrawImageFit fit = DrawImageFit.Contain, GfxColor? tint = null)
    {
        ArgumentNullException.ThrowIfNull(image);
        return new DrawCommand(DrawCommandKind.Image, (float)x, (float)y, (float)width, (float)height, (float)rotation,
            Clamp01(alpha), image, (int)fit | HasSource, tint ?? GfxColors.White,
            strokeColor: new GfxColor(BitConverter.SingleToUInt32Bits(source.Bottom)), strokeWidth: source.Left,
            cornerRadius: source.Top, fontSize: source.Right);
    }

    /// <summary>
    /// Creates an image command that shows a render target: the picture it holds when the list is painted, fitted into a box
    /// centred on a point.
    /// </summary>
    /// <param name="target">The target. It stays owned by the caller; once disposed it draws nothing.</param>
    /// <param name="x">The centre X.</param>
    /// <param name="y">The centre Y.</param>
    /// <param name="width">The box width.</param>
    /// <param name="height">The box height.</param>
    /// <param name="rotation">Clockwise degrees about the centre.</param>
    /// <param name="alpha">Opacity, 0 to 1 (clamped).</param>
    /// <param name="fit">How the picture fills the box.</param>
    /// <param name="tint">A color the picture is multiplied by; null (the default) or white leaves it unchanged.</param>
    /// <returns>The command.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="target"/> is null.</exception>
    public static DrawCommand ForImageTarget(RenderTarget target, double x, double y, double width, double height, double rotation = 0,
        double alpha = 1, DrawImageFit fit = DrawImageFit.Contain, GfxColor? tint = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        return new DrawCommand(DrawCommandKind.Image, (float)x, (float)y, (float)width, (float)height, (float)rotation,
            Clamp01(alpha), target, (int)fit, tint ?? GfxColors.White);
    }

    /// <summary>Creates a rectangle command: a rectangle centred on a point, filled and/or outlined.</summary>
    /// <param name="x">The centre X.</param>
    /// <param name="y">The centre Y.</param>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <param name="fill">The fill color; fully transparent (the default of <see cref="GfxColor"/>) for no fill.</param>
    /// <param name="stroke">The outline color; fully transparent for no outline.</param>
    /// <param name="strokeWidth">The outline width; 0 for no outline.</param>
    /// <param name="cornerRadius">The corner radius.</param>
    /// <param name="alpha">Opacity, 0 to 1 (clamped).</param>
    /// <param name="rotation">Clockwise degrees about the centre.</param>
    /// <returns>The command.</returns>
    public static DrawCommand ForRectangle(double x, double y, double width, double height, GfxColor fill,
        GfxColor stroke = default, double strokeWidth = 0, double cornerRadius = 0, double alpha = 1, double rotation = 0) =>
        new(DrawCommandKind.Rectangle, (float)x, (float)y, (float)width, (float)height, (float)rotation, Clamp01(alpha),
            color: fill, strokeColor: stroke, strokeWidth: (float)Math.Max(0, strokeWidth),
            cornerRadius: (float)Math.Max(0, cornerRadius));

    /// <summary>Creates a circle command: a circle centred on a point, filled and/or outlined.</summary>
    /// <param name="x">The centre X.</param>
    /// <param name="y">The centre Y.</param>
    /// <param name="radius">The radius.</param>
    /// <param name="fill">The fill color; fully transparent for no fill.</param>
    /// <param name="stroke">The outline color; fully transparent (the default) for no outline.</param>
    /// <param name="strokeWidth">The outline width; 0 for no outline.</param>
    /// <param name="alpha">Opacity, 0 to 1 (clamped).</param>
    /// <returns>The command.</returns>
    public static DrawCommand ForCircle(double x, double y, double radius, GfxColor fill, GfxColor stroke = default,
        double strokeWidth = 0, double alpha = 1)
    {
        var diameter = (float)Math.Max(0, radius * 2);
        return new DrawCommand(DrawCommandKind.Circle, (float)x, (float)y, diameter, diameter, 0, Clamp01(alpha),
            color: fill, strokeColor: stroke, strokeWidth: (float)Math.Max(0, strokeWidth));
    }

    /// <summary>Creates a text command: one line of text anchored at a point.</summary>
    /// <param name="text">The text (drawn on one line; line breaks are not interpreted).</param>
    /// <param name="x">The anchor X: the left edge, centre or right edge of the line, as <paramref name="align"/> says.</param>
    /// <param name="y">The middle of the line (half way between the font's ascent and descent).</param>
    /// <param name="typeface">The typeface. It stays owned by the caller (normally <c>FontManager</c>).</param>
    /// <param name="size">The font size.</param>
    /// <param name="color">The text color.</param>
    /// <param name="align">Where <paramref name="x"/> sits on the line.</param>
    /// <param name="alpha">Opacity, 0 to 1 (clamped).</param>
    /// <param name="rotation">Clockwise degrees about the anchor point.</param>
    /// <returns>The command.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="typeface"/> is null.</exception>
    public static DrawCommand ForText(string? text, double x, double y, GfxTypeface typeface, double size, GfxColor color,
        GfxTextAlign align = GfxTextAlign.Center, double alpha = 1, double rotation = 0)
    {
        ArgumentNullException.ThrowIfNull(typeface);
        return new DrawCommand(DrawCommandKind.Text, (float)x, (float)y, 0, 0, (float)rotation, Clamp01(alpha),
            color: color, text: text ?? string.Empty, typeface: typeface, fontSize: (float)Math.Max(0, size), textAlign: align);
    }

    /// <summary>Creates an ellipse command: an ellipse centred on a point, filled and/or outlined.</summary>
    /// <param name="x">The centre X.</param>
    /// <param name="y">The centre Y.</param>
    /// <param name="width">The whole width.</param>
    /// <param name="height">The whole height.</param>
    /// <param name="fill">The fill color; fully transparent for no fill.</param>
    /// <param name="stroke">The outline color; fully transparent (the default) for no outline.</param>
    /// <param name="strokeWidth">The outline width; 0 for no outline.</param>
    /// <param name="alpha">Opacity, 0 to 1 (clamped).</param>
    /// <param name="rotation">Clockwise degrees about the centre.</param>
    /// <returns>The command.</returns>
    public static DrawCommand ForEllipse(double x, double y, double width, double height, GfxColor fill,
        GfxColor stroke = default, double strokeWidth = 0, double alpha = 1, double rotation = 0) =>
        new(DrawCommandKind.Ellipse, (float)x, (float)y, (float)Math.Max(0, width), (float)Math.Max(0, height), (float)rotation,
            Clamp01(alpha), color: fill, strokeColor: stroke, strokeWidth: (float)Math.Max(0, strokeWidth));

    /// <summary>Creates a line command: a straight line with square ends that do not reach beyond its two points.</summary>
    /// <param name="x1">The X of one end.</param>
    /// <param name="y1">The Y of one end.</param>
    /// <param name="x2">The X of the other end.</param>
    /// <param name="y2">The Y of the other end.</param>
    /// <param name="color">The color.</param>
    /// <param name="thickness">The thickness; 0 draws nothing.</param>
    /// <param name="alpha">Opacity, 0 to 1 (clamped).</param>
    /// <returns>The command.</returns>
    public static DrawCommand ForLine(double x1, double y1, double x2, double y2, GfxColor color, double thickness = 1,
        double alpha = 1) =>
        new(DrawCommandKind.Line, (float)x1, (float)y1, (float)x2, (float)y2, 0, Clamp01(alpha), color: color,
            strokeWidth: (float)Math.Max(0, thickness));

    /// <summary>Creates a polyline command: one open line through several points, its corners joined.</summary>
    /// <param name="points">The points in order, at least two; they are copied.</param>
    /// <param name="color">The color.</param>
    /// <param name="thickness">The thickness; 0 draws nothing.</param>
    /// <param name="alpha">Opacity, 0 to 1 (clamped).</param>
    /// <returns>The command. Keep it and add it every frame when the points do not change: that copies nothing.</returns>
    /// <exception cref="ArgumentException">Thrown when there are fewer than two points.</exception>
    public static DrawCommand ForPolyline(ReadOnlySpan<GfxPoint> points, GfxColor color, double thickness = 1, double alpha = 1)
    {
        if (points.Length < 2)
            throw new ArgumentException("A polyline needs at least two points.", nameof(points));

        return new DrawCommand(DrawCommandKind.Polyline, 0, 0, 0, 0, 0, Clamp01(alpha), points.ToArray(), color: color,
            strokeWidth: (float)Math.Max(0, thickness));
    }

    /// <summary>
    /// Creates a polygon command: any outline that does not cross itself (a triangle, a diamond, a star, an L), filled and/or
    /// outlined.
    /// </summary>
    /// <param name="points">
    /// The corners in order, clockwise or counter-clockwise, at least three; they are copied. The outline closes from the last
    /// back to the first.
    /// </param>
    /// <param name="fill">The fill color; fully transparent for no fill.</param>
    /// <param name="stroke">The outline color; fully transparent (the default) for no outline.</param>
    /// <param name="strokeWidth">The outline width, centred on the edge; 0 for no outline.</param>
    /// <param name="alpha">Opacity, 0 to 1 (clamped).</param>
    /// <returns>The command. Keep it and add it every frame when the points do not change: that copies nothing.</returns>
    /// <exception cref="ArgumentException">Thrown when there are fewer than three points.</exception>
    public static DrawCommand ForPolygon(ReadOnlySpan<GfxPoint> points, GfxColor fill, GfxColor stroke = default,
        double strokeWidth = 0, double alpha = 1)
    {
        if (points.Length < 3)
            throw new ArgumentException("A polygon needs at least three points.", nameof(points));

        return new DrawCommand(DrawCommandKind.Polygon, 0, 0, 0, 0, 0, Clamp01(alpha), points.ToArray(), color: fill,
            strokeColor: stroke, strokeWidth: (float)Math.Max(0, strokeWidth));
    }

    /// <summary>Creates a text box command: a paragraph that was laid out in a box.</summary>
    /// <param name="layout">The finished layout, see <see cref="TextBoxLayout.Create(string?, double, GfxTypeface, double, GfxTextAlign, bool, int?, double?, double?, double)"/>.</param>
    /// <param name="x">The left edge of the box.</param>
    /// <param name="y">The top edge of the box.</param>
    /// <param name="color">The text color.</param>
    /// <param name="alpha">Opacity, 0 to 1 (clamped).</param>
    /// <param name="rotation">Clockwise degrees about the top-left corner.</param>
    /// <returns>The command.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="layout"/> is null.</exception>
    public static DrawCommand ForTextBox(TextBoxLayout layout, double x, double y, GfxColor color, double alpha = 1,
        double rotation = 0)
    {
        ArgumentNullException.ThrowIfNull(layout);
        return new DrawCommand(DrawCommandKind.TextBox, (float)x, (float)y, layout.Width, layout.Height, (float)rotation,
            Clamp01(alpha), layout, color: color, text: layout.Text, typeface: layout.Typeface, fontSize: layout.Size,
            textAlign: layout.Align);
    }

    /// <summary>
    /// Creates a command that draws the commands after it through a transform. It is applied before the transforms already
    /// pushed: the one pushed last is the innermost.
    /// </summary>
    /// <param name="transform">The transform.</param>
    /// <returns>The command.</returns>
    public static DrawCommand PushTransform(Matrix3x2 transform) =>
        new(DrawCommandKind.PushTransform, transform.M31, transform.M32, transform.M11, transform.M22, 0, 1,
            strokeWidth: transform.M12, cornerRadius: transform.M21);

    /// <summary>Gets the command that undoes the last <see cref="PushTransform"/>; without one it does nothing.</summary>
    public static DrawCommand PopTransform => new(DrawCommandKind.PopTransform, 0, 0, 0, 0, 0, 1);

    /// <summary>
    /// Creates a command that limits what the commands after it draw to a rectangle, and to the clips already pushed. The
    /// rectangle is in the coordinates of the transforms pushed at that moment; under a rotation the clip is the upright box
    /// around it.
    /// </summary>
    /// <param name="clip">The rectangle.</param>
    /// <returns>The command.</returns>
    public static DrawCommand PushClip(GfxRect clip) =>
        new(DrawCommandKind.PushClip, clip.Left, clip.Top, clip.Right, clip.Bottom, 0, 1);

    /// <summary>Gets the command that undoes the last <see cref="PushClip"/>; without one it does nothing.</summary>
    public static DrawCommand PopClip => new(DrawCommandKind.PopClip, 0, 0, 0, 0, 0, 1);

    /// <summary>
    /// Creates a command that sets how the commands after it are blended with what is under them, until the next one or the end
    /// of the list or render target.
    /// </summary>
    /// <param name="blend">The blend mode.</param>
    /// <returns>The command.</returns>
    public static DrawCommand SetBlend(DrawBlendMode blend) =>
        new(DrawCommandKind.SetBlend, 0, 0, 0, 0, 0, 1, option: (int)blend);

    /// <summary>
    /// Creates a command that draws the commands after it into a render target, up to the matching <see cref="EndTarget"/>.
    /// They are in the target's pixels and start with no transform, no clip and <see cref="DrawBlendMode.Alpha"/>.
    /// </summary>
    /// <param name="target">The target.</param>
    /// <param name="clear">The color the target is cleared to first, or null to draw over what it holds.</param>
    /// <returns>The command.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="target"/> is null.</exception>
    public static DrawCommand BeginTarget(RenderTarget target, GfxColor? clear)
    {
        ArgumentNullException.ThrowIfNull(target);
        return new DrawCommand(DrawCommandKind.BeginTarget, 0, 0, 0, 0, 0, 1, target, clear.HasValue ? 1 : 0,
            clear.GetValueOrDefault());
    }

    /// <summary>
    /// Gets the command that ends the last <see cref="BeginTarget"/>: the transforms, clips and blend mode from before it are
    /// back. Without one it does nothing.
    /// </summary>
    public static DrawCommand EndTarget => new(DrawCommandKind.EndTarget, 0, 0, 0, 0, 0, 1);

    private static bool HasBox(DrawCommandKind kind) =>
        kind <= DrawCommandKind.Circle || kind == DrawCommandKind.Ellipse || kind == DrawCommandKind.TextBox;

    private static float Clamp01(double value) => value > 0 ? (value < 1 ? (float)value : 1f) : 0f;
}
