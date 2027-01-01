using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.Platform.GameEngine.Rendering; //was previously: Gondwana.Rendering;
/// <summary>
/// Provides a central registry for tracking all active <see cref="RenderSurfaceHostBase"/> instances
/// in the application.
/// </summary>
/// <remarks>
/// This registry maintains a collection of all render surface hosts that have been created and not yet disposed.
/// Render surface hosts automatically register themselves upon construction and unregister upon disposal.
/// Use the <see cref="All"/> property to enumerate all active render surface hosts, which is useful for
/// debugging, diagnostics, or global rendering operations.
/// </remarks>
public static class RenderSurfaceHostRegistry
{
    private static readonly List<RenderSurfaceHostBase> _all = new();
    private static readonly object _lock = new();

    // The finished hosts of _all. Never changed, only replaced, so it can be walked without a lock.
    private static volatile RenderSurfaceHostBase[] _ready = [];

    /// <summary>
    /// Gets a read-only collection of all currently registered <see cref="RenderSurfaceHostBase"/> instances.
    /// </summary>
    /// <value>
    /// An <see cref="IReadOnlyList{T}"/> of <see cref="RenderSurfaceHostBase"/> instances representing
    /// all active render surface hosts in the application.
    /// </value>
    /// <remarks>
    /// This collection is automatically maintained as render surface hosts are created and disposed.
    /// The collection reflects the current state at the time of access and may change as hosts are
    /// added or removed.
    /// <para>
    /// <strong>Thread safety:</strong> This property returns the live backing list and is not safe to
    /// enumerate concurrently with <see cref="Register"/> or <see cref="Unregister"/> calls on other
    /// threads.  Use <see cref="Snapshot"/> when a stable, thread-safe copy is required.
    /// </para>
    /// </remarks>
    public static IReadOnlyList<RenderSurfaceHostBase> All => _all;

    /// <summary>
    /// Returns a thread-safe point-in-time snapshot of all currently registered
    /// <see cref="RenderSurfaceHostBase"/> instances.
    /// </summary>
    internal static RenderSurfaceHostBase[] Snapshot()
    {
        lock (_lock)
            return _all.ToArray();
    }

    /// <summary>
    /// Gets the registered hosts whose construction is finished. This is what the engine thread walks in each
    /// cycle: a host registers itself before its backbuffer exists, and must be passed over until then.
    /// </summary>
    /// <remarks>
    /// The array is never changed, so it can be enumerated while other threads create and dispose hosts.
    /// Do not write into it.
    /// </remarks>
    internal static RenderSurfaceHostBase[] Ready => _ready;

    internal static void Register(RenderSurfaceHostBase host)
    {
        lock (_lock)
        {
            _all.Add(host);
            UpdateReady();
        }
    }

    internal static void Unregister(RenderSurfaceHostBase host)
    {
        lock (_lock)
        {
            _all.Remove(host);
            UpdateReady();
        }
    }

    /// <summary>
    /// Takes a host whose construction has just finished into <see cref="Ready"/>.
    /// </summary>
    internal static void OnConstructed()
    {
        lock (_lock)
            UpdateReady();
    }

    private static void UpdateReady() => _ready = _all.Where(host => host.IsConstructed).ToArray();
}