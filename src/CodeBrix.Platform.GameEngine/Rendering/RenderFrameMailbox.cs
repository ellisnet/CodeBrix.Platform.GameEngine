using System;
using System.Linq;

namespace CodeBrix.Platform.GameEngine.Rendering; //was previously: Gondwana.Rendering;

/// <summary>
/// Hands recorded frames from the engine thread to the thread that draws them. The newest frame wins: a frame
/// that nobody has taken is replaced by the next one. Neither side ever waits for the other.
/// </summary>
/// <remarks>
/// There is one producer and one consumer. The lock protects only who owns a slot; frames are recorded, drawn
/// and disposed outside it. The consumer keeps the slot of the frame it shows until it takes a newer one, so
/// that it can draw that frame again; the producer alternates the other two.
/// </remarks>
internal sealed class RenderFrameMailbox : IDisposable
{
    internal enum State
    {
        /// <summary>The slot is available for a new frame.</summary>
        Free,

        /// <summary>The producer is recording the frame.</summary>
        Building,

        /// <summary>The finished frame is waiting for the consumer.</summary>
        Published,

        /// <summary>The consumer has the frame.</summary>
        Rendering
    }

    internal sealed class Slot
    {
        internal RenderFrameSnapshot? Frame;
        internal State Ownership;
    }

    private readonly object _gate = new();
    private readonly Slot[] _slots = [new(), new(), new()];
    private Slot? _published;
    private bool _closed;
    private long _publishedCount;
    private long _droppedCount;

    internal (long Published, long Dropped, int InUse) Counters
    {
        get
        {
            lock (_gate)
                return (_publishedCount, _droppedCount, _slots.Count(s => s.Ownership != State.Free));
        }
    }

    /// <summary>Tells whether a finished frame is waiting, and when it was recorded.</summary>
    internal bool TryGetWaiting(out long producedTick)
    {
        lock (_gate)
        {
            producedTick = _published?.Frame!.ProducedTick ?? 0;
            return _published is not null;
        }
    }

    /// <summary>Gives the producer a slot for a new frame, or <see langword="null"/> once the mailbox is closed.</summary>
    internal Slot? TryBeginBuild()
    {
        lock (_gate)
        {
            if (_closed)
                return null;

            if (_slots.Any(s => s.Ownership == State.Building))
                throw new InvalidOperationException("Only one thread can record a frame of a surface at a time.");

            // One frame is shown and one waits at most, so the third slot is always free here.
            var slot = _slots.First(s => s.Ownership == State.Free);
            slot.Ownership = State.Building;
            return slot;
        }
    }

    /// <summary>
    /// Makes a frame the one that waits. The mailbox takes over the frame, even if it was closed meanwhile.
    /// </summary>
    internal void Publish(Slot slot, RenderFrameSnapshot frame)
    {
        RenderFrameSnapshot? retired;

        lock (_gate)
        {
            Require(slot, State.Building);

            if (_closed)
            {
                slot.Ownership = State.Free;
                retired = frame;
            }
            else
            {
                retired = null;

                if (_published is not null)
                {
                    retired = Free(_published);
                    _droppedCount++;
                }

                slot.Frame = frame;
                slot.Ownership = State.Published;
                _published = slot;
                _publishedCount++;
            }
        }

        retired?.Dispose();
    }

    internal void AbortBuild(Slot slot)
    {
        lock (_gate)
        {
            Require(slot, State.Building);
            slot.Ownership = State.Free;
        }
    }

    /// <summary>
    /// Gives the consumer the waiting frame and takes back the one it had.
    /// </summary>
    /// <param name="held">The slot the consumer has, or <see langword="null"/>.</param>
    /// <returns>
    /// The new slot, or <see langword="null"/> when no frame is waiting; the consumer then keeps
    /// <paramref name="held"/>.
    /// </returns>
    internal Slot? TryAcquire(Slot? held)
    {
        RenderFrameSnapshot? retired = null;
        Slot slot;

        lock (_gate)
        {
            if (_closed || _published is null)
                return null;

            if (_slots.Any(s => s.Ownership == State.Rendering && !ReferenceEquals(s, held)))
                throw new InvalidOperationException("Only one consumer can take the frames of a surface.");

            if (held is not null)
            {
                Require(held, State.Rendering);
                retired = Free(held);
            }

            slot = _published;
            slot.Ownership = State.Rendering;
            _published = null;
        }

        retired?.Dispose();
        return slot;
    }

    internal void Release(Slot slot)
    {
        RenderFrameSnapshot? retired;

        lock (_gate)
        {
            Require(slot, State.Rendering);
            retired = Free(slot);
        }

        retired?.Dispose();
    }

    /// <summary>
    /// Returns the newest finished frame with a reference of its own, for any thread. The caller disposes it.
    /// </summary>
    internal RenderFrameSnapshot? RetainNewest()
    {
        lock (_gate)
        {
            var frame = (_published ?? Array.Find(_slots, s => s.Ownership == State.Rendering))?.Frame;
            frame?.AddReference();
            return frame;
        }
    }

    private static RenderFrameSnapshot? Free(Slot slot)
    {
        var frame = slot.Frame;
        slot.Frame = null;
        slot.Ownership = State.Free;
        return frame;
    }

    private void Require(Slot slot, State state)
    {
        if (!Array.Exists(_slots, candidate => ReferenceEquals(candidate, slot)) || slot.Ownership != state)
            throw new InvalidOperationException("The slot of the frame is not owned by this operation.");
    }

    /// <summary>
    /// Closes the mailbox. A frame that is being recorded or shown stays with its owner until that one lets go of it.
    /// </summary>
    public void Dispose()
    {
        RenderFrameSnapshot? retired = null;

        lock (_gate)
        {
            if (_closed)
                return;

            _closed = true;

            if (_published is not null)
                retired = Free(_published);

            _published = null;
        }

        retired?.Dispose();
    }
}
