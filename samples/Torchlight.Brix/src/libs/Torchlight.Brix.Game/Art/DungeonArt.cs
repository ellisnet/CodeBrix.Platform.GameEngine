using CodeBrix.GraphicsCore.Skia;

namespace Torchlight.Brix.Art; //was previously: Gondwana.Torchlight;

/// <summary>
/// Paints the tilesheet of the dungeon in code, so the sample needs no picture files.
/// </summary>
public static class DungeonArt
{
    /// <summary>The edge length of a frame, and of a tile of the dungeon, in pixels.</summary>
    public const int TileSize = 32;

    /// <summary>The frame of the floor.</summary>
    public const int Floor = 0;

    /// <summary>The frame of the floor with a crack.</summary>
    public const int FloorCracked = 1;

    /// <summary>The frame of a wall.</summary>
    public const int Wall = 2;

    /// <summary>The frame of a pillar.</summary>
    public const int Pillar = 3;

    /// <summary>The frame of a torch that stands in the dungeon.</summary>
    public const int Sconce = 4;

    /// <summary>The frame of the explorer walking up.</summary>
    public const int HeroUp = 5;

    /// <summary>The frame of the explorer walking down.</summary>
    public const int HeroDown = 6;

    /// <summary>The frame of the explorer walking left.</summary>
    public const int HeroLeft = 7;

    /// <summary>The frame of the explorer walking right.</summary>
    public const int HeroRight = 8;

    /// <summary>The frame of a sign on the floor.</summary>
    public const int Rune = 9;

    /// <summary>The frame of loose stones.</summary>
    public const int Stones = 10;

    /// <summary>The frame of a wall with a torch on it.</summary>
    public const int WallSconce = 11;

    private const int FrameCount = 12;

    /// <summary>
    /// Paints the frames side by side.
    /// </summary>
    /// <returns>The tilesheet. The caller owns it.</returns>
    public static GfxBitmap CreateBitmap()
    {
        var bitmap = new GfxBitmap(TileSize * FrameCount, TileSize, GfxColorType.Rgba8888, GfxAlphaType.Premul);

        using var canvas = new GfxCanvas(bitmap);
        canvas.Clear(GfxColors.Transparent);

        DrawFloor(canvas, Floor, false);
        DrawFloor(canvas, FloorCracked, true);
        DrawWall(canvas, Wall, false);
        DrawWall(canvas, Pillar, true);
        DrawSconce(canvas, Sconce);
        DrawWall(canvas, WallSconce, false);
        DrawSconce(canvas, WallSconce);

        for (int frame = HeroUp; frame <= HeroRight; frame++)
            DrawHero(canvas, frame);

        DrawRune(canvas, Rune);
        DrawStones(canvas, Stones);
        canvas.Flush();

        return bitmap;
    }

    private static GfxPaint Paint(GfxColor color) => new()
    {
        Color = color,
        IsAntialias = false,
        Style = GfxPaintStyle.Fill
    };

    private static int X(int frame) => frame * TileSize;

    //A stone floor.
    private static void DrawFloor(GfxCanvas canvas, int frame, bool cracked)
    {
        int x = X(frame);
        using var paint = Paint(new GfxColor(69, 73, 84));

        canvas.DrawRect(x, 0, 32, 32, paint);

        paint.Color = new GfxColor(57, 60, 72);
        canvas.DrawRect(x, 15, 32, 2, paint);
        canvas.DrawRect(x + 15, 0, 2, 15, paint);
        canvas.DrawRect(x + 7, 17, 2, 15, paint);

        paint.Color = new GfxColor(85, 88, 100);
        canvas.DrawRect(x + 2, 3, 9, 2, paint);
        canvas.DrawRect(x + 19, 20, 8, 2, paint);

        if (cracked)
        {
            paint.Color = new GfxColor(36, 40, 51);
            canvas.DrawLine(x + 12, 5, x + 22, 12, paint);
            canvas.DrawLine(x + 22, 12, x + 17, 20, paint);
        }
    }

