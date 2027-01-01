using System;
using System.Numerics;
using EffectsDemo.Game.Tour;
using CodeBrix.GameEngine.Graphics3D;

namespace EffectsDemo.Game.Play;

/// <summary>Moves the camera: by hand, slowly round by itself, and in a long soft glide to the next picture of the tour.</summary>
public sealed class CameraRig
{
    /// <summary>The smallest distance, in metres.</summary>
    public const float Nearest = 4f;

    /// <summary>The largest distance, in metres.</summary>
    public const float Farthest = 18f;

    private const float LowestPitch = 0.04f;
    private const float HighestPitch = 1.2f;
    private const float OrbitSpeed = 0.07f;
    private const float Softness = 9f;
    private const float TargetSoftness = 1.6f;

    private CameraView _wanted;
    private CameraView _from;
    private float _glide;
    private float _glideSeconds;

    /// <summary>Creates the rig.</summary>
    /// <param name="view">Where the camera begins.</param>
    /// <param name="target">What it looks at.</param>
    public CameraRig(CameraView view, Vector3 target)
    {
        View = _wanted = _from = view;
        Target = target;
    }

    /// <summary>Gets from where the camera looks now.</summary>
    public CameraView View { get; private set; }

    /// <summary>Gets what it looks at now.</summary>
    public Vector3 Target { get; private set; }

    /// <summary>Glides to another view.</summary>
    /// <param name="view">The view.</param>
    /// <param name="seconds">How long the glide takes.</param>
    public void GlideTo(CameraView view, float seconds)
    {
        _from = View;
        _wanted = view with { Heading = Headings.Between(View.Heading, view.Heading, 1f) };
        _glide = 0f;
        _glideSeconds = seconds;
    }

    /// <summary>Turns the camera by hand. A glide ends there.</summary>
    /// <param name="right">How far to the right, in radians.</param>
    /// <param name="down">How far down, in radians.</param>
    public void Turn(float right, float down)
    {
        if (!float.IsFinite(right) || !float.IsFinite(down))
            return;
        EndGlide();

        // A heading grows to the left.
        _wanted = _wanted with { Heading = _wanted.Heading - right, Pitch = Math.Clamp(_wanted.Pitch + down, LowestPitch, HighestPitch) };
    }

    /// <summary>Moves the camera nearer. A glide ends there.</summary>
    /// <param name="amount">How much: 1 makes the distance about a third of what it was, below 0 it goes away.</param>
    public void MoveNearer(float amount)
    {
        if (!float.IsFinite(amount))
            return;
        EndGlide();
        _wanted = _wanted with { Distance = Math.Clamp(_wanted.Distance * MathF.Exp(-amount), Nearest, Farthest) };
    }

    /// <summary>Lets time pass.</summary>
    /// <param name="seconds">The time.</param>
    /// <param name="orbits">Whether the camera goes round by itself.</param>
    /// <param name="target">What it shall look at.</param>
    public void Step(float seconds, bool orbits, Vector3 target)
    {
        Target = Vector3.Lerp(Target, target, 1f - MathF.Exp(-TargetSoftness * seconds));
        if (orbits)
        {
            _wanted = _wanted with { Heading = _wanted.Heading + (OrbitSpeed * seconds) };
            _from = _from with { Heading = _from.Heading + (OrbitSpeed * seconds) };
        }

        if (_glide < _glideSeconds)
        {
            _glide += seconds;
            View = Between(_from, _wanted, GroundModel.SmoothStep(0f, 1f, _glide / _glideSeconds));
            return;
        }

        View = Between(View, _wanted, 1f - MathF.Exp(-Softness * seconds));
    }

    /// <summary>Gets a view between two others.</summary>
    /// <param name="first">The one.</param>
    /// <param name="second">The other.</param>
    /// <param name="amount">How near to the other, from 0 to 1.</param>
    /// <returns>The view.</returns>
    public static CameraView Between(CameraView first, CameraView second, float amount) => new(
        float.Lerp(first.Heading, second.Heading, amount),
        float.Lerp(first.Pitch, second.Pitch, amount),
        float.Lerp(first.Distance, second.Distance, amount));

    private void EndGlide()
    {
        if (_glide >= _glideSeconds)
            return;
        _glide = _glideSeconds;
        _wanted = View;
    }
}
