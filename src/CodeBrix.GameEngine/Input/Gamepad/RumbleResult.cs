namespace CodeBrix.GameEngine.Input.Gamepad;

/// <summary>What became of a request to rumble. Nothing has to be done about any of them: the game goes on without.</summary>
public enum RumbleResult
{
    /// <summary>The gamepad took it.</summary>
    Accepted = 0,

    /// <summary>The gamepad, or its driver, cannot rumble.</summary>
    NotSupported = 1,

    /// <summary>There is no such gamepad, or none at all.</summary>
    NoSuchPad = 2,

    /// <summary>
    /// The gamepads are not read at the moment: the game did not start gamepad support, the engine is paused, or the
    /// player is in another program.
    /// </summary>
    NotStarted = 3,
}
