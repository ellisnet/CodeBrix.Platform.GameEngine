using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using CodeBrix.GameEngine.Rendering.Text;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.GameEngine.Drawing.Direct.DrawLists; //CodeBrix (not from Gondwana)

/// <summary>
/// A per-frame list of draw commands (images, rectangles, circles, ellipses, lines, polygons, text, boxes of text) and hit
/// regions, built by the game and handed to the renderer as a finished copy. Transforms, clips and blend modes apply to the
/// commands after them, and a part of a list can be drawn into a <see cref="RenderTarget"/>. A <see cref="DrawListDrawing"/> paints the last published copy.
/// </summary>
/// <remarks>
/// <para>
/// The frame loop is: <see cref="Clear"/>, add this frame's commands back to front, <see cref="Publish"/>. Publish
/// copies the commands into an immutable <see cref="DrawListSnapshot"/> and swaps it into <see cref="Published"/>
/// (latest wins). The render side only ever reads a published snapshot, never this builder, so a frame never shows
/// a half-built list, whatever thread builds it.
/// </para>
/// <para>
/// Threading: build (every method except <see cref="Published"/>) on ONE thread, normally the engine thread, for
/// example in <c>Engine.AfterBackgroundTasksExecute</c> or a fixed-step handler. <see cref="Published"/> may be read
/// from any thread.
/// </para>
/// <para>
/// Pictures and typefaces are resolved when a command is added, on the building thread: an asset key goes through
/// <see cref="Images"/>, a typeface key through <see cref="FontManager"/>. The commands then hold the
/// <see cref="GfxImage"/> and <see cref="GfxTypeface"/> themselves, which the caller keeps alive (do not dispose a
/// tilesheet or remove a font while a published list still uses it).
/// </para>
/// <para>
/// A command with a position, size or angle that is not finite is not added: it is counted in <see cref="SkippedCount"/> and logged once.
/// Every list starts without a transform or clip and with <see cref="DrawBlendMode.Alpha"/>. A pop without a push, and an
/// <see cref="EndTarget"/> without a <see cref="BeginTarget"/>, do nothing; what is still pushed or open at the end of the list
/// ends with it.
/// </para>
/// </remarks>
public sealed class DrawList
{
    private readonly List<DrawCommand> _commands;
    private readonly List<DrawHitRegion> _hitRegions = new();
    private DrawListSnapshot _published = DrawListSnapshot.Empty;
    private long _number;
    private long _skipped;
    private bool _namesTargets;

    //What is pushed now: for the hit regions. _states[0] is the list's own, the others belong to open render targets
    private readonly List<DrawListState> _states = new() { new DrawListState() };
    private int _openTargets;

