using System;

namespace CodeBrix.GameEngine.Graphics3D;

/// <summary>
/// Chooses how many pixels a 3D scene is drawn with, as a part of the pixels of its view. When pictures come too slowly it
/// takes fewer, and when they come in time for a while it tries more. A size that turned out to be too much is tried again
/// only after a long time, or when the view changes its size. When fewer pixels do not help, something else is slow - the
/// display, the processor - and the picture gets its pixels back.
/// </summary>
public sealed class PictureScale
{
    private static readonly float[] Scales = [0.5f, 0.6f, 0.7f, 0.8f, 0.9f, 1f];
    private const int FramesPerCheck = 45;
    private const int GoodChecksBeforeMore = 8;
    private const int GoodChecksBeforeRetry = 80;

    private int _index = 3;
    private int _highest = Scales.Length - 1;
    private int _frames;
    private int _goodChecks;
    private float _seconds;
    private float _averageBefore;
    private bool _isSomethingElseSlow;
    private int _width;
    private int _height;

    /// <summary>
    /// Gets or sets whether the scale follows the speed of the machine; <see langword="true"/> by default. Without it the
    /// scale is always <see cref="Highest"/>.
    /// </summary>
    public bool IsAdaptive { get; set; } = true;

    /// <summary>Gets or sets the smallest scale; 0.5 by default. It is never below 0.5 while the scale adapts.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not above 0 and at most 1.</exception>
    public float Lowest
    {
        get;
        set => field = Checked(value);
    } = 0.5f;

    /// <summary>Gets or sets the largest scale; 1 by default. It counts more than <see cref="Lowest"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not above 0 and at most 1.</exception>
    public float Highest
    {
        get;
        set => field = Checked(value);
    } = 1f;

    /// <summary>Gets or sets the number of pictures in a second below which the machine is too slow; 54 by default.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a positive number.</exception>
    public float LowestFrameRate
    {
        get;
        set
        {
            if (!(value > 0f) || !float.IsFinite(value))
                throw new ArgumentOutOfRangeException(nameof(value), value, "The frame rate is a positive number.");
            field = value;
        }
    } = 54f;

    /// <summary>Gets the scale: 1 for as many pixels as the view has in each direction.</summary>
    public float Scale => IsAdaptive ? MathF.Min(MathF.Max(Scales[_index], Lowest), Highest) : Highest;

    /// <summary>Forgets what was learned if the view has another size now.</summary>
    /// <param name="width">The width of the view in pixels.</param>
    /// <param name="height">The height of the view in pixels.</param>
    public void UseSize(int width, int height)
    {
        if (width == _width && height == _height)
            return;

        _width = width;
        _height = height;
        _highest = Scales.Length - 1;
        _averageBefore = 0f;
        _isSomethingElseSlow = false;
        Restart();
    }

    /// <summary>Counts a picture.</summary>
    /// <param name="seconds">The time since the picture before.</param>
    public void Count(float seconds)
    {
        // A long gap is a window that was hidden or a game that loaded, not a slow picture.
        if (!IsAdaptive || !(seconds > 0f && seconds <= 0.25f))
        {
            Restart();
            return;
        }

        _frames++;
        _seconds += seconds;
        if (_frames < FramesPerCheck)
            return;

        float average = _seconds / _frames;
        _frames = 0;
        _seconds = 0f;
        Check(average);
    }

    private void Check(float average)
    {
        // The steps beyond the limits look the same, so they are never used.
        int lowest = 0;
        while (lowest < Scales.Length - 1 && Scales[lowest + 1] <= Lowest)
            lowest++;
        int highest = Scales.Length - 1;
        while (highest > lowest && Scales[highest - 1] >= Highest)
            highest--;
        _index = Math.Clamp(_index, lowest, highest);

        if (_averageBefore > 0f && average > _averageBefore * 0.95f)
        {
            _index = Math.Min(_index + 1, highest);
            _averageBefore = 0f;
            _isSomethingElseSlow = true;
        }
        else if (average > 1f / LowestFrameRate)
        {
            _goodChecks = 0;
            _averageBefore = 0f;
            if (_index > lowest && !_isSomethingElseSlow)
            {
                _averageBefore = average;
                _index--;
                _highest = _index;
            }
        }
        else
        {
            _averageBefore = 0f;
            _goodChecks++;
            if (_index < highest && _goodChecks >= (_index < _highest ? GoodChecksBeforeMore : GoodChecksBeforeRetry))
            {
                _goodChecks = 0;
                _isSomethingElseSlow = false;
                _index++;
                _highest = Math.Max(_highest, _index);
            }
        }
    }

    private void Restart()
    {
        _frames = 0;
        _seconds = 0f;
        _goodChecks = 0;
    }

    private static float Checked(float value)
    {
        if (!(value > 0f && value <= 1f))
            throw new ArgumentOutOfRangeException(nameof(value), value, "A scale is above 0 and at most 1.");
        return value;
    }
}
