using System;
using System.Drawing;
using System.IO;
using CodeBrix.GraphicsCore.Skia;
using SilverAssertions;
using Xunit;

namespace Slider.Game.Tests; //CodeBrix (not from Gondwana)

/// <summary>
/// Tests for reading a picture and cutting it to the size of a board.
/// </summary>
public class PuzzlePictureTests
{
    private static readonly GfxColor _background = new(24, 28, 36);

    [Fact]
    public void FromBytes_reads_a_picture_and_keeps_its_file()
    {
        //Arrange
        byte[] file = PngOf(6, 4, GfxColors.Red);

        //Act
        using var picture = PuzzlePicture.FromBytes(file);

        //Assert
        picture.Bitmap.Width.Should().Be(6);
        picture.Bitmap.Height.Should().Be(4);
        picture.Bitmap.GetPixel(3, 2).Should().Be(GfxColors.Red);
        picture.FileBytes.Should().Equal(file);
    }

    [Theory]
    [InlineData("")]
    [InlineData("this is no picture")]
    public void FromBytes_refuses_what_is_not_a_picture(string content)
    {
        //Arrange + Act
        Action act = () => PuzzlePicture.FromBytes(System.Text.Encoding.ASCII.GetBytes(content));

        //Assert
        act.Should().Throw<InvalidDataException>();
    }

    //In every case the point is where the upper left corner of the upright picture is stored in a file of
    //60 by 40 pixels.
    [Theory]
    [InlineData(GfxEncodedOrigin.TopLeft, 0, 0)]
    [InlineData(GfxEncodedOrigin.TopRight, 60, 0)]
    [InlineData(GfxEncodedOrigin.BottomRight, 60, 40)]
    [InlineData(GfxEncodedOrigin.BottomLeft, 0, 40)]
    [InlineData(GfxEncodedOrigin.LeftTop, 0, 0)]
    [InlineData(GfxEncodedOrigin.RightTop, 0, 40)]
    [InlineData(GfxEncodedOrigin.RightBottom, 60, 40)]
    [InlineData(GfxEncodedOrigin.LeftBottom, 60, 0)]
    public void UprightTransform_brings_the_right_corner_to_the_upper_left(GfxEncodedOrigin origin, int x, int y)
    {
        //Arrange
        var transform = PuzzlePicture.UprightTransform(origin, 60, 40);

        //Act
        var corner = transform.MapPoint(x, y);
        var center = transform.MapPoint(30, 20);

        //Assert
        corner.Should().Be(new GfxPoint(0, 0));
        center.Should().Be(origin >= GfxEncodedOrigin.LeftTop ? new GfxPoint(20, 30) : new GfxPoint(30, 20));
    }

    [Fact]
    public void Create_leaves_equal_margins_around_a_picture_with_other_proportions()
    {
        //Arrange - a very wide picture on a board whose cells cannot get that low
        using var picture = PuzzlePicture.FromBytes(PngOf(400, 10, GfxColors.Red));
        using var font = GfxTypeface.CreateDefault();
        var board = new SlidingPuzzle(4, 4);

        //Act
        var atlas = PuzzleAtlas.Create(picture, board, new Size(400, 300), font, _background);

        //Assert
        using (atlas.Plain)
        using (atlas.Labeled)
        {
            atlas.CellSize.Should().Be(new Size(100, PuzzleImageLayout.SmallestCell));
            atlas.Plain.Width.Should().Be(400);
            atlas.Plain.Height.Should().Be(96);
            atlas.Plain.GetPixel(200, 48).Should().Be(GfxColors.Red);
            atlas.Plain.GetPixel(200, 5).Should().Be(_background);
            atlas.Plain.GetPixel(200, 90).Should().Be(_background);
        }
    }

    [Fact]
    public void Create_writes_the_home_square_on_every_piece_but_not_on_the_open_cell()
    {
        //Arrange
        using var picture = PuzzlePicture.CreateSample();
        using var font = GfxTypeface.CreateDefault();
        var board = new SlidingPuzzle(3, 3);

        //Act
        var atlas = PuzzleAtlas.Create(picture, board, new Size(900, 600), font, _background);

        //Assert
        using (atlas.Plain)
        using (atlas.Labeled)
        {
            for (int index = 0; index <= board.TotalPieces; index++)
            {
                var cell = new Rectangle(
                    index % 3 * atlas.CellSize.Width, index / 3 * atlas.CellSize.Height,
                    atlas.CellSize.Width, atlas.CellSize.Height);

                Differs(atlas.Plain, atlas.Labeled, cell).Should().Be(index < board.TotalPieces);
            }
        }
    }

    [Fact]
    public void SquareName_counts_from_one()
    {
        //Arrange + Act
        string name = PuzzleAtlas.SquareName(0, 2);

        //Assert
        name.Should().Be("1,3");
    }

    private static bool Differs(GfxBitmap first, GfxBitmap second, Rectangle area)
    {
        for (int y = area.Top; y < area.Bottom; y++)
        {
            for (int x = area.Left; x < area.Right; x++)
            {
                if (first.GetPixel(x, y) != second.GetPixel(x, y))
                    return true;
            }
        }

        return false;
    }

    private static byte[] PngOf(int width, int height, GfxColor color)
    {
        using var bitmap = new GfxBitmap(width, height, GfxColorType.Rgba8888, GfxAlphaType.Premul);
        bitmap.Erase(color);
        using var image = GfxImage.FromBitmap(bitmap);
        using var data = image.Encode(GfxEncodedImageFormat.Png, 100);
        return data.ToArray();
    }
}