    //A wall, or a pillar that stands in its place.
    private static void DrawWall(GfxCanvas canvas, int frame, bool pillar)
    {
        int x = X(frame);

        using var paint = Paint(new GfxColor(31, 35, 47));

        canvas.DrawRect(x, 0, 32, 32, paint);

        paint.Color = new GfxColor(90, 94, 105);
        canvas.DrawRect(x + 2, 2, 28, 5, paint);

        paint.Color = new GfxColor(59, 63, 76);
        canvas.DrawRect(x + 2, 9, 28, 18, paint);

        paint.Color = new GfxColor(44, 48, 60);
        canvas.DrawRect(x + 16, 9, 2, 18, paint);
        canvas.DrawRect(x + 2, 18, 28, 2, paint);

        if (pillar)
        {
            paint.Color = new GfxColor(129, 125, 110);
            canvas.DrawRect(x + 4, 4, 24, 4, paint);
            canvas.DrawRect(x + 7, 8, 18, 18, paint);

            paint.Color = new GfxColor(61, 59, 68);
            canvas.DrawRect(x + 11, 10, 10, 14, paint);
        }
    }

    //A torch on a holder.
    private static void DrawSconce(GfxCanvas canvas, int frame)
    {
        int x = X(frame);

        using var paint = Paint(new GfxColor(85, 78, 68));

        canvas.DrawRect(x + 12, 18, 8, 12, paint);

        paint.Color = new GfxColor(177, 135, 62);
        canvas.DrawRect(x + 9, 15, 14, 5, paint);

        paint.Color = new GfxColor(245, 143, 42);
        canvas.DrawRect(x + 13, 8, 7, 8, paint);

        paint.Color = new GfxColor(255, 213, 84);
        canvas.DrawRect(x + 15, 4, 3, 10, paint);
    }

    //The explorer, with a torch in hand.
    private static void DrawHero(GfxCanvas canvas, int frame)
    {
        int x = X(frame);

        using var paint = Paint(new GfxColor(20, 23, 29));

        canvas.DrawRect(x + 8, 25, 16, 5, paint);

        paint.Color = new GfxColor(37, 107, 102);
        canvas.DrawRect(x + 7, 12, 18, 15, paint);

        paint.Color = new GfxColor(70, 150, 138);
        canvas.DrawRect(x + 10, 14, 12, 9, paint);

        paint.Color = new GfxColor(217, 172, 127);
        canvas.DrawRect(x + 10, 5, 12, 10, paint);

        paint.Color = new GfxColor(73, 49, 45);
        canvas.DrawRect(x + 9, 3, 14, 5, paint);
        canvas.DrawRect(x + 9, 7, 3, 5, paint);

        if (frame != HeroUp)
        {
            paint.Color = new GfxColor(28, 39, 45);
            if (frame == HeroLeft)
                canvas.DrawRect(x + 11, 10, 3, 2, paint);
            else if (frame == HeroRight)
                canvas.DrawRect(x + 19, 10, 3, 2, paint);
            else
            {
                canvas.DrawRect(x + 12, 10, 3, 2, paint);
                canvas.DrawRect(x + 19, 10, 3, 2, paint);
            }
        }

        paint.Color = new GfxColor(121, 69, 45);
        canvas.DrawRect(x + 25, 15, 3, 12, paint);

        paint.Color = new GfxColor(255, 194, 72);
        canvas.DrawRect(x + 24, 11, 5, 6, paint);

        paint.Color = new GfxColor(255, 225, 114);
        canvas.DrawRect(x + 26, 9, 2, 5, paint);
    }

    //A sign on the floor.
    private static void DrawRune(GfxCanvas canvas, int frame)
    {
        int x = X(frame);

        using var paint = Paint(new GfxColor(54, 136, 143));

        canvas.DrawRect(x + 13, 5, 6, 22, paint);
        canvas.DrawRect(x + 6, 12, 20, 5, paint);

        paint.Color = new GfxColor(110, 202, 191);
        canvas.DrawRect(x + 15, 8, 2, 16, paint);
    }

    //Loose stones.
    private static void DrawStones(GfxCanvas canvas, int frame)
    {
        int x = X(frame);

        using var paint = Paint(new GfxColor(105, 101, 102));

        canvas.DrawRect(x + 3, 18, 12, 8, paint);
        canvas.DrawRect(x + 17, 10, 10, 9, paint);

        paint.Color = new GfxColor(143, 132, 125);
        canvas.DrawRect(x + 4, 18, 8, 2, paint);
        canvas.DrawRect(x + 18, 10, 6, 2, paint);
    }
}
