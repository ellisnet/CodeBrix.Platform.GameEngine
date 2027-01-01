using CodeBrix.GraphicsCore.Skia;

namespace Slider.Game; //was previously: Gondwana.Games.Slider;

/// <summary>
/// Paints the picture the sample starts with, so that it needs no picture file.
/// </summary>
public static class SamplePicture
{
    private const int Width = 1200;
    private const int Height = 800;

    /// <summary>
    /// Paints the picture: a house between two trees, with mountains behind it.
    /// </summary>
    /// <returns>A new bitmap, which the caller disposes.</returns>
    public static GfxBitmap Create()
    {
        var bitmap = new GfxBitmap(Width, Height, GfxColorType.Rgba8888, GfxAlphaType.Premul);

        using var canvas = new GfxCanvas(bitmap);
        using var paint = new GfxPaint { IsAntialias = true };

        //The sky with the sun and two clouds.
        canvas.Clear(new GfxColor(132, 197, 231));
        paint.Color = new GfxColor(251, 216, 115);
        canvas.DrawCircle(990, 150, 112, paint);
        paint.Color = new GfxColor(229, 238, 241);
        canvas.DrawOval(new GfxRect(115, 100, 380, 190), paint);
        canvas.DrawOval(new GfxRect(355, 175, 690, 255), paint);

        //The mountains and the meadow.
        paint.Color = new GfxColor(81, 131, 165);
        FillPolygon(canvas, paint, (0, 505), (290, 190), (560, 510), (800, 270), (Width, 520));
        paint.Color = new GfxColor(82, 155, 112);
        canvas.DrawRect(0, 510, Width, 290, paint);

        //The house: walls, roof, door and windows.
        paint.Color = new GfxColor(235, 182, 124);
        canvas.DrawRect(380, 425, 420, 285, paint);
        paint.Color = new GfxColor(126, 64, 67);
        FillPolygon(canvas, paint, (330, 430), (590, 235), (850, 430));
        paint.Color = new GfxColor(70, 107, 143);
        canvas.DrawRect(550, 550, 95, 160, paint);
        paint.Color = new GfxColor(245, 225, 166);
        canvas.DrawRect(430, 475, 75, 80, paint);
        canvas.DrawRect(695, 475, 75, 80, paint);

        //The two trees.
        paint.Color = new GfxColor(86, 125, 83);
        canvas.DrawRect(110, 460, 50, 250, paint);
        canvas.DrawRect(1010, 450, 55, 270, paint);
        paint.Color = new GfxColor(39, 111, 68);
        canvas.DrawCircle(133, 440, 115, paint);
        canvas.DrawCircle(1040, 420, 130, paint);

        //The path along the lower edge.
        paint.Color = new GfxColor(238, 194, 104);
        canvas.DrawRect(0, 740, Width, 60, paint);

        canvas.Flush();
        return bitmap;
    }

    private static void FillPolygon(GfxCanvas canvas, GfxPaint paint, params (float X, float Y)[] corners)
    {
        using var builder = new GfxPathBuilder();
        builder.MoveTo(corners[0].X, corners[0].Y);

        for (int index = 1; index < corners.Length; index++)
            builder.LineTo(corners[index].X, corners[index].Y);

        builder.Close();

        using var path = builder.Detach();
        canvas.DrawPath(path, paint);
    }
}
