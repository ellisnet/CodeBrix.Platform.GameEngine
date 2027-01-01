using System;
using System.Collections.Generic;
using System.Numerics;
using CodeBrix.GraphicsCore.Graphics3D;

namespace CodeBrix.GameEngine.Graphics3D;

/// <summary>
/// A camera behind somebody, at a distance and somewhat above. It also keeps the view free: what is near to the camera
/// disappears, and what stands between it and its target becomes nearly transparent, so that the player still sees what the
/// character bumps into. Only objects with a <see cref="SceneObject.Clearance"/> are changed.
/// </summary>
/// <remarks>
/// Give it to <see cref="GameScene3D.FollowCamera"/>; the scene updates it after <see cref="GameScene3D.OnUpdate"/>, where
/// the game sets the target and the heading for each picture.
/// </remarks>
public sealed class FollowCamera
{
    // Straight from above or below "up" would have no meaning.
    private const float SteepestPitch = 1.55f;

    private Vector3 _target;
    private float _heading;
    private float _pitch;
    private float _distance;
    private float _orbit;
    private bool _isPlaced;

    /// <summary>Gets or sets what the camera follows: the foot of the character.</summary>
    public Vector3 Target { get; set; }

    /// <summary>Gets or sets how high above <see cref="Target"/> the camera looks. Below 0 the target moves up in the picture.</summary>
    public float LookAtHeight { get; set; } = 1.25f;

    /// <summary>Gets or sets where the camera looks, as a heading on the ground. See <see cref="Headings"/>.</summary>
    public float Heading { get; set; }

    /// <summary>Gets or sets how steeply the camera looks down, in radians.</summary>
    public float Pitch { get; set; } = 0.35f;

    /// <summary>Gets or sets the smallest <see cref="Pitch"/> that is used.</summary>
    public float LowestPitch { get; set; } = 0.05f;

    /// <summary>Gets or sets the largest <see cref="Pitch"/> that is used.</summary>
    public float HighestPitch { get; set; } = 1.4f;

    /// <summary>Gets or sets how far away the camera is, in metres.</summary>
    public float Distance { get; set; } = 6.6f;

    /// <summary>Gets or sets the smallest <see cref="Distance"/> that is used.</summary>
    public float NearestDistance { get; set; } = 1f;

    /// <summary>Gets or sets the largest <see cref="Distance"/> that is used.</summary>
    public float FarthestDistance { get; set; } = 100f;

    /// <summary>
    /// Gets or sets how softly the camera follows: the time in which it makes up about two thirds of the way, in seconds. 0,
    /// the default, is at once, which is right for a game that turns the camera softly itself.
    /// </summary>
    public float SmoothSeconds { get; set; }

    /// <summary>
    /// Gets or sets whether the camera goes slowly round its target by itself, for an introduction or an end screen. When it
    /// stops, the camera is where <see cref="Heading"/> says again.
    /// </summary>
    public bool IsOrbiting { get; set; }

    /// <summary>Gets or sets how fast the camera goes round while it <see cref="IsOrbiting"/>, in radians per second.</summary>
    public float OrbitSpeed { get; set; } = 0.07f;

    /// <summary>Gets or sets how near to the camera nothing is drawn, in metres.</summary>
    public float NearClearance { get; set; } = 3.2f;

    /// <summary>
    /// Gets or sets the length of the way before the target in which things are only made transparent; what is nearer to the
    /// camera than that, and in the way, disappears.
    /// </summary>
    public float ClearanceBeforeTarget { get; set; } = 2.2f;

    /// <summary>Gets or sets how far beside the line of sight a thing in the way disappears, in metres.</summary>
    public float HideWidth { get; set; } = 2f;

    /// <summary>Gets or sets how far beside the line of sight a thing near the target becomes transparent, in metres.</summary>
    public float FadeWidth { get; set; } = 1.4f;

    /// <summary>Gets or sets what is left of a thing that is transparent, from 0 to 1.</summary>
    public float FadedAlpha { get; set; } = 0.16f;

    /// <summary>Gets or sets how quickly things disappear and come back: the part of the way in one second.</summary>
    public float FadeSpeed { get; set; } = 9f;

