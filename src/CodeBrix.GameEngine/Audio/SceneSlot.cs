using System;
using System.Threading;
using CodeBrix.Audio.Engine.Acoustics;
using CodeBrix.Audio.Spatial;
using CodeBrix.Audio.Spatial.Hrtf;
using CodeBrix.Audio.Spatial.Models;

namespace CodeBrix.GameEngine.Audio;

/// <summary>
/// One 3D scene of a <see cref="StageOutput"/>. Usually there is one; while a scene with other settings takes over there are
/// two, and one that is no longer needed goes on until its last echo is over.
/// </summary>
internal sealed class SceneSlot
{
    private const int Live = 0;
    private const int Retiring = 1;
    private const int Done = 2;

    // -100 dB.
    private const float Inaudible = 1e-5f;

    // Echoes can be a second apart, in a canyon for example.
    private const float SecondsToSleep = 3f;

    private readonly float[] _buffer = new float[StageOutput.BlockFrames * 2];
    private readonly int _framesToSleep;
    private int _silentFrames;
    private int _state;

    internal SceneSlot(int sampleRate, SpatialSoundSettings settings)
    {
        Output = settings.Output;
        HeadModel = settings.HeadModel;
        Scene = new SpatialScene(sampleRate, new SpatialSceneOptions
        {
            SubBlockFrames = StageOutput.BlockFrames,
            OutputMode = Output,
            Hrtf = HeadModel,
            DistanceModel = DistanceModel.None,
            AirAbsorption = AirAbsorptionModel.None,
            Location = settings.Location,
        })
        {
            MasterGain = AudioMixer.HeardMasterVolume,
        };
        _framesToSleep = (int)(sampleRate * SecondsToSleep);
        _silentFrames = _framesToSleep;
        Loudness = LoudnessOf(Output);
    }

    internal SpatialScene Scene { get; }

    internal SpatialOutputMode Output { get; }

    internal HrtfModel? HeadModel { get; }

    /// <summary>The gain that makes a sound as loud as it is the simple way.</summary>
    internal float Loudness { get; }

    /// <summary>How many feeds have laid down something for the next block. Audio thread only.</summary>
    internal int Fed { get; set; }

    internal bool IsDone => Volatile.Read(ref _state) == Done;

    internal bool IsLive => Volatile.Read(ref _state) == Live;

    internal bool Fits(SpatialSoundSettings settings) =>
        Output == settings.Output && ReferenceEquals(HeadModel, settings.HeadModel);

    internal void Retire() => Interlocked.CompareExchange(ref _state, Retiring, Live);

    /// <summary>Takes <see cref="Retire"/> back.</summary>
    /// <returns><see langword="false"/> if it is over already.</returns>
    internal bool Revive() => Interlocked.CompareExchange(ref _state, Live, Retiring) != Done;

    internal void Apply(SpatialSoundSettings settings)
    {
        AcousticLocation location = settings.Location ?? AcousticLocation.None;
        if (!ReferenceEquals(Scene.Location, location) && !(IsNone(location) && IsNone(Scene.Location)))
            Scene.Location = location;
        if (!ReferenceEquals(Scene.Listener.PerspectiveCorrection, settings.Perspective))
            Scene.Listener.PerspectiveCorrection = settings.Perspective;
    }

    /// <summary>How many frames a sound needs on its way through the scene.</summary>
    internal int MeasureLatency() => Output == SpatialOutputMode.Speakers
        ? 0
        : Math.Clamp(Scene.Hrtf.CreateRenderer(new HrtfRendererSetup(Scene.SampleRate, StageOutput.BlockFrames)).LatencyFrames, 0, 4096);

    /// <summary>Adds the next block to the mix. Costs nothing when the scene has been silent for some time.</summary>
    internal void Render(Span<float> mix, float from, float to)
    {
        if (Fed > 0)
            _silentFrames = 0;

        Fed = 0;
        if (_silentFrames >= _framesToSleep)
        {
            Interlocked.CompareExchange(ref _state, Done, Retiring);
            return;
        }

        Scene.Read(_buffer);
        float peak = 0f;
        float step = (to - from) / StageOutput.BlockFrames;
        for (int frame = 0; frame < StageOutput.BlockFrames; frame++)
        {
            float gain = from + (step * (frame + 1));
            float left = _buffer[frame * 2];
            float right = _buffer[(frame * 2) + 1];
            mix[frame * 2] += left * gain;
            mix[(frame * 2) + 1] += right * gain;
            peak = MathF.Max(peak, MathF.Max(MathF.Abs(left), MathF.Abs(right)));
        }

        _silentFrames = peak > Inaudible ? 0 : _silentFrames + StageOutput.BlockFrames;
    }

    private static bool IsNone(AcousticLocation location) => location.Kind == AcousticLocationKind.None;

    // Measured with noise that has the same energy in each octave, over the directions. Single directions differ by up to
    // 3 dB from it, as they do for real ears: what is behind is quieter than what is at the side.
    private static float LoudnessOf(SpatialOutputMode output) => output switch
    {
        SpatialOutputMode.Speakers => 1f,
        SpatialOutputMode.AmbisonicHeadphones => 0.59f,
        _ => 0.79f,
    };
}
