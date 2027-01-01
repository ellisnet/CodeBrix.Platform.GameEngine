using System;
using System.IO;
using CodeBrix.GraphicsCore.Skia;

namespace Slider.Game; //CodeBrix (not from Gondwana)

/// <summary>
/// The picture of a puzzle: its pixels, and the picture file they came from so that a saved puzzle can
/// carry it along.
/// </summary>
public sealed class PuzzlePicture : IDisposable
{
    /// <summary>The most pixels a picture may have.</summary>
    public const long MaximumPixels = 100_000_000;

    /// <summary>The largest picture file that is read, in bytes.</summary>
    public const long MaximumFileBytes = 64 * 1024 * 1024;

    private PuzzlePicture(GfxBitmap bitmap, byte[] fileBytes)
    {
        Bitmap = bitmap;
        FileBytes = fileBytes;
    }

    /// <summary>Gets the pixels, the right way up.</summary>
    public GfxBitmap Bitmap { get; }

    /// <summary>
    /// Gets the content of the picture file, or <see langword="null"/> for the sample picture, which has none.
    /// </summary>
    public byte[] FileBytes { get; }

    /// <summary>
    /// Creates the picture the sample paints itself.
    /// </summary>
    /// <returns>The picture, which the caller disposes.</returns>
    public static PuzzlePicture CreateSample() => new(SamplePicture.Create(), fileBytes: null);

    /// <summary>
    /// Reads a picture file.
    /// </summary>
    /// <param name="path">The full path of the file.</param>
    /// <returns>The picture, which the caller disposes.</returns>
    /// <exception cref="InvalidDataException">The file is no picture, or the picture is too large.</exception>
    public static PuzzlePicture FromFile(string path)
    {
        if (new FileInfo(path).Length > MaximumFileBytes)
            throw new InvalidDataException("The picture file is too large.");

        return FromBytes(File.ReadAllBytes(path));
    }

    /// <summary>
    /// Decodes the content of a picture file.
    /// </summary>
    /// <param name="fileBytes">The content of the file.</param>
    /// <returns>The picture, which the caller disposes.</returns>
    /// <exception cref="InvalidDataException">
    /// The content is no picture that can be read, or the picture is too large.
    /// </exception>
    public static PuzzlePicture FromBytes(byte[] fileBytes)
    {
        ArgumentNullException.ThrowIfNull(fileBytes);

        using var data = GfxData.CreateCopy(fileBytes);
        using var codec = GfxCodec.Create(data)
            ?? throw new InvalidDataException("The file is not a picture that can be read.");

        //The size is in the header, so an oversized picture is refused before any memory is taken for it.
        if ((long)codec.Info.Width * codec.Info.Height > MaximumPixels)
            throw new InvalidDataException("The picture has too many pixels.");

        var info = new GfxImageInfo(codec.Info.Width, codec.Info.Height, GfxColorType.Rgba8888, GfxAlphaType.Premul);
        var bitmap = GfxBitmap.Decode(codec, info)
            ?? throw new InvalidDataException("The picture is damaged.");

        return new PuzzlePicture(TurnUpright(bitmap, codec.EncodedOrigin), fileBytes);
    }

    /// <summary>
    /// Gets the transform that turns the pixels of a picture file the right way up. Cameras store a picture
    /// as the sensor saw it and only note how the camera was held.
    /// </summary>
    /// <param name="origin">What the file says about the first row and the first column of its pixels.</param>
    /// <param name="width">The width of the stored picture, in pixels.</param>
    /// <param name="height">The height of the stored picture, in pixels.</param>
    /// <returns>The transform from the stored picture to the upright one.</returns>
    public static GfxMatrix UprightTransform(GfxEncodedOrigin origin, int width, int height) => origin switch
    {
        GfxEncodedOrigin.TopRight => Transform(-1, 0, width, 0, 1, 0),
        GfxEncodedOrigin.BottomRight => Transform(-1, 0, width, 0, -1, height),
        GfxEncodedOrigin.BottomLeft => Transform(1, 0, 0, 0, -1, height),
        GfxEncodedOrigin.LeftTop => Transform(0, 1, 0, 1, 0, 0),
        GfxEncodedOrigin.RightTop => Transform(0, -1, height, 1, 0, 0),
        GfxEncodedOrigin.RightBottom => Transform(0, -1, height, -1, 0, width),
        GfxEncodedOrigin.LeftBottom => Transform(0, 1, 0, -1, 0, width),
        _ => GfxMatrix.Identity
    };

    /// <summary>
    /// Releases the pixels of the picture.
    /// </summary>
    public void Dispose() => Bitmap.Dispose();

    private static GfxMatrix Transform(float scaleX, float skewX, float moveX, float skewY, float scaleY, float moveY) =>
        new(scaleX, skewX, moveX, skewY, scaleY, moveY, 0, 0, 1);

    private static GfxBitmap TurnUpright(GfxBitmap stored, GfxEncodedOrigin origin)
    {
        if (origin == GfxEncodedOrigin.TopLeft)
            return stored;

        using (stored)
        {
            //From here on the first row of the file is a column of the picture, so the sides change places.
            bool sidesSwap = origin >= GfxEncodedOrigin.LeftTop;

            var upright = new GfxBitmap(
                sidesSwap ? stored.Height : stored.Width,
                sidesSwap ? stored.Width : stored.Height,
                GfxColorType.Rgba8888,
                GfxAlphaType.Premul);

            using var canvas = new GfxCanvas(upright);
            canvas.Clear(GfxColors.Transparent);
            canvas.SetMatrix(UprightTransform(origin, stored.Width, stored.Height));
            canvas.DrawBitmap(stored, 0f, 0f, GfxSamplingOptions.Default);
            canvas.Flush();
            return upright;
        }
    }
}
