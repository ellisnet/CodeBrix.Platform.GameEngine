using System;
using System.IO;
using System.Text;
using EffectsDemo.Game.Play;

namespace EffectsDemo.Game.Hosting;

/// <summary>Makes the sounds of the wet log from noise and sines, so that the demo needs no file for them.</summary>
public static class SoundSynth
{
    /// <summary>How many values a second of a sound has.</summary>
    public const int Rate = 44100;

    /// <summary>Makes the log on the fire: a knock when it lands, and a hiss with a few pops that gets stronger until the bang.</summary>
    /// <returns>The sound as a WAV file.</returns>
    public static byte[] Hiss()
    {
        var random = new Random(12);
        float[] sound = new float[(int)(WetLog.Seconds * Rate)];
        float slow = 0f;
        float soft = 0f;
        float waver = 0f;
        for (int index = 0; index < sound.Length; index++)
        {
            float time = index / (float)Rate;
            float noise = Noise(random);

            // Only the high part of the noise hisses, and it is never quite steady.
            slow += (noise - slow) * 0.35f;
            soft += ((noise - slow) - soft) * 0.7f;
            waver += (Noise(random) - waver) * 0.0006f;
            float loudness = Math.Clamp((time - 0.45f) * 1.6f, 0f, 1f) * (0.10f + (0.16f * MathF.Pow(time / WetLog.Seconds, 3f)));
            sound[index] = soft * loudness * Math.Clamp(1f + (waver * 22f), 0.35f, 1.7f);
        }

        AddKnock(sound, 0.42f);
        foreach (float pop in WetLog.Pops)
            AddCrack(sound, random, pop, 0.45f, 0.004f);

        // No click at the end: the bang takes over there.
        int fade = Rate / 100;
        for (int index = 0; index < fade; index++)
            sound[^(index + 1)] *= index / (float)fade;
        return ToWav(sound);
    }

    /// <summary>Makes the bang: a deep thump with a crack, and then the crackling of many sparks that dies away.</summary>
    /// <returns>The sound as a WAV file.</returns>
    public static byte[] Bang()
    {
        var random = new Random(5);
        float[] sound = new float[(int)(5f * Rate)];
        float phase = 0f;
        float rumble = 0f;
        for (int index = 0; index < sound.Length; index++)
        {
            float time = index / (float)Rate;
            float noise = Noise(random);
            rumble += (noise - rumble) * (0.02f + (0.4f * MathF.Exp(-time * 14f)));
            phase += (42f + (120f * MathF.Exp(-time * 16f))) * MathF.Tau / Rate;
            float thump = MathF.Sin(phase) * MathF.Exp(-time * 5.5f);
            float crack = noise * 0.9f * MathF.Exp(-time * 42f);
            float roll = rumble * 2.2f * MathF.Exp(-time * 3.4f);
            sound[index] = MathF.Tanh(1.7f * (thump + crack + roll)) * 0.72f * MathF.Min(1f, time * 1500f);
        }

        // Sparks crackle: very many at first, and then fewer and quieter ones.
        for (int spark = 0; spark < 190; spark++)
        {
            float part = random.NextSingle();
            float start = 0.12f + (4f * part * part);
            AddCrack(sound, random, start, 0.26f * MathF.Exp(-start * 0.75f) * (0.35f + random.NextSingle()), 0.0012f + (0.003f * random.NextSingle()));
        }

        int fade = Rate / 4;
        for (int index = 0; index < fade; index++)
            sound[^(index + 1)] *= index / (float)fade;
        return ToWav(sound);
    }

    private static float Noise(Random random) => (random.NextSingle() * 2f) - 1f;

    private static void AddKnock(float[] sound, float start)
    {
        int first = (int)(start * Rate);
        for (int index = first; index < Math.Min(sound.Length, first + (Rate / 4)); index++)
        {
            float time = (index - first) / (float)Rate;
            float wood = MathF.Sin(time * MathF.Tau * 165f) + (0.6f * MathF.Sin(time * MathF.Tau * 412f) * MathF.Exp(-time * 30f));
            sound[index] += wood * 0.5f * MathF.Exp(-time * 26f) * MathF.Min(1f, time * 900f);
        }
    }

    private static void AddCrack(float[] sound, Random random, float start, float loudness, float seconds)
    {
        int first = (int)(start * Rate);
        float length = seconds * Rate;
        for (int index = 0; index < length * 6f && first + index < sound.Length; index++)
            sound[first + index] += Noise(random) * loudness * MathF.Exp(-index / length);
    }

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
