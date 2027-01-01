namespace CodeBrix.GameEngine.Graphics3D;

/// <summary>What happens to an object that is in the way of the <see cref="FollowCamera"/>.</summary>
public enum CameraClearance
{
    /// <summary>Nothing: it is always drawn.</summary>
    None,

    /// <summary>It is not drawn while it is very near to the camera. For grass and other small things.</summary>
    HideWhenNear,

    /// <summary>
    /// It disappears softly when it is near to the camera, and becomes nearly transparent when it stands between the camera
    /// and what the camera looks at. For trees, rocks and walls.
    /// </summary>
    Fade,
}
