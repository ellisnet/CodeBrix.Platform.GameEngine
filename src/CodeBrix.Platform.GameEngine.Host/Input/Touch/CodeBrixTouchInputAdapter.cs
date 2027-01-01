using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.CompilerServices;
using CodeBrix.GameEngine.Host.Rendering;
using CodeBrix.GameEngine.Input.Touch;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;

namespace CodeBrix.GameEngine.Host.Input.Touch;

/// <summary>
/// Provides a passive touch/pointer state adapter for CodeBrix.Platform applications, implementing
/// <see cref="ITouchAdapter"/> by translating <see cref="UIElement.PointerPressed"/>,
/// <see cref="UIElement.PointerMoved"/>, <see cref="UIElement.PointerReleased"/>, and
/// <see cref="UIElement.PointerCaptureLost"/> events into engine touch state. Events are not raised
/// directly; the <see cref="CodeBrix.GameEngine.Input.Touch.TouchEventPoller"/> polls this
/// adapter each engine frame to detect transitions and raise events.
/// </summary>
/// <remarks>
/// <para>
/// On physical touch devices, each finger contact is tracked by the pointer ID and exposed as a
/// unique <see cref="TouchPoint"/>. Mouse pointers are ignored by default so an application that
/// also initializes a mouse adapter does not receive duplicate mouse and touch input. Pass
/// <c>emulateMouse: true</c> to the constructor when single-contact mouse emulation is desired,
/// in which case primary mouse-button input is exposed as touch <c>Id = 0</c>.
/// </para>
/// <para>
/// Every <see cref="TouchPoint.Position"/> is in logical Backbuffer ScreenPx, mapped from the
/// element's own pixels through the render surface adapter's presentation transform; a contact on
/// the letterbox or pillarbox margins keeps its outside coordinates rather than being clamped.
/// The element can be any other one too, a 3D view for example: then the positions are in its own
/// units, and <see cref="SurfaceSize"/> tells how large it is.
/// </para>
/// <para>
/// The pointer events of the contacts this adapter tracks are marked handled
/// (<see cref="PointerRoutedEventArgs.Handled"/>), so ancestors of the surface do not act on them as well;
/// events it ignores (mouse input without <c>emulateMouse</c>, a move or release of a contact it is not
/// tracking) are left as they were. An event something inside the surface handled first is left alone.
/// </para>
/// <para>
/// Dispose this adapter to unsubscribe from all pointer events.
/// </para>
/// </remarks>
public sealed class CodeBrixTouchInputAdapter : ITouchAdapter, IDisposable
{
    private readonly UIElement _element;
    private readonly PointerCoordinateMapper _coordinates;
    private readonly bool _emulateMouse;
    private readonly Dictionary<int, TouchPoint> _activeTouches = new();
    private TouchPoint[] _activeTouchesSnapshot = Array.Empty<TouchPoint>();
    private readonly ConcurrentQueue<TouchPoint> _pendingBegins = new();
    private readonly ConcurrentQueue<TouchPoint> _pendingEnds = new();
    private readonly PointerEventHandler _pressedHandler;
    private readonly PointerEventHandler _movedHandler;
    private readonly PointerEventHandler _releasedHandler;
    private readonly PointerEventHandler _captureLostHandler;
    private StrongBox<SizeF>? _surfaceSize;
    private bool _isDisposed;

    /// <inheritdoc />
    public IReadOnlyList<TouchPoint> ActiveTouches => _activeTouchesSnapshot;

    /// <inheritdoc />
    /// <remarks>
    /// It is <see langword="null"/> for a <see cref="GameSurfaceCanvas"/>, whose positions are converted to the picture of
    /// the engine. Any other element reports its own size, as it was at the last touch.
    /// </remarks>
    public SizeF? SurfaceSize => _surfaceSize?.Value;

    /// <summary>
    /// Initializes a new instance of the <see cref="CodeBrixTouchInputAdapter"/> class,
    /// attaching pointer event handlers to the specified element.
    /// </summary>
    /// <param name="element">
    /// The element whose pointer events will be translated into touch events. Must not be <see langword="null"/>.
    /// </param>
    /// <param name="emulateMouse">
    /// When <c>true</c>, primary mouse-button input is also exposed as touch ID 0.
    /// The default is <c>false</c> to keep mouse and physical touch input distinct.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="element"/> is <see langword="null"/>.</exception>
    public CodeBrixTouchInputAdapter(UIElement element, bool emulateMouse = false)
    {
        _element = element ?? throw new ArgumentNullException(nameof(element));
        _coordinates = new PointerCoordinateMapper(element);
        _emulateMouse = emulateMouse;

        // Subscribed for handled events too, so the adapters on one surface each see every event
        // whichever of them marked it handled first (see SurfacePointerEvents).
        _pressedHandler = OnPointerPressed;
        _movedHandler = OnPointerMoved;
        _releasedHandler = OnPointerReleased;
        _captureLostHandler = OnPointerCaptureLost;
        SurfacePointerEvents.Subscribe(_element, UIElement.PointerPressedEvent, _pressedHandler);
        SurfacePointerEvents.Subscribe(_element, UIElement.PointerMovedEvent, _movedHandler);
        SurfacePointerEvents.Subscribe(_element, UIElement.PointerReleasedEvent, _releasedHandler);
        SurfacePointerEvents.Subscribe(_element, UIElement.PointerCaptureLostEvent, _captureLostHandler);
        SurfacePointerEvents.Subscribe(_element, UIElement.PointerCanceledEvent, _captureLostHandler);

        Engine.Logger.LogInformation("CodeBrixTouchInputAdapter initialized.");
    }

