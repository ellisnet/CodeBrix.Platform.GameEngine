using Campfire.Brix.Game.Play;
using System;
using System.IO;
using System.Text;

namespace Campfire.Brix.Audio;

/// <summary>
/// Makes the sounds that no file has: the voices of the animals, the crackling fire, the crickets, the warning and the
/// little tunes. Every sound is worked out from sines and noise, so the game owns all of them.
/// </summary>
internal static class SoundSynth
{
    // The rate of the sound output, so that nothing has to be converted.
    private const int Rate = 44100;

    /// <summary>Makes the call of the fox: two short yelps and a long one.</summary>
    /// <returns>The sound as a WAV file.</returns>
    public static byte[] FoxCall() => ToWav(Join(
        Voice(0.11f, 620f, 980f, 700f, 0.35f, 0f),
        Silence(0.05f),
        Voice(0.11f, 660f, 1040f, 740f, 0.35f, 0f),
        Silence(0.05f),
        Voice(0.42f, 700f, 1180f, 760f, 0.3f, 5f)));

    /// <summary>Makes the voice of a friend.</summary>
    /// <param name="kind">The friend.</param>
    /// <returns>The sound as a WAV file.</returns>
    public static byte[] Friend(AnimalKind kind) => ToWav(kind switch
    {
        AnimalKind.Cat => Join(Voice(0.62f, 480f, 860f, 520f, 0.45f, 6f), Silence(0.12f), Voice(0.5f, 520f, 900f, 500f, 0.45f, 6f)),
        AnimalKind.Dog => Join(Bark(0.16f, 430f, 190f), Silence(0.1f), Bark(0.16f, 450f, 200f), Silence(0.22f), Bark(0.2f, 470f, 180f)),
        AnimalKind.Pig => Join(Grunt(0.24f, 120f, 185f), Silence(0.09f), Grunt(0.3f, 135f, 210f)),
        AnimalKind.Bunny => Join(Voice(0.09f, 1500f, 2100f, 1700f, 0.12f, 0f), Silence(0.07f), Voice(0.09f, 1600f, 2250f, 1800f, 0.12f, 0f), Silence(0.07f), Voice(0.14f, 1500f, 2350f, 1600f, 0.12f, 0f)),
        _ => Join(Bleat(0.55f, 330f), Silence(0.1f), Bleat(0.7f, 300f)),
    });

    /// <summary>Makes the warning that the fire is low: two soft, deep bells.</summary>
    /// <returns>The sound as a WAV file.</returns>
    public static byte[] LowFire() => ToWav(Tune([(293.7f, 0f), (220f, 0.42f)], 1.5f, 0.9f));

    /// <summary>Makes the tune for a friend that was found.</summary>
    /// <returns>The sound as a WAV file.</returns>
    public static byte[] Found() => ToWav(Tune([(523.3f, 0f), (659.3f, 0.11f), (784f, 0.22f)], 0.8f, 0.7f));

    /// <summary>Makes the tune for a friend that came home.</summary>
    /// <returns>The sound as a WAV file.</returns>
    public static byte[] Home() => ToWav(Tune([(523.3f, 0f), (659.3f, 0.1f), (784f, 0.2f), (1046.5f, 0.32f)], 1.2f, 0.7f));

    /// <summary>Makes the tune for a won game.</summary>
    /// <returns>The sound as a WAV file.</returns>
    public static byte[] Won() => ToWav(Tune(
        [(392f, 0f), (523.3f, 0.18f), (659.3f, 0.36f), (784f, 0.54f), (659.3f, 0.78f), (784f, 0.96f), (1046.5f, 1.2f), (523.3f, 1.2f), (659.3f, 1.2f)], 2.2f, 0.55f));

    /// <summary>Makes the tune for a lost game.</summary>
    /// <returns>The sound as a WAV file.</returns>
    public static byte[] Lost() => ToWav(Tune([(392f, 0f), (349.2f, 0.35f), (311.1f, 0.7f), (261.6f, 1.1f), (196f, 1.1f)], 2.4f, 0.65f));