    /// <summary>Creates an empty list.</summary>
    /// <param name="images">
    /// The picture library for asset-key image commands; pass one library to several lists to share it. Null
    /// creates a library for this list.
    /// </param>
    /// <param name="capacity">The initial command capacity.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="capacity"/> is negative.</exception>
    public DrawList(DrawImageLibrary? images = null, int capacity = 256)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(capacity);
        Images = images ?? new DrawImageLibrary();
        _commands = new List<DrawCommand>(capacity);
    }

    /// <summary>Gets the picture library used by <see cref="Image(string, string?, double, double, double, double, double, double, DrawImageFit, GfxColor?)"/>.</summary>
    public DrawImageLibrary Images { get; }

    /// <summary>Gets the commands added since the last <see cref="Clear"/> (the list being built, not the published one).</summary>
    public IReadOnlyList<DrawCommand> Commands => _commands;

    /// <summary>Gets the hit regions added since the last <see cref="Clear"/>.</summary>
    public IReadOnlyList<DrawHitRegion> HitRegions => _hitRegions;

    /// <summary>Gets the number of commands added since the last <see cref="Clear"/>.</summary>
    public int Count => _commands.Count;

    /// <summary>
    /// Gets how many commands and hit regions were left out so far because a number in them was not finite. <see cref="Clear"/>
    /// does not reset it.
    /// </summary>
    public long SkippedCount => _skipped;

    /// <summary>
    /// Gets the last published snapshot (<see cref="DrawListSnapshot.Empty"/> before the first publish). Safe to read
    /// from any thread; hit-test pointer input against it so the test matches what the player sees.
    /// </summary>
    public DrawListSnapshot Published => Volatile.Read(ref _published);

    /// <summary>Starts a new frame: removes every command and hit region. The published snapshot is unchanged.</summary>
    public void Clear()
    {
        _commands.Clear();
        _hitRegions.Clear();
        _states[0].Reset();
        _openTargets = 0;
        _namesTargets = false;
    }

    /// <summary>
    /// Copies the commands and hit regions into a new immutable snapshot, numbers it, and makes it the
    /// <see cref="Published"/> one. The builder keeps its contents (call <see cref="Clear"/> to start the next frame).
    /// </summary>
    /// <returns>The published snapshot.</returns>
    public DrawListSnapshot Publish()
    {
        var snapshot = new DrawListSnapshot(_commands.ToArray(), _hitRegions.ToArray(), ++_number, _namesTargets);
        Volatile.Write(ref _published, snapshot);
        return snapshot;
    }

    /// <summary>Adds a command made with the <see cref="DrawCommand"/> factories.</summary>
    /// <param name="command">The command.</param>
    /// <remarks>
    /// The commands that push, pop, begin and end count for the hit regions as the methods do. The numbers are not checked.
    /// </remarks>
    public void Add(in DrawCommand command)
    {
        _commands.Add(command);
        if (command.Target is not null)
            _namesTargets = true;
        if (command.Kind < DrawCommandKind.PushTransform)
            return;

        switch (command.Kind)
        {
            //A render target starts with nothing pushed, and what was pushed before is back at its end
            case DrawCommandKind.BeginTarget:
                _openTargets++;
                if (_states.Count == _openTargets)
                    _states.Add(new DrawListState());
                _states[_openTargets].Reset();
                break;
            case DrawCommandKind.EndTarget:
                _openTargets = Math.Max(0, _openTargets - 1);
                break;
            default:
                _states[_openTargets].Apply(command);
                break;
        }
    }

    /// <summary>Adds an image fitted into a box centred on a point. A null picture adds nothing.</summary>
    /// <param name="image">The picture, or null to skip.</param>
    /// <param name="x">The centre X.</param>
    /// <param name="y">The centre Y.</param>
    /// <param name="width">The box width.</param>
    /// <param name="height">The box height.</param>
    /// <param name="rotation">Clockwise degrees about the centre.</param>
    /// <param name="alpha">Opacity, 0 to 1.</param>
    /// <param name="fit">How the picture fills the box.</param>
    /// <param name="tint">A color the picture is multiplied by; null (the default) or white leaves it unchanged.</param>
    /// <returns><see langword="true"/> when a command was added.</returns>
    public bool Image(GfxImage? image, double x, double y, double width, double height, double rotation = 0, double alpha = 1,
        DrawImageFit fit = DrawImageFit.Contain, GfxColor? tint = null)
    {
        if (image == null || !AreFinite("image", x, y, width, height, rotation))
            return false;

        _commands.Add(DrawCommand.ForImage(image, x, y, width, height, rotation, alpha, fit, tint));
        return true;
    }

    /// <summary>Adds a part of a picture, fitted into a box centred on a point. A null picture adds nothing.</summary>
    /// <param name="image">The picture, or null to skip.</param>
    /// <param name="source">
    /// The part that is drawn, in the picture's pixels. Smooth scaling mixes the pixels beside the part into its edge: leave a gap
    /// between the pictures of one sheet.
    /// </param>
    /// <param name="x">The centre X.</param>
    /// <param name="y">The centre Y.</param>
    /// <param name="width">The box width.</param>
    /// <param name="height">The box height.</param>
    /// <param name="rotation">Clockwise degrees about the centre.</param>
    /// <param name="alpha">Opacity, 0 to 1.</param>
    /// <param name="fit">How the part fills the box.</param>
    /// <param name="tint">A color the picture is multiplied by; null (the default) or white leaves it unchanged.</param>
    /// <returns><see langword="true"/> when a command was added.</returns>
    public bool ImageRegion(GfxImage? image, GfxRect source, double x, double y, double width, double height, double rotation = 0,
        double alpha = 1, DrawImageFit fit = DrawImageFit.Contain, GfxColor? tint = null)
    {
        if (image == null || !AreFinite("image", x, y, width, height, rotation, source.Left, source.Top, source.Right, source.Bottom))
            return false;

        _commands.Add(DrawCommand.ForImageRegion(image, source, x, y, width, height, rotation, alpha, fit, tint));
        return true;
    }

    /// <summary>
    /// Adds a render target, shown like an image fitted into a box centred on a point. Within this list it shows what was drawn
    /// into the target before this command; what other lists or <see cref="RenderTarget.Draw"/> drew there, it shows as it is when
    /// the list is painted. A target that is still empty or was disposed draws nothing.
    /// </summary>
    /// <param name="target">The target.</param>
    /// <param name="x">The centre X.</param>
    /// <param name="y">The centre Y.</param>
    /// <param name="width">The box width.</param>
    /// <param name="height">The box height.</param>
    /// <param name="rotation">Clockwise degrees about the centre.</param>
    /// <param name="alpha">Opacity, 0 to 1.</param>
    /// <param name="fit">How the picture fills the box.</param>
    /// <param name="tint">A color the picture is multiplied by; null (the default) or white leaves it unchanged.</param>
    /// <returns><see langword="true"/> when a command was added.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="target"/> is null.</exception>
    public bool ImageTarget(RenderTarget target, double x, double y, double width, double height, double rotation = 0, double alpha = 1,
        DrawImageFit fit = DrawImageFit.Contain, GfxColor? tint = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (!AreFinite("image", x, y, width, height, rotation))
            return false;

        Add(DrawCommand.ForImageTarget(target, x, y, width, height, rotation, alpha, fit, tint));
        return true;
    }

    /// <summary>Adds a tilesheet frame fitted into a box centred on a point. A frame with no picture adds nothing.</summary>
    /// <param name="frame">The frame.</param>
    /// <param name="x">The centre X.</param>
    /// <param name="y">The centre Y.</param>
    /// <param name="width">The box width.</param>
    /// <param name="height">The box height.</param>
    /// <param name="rotation">Clockwise degrees about the centre.</param>
    /// <param name="alpha">Opacity, 0 to 1.</param>
    /// <param name="fit">How the picture fills the box.</param>
    /// <param name="tint">A color the picture is multiplied by; null (the default) or white leaves it unchanged.</param>
    /// <returns><see langword="true"/> when a command was added.</returns>
    public bool Image(Frame frame, double x, double y, double width, double height, double rotation = 0, double alpha = 1,
        DrawImageFit fit = DrawImageFit.Contain, GfxColor? tint = null) =>
        Image(frame.GfxImage, x, y, width, height, rotation, alpha, fit, tint);

    /// <summary>
    /// Adds a picture looked up by asset key and frame name through <see cref="Images"/>, fitted into a box centred on
    /// a point. A picture that cannot be found adds nothing (it is logged once and listed in
    /// <see cref="DrawImageLibrary.Missing"/>).
    /// </summary>
    /// <param name="assetKey">The tilesheet name or asset key.</param>
    /// <param name="frameName">The frame name, or null for a whole picture.</param>
    /// <param name="x">The centre X.</param>
    /// <param name="y">The centre Y.</param>
    /// <param name="width">The box width.</param>
    /// <param name="height">The box height.</param>
    /// <param name="rotation">Clockwise degrees about the centre.</param>
    /// <param name="alpha">Opacity, 0 to 1.</param>
    /// <param name="fit">How the picture fills the box.</param>
    /// <param name="tint">A color the picture is multiplied by; null (the default) or white leaves it unchanged.</param>
    /// <returns><see langword="true"/> when a command was added.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="assetKey"/> is null or whitespace.</exception>
    public bool Image(string assetKey, string? frameName, double x, double y, double width, double height, double rotation = 0,
        double alpha = 1, DrawImageFit fit = DrawImageFit.Contain, GfxColor? tint = null) =>
        Image(Images.Get(assetKey, frameName), x, y, width, height, rotation, alpha, fit, tint);

    /// <summary>Adds a rectangle centred on a point, filled and/or outlined.</summary>
    /// <param name="x">The centre X.</param>
    /// <param name="y">The centre Y.</param>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <param name="fill">The fill color; fully transparent for no fill.</param>
    /// <param name="stroke">The outline color; fully transparent (the default) for no outline.</param>
    /// <param name="strokeWidth">The outline width; 0 for no outline.</param>
    /// <param name="cornerRadius">The corner radius.</param>
    /// <param name="alpha">Opacity, 0 to 1.</param>
    /// <param name="rotation">Clockwise degrees about the centre.</param>
    public void Rectangle(double x, double y, double width, double height, GfxColor fill, GfxColor stroke = default,
        double strokeWidth = 0, double cornerRadius = 0, double alpha = 1, double rotation = 0)
    {
        if (AreFinite("rectangle", x, y, width, height, rotation))
            _commands.Add(DrawCommand.ForRectangle(x, y, width, height, fill, stroke, strokeWidth, cornerRadius, alpha, rotation));
    }

    /// <summary>Adds a rectangle given by its edges, filled and/or outlined.</summary>
    /// <param name="rect">The rectangle.</param>
    /// <param name="fill">The fill color; fully transparent for no fill.</param>
    /// <param name="stroke">The outline color; fully transparent (the default) for no outline.</param>
    /// <param name="strokeWidth">The outline width; 0 for no outline.</param>
    /// <param name="cornerRadius">The corner radius.</param>
    /// <param name="alpha">Opacity, 0 to 1.</param>
    public void Rectangle(GfxRect rect, GfxColor fill, GfxColor stroke = default, double strokeWidth = 0, double cornerRadius = 0,
        double alpha = 1) =>
        Rectangle(rect.MidX, rect.MidY, rect.Width, rect.Height, fill, stroke, strokeWidth, cornerRadius, alpha);

    /// <summary>Adds a circle centred on a point, filled and/or outlined.</summary>
    /// <param name="x">The centre X.</param>
    /// <param name="y">The centre Y.</param>
    /// <param name="radius">The radius.</param>
    /// <param name="fill">The fill color; fully transparent for no fill.</param>
    /// <param name="stroke">The outline color; fully transparent (the default) for no outline.</param>
    /// <param name="strokeWidth">The outline width; 0 for no outline.</param>
    /// <param name="alpha">Opacity, 0 to 1.</param>
    public void Circle(double x, double y, double radius, GfxColor fill, GfxColor stroke = default, double strokeWidth = 0,
        double alpha = 1)
    {
        if (AreFinite("circle", x, y, radius))
            _commands.Add(DrawCommand.ForCircle(x, y, radius, fill, stroke, strokeWidth, alpha));
    }

    /// <summary>Adds an ellipse centred on a point, filled and/or outlined.</summary>
    /// <param name="x">The centre X.</param>
    /// <param name="y">The centre Y.</param>
    /// <param name="width">The whole width.</param>
    /// <param name="height">The whole height.</param>
    /// <param name="fill">The fill color; fully transparent for no fill.</param>
    /// <param name="stroke">The outline color; fully transparent (the default) for no outline.</param>
    /// <param name="strokeWidth">The outline width; 0 for no outline.</param>
    /// <param name="alpha">Opacity, 0 to 1.</param>
    /// <param name="rotation">Clockwise degrees about the centre.</param>
    public void Ellipse(double x, double y, double width, double height, GfxColor fill, GfxColor stroke = default,
        double strokeWidth = 0, double alpha = 1, double rotation = 0)
    {
        if (AreFinite("ellipse", x, y, width, height, strokeWidth, alpha, rotation))
            _commands.Add(DrawCommand.ForEllipse(x, y, width, height, fill, stroke, strokeWidth, alpha, rotation));
    }

    /// <summary>Adds a straight line with square ends that do not reach beyond its two points.</summary>
    /// <param name="x1">The X of one end.</param>
    /// <param name="y1">The Y of one end.</param>
    /// <param name="x2">The X of the other end.</param>
    /// <param name="y2">The Y of the other end.</param>
    /// <param name="color">The color.</param>
    /// <param name="thickness">The thickness; 0 draws nothing.</param>
    /// <param name="alpha">Opacity, 0 to 1.</param>
    public void Line(double x1, double y1, double x2, double y2, GfxColor color, double thickness = 1, double alpha = 1)
    {
        if (AreFinite("line", x1, y1, x2, y2, thickness, alpha))
            _commands.Add(DrawCommand.ForLine(x1, y1, x2, y2, color, thickness, alpha));
    }

    /// <summary>Adds one open line through several points, its corners joined. Fewer than two points add nothing.</summary>
    /// <param name="points">The points in order; they are copied.</param>
    /// <param name="color">The color.</param>
    /// <param name="thickness">The thickness; 0 draws nothing.</param>
    /// <param name="alpha">Opacity, 0 to 1.</param>
    /// <returns><see langword="true"/> when a command was added.</returns>
    public bool Polyline(ReadOnlySpan<GfxPoint> points, GfxColor color, double thickness = 1, double alpha = 1)
    {
        if (points.Length < 2)
        {
            DrawListWarnings.Once("A polyline with fewer than two points was not drawn.");
            return false;
        }

        if (!AreFinite("polyline", points, thickness, alpha))
            return false;

        _commands.Add(DrawCommand.ForPolyline(points, color, thickness, alpha));
        return true;
    }

    /// <summary>
    /// Adds a polygon: any outline that does not cross itself, filled and/or outlined. Fewer than three points add nothing. For
    /// one whose points do not change, keep a <see cref="DrawCommand.ForPolygon"/> command and <see cref="Add"/> it: that copies
    /// nothing.
    /// </summary>
    /// <param name="points">
    /// The corners in order, clockwise or counter-clockwise; they are copied. The outline closes from the last back to the first.
    /// </param>
    /// <param name="fill">The fill color; fully transparent for no fill.</param>
    /// <param name="stroke">The outline color; fully transparent (the default) for no outline.</param>
    /// <param name="strokeWidth">The outline width, centred on the edge; 0 for no outline.</param>
    /// <param name="alpha">Opacity, 0 to 1.</param>
    /// <returns><see langword="true"/> when a command was added.</returns>
    public bool Polygon(ReadOnlySpan<GfxPoint> points, GfxColor fill, GfxColor stroke = default, double strokeWidth = 0,
        double alpha = 1)
    {
        if (points.Length < 3)
        {
            DrawListWarnings.Once("A polygon with fewer than three points was not drawn.");
            return false;
        }

        if (!AreFinite("polygon", points, strokeWidth, alpha))
            return false;

        _commands.Add(DrawCommand.ForPolygon(points, fill, stroke, strokeWidth, alpha));
        return true;
    }

    /// <summary>Adds one line of text in a typeface registered with <see cref="FontManager"/>.</summary>
    /// <param name="text">The text.</param>
    /// <param name="x">The anchor X: the left edge, centre or right edge of the line, as <paramref name="align"/> says.</param>
    /// <param name="y">The middle of the line.</param>
    /// <param name="typefaceKey">The <see cref="FontManager"/> key of the typeface.</param>
    /// <param name="size">The font size.</param>
    /// <param name="color">The text color.</param>
    /// <param name="align">Where <paramref name="x"/> sits on the line.</param>
    /// <param name="alpha">Opacity, 0 to 1.</param>
    /// <param name="rotation">Clockwise degrees about the anchor point.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="typefaceKey"/> is null or whitespace.</exception>
    /// <exception cref="KeyNotFoundException">Thrown when no font is registered under <paramref name="typefaceKey"/>.</exception>
    public void Text(string? text, double x, double y, string typefaceKey, double size, GfxColor color,
        GfxTextAlign align = GfxTextAlign.Center, double alpha = 1, double rotation = 0) =>
        Text(text, x, y, FontManager.Instance.Get(typefaceKey), size, color, align, alpha, rotation);

    /// <summary>Adds one line of text in a typeface the caller holds.</summary>
    /// <param name="text">The text.</param>
    /// <param name="x">The anchor X: the left edge, centre or right edge of the line, as <paramref name="align"/> says.</param>
    /// <param name="y">The middle of the line.</param>
    /// <param name="typeface">The typeface.</param>
    /// <param name="size">The font size.</param>
    /// <param name="color">The text color.</param>
    /// <param name="align">Where <paramref name="x"/> sits on the line.</param>
    /// <param name="alpha">Opacity, 0 to 1.</param>
    /// <param name="rotation">Clockwise degrees about the anchor point.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="typeface"/> is null.</exception>
    public void Text(string? text, double x, double y, GfxTypeface typeface, double size, GfxColor color,
        GfxTextAlign align = GfxTextAlign.Center, double alpha = 1, double rotation = 0)
    {
        ArgumentNullException.ThrowIfNull(typeface);
        if (AreFinite("text", x, y, size, rotation))
            _commands.Add(DrawCommand.ForText(text, x, y, typeface, size, color, align, alpha, rotation));
    }

    /// <summary>
    /// Adds a paragraph that wraps in a box of a given width, in a typeface registered with <see cref="FontManager"/>. See
    /// <see cref="TextBoxLayout"/> for how it is laid out.
    /// </summary>
    /// <param name="text">The text; a line break starts a new line.</param>
    /// <param name="x">The left edge of the box.</param>
    /// <param name="y">The top edge of the box (not the middle of a line, as for <c>Text</c>).</param>
    /// <param name="width">The width of the box.</param>
    /// <param name="typefaceKey">The <see cref="FontManager"/> key of the typeface.</param>
    /// <param name="size">The font size; the largest one when <paramref name="shrinkToFit"/> is given.</param>
    /// <param name="color">The text color.</param>
    /// <param name="align">How each line sits in the width.</param>
    /// <param name="alpha">Opacity, 0 to 1.</param>
    /// <param name="rotation">Clockwise degrees about the top-left corner of the box.</param>
    /// <param name="breakAnywhere">Whether a line may break between any two characters, for scripts written without spaces.</param>
    /// <param name="maxLines">The most lines; the rest of the text is cut. Null for no limit.</param>
    /// <param name="maxHeight">The most height; a line that would end below it is cut, with the rest. Null for no limit.</param>
    /// <param name="shrinkToFit">
    /// The smallest font size, to make the text as large as possible while all of it fits; null keeps the size as given.
    /// </param>
    /// <param name="lineSpacing">The distance between the lines, as a multiple of the font's own.</param>
    /// <returns>The layout: the lines, the height, whether the text was cut, and the bounds for a hit region.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="typefaceKey"/> is null or whitespace.</exception>
    /// <exception cref="KeyNotFoundException">Thrown when no font is registered under <paramref name="typefaceKey"/>.</exception>
    public TextBoxLayout TextBox(string? text, double x, double y, double width, string typefaceKey, double size, GfxColor color,
        GfxTextAlign align = GfxTextAlign.Left, double alpha = 1, double rotation = 0, bool breakAnywhere = false,
        int? maxLines = null, double? maxHeight = null, double? shrinkToFit = null, double lineSpacing = 1) =>
        TextBox(text, x, y, width, FontManager.Instance.Get(typefaceKey), size, color, align, alpha, rotation, breakAnywhere,
            maxLines, maxHeight, shrinkToFit, lineSpacing);

    /// <summary>
    /// Adds a paragraph that wraps in a box of a given width, in a typeface the caller holds. See <see cref="TextBoxLayout"/> for
    /// how it is laid out.
    /// </summary>
    /// <param name="text">The text; a line break starts a new line.</param>
    /// <param name="x">The left edge of the box.</param>
    /// <param name="y">The top edge of the box (not the middle of a line, as for <c>Text</c>).</param>
    /// <param name="width">The width of the box.</param>
    /// <param name="typeface">The typeface.</param>
    /// <param name="size">The font size; the largest one when <paramref name="shrinkToFit"/> is given.</param>
    /// <param name="color">The text color.</param>
    /// <param name="align">How each line sits in the width.</param>
    /// <param name="alpha">Opacity, 0 to 1.</param>
    /// <param name="rotation">Clockwise degrees about the top-left corner of the box.</param>
    /// <param name="breakAnywhere">Whether a line may break between any two characters, for scripts written without spaces.</param>
    /// <param name="maxLines">The most lines; the rest of the text is cut. Null for no limit.</param>
    /// <param name="maxHeight">The most height; a line that would end below it is cut, with the rest. Null for no limit.</param>
    /// <param name="shrinkToFit">
    /// The smallest font size, to make the text as large as possible while all of it fits; null keeps the size as given.
    /// </param>
    /// <param name="lineSpacing">The distance between the lines, as a multiple of the font's own.</param>
    /// <returns>The layout: the lines, the height, whether the text was cut, and the bounds for a hit region.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="typeface"/> is null.</exception>
    public TextBoxLayout TextBox(string? text, double x, double y, double width, GfxTypeface typeface, double size, GfxColor color,
        GfxTextAlign align = GfxTextAlign.Left, double alpha = 1, double rotation = 0, bool breakAnywhere = false,
        int? maxLines = null, double? maxHeight = null, double? shrinkToFit = null, double lineSpacing = 1)
    {
        var layout = TextBoxLayout.Create(text, width, typeface, size, align, breakAnywhere, maxLines, maxHeight, shrinkToFit,
            lineSpacing);
        if (AreFinite("text box", x, y, width, size, alpha, rotation, maxHeight ?? 0, shrinkToFit ?? 0, lineSpacing))
            _commands.Add(DrawCommand.ForTextBox(layout, x, y, color, alpha, rotation));
        return layout;
    }

    /// <summary>Adds a paragraph that was laid out before, see <see cref="TextBoxLayout"/>.</summary>
    /// <param name="layout">The layout.</param>
    /// <param name="x">The left edge of the box.</param>
    /// <param name="y">The top edge of the box.</param>
    /// <param name="color">The text color.</param>
    /// <param name="alpha">Opacity, 0 to 1.</param>
    /// <param name="rotation">Clockwise degrees about the top-left corner of the box.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="layout"/> is null.</exception>
    public void TextBox(TextBoxLayout layout, double x, double y, GfxColor color, double alpha = 1, double rotation = 0)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (AreFinite("text box", x, y, alpha, rotation))
            _commands.Add(DrawCommand.ForTextBox(layout, x, y, color, alpha, rotation));
    }

    /// <summary>
    /// Draws the commands after this one through a transform, until the matching <see cref="PopTransform"/>. It is applied before
    /// the transforms already pushed: the one pushed last is the innermost. Sizes, outlines and text are transformed too.
    /// </summary>
    /// <param name="transform">The transform, for example <c>Matrix3x2.CreateRotation(angle, centre)</c>.</param>
    public void PushTransform(Matrix3x2 transform) => Add(DrawCommand.PushTransform(transform));

    /// <summary>Undoes the last <see cref="PushTransform"/>. The clips stay.</summary>
    public void PopTransform() => Add(DrawCommand.PopTransform);

    /// <summary>
    /// Limits what the commands after this one draw to a rectangle, and to the clips already pushed, until the matching
    /// <see cref="PopClip"/>.
    /// </summary>
    /// <param name="clip">
    /// The rectangle, in the coordinates of the transforms pushed now. Under a rotation the clip is the upright box around it.
    /// </param>
    public void PushClip(GfxRect clip) => Add(DrawCommand.PushClip(clip));

    /// <summary>Undoes the last <see cref="PushClip"/>. The transforms stay.</summary>
    public void PopClip() => Add(DrawCommand.PopClip);

    /// <summary>
    /// Sets how the commands after this one are blended with what is under them, until the next call or the end of the list or
    /// render target.
    /// </summary>
    /// <param name="blend">The blend mode.</param>
    public void SetBlend(DrawBlendMode blend) => Add(DrawCommand.SetBlend(blend));

    /// <summary>
    /// Draws the commands after this one into a render target, up to the matching <see cref="EndTarget"/>. They are in the
    /// target's pixels and start with no transform, no clip and <see cref="DrawBlendMode.Alpha"/>. A part for another target may
    /// stand inside. This happens once for each published list, when a <see cref="DrawListDrawing"/> takes it, and before
    /// anything of that frame is drawn on the screen. A disposed target leaves the part out.
    /// </summary>
    /// <param name="target">The target.</param>
    /// <param name="clear">The color the target is cleared to first, or null to draw over what it holds.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="target"/> is null.</exception>
    public void BeginTarget(RenderTarget target, GfxColor? clear) => Add(DrawCommand.BeginTarget(target, clear));

    /// <summary>
    /// Ends the last <see cref="BeginTarget"/>. The transforms, clips and blend mode from before it are back.
    /// </summary>
    public void EndTarget() => Add(DrawCommand.EndTarget);

    /// <summary>
    /// Adds a hit region (it draws nothing) centred on a point, for pointer tests against <see cref="Published"/>. It follows
    /// what is pushed now: it is the upright box around the transformed rectangle, cut to the clips, so that it answers only
    /// where it can be seen; one that is clipped away is not added. Inside a render target nothing can be hit: a region there is
    /// not added (and that is logged once). Add it where the target is shown.
    /// </summary>
    /// <param name="x">The centre X.</param>
    /// <param name="y">The centre Y.</param>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <param name="id">What the region stands for (a button name, a link, ...).</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="id"/> is null.</exception>
    public void HitRegion(double x, double y, double width, double height, string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (!AreFinite("hit region", x, y, width, height))
            return;

        if (_openTargets > 0)
        {
            DrawListWarnings.Once("A hit region was added inside a render target, where nothing can be hit: it is left out.");
            return;
        }

        var region = new DrawHitRegion((float)x, (float)y, (float)width, (float)height, id);
        var state = _states[0];
        if (state.HasTransform || state.HasClip)
        {
            var bounds = state.BoundsOf(new GfxRect(region.X - (region.Width / 2), region.Y - (region.Height / 2),
                region.X + (region.Width / 2), region.Y + (region.Height / 2)));
            if (state.HasClip)
            {
                bounds = state.CutToClip(bounds);
                if (DrawListState.IsNothing(bounds))
                    return;
            }

            region = new DrawHitRegion(bounds.MidX, bounds.MidY, bounds.Width, bounds.Height, id);
        }

        _hitRegions.Add(region);
    }

    /// <summary>
    /// Adds a hit region given by its edges, for example the <see cref="TextBoxLayout.Bounds"/> of a text box. Otherwise as the
    /// other overload.
    /// </summary>
    /// <param name="rect">The rectangle.</param>
    /// <param name="id">What the region stands for (a button name, a link, ...).</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="id"/> is null.</exception>
    public void HitRegion(GfxRect rect, string id) => HitRegion(rect.MidX, rect.MidY, rect.Width, rect.Height, id);

    private bool AreFinite(string what, params ReadOnlySpan<double> numbers)
    {
        foreach (var number in numbers)
        {
            //A number too large for a float would be infinite there
            if (!float.IsFinite((float)number))
                return Refuse(what);
        }

        return true;
    }

    private bool AreFinite(string what, ReadOnlySpan<GfxPoint> points, double width, double alpha)
    {
        foreach (var point in points)
        {
            if (!float.IsFinite(point.X) || !float.IsFinite(point.Y))
                return Refuse(what);
        }

        return AreFinite(what, width, alpha);
    }

    private bool Refuse(string what)
    {
        _skipped++;
        DrawListWarnings.Once($"A draw list command ({what}) with a number that is not finite was not drawn.");
        return false;
    }
}
