using CodeBrix.GraphicsCore.Skia;

namespace CodeBrix.Platform.GameEngine.Drawing;

/// <summary>
/// Specifies the sampling quality used when an image is scaled or filtered during rendering.
/// </summary>
/// <remarks>
/// This is the engine-level replacement for the <c>SKFilterQuality</c> enum, which was
/// removed in SkiaSharp 4. Each value maps to an equivalent <see cref="GfxSamplingOptions"/> value
/// via <see cref="ImageFilterQualityExtensions.ToSamplingOptions(ImageFilterQuality)"/>.
/// </remarks>
public enum ImageFilterQuality
{
    /// <summary>Nearest-neighbor sampling; ideal for pixel art and pixel-perfect rendering.</summary>
    None,

    /// <summary>Bilinear filtering; faster, but may appear blurry when scaled up.</summary>
    Low,

    /// <summary>Bilinear filtering with mipmapping; a good balance of quality and performance.</summary>
    Medium,

    /// <summary>Bicubic (Mitchell) resampling; highest quality and slowest performance.</summary>
    High,
}

/// <summary>
/// Provides mapping from <see cref="ImageFilterQuality"/> to Skia sampling options.
/// </summary>
internal static class ImageFilterQualityExtensions
{
    /// <summary>
    /// Maps an <see cref="ImageFilterQuality"/> value to the equivalent
    /// <see cref="GfxSamplingOptions"/> used by draw and shader calls.
    /// </summary>
    /// <param name="quality">The engine filter-quality value.</param>
    /// <returns>The equivalent <see cref="GfxSamplingOptions"/>.</returns>
    public static GfxSamplingOptions ToSamplingOptions(this ImageFilterQuality quality) => quality switch
    {
        ImageFilterQuality.None => new GfxSamplingOptions(GfxFilterMode.Nearest, GfxMipmapMode.None),
        ImageFilterQuality.Low => new GfxSamplingOptions(GfxFilterMode.Linear, GfxMipmapMode.None),
        ImageFilterQuality.Medium => new GfxSamplingOptions(GfxFilterMode.Linear, GfxMipmapMode.Linear),
        ImageFilterQuality.High => new GfxSamplingOptions(GfxCubicResampler.Mitchell),
        _ => GfxSamplingOptions.Default,
    };
}
