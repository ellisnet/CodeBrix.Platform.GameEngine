using System;
using System.Buffers;
using System.Runtime.InteropServices;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.Platform.GameEngine.Drawing.Direct; //CodeBrix (not from Gondwana)

/// <summary>
/// How a light fades from its center to its edge: the four stops of its gradient.
/// </summary>
internal readonly record struct RadialFalloff(
    GfxColor Inner, GfxColor Middle, GfxColor Outer, float Hotspot, float Midpoint, float RadiusWorldPx);

/// <summary>
/// The area that a light of some size reaches, in world pixels relative to its center: an outline that ends at the
/// walls, and for a grid of places how much of the light arrives there.
/// </summary>
/// <remarks>
/// The grid is in a rented array, which <see cref="Dispose"/> gives back.
/// </remarks>
internal sealed class SoftLitArea(GfxPath outline, byte[] shares, int columns, int rows, float left, float top, float cell, float firstBlock)
    : IDisposable
{
    private const int FalloffSteps = 1024;

    [ThreadStatic] private static uint[]? _pixels;
    [ThreadStatic] private static uint[]? _falloffColors;

    private byte[]? _shares = shares;
    private GfxShader? _mask;

    /// <summary>Gets everything that at least a part of the light reaches.</summary>
    internal GfxPath Outline => outline;

    /// <summary>Gets how far the nearest blocker is from the center.</summary>
    internal float FirstBlock => firstBlock;

    /// <summary>Gets how much of the light arrives at a place, from 0 to 1, without mixing neighbors.</summary>
    internal float ShareAt(double x, double y)
        => _shares![(int)Math.Floor((y - top) / cell) * columns + (int)Math.Floor((x - left) / cell)] / 255f;

    /// <summary>Gets a shader whose alpha says how much of the light arrives. It belongs to this object.</summary>
    internal GfxShader Mask => _mask ??= MakeMask();

    /// <summary>
    /// Makes a shader of the light as it arrives: its falloff and the shadows in one image.
    /// </summary>
    /// <remarks>
    /// The CPU tier draws it about as fast as the gradient alone, while a gradient times a mask takes twice as long.
    /// </remarks>
    internal GfxShader MakeGlow(in RadialFalloff falloff)
    {
        var colors = MakeFalloffColors(falloff);
        var pixels = GetPixels();
        float toStep = (FalloffSteps - 1) / falloff.RadiusWorldPx;

        for (int row = 0; row < rows; row++)
        {
            var shares = _shares.AsSpan(row * columns, columns);
            var line = pixels.AsSpan(row * columns, columns);
            float y = (top + (row + 0.5f) * cell) * toStep;
            float x = (left + 0.5f * cell) * toStep, step = cell * toStep;

            for (int column = 0; column < shares.Length; column++)
            {
                uint share = shares[column];

                if (share == 0)
                {
                    line[column] = 0;
                    continue;
                }

                float across = x + column * step;
                uint color = colors[Math.Min((int)(MathF.Sqrt(across * across + y * y) + 0.5f), FalloffSteps - 1)];

                if (share < 255)
                {
                    // Two channels at a time, divided by 255.
                    uint even = (color & 0x00FF00FF) * share + 0x00800080, odd = ((color >> 8) & 0x00FF00FF) * share + 0x00800080;
                    even = ((even + ((even >> 8) & 0x00FF00FF)) >> 8) & 0x00FF00FF;
                    odd = (odd + ((odd >> 8) & 0x00FF00FF)) & 0xFF00FF00;
                    color = even | odd;
                }

                line[column] = color;
            }
        }

        return MakeImageShader(pixels);
    }

    public void Dispose()
    {
        outline.Dispose();
        _mask?.Dispose();
        _mask = null;

        if (_shares is not null)
            ArrayPool<byte>.Shared.Return(_shares);

        _shares = null;
    }

    private static uint[] MakeFalloffColors(in RadialFalloff falloff)
    {
        var colors = _falloffColors ??= new uint[FalloffSteps];

        for (int i = 0; i < FalloffSteps; i++)
        {
            float at = i / (float)(FalloffSteps - 1);

            colors[i] = at <= falloff.Hotspot
                ? Mix(falloff.Inner, falloff.Inner, 0f)
                : at <= falloff.Midpoint
                    ? Mix(falloff.Inner, falloff.Middle, (at - falloff.Hotspot) / (falloff.Midpoint - falloff.Hotspot))
                    : Mix(falloff.Middle, falloff.Outer, (at - falloff.Midpoint) / (1f - falloff.Midpoint));
        }

        return colors;
    }

    // Premultiplied, with blue in the lowest byte.
    private static uint Mix(GfxColor from, GfxColor to, float share)
    {
        float alpha = from.Alpha + (to.Alpha - from.Alpha) * share;

        uint Channel(byte first, byte second)
            => (uint)((first + (second - first) * share) * alpha / 255f + 0.5f);

        return (uint)(alpha + 0.5f) << 24 | Channel(from.Red, to.Red) << 16 | Channel(from.Green, to.Green) << 8 | Channel(from.Blue, to.Blue);
    }

    // With four equal channels, as the CPU mixes the neighboring places of an image with only alpha far more slowly.
    private GfxShader MakeMask()
    {
        var pixels = GetPixels();

        for (int i = 0; i < rows * columns; i++)
            pixels[i] = _shares![i] * 0x01010101u;

        return MakeImageShader(pixels);
    }

    private uint[] GetPixels()
    {
        if (_pixels is null || _pixels.Length < rows * columns)
            _pixels = new uint[rows * columns];

        return _pixels;
    }

    private GfxShader MakeImageShader(uint[] pixels)
    {
        var info = new GfxImageInfo(columns, rows, GfxColorType.Bgra8888, GfxAlphaType.Premul);
        using var image = GfxImage.FromPixelCopy(info, MemoryMarshal.AsBytes(pixels.AsSpan(0, rows * columns)), columns * 4);
        return GfxShader.CreateImage(
            image,
            GfxShaderTileMode.Clamp,
            GfxShaderTileMode.Clamp,
            new GfxSamplingOptions(GfxFilterMode.Linear),
            GfxMatrix.CreateScaleTranslation(cell, cell, left, top));
    }
}
