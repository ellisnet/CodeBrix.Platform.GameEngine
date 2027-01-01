using System;

namespace CodeBrix.Platform.GameEngine.Host.Input.Gamepad;

/// <summary>
/// Identifies why SDL gamepad support could not be started.
/// </summary>
/// <remarks>
/// This is the machine-readable counterpart to <see cref="SdlGamepadManager.UnavailableReason"/>.
/// Branch on this; show the reason text to the player.
/// </remarks>
public enum SdlGamepadUnavailableCause
{
    /// <summary>
    /// Gamepad support started successfully. No failure occurred.
    /// </summary>
    None = 0,

    /// <summary>
    /// The SDL native library could not be found or loaded.
    /// </summary>
    /// <remarks>
    /// The library ships inside the application on every platform, so this indicates a packaging problem and
    /// is worth reporting as a bug.
    /// </remarks>
    NativeLibraryMissing = 1,

    /// <summary>
    /// SDL loaded, but initializing its gamepad subsystem failed.
    /// </summary>
    SubsystemInitializationFailed = 2,
}