    /// <summary>Makes the crackling of the campfire; its end fits its start.</summary>
    /// <returns>The sound as a WAV file.</returns>
    public static byte[] Fire()
    {
        var random = new Random(4);
        float[] sound = new float[Rate * 6];
        float slow = 0f;
        float deep = 0f;
        for (int index = 0; index < sound.Length; index++)
        {
            slow += ((random.NextSingle() * 2f) - 1f - slow) * 0.06f;
            deep += (slow - deep) * 0.03f;
            sound[index] = (slow * 0.18f) + (deep * 1.1f);
        }

        for (int crack = 0; crack < 70; crack++)
        {
            int start = random.Next(sound.Length);
            float loudness = 0.08f + (0.5f * MathF.Pow(random.NextSingle(), 3f));
            float length = Rate * (0.002f + (random.NextSingle() * 0.008f));
            for (int index = 0; index < length * 5f; index++)
                sound[(start + index) % sound.Length] += ((random.NextSingle() * 2f) - 1f) * loudness * MathF.Exp(-index / length);
        }

        return ToWav(MakeLoop(sound));
    }

    /// <summary>Makes the crickets of the night; the end fits the start.</summary>
    /// <returns>The sound as a WAV file.</returns>
    public static byte[] Night()
    {
        var random = new Random(9);
        float[] sound = new float[Rate * 8];
        foreach ((float pitch, float pause, float loudness) in new[] { (4300f, 0.95f, 0.05f), (3850f, 1.33f, 0.035f), (4720f, 1.77f, 0.02f) })
        {
            for (float start = random.NextSingle(); start < 7.4f; start += pause * (0.9f + (0.2f * random.NextSingle())))
            {
                for (int index = 0; index < Rate * 0.36f; index++)
                {
                    float time = index / (float)Rate;
                    float chirp = MathF.Max(0f, MathF.Sin(time * MathF.Tau * 28f));
                    int place = (int)(start * Rate) + index;
                    if (place < sound.Length)
                        sound[place] += MathF.Sin(time * MathF.Tau * pitch) * chirp * Fade(time, 0.36f, 0.05f) * loudness;
                }
            }
        }

        return ToWav(sound);
    }

    // A voice that glides up and down again, with overtones and a little breath.
    private static float[] Voice(float seconds, float from, float over, float to, float overtones, float vibrato)
    {
        float[] sound = new float[(int)(seconds * Rate)];
        float phase = 0f;
        for (int index = 0; index < sound.Length; index++)
        {
            float time = index / (float)Rate;
            float part = time / seconds;
            float pitch = part < 0.4f ? float.Lerp(from, over, Ease(part / 0.4f)) : float.Lerp(over, to, Ease((part - 0.4f) / 0.6f));
            pitch *= 1f + (vibrato > 0f ? 0.018f * MathF.Sin(time * MathF.Tau * vibrato) : 0f);
            phase += pitch * MathF.Tau / Rate;
            float value = MathF.Sin(phase) + (overtones * MathF.Sin(phase * 2f)) + (overtones * 0.7f * MathF.Sin(phase * 3f)) + (overtones * 0.35f * MathF.Sin(phase * 4f));
            sound[index] = value * 0.42f * Fade(time, seconds, MathF.Min(0.05f, seconds * 0.3f));
        }

        return sound;
    }

    private static float[] Bark(float seconds, float from, float to)
    {
        var random = new Random(2);
        float[] sound = new float[(int)(seconds * Rate)];
        float phase = 0f;
        float breath = 0f;
        for (int index = 0; index < sound.Length; index++)
        {
            float time = index / (float)Rate;
            phase += float.Lerp(from, to, Ease(time / seconds)) * MathF.Tau / Rate;
            breath += ((random.NextSingle() * 2f) - 1f - breath) * 0.25f;
            float value = MathF.Tanh(2.2f * (MathF.Sin(phase) + (0.5f * MathF.Sin(phase * 2f)) + (0.4f * MathF.Sin(phase * 3f)))) + (breath * 0.9f);
            sound[index] = value * 0.5f * Fade(time, seconds, 0.02f) * MathF.Exp(-time * 6f);
        }

        return sound;
    }