    /// <summary>Goes to its place at once with the next picture, without <see cref="SmoothSeconds"/>; for a new game.</summary>
    public void Jump() => _isPlaced = false;

    /// <summary>Puts a camera where it belongs. The scene calls it; a game calls it only without a scene.</summary>
    /// <param name="camera">The camera.</param>
    /// <param name="seconds">The time since the last picture; 0 while the game stands still.</param>
    public void Update(Camera camera, float seconds)
    {
        ArgumentNullException.ThrowIfNull(camera);
        _orbit = IsOrbiting ? _orbit + (seconds * OrbitSpeed) : 0f;
        Vector3 target = Target + new Vector3(0f, LookAtHeight, 0f);
        float heading = Heading + _orbit;
        float pitch = Math.Clamp(Limit(Pitch, LowestPitch, HighestPitch), -SteepestPitch, SteepestPitch);
        float distance = MathF.Max(Limit(Distance, NearestDistance, FarthestDistance), 0.01f);

        // A game that lost a number on its way keeps the last good picture.
        if (!float.IsFinite(target.LengthSquared() + heading + pitch + distance))
            return;

        float amount = _isPlaced && SmoothSeconds > 0f ? 1f - MathF.Exp(-seconds / SmoothSeconds) : 1f;
        _isPlaced = true;
        _target = amount >= 1f ? target : Vector3.Lerp(_target, target, amount);
        _heading = amount >= 1f ? heading : Headings.Between(_heading, heading, amount);
        _pitch = float.Lerp(_pitch, pitch, amount);
        _distance = float.Lerp(_distance, distance, amount);

        Vector3 ahead = Headings.At(Headings.Direction(_heading));
        camera.Target = _target;
        camera.Position = _target - (ahead * (MathF.Cos(_pitch) * _distance)) + new Vector3(0f, MathF.Sin(_pitch) * _distance, 0f);
    }

    /// <summary>Keeps the view free. The scene calls it after <see cref="Update"/>; a game calls it only without a scene.</summary>
    /// <param name="camera">The camera.</param>
    /// <param name="objects">The things of the scene.</param>
    /// <param name="seconds">The time since the last picture. At 0 every thing is at once as it will be.</param>
    public void ClearView(Camera camera, IReadOnlyList<SceneObject> objects, float seconds)
    {
        ArgumentNullException.ThrowIfNull(camera);
        ArgumentNullException.ThrowIfNull(objects);
        Vector2 eye = Headings.Under(camera.Position);
        Vector2 way = Headings.Under(camera.Target) - eye;
        float length = MathF.Max(way.Length(), 0.01f);
        Vector2 direction = way / length;
        float change = seconds > 0f ? MathF.Min(1f, seconds * FadeSpeed) : 1f;
        for (int index = 0; index < objects.Count; index++)
        {
            SceneObject thing = objects[index];
            if (thing.Clearance == CameraClearance.HideWhenNear)
            {
                thing.ClearanceAlpha = Vector3.DistanceSquared(thing.Middle, camera.Position) > NearClearance * NearClearance ? 1f : 0f;
            }
            else if (thing.Clearance == CameraClearance.Fade)
            {
                float wanted = WantedAlpha(Headings.Under(thing.Middle) - eye, direction, length);
                float alpha = thing.ClearanceAlpha;
                thing.ClearanceAlpha = MathF.Abs(alpha - wanted) < 0.02f ? wanted : float.Lerp(alpha, wanted, change);
            }
        }
    }

    private float WantedAlpha(Vector2 offset, Vector2 direction, float length)
    {
        float along = Vector2.Dot(offset, direction);
        float beside = MathF.Abs((offset.X * direction.Y) - (offset.Y * direction.X));
        bool isInFront = along > -1.5f && along < length - 0.2f;
        if (offset.Length() < NearClearance || (isInFront && beside < HideWidth && along < length - ClearanceBeforeTarget))
            return 0f;
        return isInFront && beside < FadeWidth ? FadedAlpha : 1f;
    }

    private static float Limit(float value, float lowest, float highest) => MathF.Min(MathF.Max(value, lowest), highest);
}
