using System;
using CodeBrix.Audio.Engine.Acoustics;
using CodeBrix.Audio.Spatial;
using CodeBrix.Audio.Spatial.Hrtf;
using CodeBrix.Audio.Spatial.Models;

namespace CodeBrix.GameEngine.Audio;

/// <summary>
/// How the 3D sound of a <see cref="SoundStage"/> is made; see <see cref="SoundStage.Spatial"/>. Nothing here has to be set,
/// and nothing here is heard while <see cref="SoundStage.Use3DSound"/> is off. Everything can be changed while sounds play:
/// they go over to it smoothly.
/// </summary>
public sealed class SpatialSoundSettings
{
    private readonly Action _changed;
    private AcousticLocation? _location;
    private float _echo = 1f;
    private SpatialOutputMode _output = SpatialOutputMode.Headphones;
    private HrtfModel? _headModel;
    private PerspectiveCorrection? _perspective;
    private AirAbsorptionModel? _air;
    private float _metresPerUnit = 1f;
    private int _maximumShortSounds = 16;

    internal SpatialSoundSettings(Action changed) => _changed = changed;

    /// <summary>
    /// Gets or sets the place the listener is in, for its echo: <see cref="AcousticLocations.Forest"/>,
    /// <see cref="AcousticLocations.Cathedral"/> and many others. <see langword="null"/>, the default, is a place without an
    /// echo. The place goes along with the listener.
    /// </summary>
    /// <remarks>A new place is prepared on the calling thread, so choose it while a level loads where that matters.</remarks>
    public AcousticLocation? Location
    {
        get => _location;
        set => Set(ref _location, value);
    }

    /// <summary>Gets or sets how strong the echo of <see cref="Location"/> is: 1, the default, as the place has it; 0 is none.</summary>
    public float Echo
    {
        get => _echo;
        set => Set(ref _echo, value is >= 0f and <= 4f
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "The echo must be from 0 to 4."));
    }

    /// <summary>
    /// Gets or sets what the player listens with. <see cref="SpatialOutputMode.Headphones"/>, the default, is the most exact.
    /// <see cref="SpatialOutputMode.AmbisonicHeadphones"/> costs much at once and then little for each further sound: it is
    /// the cheaper way only with a great many of them, and a little less exact. <see cref="SpatialOutputMode.Speakers"/> is for two loudspeakers: left and right, but no front and back.
    /// </summary>
    public SpatialOutputMode Output
    {
        get => _output;
        set => Set(ref _output, Enum.IsDefined(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown output mode."));
    }

    /// <summary>Gets or sets the model of the head, for a game that brings a measured one; <see langword="null"/>, the default, is the built-in one.</summary>
    public HrtfModel? HeadModel
    {
        get => _headModel;
        set => Set(ref _headModel, value);
    }

    /// <summary>
    /// Gets or sets a correction for the picture of a camera with a wide view, which shows things nearer to the middle than
    /// they are heard; <see langword="null"/>, the default, is none.
    /// </summary>
    public PerspectiveCorrection? Perspective
    {
        get => _perspective;
        set => Set(ref _perspective, value);
    }

    /// <summary>
    /// Gets or sets how the air takes the high tones from a started sound that is far away; <see langword="null"/>, the
    /// default, is not at all. It needs the right <see cref="MetresPerUnit"/>, and makes far sounds a little quieter.
    /// </summary>
    public AirAbsorptionModel? Air
    {
        get => _air;
        set => Set(ref _air, value);
    }

    /// <summary>
    /// Gets or sets how long a unit of the game is, in metres. At first 1. Only <see cref="PlacedSound.Doppler"/>,
    /// <see cref="Air"/> and sounds very near to the listener need it: a game that measures in pixels and has a figure of 60
    /// pixels takes about 0.03.
    /// </summary>
    public float MetresPerUnit
    {
        get => _metresPerUnit;
        set => Set(ref _metresPerUnit, value > 0f && float.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "The length must be above zero."));
    }

    /// <summary>
    /// Gets or sets how many of the short sounds (<c>TryPlay</c>) are in 3D at once. At first 16. More of them play the simple
    /// way. The limit of their pool applies to all together.
    /// </summary>
    public int MaximumShortSounds
    {
        get => _maximumShortSounds;
        set => Set(ref _maximumShortSounds, value >= 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "The number must be zero or more."));
    }

    private void Set<T>(ref T field, T value)
    {
        if (System.Collections.Generic.EqualityComparer<T>.Default.Equals(field, value))
            return;

        field = value;
        _changed();
    }
}
