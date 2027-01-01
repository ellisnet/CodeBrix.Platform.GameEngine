using System;
using System.Numerics;
using CodeBrix.GameEngine.Drawing.Direct.DrawLists;
using CodeBrix.GraphicsCore.Skia;
using SilverAssertions;
using Xunit;

namespace CodeBrix.GameEngine.Tests;

/// <summary>
/// Covers the pixels of the line, polyline, polygon and ellipse commands, of tinted images, and what transforms, clips and
/// blend modes do to the commands after them. The lists are drawn into a <see cref="RenderTarget"/>, which uses the same
/// painter as a <see cref="DrawListDrawing"/>.
/// </summary>
public class DrawListShapesTests
{
    private const int Size = 64;

    [Fact]
    public void a_line_has_its_thickness_and_ends_at_its_points()
    {
        //Arrange
        var list = new DrawList();
        list.Line(10, 20, 50, 20, GfxColors.Red, thickness: 4);

        //Act
        using var pixels = Draw(list);

        //Assert
        pixels.GetPixel(11, 20).Should().Be(GfxColors.Red);
        pixels.GetPixel(30, 18).Should().Be(GfxColors.Red);
        pixels.GetPixel(30, 23).Should().Be(GfxColors.Black);
        pixels.GetPixel(8, 20).Should().Be(GfxColors.Black);
        pixels.GetPixel(51, 20).Should().Be(GfxColors.Black);
    }

    [Fact]
    public void a_line_without_thickness_draws_nothing()
    {
        //Arrange
        var list = new DrawList();
        list.Line(10, 20, 50, 20, GfxColors.Red, thickness: 0);

        //Act
        using var pixels = Draw(list);

        //Assert
        pixels.GetPixel(30, 20).Should().Be(GfxColors.Black);
    }

    [Fact]
    public void a_polyline_stays_open()
    {
        //Arrange
        var list = new DrawList();
        list.Polyline([new GfxPoint(10, 10), new GfxPoint(50, 10), new GfxPoint(50, 50), new GfxPoint(10, 50)], GfxColors.Red, 4);

        //Act
        using var pixels = Draw(list);

        //Assert
        pixels.GetPixel(30, 10).Should().Be(GfxColors.Red);
        pixels.GetPixel(50, 30).Should().Be(GfxColors.Red);
        pixels.GetPixel(10, 30).Should().Be(GfxColors.Black);
        pixels.GetPixel(30, 30).Should().Be(GfxColors.Black);
    }

    [Fact]
    public void a_concave_polygon_is_filled_exactly_inside_and_its_outline_is_closed()
    {
        //Arrange - an L
        GfxPoint[] points = [new(10, 10), new(30, 10), new(30, 40), new(50, 40), new(50, 54), new(10, 54)];
        var list = new DrawList();
        list.Polygon(points, GfxColors.Lime, GfxColors.Red, strokeWidth: 2);

        //Act
        using var pixels = Draw(list);

        //Assert
        pixels.GetPixel(20, 25).Should().Be(GfxColors.Lime);
        pixels.GetPixel(40, 47).Should().Be(GfxColors.Lime);
        pixels.GetPixel(40, 25).Should().Be(GfxColors.Black);
        pixels.GetPixel(10, 30).Should().Be(GfxColors.Red);
    }

    [Fact]
    public void an_ellipse_reaches_its_width_and_height_and_turns()
    {
        //Arrange
        var list = new DrawList();
        list.Ellipse(32, 32, 50, 10, GfxColors.Red);
        var turned = new DrawList();
        turned.Ellipse(32, 32, 50, 10, GfxColors.Red, rotation: 90);

        //Act
        using var pixels = Draw(list);
        using var turnedPixels = Draw(turned);

        //Assert
        pixels.GetPixel(12, 32).Should().Be(GfxColors.Red);
        pixels.GetPixel(32, 20).Should().Be(GfxColors.Black);
        turnedPixels.GetPixel(12, 32).Should().Be(GfxColors.Black);
        turnedPixels.GetPixel(32, 12).Should().Be(GfxColors.Red);
    }

    [Fact]
    public void shapes_with_too_few_points_are_not_added()
    {
        //Arrange
        var list = new DrawList();

        //Act
        var polygon = list.Polygon([new GfxPoint(0, 0), new GfxPoint(1, 1)], GfxColors.Red);
        var polyline = list.Polyline([new GfxPoint(0, 0)], GfxColors.Red);

        //Assert
        polygon.Should().BeFalse();
        polyline.Should().BeFalse();
        list.Count.Should().Be(0);
    }

    [Fact]
    public void a_list_keeps_its_own_copy_of_the_points()
    {
        //Arrange
        GfxPoint[] points = [new(0, 0), new(20, 0), new(20, 20)];
        var list = new DrawList();
        list.Polygon(points, GfxColors.Red);

        //Act
        points[0] = new GfxPoint(99, 99);

        //Assert
        list.Commands[0].Points[0].Should().Be(new GfxPoint(0, 0));
    }

