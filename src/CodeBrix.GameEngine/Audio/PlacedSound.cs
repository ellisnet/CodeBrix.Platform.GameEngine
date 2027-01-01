using System;
using System.Numerics;
using CodeBrix.Audio.Spatial;

namespace CodeBrix.GameEngine.Audio;

/// <summary>
/// A sound that plays at a place of the game: a fire, a stream, an engine, a voice that walks along. Get one from
/// <see cref="SoundStage.Start(string, Vector3, float, bool, SoundFalloff?)"/>; change its values at any time. What is
/// heard follows at the next <see cref="SoundStage.Update"/>, smoothly.
/// </summary>
public sealed class PlacedSound
{
    private readonly SoundStage _stage;
    private Vector3 _place;
    private float _volume;
    private float _occlusion;
    private ThreeBandGains _transmission = new(0.3f, 0.08f, 0.02f);

    internal PlacedSound(SoundStage stage, Func<PlacedSound, PlacedVoice> createVoice, Vector3 place, float volume, bool isLooping, SoundFalloff? falloff)
    {
        _stage = stage;
        CreateVoice = createVoice;
        _place = SoundStage.IsFinite(place) ? place : Vector3.Zero;
        Volume = volume;
        IsLooping = isLooping;
        Falloff = falloff;
    }

    /// <summary>Gets or sets where the sound is. A value that is not a number is ignored.</summary>
    public Vector3 Place
    {
        get => _place;
        set
        {
            if (SoundStage.IsFinite(value))
                _place = value;
        }
    }

    /// <summary>Gets or sets the volume at the place itself, 0 to 1. A value that is not a number is ignored.</summary>
    public float Volume
    {
        get => _volume;
        set
        {
            if (!float.IsNaN(value))
                _volume = Math.Clamp(value, 0f, 1f);
        }
    }

    /// <summary>Gets or sets how the sound becomes quieter with the distance; <see langword="null"/> takes the stage's.</summary>
    public SoundFalloff? Falloff { get; set; }

    /// <summary>
    /// Gets or sets the mixer bus, and with it the volume slider of the player that applies. A bus of the game's own
    /// (<see cref="AudioMixer.GetBus"/>) is possible too, and the sound starts on it if its <see cref="AudioResource"/> is on one.
    /// </summary>
    public AudioBus Bus { get; set; } = AudioBus.Sfx;

    /// <summary>
    /// Gets or sets how important the sound is. When there are more sounds than voices, the more important ones are
    /// heard, and among equals the louder ones.
    /// </summary>
    public int Priority { get; set; }

    /// <summary>
    /// Gets or sets whether a pause of the engine stops the sound: <see langword="null"/> (at first) decides as for every
    /// other sound - endless and long ones stop, short ones play on.
    /// </summary>
    public bool? SuspendOnEnginePause { get; set; }

    /// <summary>
    /// Gets or sets how much of the way to the listener is blocked by a wall or something else, 0 (free, at first) to 1. The
    /// game finds it out itself. In 3D sound it muffles the sound and leaves its echo; without, it only makes it quieter. A
    /// value that is not a number is ignored.
    /// </summary>
    public float Occlusion
    {
        get => _occlusion;
        set
        {
            if (!float.IsNaN(value))
                _occlusion = Math.Clamp(value, 0f, 1f);
        }
    }

    /// <summary>
    /// Gets or sets what still passes through that wall of the low, middle and high tones, 0 to 1 each. At first that of a
    /// house wall: some of the low ones and nearly none of the high ones. Values that are not numbers are ignored.
    /// </summary>
    public ThreeBandGains Transmission
    {
        get => _transmission;
        set
        {
            if (float.IsFinite(value.Low + value.Mid + value.High))
                _transmission = new ThreeBandGains(Math.Clamp(value.Low, 0f, 1f), Math.Clamp(value.Mid, 0f, 1f), Math.Clamp(value.High, 0f, 1f));
        }
    }

    /// <summary>
    /// Gets or sets whether the sound becomes higher while it comes nearer and lower while it goes away, as a passing car
    /// does. At first off. Only in 3D sound, and it needs the right <see cref="SpatialSoundSettings.MetresPerUnit"/>. Not for
    /// something that jumps to another place.
    /// </summary>
    public bool Doppler { get; set; }

    /// <summary>Gets whether the sound goes round and round.</summary>
    public bool IsLooping { get; }

    /// <summary>Gets whether the sound goes on. It is <see langword="false"/> after <see cref="Stop"/> and after its end.</summary>
    public bool IsPlaying { get; internal set; } = true;

    /// <summary>
    /// Gets whether the sound has one of the voices of the stage at the moment. A loop that is too far away to be heard,
    /// or less important than others, waits without one and comes back by itself.
    /// </summary>
    public bool IsHeard { get; internal set; }

    /// <summary>Gets how it reached the listener at the last update, before the volume sliders of the player.</summary>
    public HeardSound Heard { get; internal set; }

    /// <summary>The volume that reaches the listener when nothing is in the way, before the sliders.</summary>
    internal float Loudness => _volume * Heard.Volume;

    /// <summary>What the wall leaves of the volume without 3D sound: as much energy as in the three bands together.</summary>
    internal float PartThatPasses
    {
        get
        {
            if (_occlusion <= 0f)
                return 1f;

            float low = 1f - (_occlusion * (1f - _transmission.Low));
            float mid = 1f - (_occlusion * (1f - _transmission.Mid));
            float high = 1f - (_occlusion * (1f - _transmission.High));
            return MathF.Sqrt(((low * low) + (mid * mid) + (high * high)) / 3f);
        }
    }

    internal Func<PlacedSound, PlacedVoice> CreateVoice { get; }

    internal PlacedVoice? Voice { get; set; }

    /// <summary>Whether its distance in a 3D scene is the true one; see <see cref="SpatialSpace"/>.</summary>
    internal bool NeedsTrueDistance { get; set; }

    /// <summary>Moves the sound in a flat game.</summary>
    /// <param name="place">The place on the screen or on the ground.</param>
    public void MoveTo(Vector2 place) => Place = SoundStage.OnGround(place);

    /// <summary>Fades the sound out quickly and ends it for good.</summary>
    public void Stop() => _stage.Stop(this);
}
