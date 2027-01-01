using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.GameEngine.Tests;

/// <summary>Files in memory for the tests of maps and atlases, and a list of the names that were asked for.</summary>
internal sealed class TiledTestFiles
{
    private readonly Dictionary<string, byte[]> _files = new(StringComparer.Ordinal);

    /// <summary>Gets the names that were opened, in order.</summary>
    public List<string> Opened { get; } = [];

    /// <summary>Gets the number of streams that were opened and not disposed.</summary>
    public int Open { get; private set; }

    /// <summary>Adds a text file.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="text">Its text.</param>
    /// <returns>These files.</returns>
    public TiledTestFiles Text(string name, string text)
    {
        _files[name] = Encoding.UTF8.GetBytes(text);
        return this;
    }

    /// <summary>Adds a PNG picture.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="width">Its width.</param>
    /// <param name="height">Its height.</param>
    /// <param name="paint">Gives the colour of each pixel; null for grey.</param>
    /// <returns>These files.</returns>
    public TiledTestFiles Picture(string name, int width, int height, Func<int, int, GfxColor>? paint = null)
    {
        using var bitmap = Bitmap(width, height, paint);
        using var image = GfxImage.FromBitmap(bitmap);
        using var data = image.Encode(GfxEncodedImageFormat.Png, 100);
        _files[name] = data.ToArray();
        return this;
    }

    /// <summary>Makes a bitmap.</summary>
    /// <param name="width">Its width.</param>
    /// <param name="height">Its height.</param>
    /// <param name="paint">Gives the colour of each pixel; null for grey.</param>
    /// <returns>The bitmap.</returns>
    public static GfxBitmap Bitmap(int width, int height, Func<int, int, GfxColor>? paint = null)
    {
        var bitmap = new GfxBitmap(new GfxImageInfo(width, height, GfxColorType.Rgba8888, GfxAlphaType.Premul));
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
                bitmap.SetPixel(x, y, paint?.Invoke(x, y) ?? GfxColors.Gray);
        }

        return bitmap;
    }

    /// <summary>Opens a file.</summary>
    /// <param name="name">Its name.</param>
    /// <returns>The stream.</returns>
    public Stream OpenFile(string name)
    {
        Opened.Add(name);
        if (!_files.TryGetValue(name, out byte[]? bytes))
            throw new FileNotFoundException($"There is no file {name}.", name);
        Open++;
        return new CountedStream(this, bytes);
    }

    private sealed class CountedStream(TiledTestFiles files, byte[] bytes) : MemoryStream(bytes, writable: false)
    {
        private bool _closed;

        protected override void Dispose(bool disposing)
        {
            if (!_closed)
                files.Open--;
            _closed = true;
            base.Dispose(disposing);
        }
    }
}
