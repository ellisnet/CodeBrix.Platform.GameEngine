using CodeBrix.Platform.GameEngine.Drawing;
using SilverAssertions;
using CodeBrix.GraphicsCore.Skia;
using Xunit;

namespace CodeBrix.Platform.GameEngine.Tests;

/// <summary>
/// Verifies the replacement for the removed <c>SKFilterQuality</c> enum:
/// <see cref="ImageFilterQuality"/> mapping to <see cref="GfxSamplingOptions"/>.
/// </summary>
public class ImageFilterQualityTests
{
    [Fact]
    public void ToSamplingOptions_None_is_nearest_no_mipmap()
    {
        //Arrange
        var sampling = ImageFilterQuality.None.ToSamplingOptions();

        //Assert
        sampling.Filter.Should().Be(GfxFilterMode.Nearest);
        sampling.Mipmap.Should().Be(GfxMipmapMode.None);
        sampling.UseCubic.Should().BeFalse();
    }

    [Fact]
    public void ToSamplingOptions_Low_is_linear_no_mipmap()
    {
        //Arrange
        var sampling = ImageFilterQuality.Low.ToSamplingOptions();

        //Assert
        sampling.Filter.Should().Be(GfxFilterMode.Linear);
        sampling.Mipmap.Should().Be(GfxMipmapMode.None);
    }

    [Fact]
    public void ToSamplingOptions_Medium_is_linear_with_mipmap()
    {
        //Arrange
        var sampling = ImageFilterQuality.Medium.ToSamplingOptions();

        //Assert
        sampling.Filter.Should().Be(GfxFilterMode.Linear);
        sampling.Mipmap.Should().Be(GfxMipmapMode.Linear);
    }

    [Fact]
    public void ToSamplingOptions_High_uses_cubic()
        => ImageFilterQuality.High.ToSamplingOptions().UseCubic.Should().BeTrue();
}
