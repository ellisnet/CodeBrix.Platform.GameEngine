using System;
using System.Collections.Generic;
using System.Threading;
using CodeBrix.GameEngine.Input.Touch;
using CodeBrix.GameEngine.Input.Touch.Gestures;

namespace CodeBrix.GameEngine.Input.Actions;

/// <summary>
/// Counts the taps and swipes for an <see cref="InputActionMap"/>. The fingers come from a touch source, or from the
/// controls on the screen, which pass on those that are not on a control.
/// </summary>
/// <remarks>
/// It never calls the map, so it can be called on the thread of the touch source at any time. The recognizers are its own,
/// because those of the source also see the fingers on the controls; they have the limits set there.
/// </remarks>
internal sealed class GestureCounter : ITouchInput
{
    private readonly object _gate = new(); // innermost: nothing is called out of here while it is held
    private readonly TapGestureRecognizer _tap;
    private readonly SwipeGestureRecognizer _swipe;
    private readonly int[] _swipes = new int[4];
    private ITouchInput? _source;
    private int _taps;

    public GestureCounter()
    {
        _swipe = new SwipeGestureRecognizer(this);
        _tap = new TapGestureRecognizer(this) { CompetingSwipeRecognizer = _swipe };
        _tap.Tapped += (_, _) => Interlocked.Increment(ref _taps);
        _swipe.Swiped += (_, e) => Interlocked.Increment(ref _swipes[(int)e.Direction]);
    }

    public event EventHandler<TouchEventArgs>? TouchBegan;

    public event EventHandler<TouchEventArgs>? TouchMoved;

    public event EventHandler<TouchEventArgs>? TouchEnded;

    public IReadOnlyList<TouchPoint> ActiveTouches => [];

    /// <summary>Returns how often the gesture of a binding was made.</summary>
    public int GetCount(InputBinding binding) => binding.SwipeDirection is { } direction
        ? Volatile.Read(ref _swipes[(int)direction])
        : Volatile.Read(ref _taps);

    /// <summary>Listens to a source itself; <see langword="null"/> for none.</summary>
    public void ListenTo(ITouchInput? source)
    {
        var previous = _source;
        if (ReferenceEquals(previous, source))
            return;

        _source = source;
        if (previous is not null)
        {
            previous.TouchBegan -= OnBegan;
            previous.TouchMoved -= OnMoved;
            previous.TouchEnded -= OnEnded;
            if (previous is TouchEventPoller poller)
                poller.ContactsForgotten -= Reset;
        }

        Reset();
        if (source is not null)
        {
            source.TouchBegan += OnBegan;
            source.TouchMoved += OnMoved;
            source.TouchEnded += OnEnded;
            if (source is TouchEventPoller poller)
                poller.ContactsForgotten += Reset;
        }
    }

    /// <summary>Forgets the fingers on the screen: their end will not be told.</summary>
    public void Reset()
    {
        lock (_gate)
        {
            _tap.Reset();
            _swipe.Reset();
        }
    }

    public void OnBegan(object? sender, TouchEventArgs e)
    {
        lock (_gate)
            TouchBegan?.Invoke(this, e);
    }

    public void OnMoved(object? sender, TouchEventArgs e)
    {
        lock (_gate)
        {
            TakeLimits(sender);
            TouchMoved?.Invoke(this, e);
        }
    }

    public void OnEnded(object? sender, TouchEventArgs e)
    {
        lock (_gate)
        {
            TakeLimits(sender);
            TouchEnded?.Invoke(this, e);
        }
    }

    private void TakeLimits(object? sender)
    {
        if (sender is not TouchEventPoller poller)
            return;

        _tap.MaxTapDurationSeconds = poller.TapRecognizer.MaxTapDurationSeconds;
        _tap.MaxTapMovementPixels = poller.TapRecognizer.MaxTapMovementPixels;
        _swipe.MinimumSwipeSpeedPixelsPerSecond = poller.SwipeRecognizer.MinimumSwipeSpeedPixelsPerSecond;
        _swipe.MinimumSwipeDistancePixels = poller.SwipeRecognizer.MinimumSwipeDistancePixels;
    }
}
