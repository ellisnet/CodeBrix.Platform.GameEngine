using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.GameEngine.Drawing.Direct.DrawLists; //CodeBrix (not from Gondwana)

/// <summary>
/// A finished, published copy of a <see cref="DrawList"/>: its commands (back to front) and hit regions. It never
/// changes after it is made, so the render side can draw it on any thread while the game builds the next one. Only the
/// pictures of the render targets it names change.
/// </summary>
public sealed class DrawListSnapshot
{
    private readonly DrawCommand[] _commands;
    private readonly DrawHitRegion[] _hitRegions;
    private readonly Lock? _targetGate;
    private Dictionary<int, GfxImage?>? _fixedPictures;
    private volatile bool _targetsAreDrawn;

    /// <summary>An empty snapshot (number 0): what a list publishes before its first <see cref="DrawList.Publish"/>.</summary>
    public static readonly DrawListSnapshot Empty = new(Array.Empty<DrawCommand>(), Array.Empty<DrawHitRegion>(), 0);

    /// <summary>
    /// Creates a snapshot from commands and hit regions, copying both, so the snapshot stays unchanged whatever the
    /// caller does with its collections afterwards.
    /// </summary>
    /// <param name="commands">The commands, back to front.</param>
    /// <param name="hitRegions">The hit regions, back to front (the last one wins a <see cref="HitTest"/>); null for none.</param>
    /// <param name="number">A frame number for the caller's own bookkeeping.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="commands"/> is null.</exception>
    public DrawListSnapshot(IEnumerable<DrawCommand> commands, IEnumerable<DrawHitRegion>? hitRegions = null, long number = 0)
        : this(
            (commands ?? throw new ArgumentNullException(nameof(commands))).ToArray(),
            hitRegions?.ToArray() ?? Array.Empty<DrawHitRegion>(),
            number,
            null)
    {
    }

    //The arrays are owned by the new snapshot (never shared with a builder). namesTargets: whether a command names a render
    //  target; null to find out
    internal DrawListSnapshot(DrawCommand[] commands, DrawHitRegion[] hitRegions, long number, bool? namesTargets)
    {
        _commands = commands;
        _hitRegions = hitRegions;
        Commands = Array.AsReadOnly(commands);
        HitRegions = Array.AsReadOnly(hitRegions);
        Number = number;
        if (namesTargets == false)
            return;

        foreach (ref readonly var command in commands.AsSpan())
        {
            if (command.Target is null)
                continue;

            NamesTargets = true;
            DrawsTargets |= command.Kind == DrawCommandKind.BeginTarget;
        }

        if (DrawsTargets)
            _targetGate = new Lock();
    }

    /// <summary>Gets the commands, back to front.</summary>
    public ReadOnlyCollection<DrawCommand> Commands { get; }

    /// <summary>Gets the hit regions, in the order they were added.</summary>
    public ReadOnlyCollection<DrawHitRegion> HitRegions { get; }

    /// <summary>
    /// Gets the frame number: <see cref="DrawList.Publish"/> numbers its snapshots 1, 2, 3, ... per list;
    /// <see cref="Empty"/> is 0.
    /// </summary>
    public long Number { get; }

    //The render side iterates the array directly (no enumerator, no copies of the wrapper)
    internal DrawCommand[] CommandArray => _commands;

    //Whether a command shows a render target or draws into one
    internal bool NamesTargets { get; }

    //Whether there is a BeginTarget command
    internal bool DrawsTargets { get; }

    internal Lock TargetGate => _targetGate!;

    //Whether the render targets were drawn into already: that happens once, however often the snapshot is painted
    internal bool TargetsAreDrawn
    {
        get => _targetsAreDrawn;
        set => _targetsAreDrawn = value;
    }

    //Makes an image command that shows a render target show this picture of it, whatever is drawn into the target later
    internal void FixPicture(int command, GfxImage? picture)
    {
        _fixedPictures ??= new Dictionary<int, GfxImage?>();
        _fixedPictures[command] = picture;
    }

    internal bool TryGetFixedPicture(int command, out GfxImage? picture)
    {
        picture = null;
        return _fixedPictures is not null && _fixedPictures.TryGetValue(command, out picture);
    }

    //Changes when a render target that the list only shows got a new picture
    internal long TargetVersion
    {
        get
        {
            if (!NamesTargets)
                return 0;

            var sum = 0L;
            foreach (ref readonly var command in _commands.AsSpan())
            {
                if (command.Kind == DrawCommandKind.Image && command.Target is { } target)
                    sum += target.Version;
            }

            return sum;
        }
    }

    /// <summary>
    /// Finds the hit region under a point: the LAST one added that contains it, so a region added later (drawn on
    /// top) wins where two overlap.
    /// </summary>
    /// <param name="x">The point's X, in the list's coordinates.</param>
    /// <param name="y">The point's Y, in the list's coordinates.</param>
    /// <returns>The region, or <see langword="null"/> when the point hits none.</returns>
    public DrawHitRegion? HitTest(double x, double y)
    {
        for (var i = _hitRegions.Length - 1; i >= 0; i--)
        {
            if (_hitRegions[i].Contains(x, y))
            {
                return _hitRegions[i];
            }
        }

        return null;
    }

    /// <summary>Gets the hit region with an id: the LAST one added under it.</summary>
    /// <param name="id">The id.</param>
    /// <returns>The region, or <see langword="null"/> when there is none.</returns>
    public DrawHitRegion? HitRegion(string id)
    {
        for (var i = _hitRegions.Length - 1; i >= 0; i--)
        {
            if (string.Equals(_hitRegions[i].Id, id, StringComparison.Ordinal))
                return _hitRegions[i];
        }

        return null;
    }
}
