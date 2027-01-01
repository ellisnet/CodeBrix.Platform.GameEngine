using System;
using System.Collections.Generic;
using System.IO;
using CodeBrix.Audio.Wave;

namespace CodeBrix.GameEngine.Audio; //CodeBrix (not from Gondwana)

/// <summary>
/// A short sound effect decoded ONCE into raw float PCM in memory, so it can be played many
/// times (and by many overlapping voices) with zero per-play decode, file, or allocation cost
/// on the real-time audio thread. This is the classic preload-to-PCM pattern for rapid-fire
/// game sound effects.
/// </summary>
/// <remarks>
/// <para>
/// One <see cref="CachedSound"/> holds the decoded samples; any number of
/// <see cref="CachedSoundSampleProvider"/> readers (one per play) share that single array.
/// <see cref="AudioResourceManager"/> preloads qualifying short effects automatically (see
/// <see cref="AudioResourceManager.PreloadShortSoundEffectMaxSeconds"/>) and
/// <see cref="SfxVoicePool"/> plays them; these constructors exist for games that manage
/// cached sounds directly.
/// </para>
/// <para>
/// When the app has pinned the device format (<see cref="AudioSystem.Initialize"/>) and the
/// source's sample rate differs, decoding rate-converts to the device rate up front — so
/// playback never needs a conversion stage. Reserve streaming readers for long,
/// single-instance material (music, ambience); preloading those would hold minutes of raw
/// PCM in memory.
/// </para>
/// </remarks>
public sealed class CachedSound
{
    /// <summary>
    /// The decoded samples: 32-bit float PCM, interleaved when multi-channel.
    /// Treat as read-only — every reader over this sound shares this one array.
    /// </summary>
    public float[] AudioData { get; }

    /// <summary>The format of <see cref="AudioData"/> (IEEE float, decoded rate and channels).</summary>
    public WaveFormat WaveFormat { get; }

    /// <summary>The sample rate of the decoded data in Hz.</summary>
    public int SampleRate => WaveFormat.SampleRate;

    /// <summary>The channel count of the decoded data.</summary>
    public int Channels => WaveFormat.Channels;

    /// <summary>The total duration of the decoded sound.</summary>
    public TimeSpan Duration =>
        TimeSpan.FromSeconds(AudioData.Length / (double)(SampleRate * Channels));

    private float _monoLevel;

    /// <summary>
    /// What makes up for the loudness that is lost when the two sides of the sound are put together: 1 when they are alike,
    /// more when they differ.
    /// </summary>
    internal float MonoLevel => _monoLevel > 0f ? _monoLevel : _monoLevel = MeasureMonoLevel();

    private float MeasureMonoLevel()
    {
        int channels = Channels;
        if (channels < 2)
            return 1f;

        double sides = 0.0;
        double middle = 0.0;
        for (int i = 0; i + 1 < AudioData.Length; i += channels)
        {
            double left = AudioData[i];
            double right = AudioData[i + 1];
            double sum = (left + right) * 0.5;
            sides += ((left * left) + (right * right)) * 0.5;
            middle += sum * sum;
        }

        return sides <= 0.0 ? 1f : (float)Math.Clamp(Math.Sqrt(sides / Math.Max(middle, 1e-12)), 1.0, 2.0);
    }

    /// <summary>
    /// Decodes the given sample source to the end into memory. The caller keeps ownership of
    /// the source (dispose it afterwards if it is disposable).
    /// </summary>
    /// <param name="source">The sample source to decode; it is read to the end.</param>
    public CachedSound(ISampleProvider source)
    {
        ArgumentNullException.ThrowIfNull(source);

        var provider = source;
        if (AudioSystem.IsInitialized && provider.WaveFormat.SampleRate != AudioSystem.DeviceSampleRate)
        {
            // The app pinned the device rate and this source differs — convert once, at
            // decode time, so no per-play conversion stage is ever needed (CodeBrix.Audio
            // has no resampler; an odd-rate voice would be rejected at Init).
            provider = new VariableRateSampleProvider(provider, AudioSystem.DeviceSampleRate);
        }

        var samples = new List<float>();
        var chunk = new float[provider.WaveFormat.SampleRate * provider.WaveFormat.Channels];
        int read;
        while ((read = provider.Read(chunk)) > 0)
        {
            samples.AddRange(chunk.AsSpan(0, read));
        }

        AudioData = samples.ToArray();
        WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(
            provider.WaveFormat.SampleRate, provider.WaveFormat.Channels);
    }

    /// <summary>
    /// Decodes the given wave stream to the end into memory. The caller keeps ownership of
    /// the stream (dispose it afterwards).
    /// </summary>
    /// <param name="source">The wave stream to decode; it is read to the end.</param>
    public CachedSound(WaveStream source)
        : this((source ?? throw new ArgumentNullException(nameof(source))).ToSampleProvider())
    { }

    /// <summary>
    /// Loads and decodes an audio file into memory in one step, using the same format
    /// registry as <see cref="AudioResourceManager"/> (<see cref="PlatformAudioFactory"/>).
    /// </summary>
    /// <param name="filePath">The path to the audio file on disk.</param>
    /// <returns>The decoded sound.</returns>
    public static CachedSound FromFile(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        var (readerFactory, _) = PlatformAudioFactory.GetReaderFactory(filePath);
        using var fileStream = File.OpenRead(filePath);
        using var reader = readerFactory(fileStream);
        return new CachedSound(reader);
    }

    /// <summary>
    /// Loads and decodes an audio file from a stream, as <see cref="FromFile"/> does from the disk.
    /// </summary>
    /// <param name="stream">The file. The stream need not be able to seek, and stays open.</param>
    /// <param name="fileNameOrExtension">The name of the file or its extension with the dot, which tells the format.</param>
    /// <returns>The decoded sound.</returns>
    /// <exception cref="NotSupportedException">There is no reader for the format, or it can only read from the disk.</exception>
    public static CachedSound FromStream(Stream stream, string fileNameOrExtension)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileNameOrExtension);

        var (readerFactory, requiresFile) = PlatformAudioFactory.GetReaderFactory(fileNameOrExtension);
        if (requiresFile)
        {
            throw new NotSupportedException(
                $"The reader registered for '{Path.GetExtension(fileNameOrExtension)}' needs a file on the disk. Use {nameof(FromFile)}.");
        }

        using var copy = Files.StreamOpener.Copy(stream);
        using var reader = readerFactory(copy);
        return new CachedSound(reader);
    }
}
