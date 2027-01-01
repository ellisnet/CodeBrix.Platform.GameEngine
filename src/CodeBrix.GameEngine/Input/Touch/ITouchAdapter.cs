using System.Drawing;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.GameEngine.Input.Touch; //was previously: Gondwana.Input.Touch;
/// <summary>
/// Defines a passive adapter interface for accessing touch device state.
/// Implementations update their internal state in response to platform events and expose
/// that state for polling by <see cref="TouchEventPoller"/>. No events are raised directly
/// from an adapter; all event routing is handled by the poller.
/// </summary>
public interface ITouchAdapter
{
    /// <summary>
    /// Drains and returns all touch contacts that began since the last call.
    /// Keeping beginnings in a queue prevents a short tap that begins and ends between two
    /// engine polls from being lost. Adapters that do not maintain a beginning queue may rely
    /// on the default empty implementation; the poller will still discover active contacts
    /// from <see cref="ActiveTouches"/>.
    /// </summary>
    /// <returns>
    /// A snapshot of all contacts that began since the previous call to this method, or an
    /// empty list for adapters that do not queue beginnings.
    /// </returns>
    IReadOnlyList<TouchPoint> ConsumeBeganTouches() => Array.Empty<TouchPoint>();

    /// <summary>
    /// Gets the list of touch contact points that are currently active (in contact with the surface).
    /// This list reflects the state at the most recent platform pointer event.
    /// An empty list indicates no fingers are currently in contact.
    /// </summary>
    IReadOnlyList<TouchPoint> ActiveTouches { get; }

    /// <summary>
    /// Gets the size of the area the positions are in, in the same units, when the touches come from an element that is
    /// not the 2D surface of the engine - a 3D view, for example, whose picture can have more pixels than the element has
    /// units. What is drawn over that picture then knows where a finger is. <see langword="null"/> (the default) when
    /// the positions are in the pixels of the engine's picture already.
    /// </summary>
    SizeF? SurfaceSize => null;

    /// <summary>
    /// Drains and returns all touch contacts that ended (lifted or cancelled) since the last call.
    /// Each entry preserves the original <see cref="TouchPhase"/> (<see cref="TouchPhase.Ended"/>
    /// or <see cref="TouchPhase.Cancelled"/>) so the poller can distinguish between the two.
    /// This method is intended to be called once per engine tick by the <see cref="TouchEventPoller"/>.
    /// </summary>
    /// <returns>
    /// A snapshot of all contacts that ended since the previous call to this method.
    /// The returned list is cleared from the adapter's internal queue on each call.
    /// </returns>
    IReadOnlyList<TouchPoint> ConsumeEndedTouches();
}