    private void OnPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (!SurfacePointerEvents.IsAvailable(e))
            return;

        if (IsMouse(e) && !_emulateMouse)
            return;

        var point = e.GetCurrentPoint(_element);

        // For mouse pointers, only emulate touch for the primary (left) button.
        if (IsMouse(e) && !point.Properties.IsLeftButtonPressed)
            return;

        var id = GetTouchId(e);
        var touch = new TouchPoint(id, _coordinates.ToScreenPx(point.Position), TouchPhase.Began);

        NoteSurfaceSize();
        _activeTouches[id] = touch;
        RebuildSnapshot();
        _pendingBegins.Enqueue(touch);
        SurfacePointerEvents.Consume(e);
    }

    private void OnPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!SurfacePointerEvents.IsAvailable(e))
            return;

        if (IsMouse(e) && !_emulateMouse)
            return;

        var id = GetTouchId(e);

        // Only track movement for contacts that are already active (button/finger held).
        if (!_activeTouches.ContainsKey(id))
            return;

        var point = e.GetCurrentPoint(_element);
        var touch = new TouchPoint(id, _coordinates.ToScreenPx(point.Position), TouchPhase.Moved);

        _activeTouches[id] = touch;
        RebuildSnapshot();
        SurfacePointerEvents.Consume(e);
    }

    private void OnPointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!SurfacePointerEvents.IsAvailable(e))
            return;

        if (IsMouse(e) && !_emulateMouse)
            return;

        var id = GetTouchId(e);

        if (!_activeTouches.ContainsKey(id))
            return;

        var point = e.GetCurrentPoint(_element);
        var touch = new TouchPoint(id, _coordinates.ToScreenPx(point.Position), TouchPhase.Ended);

        _activeTouches.Remove(id);
        RebuildSnapshot();
        _pendingEnds.Enqueue(touch);
        SurfacePointerEvents.Consume(e);
    }

    private void OnPointerCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        if (!SurfacePointerEvents.IsAvailable(e))
            return;

        if (IsMouse(e) && !_emulateMouse)
            return;

        // The system cancelled the pointer.
        var id = GetTouchId(e);

        if (!_activeTouches.TryGetValue(id, out var existing))
            return;

        var touch = new TouchPoint(existing.Id, existing.Position, TouchPhase.Cancelled);
        _activeTouches.Remove(id);
        RebuildSnapshot();
        _pendingEnds.Enqueue(touch);
        SurfacePointerEvents.Consume(e);
    }

    /// <inheritdoc />
    public IReadOnlyList<TouchPoint> ConsumeBeganTouches()
    {
        if (_pendingBegins.IsEmpty)
            return Array.Empty<TouchPoint>();

        var snapshot = new List<TouchPoint>(_pendingBegins.Count);
        while (_pendingBegins.TryDequeue(out var touch))
            snapshot.Add(touch);
        return snapshot;
    }

    /// <inheritdoc />
    public IReadOnlyList<TouchPoint> ConsumeEndedTouches()
    {
        if (_pendingEnds.IsEmpty)
            return Array.Empty<TouchPoint>();

        var snapshot = new List<TouchPoint>(_pendingEnds.Count);
        while (_pendingEnds.TryDequeue(out var touch))
            snapshot.Add(touch);
        return snapshot;
    }

    // The element is asked on its own thread; the engine reads the answer on another.
    private void NoteSurfaceSize()
    {
        if (_element is not GameSurfaceCanvas)
            _surfaceSize = new StrongBox<SizeF>(new SizeF(_element.ActualSize.X, _element.ActualSize.Y));
    }

    private void RebuildSnapshot()
    {
        _activeTouchesSnapshot = _activeTouches.Values.ToArray();
    }

    private static bool IsMouse(PointerRoutedEventArgs e)
        => e.Pointer.PointerDeviceType == global::Microsoft.UI.Input.PointerDeviceType.Mouse;

    /// <summary>
    /// Maps a pointer to a stable integer touch ID. On desktop (mouse), all contacts map to <c>0</c>;
    /// on touch and stylus devices, the platform pointer ID is used directly.
    /// </summary>
    private static int GetTouchId(PointerRoutedEventArgs e)
        => IsMouse(e) ? 0 : (int)e.Pointer.PointerId;

    /// <summary>
    /// Releases all resources held by this adapter, unsubscribing from all pointer events.
    /// </summary>
    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;

        SurfacePointerEvents.Unsubscribe(_element, UIElement.PointerPressedEvent, _pressedHandler);
        SurfacePointerEvents.Unsubscribe(_element, UIElement.PointerMovedEvent, _movedHandler);
        SurfacePointerEvents.Unsubscribe(_element, UIElement.PointerReleasedEvent, _releasedHandler);
        SurfacePointerEvents.Unsubscribe(_element, UIElement.PointerCaptureLostEvent, _captureLostHandler);
        SurfacePointerEvents.Unsubscribe(_element, UIElement.PointerCanceledEvent, _captureLostHandler);

        Engine.Logger.LogInformation("CodeBrixTouchInputAdapter disposed.");
    }
}