    [Fact]
    public void commands_with_numbers_that_are_not_finite_are_counted_and_left_out()
    {
        //Arrange
        var list = new DrawList();

        //Act
        list.Circle(double.NaN, 0, 1, GfxColors.White);
        list.Rectangle(0, 0, double.PositiveInfinity, 1, GfxColors.White);
        list.Text("x", 0, double.NaN, GfxTypeface.Default, 12, GfxColors.White);
        list.Line(double.NaN, 0, 1, 1, GfxColors.White);
        list.Polygon([new GfxPoint(0, 0), new GfxPoint(1, 0), new GfxPoint(float.NaN, 1)], GfxColors.White);
        list.Ellipse(0, 0, 1, double.NaN, GfxColors.White);
        list.TextBox("x", double.NaN, 0, 100, GfxTypeface.Default, 12, GfxColors.White);
        list.HitRegion(double.NaN, 0, 1, 1, "x");

        //Assert
        list.Count.Should().Be(0);
        list.HitRegions.Should().BeEmpty();
        list.SkippedCount.Should().Be(8L);
    }

    [Fact]
    public void such_commands_drew_nothing_before_they_were_left_out()
    {
        //Arrange - added by value, which checks nothing
        var list = new DrawList();
        foreach (var bad in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
        {
            list.Add(DrawCommand.ForRectangle(bad, 32, 200, 200, GfxColors.Red));
            list.Add(DrawCommand.ForRectangle(32, 32, bad, 200, GfxColors.Red));
            list.Add(DrawCommand.ForRectangle(32, 32, 200, 200, GfxColors.Red, rotation: bad));
            list.Add(DrawCommand.ForCircle(bad, 32, 200, GfxColors.Red));
            list.Add(DrawCommand.ForText("MMM", bad, 32, GfxTypeface.Default, 20, GfxColors.Red));
        }

        list.Add(DrawCommand.ForCircle(32, 32, double.PositiveInfinity, GfxColors.Red));

        //Act
        using var pixels = Draw(list);

        //Assert
        IsAllBlack(pixels).Should().BeTrue();
    }

    [Fact]
    public void the_transform_pushed_last_is_the_innermost()
    {
        //Arrange - twice as large first, then moved by (20, 10)
        var list = new DrawList();
        list.PushTransform(Matrix3x2.CreateTranslation(20, 10));
        list.PushTransform(Matrix3x2.CreateScale(2));
        list.Rectangle(5, 5, 4, 4, GfxColors.Red);
        list.PopTransform();
        list.Rectangle(5, 5, 4, 4, GfxColors.Lime);
        list.PopTransform();
        list.Rectangle(5, 5, 4, 4, GfxColors.Blue);

        //Act
        using var pixels = Draw(list);

        //Assert
        pixels.GetPixel(30, 20).Should().Be(GfxColors.Red);
        pixels.GetPixel(27, 17).Should().Be(GfxColors.Red);
        pixels.GetPixel(25, 15).Should().Be(GfxColors.Lime);
        pixels.GetPixel(5, 5).Should().Be(GfxColors.Blue);
    }

    [Fact]
    public void clips_nest_and_lie_in_the_transforms_of_their_moment()
    {
        //Arrange - (10, 10)-(40, 40), and in it, moved by 30, (30, 0)-(60, 60)
        var list = new DrawList();
        list.PushClip(new GfxRect(10, 10, 40, 40));
        list.PushTransform(Matrix3x2.CreateTranslation(30, 0));
        list.PushClip(new GfxRect(0, 0, 30, 60));
        list.PopTransform();
        list.Rectangle(32, 32, 64, 64, GfxColors.Red);
        list.PopClip();
        list.Rectangle(32, 12, 64, 4, GfxColors.Lime);
        list.PopClip();
        list.Rectangle(60, 60, 4, 4, GfxColors.Blue);

        //Act
        using var pixels = Draw(list);

        //Assert
        pixels.GetPixel(35, 30).Should().Be(GfxColors.Red);
        pixels.GetPixel(20, 30).Should().Be(GfxColors.Black);
        pixels.GetPixel(45, 30).Should().Be(GfxColors.Black);
        pixels.GetPixel(20, 12).Should().Be(GfxColors.Lime);
        pixels.GetPixel(45, 12).Should().Be(GfxColors.Black);
        pixels.GetPixel(60, 60).Should().Be(GfxColors.Blue);
    }

    [Fact]
    public void a_clip_under_a_rotation_is_the_upright_box_around_it()
    {
        //Arrange
        var list = new DrawList();
        list.PushTransform(Matrix3x2.CreateRotation(MathF.PI / 4, new Vector2(32, 32)));
        list.PushClip(new GfxRect(22, 22, 42, 42));
        list.PopTransform();
        list.Rectangle(32, 32, 64, 64, GfxColors.Red);

        //Act
        using var pixels = Draw(list);

        //Assert - 20 x 20 turned by 45 degrees spans 28.3 pixels
        pixels.GetPixel(20, 20).Should().Be(GfxColors.Red);
        pixels.GetPixel(16, 32).Should().Be(GfxColors.Black);
    }

    [Fact]
    public void clips_that_do_not_meet_leave_nothing()
    {
        //Arrange
        var list = new DrawList();
        list.PushClip(new GfxRect(0, 0, 10, 10));
        list.PushClip(new GfxRect(20, 20, 30, 30));
        list.Rectangle(32, 32, 64, 64, GfxColors.Red);

        //Act
        using var pixels = Draw(list);

        //Assert
        IsAllBlack(pixels).Should().BeTrue();
    }

    [Fact]
    public void pops_without_a_push_do_nothing_and_what_is_still_pushed_ends_with_the_list()
    {
        //Arrange
        var unbalanced = new DrawList();
        unbalanced.PopTransform();
        unbalanced.PopClip();
        unbalanced.EndTarget();
        unbalanced.Rectangle(5, 5, 4, 4, GfxColors.Red);
        unbalanced.PushTransform(Matrix3x2.CreateTranslation(500, 500));
        unbalanced.PushClip(new GfxRect(0, 0, 1, 1));
        unbalanced.SetBlend(DrawBlendMode.Multiply);
        var next = new DrawList();
        next.Rectangle(20, 20, 4, 4, GfxColors.Lime);
        using var target = new RenderTarget(Size, Size);

        //Act
        target.Draw(unbalanced.Publish(), GfxColors.Black);
        target.Draw(next.Publish(), clear: null);
        using var pixels = target.ToBitmap();

        //Assert
        pixels.GetPixel(5, 5).Should().Be(GfxColors.Red);
        pixels.GetPixel(20, 20).Should().Be(GfxColors.Lime);
    }

    [Fact]
    public void additive_adds_and_multiply_multiplies_whatever_the_alpha()
    {
        //Arrange
        var list = new DrawList();
        list.Rectangle(32, 32, 64, 64, new GfxColor(100, 100, 100));
        list.SetBlend(DrawBlendMode.Additive);
        list.Rectangle(10, 10, 10, 10, new GfxColor(50, 0, 0));
        list.Rectangle(30, 10, 10, 10, new GfxColor(100, 0, 0), alpha: 0.5);
        list.SetBlend(DrawBlendMode.Multiply);
        list.Rectangle(10, 30, 10, 10, new GfxColor(128, 255, 0), alpha: 0.5);
        list.SetBlend(DrawBlendMode.Alpha);
        list.Rectangle(30, 30, 10, 10, GfxColors.Blue);

        //Act
        using var pixels = Draw(list);

        //Assert
        pixels.GetPixel(10, 10).Should().Be(new GfxColor(150, 100, 100));
        ((int)pixels.GetPixel(30, 10).Red).Should().BeInRange(148, 151);
        ((int)pixels.GetPixel(10, 30).Red).Should().BeInRange(49, 51);
        pixels.GetPixel(10, 30).Green.Should().Be((byte)100);
        pixels.GetPixel(10, 30).Blue.Should().Be((byte)0);
        pixels.GetPixel(30, 30).Should().Be(GfxColors.Blue);
    }

    [Fact]
    public void a_tint_multiplies_the_picture_of_its_own_command_only()
    {
        //Arrange
        using var bitmap = new GfxBitmap(4, 4);
        bitmap.Erase(new GfxColor(200, 200, 200));
        using var image = GfxImage.FromBitmap(bitmap);
        var list = new DrawList();
        list.Image(image, 10, 10, 10, 10, tint: GfxColors.Red);
        list.Image(image, 30, 10, 10, 10, tint: GfxColors.Red.WithAlpha(128));
        list.Image(image, 50, 10, 10, 10);

        //Act
        using var pixels = Draw(list);

        //Assert
        pixels.GetPixel(10, 10).Should().Be(new GfxColor(200, 0, 0));
        ((int)pixels.GetPixel(30, 10).Red).Should().BeInRange(98, 102);
        pixels.GetPixel(50, 10).Should().Be(new GfxColor(200, 200, 200));
        list.Commands[2].Color.Should().Be(GfxColors.White);
    }

    [Fact]
    public void a_part_of_a_picture_fills_its_box_by_its_own_size()
    {
        //Arrange - 8 x 4, its right half green; the part is 4 x 4
        using var bitmap = new GfxBitmap(8, 4);
        bitmap.Erase(GfxColors.Red);
        bitmap.Erase(GfxColors.Lime, new GfxRectI(4, 0, 8, 4));
        using var image = GfxImage.FromBitmap(bitmap);
        var list = new DrawList();
        list.ImageRegion(image, new GfxRect(4, 0, 8, 4), 20, 20, 20, 20);

        //Act
        using var pixels = Draw(list);

        //Assert
        list.Commands[0].Source.Should().Be(new GfxRect(4, 0, 8, 4));
        pixels.GetPixel(14, 14).Should().Be(GfxColors.Lime);
        pixels.GetPixel(8, 20).Should().Be(GfxColors.Black);
        pixels.GetPixel(28, 28).Should().Be(GfxColors.Lime);
        pixels.GetPixel(32, 20).Should().Be(GfxColors.Black);
    }

    [Fact]
    public void hit_regions_follow_transforms_and_are_cut_to_clips()
    {
        //Arrange
        var list = new DrawList();
        list.PushTransform(Matrix3x2.CreateTranslation(100, 0));
        list.PushTransform(Matrix3x2.CreateScale(2));
        list.HitRegion(10, 10, 10, 10, "inner");
        list.PopTransform();
        list.PopTransform();
        list.PushClip(new GfxRect(0, 0, 100, 50));
        list.HitRegion(50, 50, 40, 40, "half");
        list.HitRegion(50, 200, 10, 10, "scrolled away");
        list.PopClip();
        list.HitRegion(new GfxRect(5, 5, 15, 25), "plain");

        //Act
        var snapshot = list.Publish();

        //Assert
        snapshot.HitRegions.Should().HaveCount(3);
        snapshot.HitRegion("inner").Should().Be(new DrawHitRegion(120, 20, 20, 20, "inner"));
        snapshot.HitRegion("half").Should().Be(new DrawHitRegion(50, 40, 40, 20, "half"));
        snapshot.HitRegion("plain").Should().Be(new DrawHitRegion(10, 15, 10, 20, "plain"));
        snapshot.HitRegion("scrolled away").Should().BeNull();
        snapshot.HitTest(50, 60).Should().BeNull();
    }

    [Fact]
    public void Clear_forgets_what_is_pushed()
    {
        //Arrange
        var list = new DrawList();
        list.PushTransform(Matrix3x2.CreateTranslation(100, 0));
        list.PushClip(new GfxRect(0, 0, 1, 1));

        //Act
        list.Clear();
        list.HitRegion(10, 10, 10, 10, "x");

        //Assert
        list.HitRegions[0].Should().Be(new DrawHitRegion(10, 10, 10, 10, "x"));
    }

    [Fact]
    public void filling_a_list_again_allocates_nothing()
    {
        //Arrange
        using var bitmap = new GfxBitmap(4, 4);
        using var image = GfxImage.FromBitmap(bitmap);
        using var target = new RenderTarget(4, 4);
        var star = DrawCommand.ForPolygon([new GfxPoint(0, 0), new GfxPoint(4, 0), new GfxPoint(2, 4)], GfxColors.Red);
        var list = new DrawList();
        Fill();
        Fill();

        //Act
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
            Fill();
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        //Assert
        allocated.Should().Be(0L);

        void Fill()
        {
            list.Clear();
            list.Image(image, 1, 2, 3, 4);
            list.Rectangle(1, 2, 3, 4, GfxColors.Red);
            list.Circle(1, 2, 3, GfxColors.Red);
            list.Text("text", 1, 2, GfxTypeface.Default, 12, GfxColors.Red);
            list.HitRegion(1, 2, 3, 4, "id");
            list.Line(1, 2, 3, 4, GfxColors.Red);
            list.Ellipse(1, 2, 3, 4, GfxColors.Red);
            list.TextBox("some text in a box", 1, 2, 40, GfxTypeface.Default, 12, GfxColors.Red);
            list.Add(star);
            list.PushTransform(Matrix3x2.CreateScale(2));
            list.PushClip(new GfxRect(0, 0, 1, 1));
            list.SetBlend(DrawBlendMode.Additive);
            list.BeginTarget(target, GfxColors.Black);
            list.PushTransform(Matrix3x2.CreateScale(2));
            list.EndTarget();
            list.ImageTarget(target, 1, 2, 3, 4);
            list.PopClip();
            list.PopTransform();
        }
    }

    private static GfxBitmap Draw(DrawList list)
    {
        using var target = new RenderTarget(Size, Size);
        target.Draw(list.Publish(), GfxColors.Black);
        return target.ToBitmap();
    }

    private static bool IsAllBlack(GfxBitmap bitmap)
    {
        foreach (var pixel in bitmap.Pixels)
        {
            if (pixel != GfxColors.Black)
                return false;
        }

        return true;
    }
}
