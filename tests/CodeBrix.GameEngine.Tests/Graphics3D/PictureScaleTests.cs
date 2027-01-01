using System;
using CodeBrix.GameEngine.Graphics3D;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests.Graphics3D;

/// <summary>Validates <see cref="PictureScale"/>.</summary>
public class PictureScaleTests
{
    private const int FramesPerCheck = 45;

    private static void Check(PictureScale scale, float seconds, int times = 1)
    {
        for (int frame = 0; frame < FramesPerCheck * times; frame++)
            scale.Count(seconds);
    }

    [Fact]
    public void it_starts_at_four_fifths()
    {
        //Act
        float scale = new PictureScale().Scale;

        //Assert
        scale.Should().Be(0.8f);
    }

    [Fact]
    public void slow_pictures_get_fewer_pixels_while_that_helps()
    {
        //Arrange
        var scale = new PictureScale();

        //Act
        Check(scale, 0.040f);
        Check(scale, 0.030f);
        Check(scale, 0.022f);
        Check(scale, 0.015f);

        //Assert
        scale.Scale.Should().Be(0.5f);
    }

    [Fact]
    public void the_picture_gets_its_pixels_back_when_fewer_did_not_help()
    {
        //Arrange
        var scale = new PictureScale();
        Check(scale, 0.030f);
        scale.Scale.Should().Be(0.7f);

        //Act
        Check(scale, 0.030f, 4);

        //Assert
        scale.Scale.Should().Be(0.8f);
    }

    [Fact]
    public void pictures_in_time_get_more_pixels_after_a_while()
    {
        //Arrange
        var scale = new PictureScale();

        //Act
        Check(scale, 0.016f, 7);
        float before = scale.Scale;
        Check(scale, 0.016f);

        //Assert
        before.Should().Be(0.8f);
        scale.Scale.Should().Be(0.9f);
    }

    [Fact]
    public void a_size_that_was_too_much_is_tried_again_late_or_in_another_window()
    {
        //Arrange
        var scale = new PictureScale();
        scale.UseSize(100, 100);
        Check(scale, 0.030f);
        Check(scale, 0.010f, 10);
        scale.Scale.Should().Be(0.7f);

        //Act
        scale.UseSize(200, 100);
        Check(scale, 0.010f, 8);

        //Assert
        scale.Scale.Should().Be(0.8f);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(0.5f)]
    [InlineData(float.NaN)]
    public void a_gap_is_no_slow_picture(float gap)
    {
        //Arrange
        var scale = new PictureScale();

        //Act
        for (int time = 0; time < 20; time++)
        {
            for (int frame = 0; frame < FramesPerCheck - 1; frame++)
                scale.Count(0.1f);
            scale.Count(gap);
        }

        //Assert
        scale.Scale.Should().Be(0.8f);
    }

    [Fact]
    public void the_limits_are_kept()
    {
        //Arrange
        var scale = new PictureScale { Lowest = 0.65f, Highest = 0.85f };

        //Act
        for (float seconds = 0.2f; seconds > 0.019f; seconds *= 0.8f)
            Check(scale, seconds);
        float low = scale.Scale;
        scale.UseSize(10, 10);
        Check(scale, 0.01f, 200);

        //Assert
        low.Should().Be(0.65f);
        scale.Scale.Should().Be(0.85f);
    }

    [Fact]
    public void a_scale_that_does_not_adapt_is_the_highest()
    {
        //Arrange
        var scale = new PictureScale { IsAdaptive = false, Highest = 0.75f };

        //Act
        Check(scale, 0.1f, 5);

        //Assert
        scale.Scale.Should().Be(0.75f);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(1.5f)]
    [InlineData(float.NaN)]
    public void a_limit_that_is_no_scale_is_refused(float value)
    {
        //Arrange
        var scale = new PictureScale();

        //Act
        Action low = () => scale.Lowest = value;
        Action high = () => scale.Highest = value;

        //Assert
        low.Should().Throw<ArgumentOutOfRangeException>();
        high.Should().Throw<ArgumentOutOfRangeException>();
    }
}