    private static float[] Grunt(float seconds, float from, float to)
    {
        var random = new Random(3);
        float[] sound = new float[(int)(seconds * Rate)];
        float phase = 0f;
        float breath = 0f;
        for (int index = 0; index < sound.Length; index++)
        {
            float time = index / (float)Rate;
            phase += float.Lerp(from, to, time / seconds) * MathF.Tau / Rate;
            breath += ((random.NextSingle() * 2f) - 1f - breath) * 0.35f;
            float saw = (phase % MathF.Tau / MathF.PI) - 1f;
            float rattle = 0.62f + (0.38f * MathF.Sin(time * MathF.Tau * 31f));
            sound[index] = ((saw * 0.55f) + (MathF.Sin(phase * 5f) * 0.25f) + (breath * 0.5f)) * rattle * 0.6f * Fade(time, seconds, 0.035f);
        }

        return sound;
    }

    private static float[] Bleat(float seconds, float pitch)
    {
        float[] sound = Voice(seconds, pitch * 1.06f, pitch * 1.12f, pitch * 0.94f, 0.6f, 9f);
        for (int index = 0; index < sound.Length; index++)
            sound[index] *= 0.72f + (0.28f * MathF.Sin(index / (float)Rate * MathF.Tau * 9f));
        return sound;
    }

    // Notes that ring out like a small bell.
    private static float[] Tune((float Pitch, float Start)[] notes, float ringSeconds, float loudness)
    {
        float[] sound = new float[(int)((notes[^1].Start + ringSeconds) * Rate)];
        foreach ((float pitch, float start) in notes)
        {
            int first = (int)(start * Rate);
            for (int index = first; index < sound.Length; index++)
            {
                float time = (index - first) / (float)Rate;
                float fade = MathF.Exp(-time * 4.5f / ringSeconds) * MathF.Min(1f, time * 200f);
                float angle = time * MathF.Tau * pitch;
                sound[index] += (MathF.Sin(angle) + (0.3f * MathF.Sin(angle * 2f) * MathF.Exp(-time * 5f)) + (0.12f * MathF.Sin(angle * 4.1f) * MathF.Exp(-time * 12f))) * fade * loudness * 0.4f;
            }
        }

        int fadeLength = Rate / 20;
        for (int index = 0; index < fadeLength; index++)
            sound[^(index + 1)] *= index / (float)fadeLength;
        return sound;
    }

    private static float[] MakeLoop(float[] sound)
    {
        // The last part is blended over the first one and cut off.
        int blend = Rate / 4;
        float[] loop = new float[sound.Length - blend];
        Array.Copy(sound, loop, loop.Length);
        for (int index = 0; index < blend; index++)
        {
            float part = index / (float)blend;
            loop[index] = (loop[index] * part) + (sound[loop.Length + index] * (1f - part));
        }

        return loop;
    }

    private static float[] Silence(float seconds) => new float[(int)(seconds * Rate)];

    private static float[] Join(params float[][] parts)
    {
        int length = 0;
        foreach (float[] part in parts)
            length += part.Length;
        float[] sound = new float[length];
        int start = 0;
        foreach (float[] part in parts)
        {
            part.CopyTo(sound, start);
            start += part.Length;
        }

        return sound;
    }

    private static float Ease(float part) => part * part * (3f - (2f * part));

    private static float Fade(float time, float seconds, float fade) => Math.Clamp(MathF.Min(time, seconds - time) / fade, 0f, 1f);

    private static byte[] ToWav(float[] sound)
    {
        using var file = new MemoryStream();
        using (var writer = new BinaryWriter(file, Encoding.ASCII))
        {
            int bytes = sound.Length * 2;
            writer.Write("RIFF"u8);
            writer.Write(36 + bytes);
            writer.Write("WAVEfmt "u8);
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(Rate);
            writer.Write(Rate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write("data"u8);
            writer.Write(bytes);
            foreach (float value in sound)
                writer.Write((short)(Math.Clamp(value, -1f, 1f) * 32000f));
        }

        return file.ToArray();
    }
}
