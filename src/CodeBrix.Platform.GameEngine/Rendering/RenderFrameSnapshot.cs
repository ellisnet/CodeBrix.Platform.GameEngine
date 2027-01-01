using System;
using System.Threading;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.Platform.GameEngine.Rendering; //was previously: Gondwana.Rendering;

/// <summary>
/// The finished drawing commands of one frame of a surface. It holds no live scene objects.
/// </summary>
/// <remarks>
/// A recorded picture copies paints and paths and keeps its own references to images and fonts, so changing or
/// disposing what was drawn does not touch it. It holds images in ordinary memory only, never something that
/// belongs to a graphics context. Every holder has a reference of its own and disposes it once; the picture
/// goes with the last one.
/// </remarks>
internal sealed class RenderFrameSnapshot : IDisposable
{
    private readonly GfxPicture _commands;
    private int _references = 1;

    internal RenderFrameSnapshot(GfxPicture commands, long producedTick, int width, int height)
    {
        _commands = commands;
        ProducedTick = producedTick;
        Width = width;
        Height = height;
    }

    internal long ProducedTick { get; }
    internal int Width { get; }
    internal int Height { get; }

    /// <summary>Gets the approximate number of drawing commands.</summary>
    internal int OperationCount => _commands.ApproximateOperationCount;

    /// <summary>Whether the last reference is gone.</summary>
    internal bool IsDisposed => Volatile.Read(ref _references) <= 0;

    /// <summary>Adds a reference. Only somebody who knows that one exists may call it.</summary>
    internal void AddReference() => Interlocked.Increment(ref _references);

    internal void Replay(GfxCanvas canvas)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);

        canvas.Save();
        _commands.Playback(canvas);
        canvas.Restore();
    }

    /// <summary>Gives up one reference.</summary>
    public void Dispose()
    {
        if (Interlocked.Decrement(ref _references) == 0)
            _commands.Dispose();
    }
}
