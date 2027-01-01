using CodeBrix.GraphicsCore.Skia;

namespace StarSiege.Brix.Art; //was previously: Gondwana.Demos.StarSiege;

/// <summary>
/// Paints every picture of the game into one sheet: the ships, the shots and the parts of the Dreadnought.
/// </summary>
public static class StarSiegeArt
{
    /// <summary>The width and height of one picture on the sheet, in pixels.</summary>
    public const int FrameSize = 96;

    /// <summary>The number of pictures on the sheet. They lie side by side.</summary>
    public const int FrameCount = 9;

    /// <summary>The picture of the player's ship.</summary>
    public const int PlayerFrame = 0;

    /// <summary>The picture of the player's shots.</summary>
    public const int PlayerShotFrame = 4;

    /// <summary>The picture of the enemies' shots.</summary>
    public const int EnemyShotFrame = 5;

    /// <summary>The picture of the reactor in the middle of the Dreadnought.</summary>
    public const int ReactorFrame = 6;

    /// <summary>The picture of a gun turret of the Dreadnought.</summary>
    public const int TurretFrame = 7;

    /// <summary>The picture of an outer module of the Dreadnought.</summary>
    public const int OuterModuleFrame = 8;

    /// <summary>
    /// Paints the sheet. The frames 1, 2 and 3 are the three kinds of enemy ships.
    /// </summary>
    /// <returns>The sheet. The caller owns it.</returns>
    public static GfxBitmap CreateBitmap()
    {
        var bitmap = new GfxBitmap(FrameSize * FrameCount, FrameSize, GfxColorType.Rgba8888, GfxAlphaType.Premul);
        using var canvas = new GfxCanvas(bitmap);
        canvas.Clear(GfxColors.Transparent);
        using var paint = new GfxPaint { IsAntialias = true };

        for (int frame = 0; frame < FrameCount; frame++)
        {
            canvas.Save();
            canvas.Translate(frame * FrameSize + FrameSize / 2, FrameSize / 2);

            switch (frame)
            {
                case PlayerFrame:
                    Hull(canvas, paint, new GfxColor(49, 153, 220), new(0, -44), new(16, -8), new(42, 25), new(40, 40), new(0, 23), new(-40, 40), new(-42, 25), new(-16, -8));
                    Disk(canvas, paint, 0, -9, 10, new GfxColor(176, 250, 255));
                    Disk(canvas, paint, -16, 24, 6, GfxColors.Cyan);
                    Disk(canvas, paint, 16, 24, 6, GfxColors.Cyan);
                    break;
                case 1:
                    Hull(canvas, paint, new GfxColor(202, 57, 107), new(-40, -30), new(-15, -18), new(0, -34), new(15, -18), new(40, -30), new(27, 15), new(0, 39), new(-27, 15));
                    Disk(canvas, paint, 0, 10, 9, GfxColors.Orange);
                    break;
                case 2:
                    Hull(canvas, paint, new GfxColor(134, 66, 218), new(-43, -25), new(-25, -39), new(-10, -15), new(10, -15), new(25, -39), new(43, -25), new(32, 30), new(0, 42), new(-32, 30));
                    Disk(canvas, paint, -20, 13, 8, GfxColors.HotPink);
                    Disk(canvas, paint, 20, 13, 8, GfxColors.HotPink);
                    break;
                case 3:
                    Hull(canvas, paint, new GfxColor(178, 91, 45), new(-30, -42), new(30, -42), new(42, -10), new(30, 34), new(0, 44), new(-30, 34), new(-42, -10));
                    Disk(canvas, paint, 0, 16, 13, GfxColors.Gold);
                    break;
                case PlayerShotFrame:
                    Disk(canvas, paint, 0, 0, 43, GfxColors.Cyan);
                    Disk(canvas, paint, 0, 0, 25, GfxColors.White);
                    break;
                case EnemyShotFrame:
                    Disk(canvas, paint, 0, 0, 43, GfxColors.OrangeRed);
                    Disk(canvas, paint, 0, 0, 23, GfxColors.Yellow);
                    break;
                case ReactorFrame:
                    Hull(canvas, paint, new GfxColor(76, 93, 135), new(-24, -44), new(24, -44), new(42, -16), new(36, 25), new(0, 45), new(-36, 25), new(-42, -16));
                    Disk(canvas, paint, 0, 7, 22, GfxColors.DarkRed);
                    Disk(canvas, paint, 0, 7, 14, GfxColors.OrangeRed);
                    Disk(canvas, paint, 0, 7, 6, GfxColors.White);
                    break;
                case TurretFrame:
                    Hull(canvas, paint, new GfxColor(125, 70, 128), new(-38, -35), new(38, -35), new(42, 17), new(17, 39), new(-17, 39), new(-42, 17));
                    Disk(canvas, paint, 0, 0, 22, GfxColors.MediumVioletRed);
                    Disk(canvas, paint, 0, 11, 10, GfxColors.Gold);
                    break;
                case OuterModuleFrame:
                    Hull(canvas, paint, new GfxColor(78, 115, 150), new(-36, -43), new(36, -43), new(44, 8), new(22, 41), new(-22, 41), new(-44, 8));
                    Disk(canvas, paint, 0, -9, 14, GfxColors.DeepSkyBlue);
                    Disk(canvas, paint, 0, 18, 7, GfxColors.White);
                    break;
            }

            canvas.Restore();
        }

        canvas.Flush();
        return bitmap;
    }

    private static void Hull(GfxCanvas canvas, GfxPaint paint, GfxColor color, params GfxPoint[] points)
    {
        using var outline = new GfxPathBuilder();
        outline.MoveTo(points[0]);

        for (int i = 1; i < points.Length; i++)
            outline.LineTo(points[i]);

        outline.Close();
        using GfxPath path = outline.Snapshot();

        paint.Style = GfxPaintStyle.Fill;
        paint.Color = color;
        canvas.DrawPath(path, paint);
        paint.Style = GfxPaintStyle.Stroke;
        paint.StrokeWidth = 3;
        paint.Color = new GfxColor(214, 229, 245);
        canvas.DrawPath(path, paint);
        paint.Style = GfxPaintStyle.Fill;
    }

    private static void Disk(GfxCanvas canvas, GfxPaint paint, float x, float y, float radius, GfxColor color)
    {
        paint.Color = color;
        canvas.DrawCircle(x, y, radius, paint);
    }
}
