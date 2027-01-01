using System;

namespace Campfire.Brix.Rendering;

/// <summary>
/// Chooses how many pixels the 3D scene is drawn with, as a part of the pixels of the window. When pictures come too
/// slowly it takes fewer, and when they come in time for a while it tries more. A size that turned out to be too much
/// is tried again only after a long time, or when the window changes. When fewer pixels do not help, something else
/// is slow - the display, the processor - and the picture gets its pixels back.
/// </summary>
internal sealed class PictureScale
{
    private static readonly float[] Scales = [0.5f, 0.6f, 0.7f, 0.8f, 0.9f, 1f];
    private const int FramesPerCheck = 45;
    private const float TooSlowSeconds = 1f / 54f;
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

    /// <summary>Gets the scale, from 0.5 to 1.</summary>
    public float Scale => Scales[_index];

    /// <summary>Forgets what was learned if the window has another size now.</summary>
    /// <param name="width">The width of the window in pixels.</param>
    /// <param name="height">The height of the window in pixels.</param>
    public void UseWindow(int width, int height)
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
        if (seconds <= 0f || seconds > 0.25f)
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
        if (_averageBefore > 0f && average > _averageBefore * 0.95f)
        {
            _index = Math.Min(_index + 1, Scales.Length - 1);
            _averageBefore = 0f;
            _isSomethingElseSlow = true;
        }
        else if (average > TooSlowSeconds)
        {
            _goodChecks = 0;
            _averageBefore = 0f;
            if (_index > 0 && !_isSomethingElseSlow)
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
            if (_index < Scales.Length - 1 && _goodChecks >= (_index < _highest ? GoodChecksBeforeMore : GoodChecksBeforeRetry))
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
}
