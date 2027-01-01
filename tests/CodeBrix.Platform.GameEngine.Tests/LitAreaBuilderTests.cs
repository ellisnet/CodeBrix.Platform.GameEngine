using System;
using System.Collections.Generic;
using System.Drawing;
using CodeBrix.GraphicsCore.Skia;
using CodeBrix.Platform.GameEngine.Drawing.Direct;
using CodeBrix.Platform.GameEngine.Scenes;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Platform.GameEngine.Tests;

/// <summary>
/// Covers the outline <see cref="LitAreaBuilder"/> computes for one light, without drawing anything. The maps are
/// drawn with characters: '#' blocks light, '.' does not.
/// </summary>
public class LitAreaBuilderTests
{
    private const int Tile = 32;

    [Fact]
    public void Build_makes_no_outline_when_no_blocker_is_near()
    {
        //Arrange - the wall is two tiles away from a light that reaches one tile
        using var map = new Map("....#", "....#", "....#");

        //Act
        using var area = map.Build(new PointF(48, 48), 32);

        //Assert
        area.Should().BeNull();
    }

    [Fact]
    public void Build_stops_at_a_wall_and_lights_the_first_tile_of_it()
    {
        //Arrange
        using var map = new Map("...##..", "...##..", "...##..");

        //Act
        using var area = map.Build(new PointF(48, 48), 200);

        //Assert - room, near half of the wall, far half of the wall, behind the wall
        IsLit(area, 48, 48, 80, 48).Should().BeTrue();
        IsLit(area, 48, 48, 127, 48).Should().BeTrue();
        IsLit(area, 48, 48, 129, 48).Should().BeFalse();
        IsLit(area, 48, 48, 180, 48).Should().BeFalse();
    }

    [Fact]
    public void Build_makes_one_straight_edge_of_a_wall_of_many_tiles()
    {
        //Arrange - a room of 6 x 3 tiles
        using var map = new Map("########", "#......#", "#......#", "#......#", "########");

        //Act
        using var area = map.Build(new PointF(120, 70), 400);

        //Assert - the outline is the outer edge of the walls, with no point between two tiles
        area!.Bounds.Should().Be(new GfxRect(-120, -70, 256 - 120, 160 - 70));

        foreach (var point in area.Points)
        {
            bool onOuterEdge = point.X is -120 or 136 || point.Y is -70 or 90;
            onOuterEdge.Should().BeTrue();
        }

        IsLit(area, 120, 70, 1, 1).Should().BeTrue();
        IsLit(area, 120, 70, 255, 159).Should().BeTrue();
    }

    [Fact]
    public void Build_lets_nothing_through_between_two_walls_that_touch_at_a_corner()
    {
        //Arrange - the two tiles share the point (64, 64)
        using var map = new Map(".....", "..#..", ".#...", ".....", ".....");
        var light = new PointF(48, 48);

        //Act
        using var area = map.Build(light, 200);

        //Assert - all along the diagonal behind the corner
        for (float distance = 0.01f; distance < 60; distance += 0.25f)
            IsLit(area, light.X, light.Y, 64 + distance, 64 + distance).Should().BeFalse();

        IsLit(area, light.X, light.Y, 63, 63).Should().BeTrue();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Build_lights_the_corner_of_a_room_only_when_something_stands_there(bool cornerIsWall)
    {
        //Arrange
        using var map = new Map(cornerIsWall ? "####" : ".###", "#...", "#...", "#...");

        //Act
        using var area = map.Build(new PointF(80, 80), 200);

        //Assert
        IsLit(area, 80, 80, 16, 16).Should().Be(cornerIsWall);
        IsLit(area, 80, 80, 48, 16).Should().BeTrue();
        IsLit(area, 80, 80, 16, 48).Should().BeTrue();
    }

    [Fact]
    public void Build_lights_a_whole_pillar_and_nothing_behind_it()
    {
        //Arrange
        using var map = new Map(".....", ".....", "..#..", ".....", ".....");

        //Act
        using var area = map.Build(new PointF(40, 40), 200);

        //Assert - all four corners of the pillar, then the shadow
        foreach (var (x, y) in new[] { (65, 65), (95, 65), (65, 95), (95, 95) })
            IsLit(area, 40, 40, x, y).Should().BeTrue();

        IsLit(area, 40, 40, 98, 98).Should().BeFalse();
        IsLit(area, 40, 40, 140, 140).Should().BeFalse();
    }

    [Theory]
    [InlineData(null, 32f)]
    [InlineData(8f, 8f)]
    [InlineData(0f, 0f)]
    [InlineData(500f, 32f)]
    public void Build_goes_into_a_wall_as_deep_as_the_game_wants_but_never_through_it(float? depth, float expected)
    {
        //Arrange - a wall of one tile
        using var map = new Map("...#..", "...#..", "...#..");
        map.Blockers.FaceDepthPx = depth;

        //Act
        using var area = map.Build(new PointF(48, 48), 200);

        //Assert
        IsLit(area, 48, 48, 95, 48).Should().BeTrue();
        IsLit(area, 48, 48, 96.5f, 48).Should().Be(expected > 0);
        IsLit(area, 48, 48, 96 + expected - 0.5f, 48).Should().BeTrue();
        IsLit(area, 48, 48, 96 + expected + 0.5f, 48).Should().BeFalse();
    }

    [Fact]
    public void Build_shines_out_of_every_open_side_of_the_wall_tile_a_light_is_in()
    {
        //Arrange - a sconce in the middle of a wall between two rooms
        using var map = new Map(".......", ".......", "#######", ".......", ".......");
        var light = new PointF(112, 80);

        //Act
        using var area = map.Build(light, 90);

        //Assert - its own tile, half of each room, and the wall beside it
        IsLit(area, light.X, light.Y, 112, 80).Should().BeTrue();
        IsLit(area, light.X, light.Y, 112, 40).Should().BeTrue();
        IsLit(area, light.X, light.Y, 60, 60).Should().BeTrue();
        IsLit(area, light.X, light.Y, 112, 120).Should().BeTrue();
        IsLit(area, light.X, light.Y, 40, 80).Should().BeTrue();
    }

    [Fact]
    public void Build_lights_one_room_when_the_light_is_just_in_front_of_the_wall()
    {
        //Arrange
        using var map = new Map(".......", ".......", "#######", ".......", ".......");
        var light = new PointF(112, 97);

        //Act
        using var area = map.Build(light, 90);

        //Assert
        IsLit(area, light.X, light.Y, 112, 80).Should().BeTrue();
        IsLit(area, light.X, light.Y, 40, 80).Should().BeTrue();
        IsLit(area, light.X, light.Y, 60, 120).Should().BeTrue();
        IsLit(area, light.X, light.Y, 112, 60).Should().BeFalse();
    }

    [Fact]
    public void Build_lights_only_the_tile_of_a_light_that_is_covered_on_every_side()
    {
        //Arrange
        using var map = new Map("#####", "#####", "#####", "#####", ".....");

        //Act
        using var area = map.Build(new PointF(80, 48), 200);

        //Assert
        area!.Bounds.Should().Be(new GfxRect(-16, -16, 16, 16));
    }

    [Theory]
    [InlineData(64f, 48f)]      // on the line between two wall tiles
    [InlineData(80f, 64f)]      // on the face of the wall
    [InlineData(64f, 64f)]      // on both
    [InlineData(80f, 64.1f)]    // almost on the face
    public void Build_shines_into_the_room_from_the_edge_of_a_wall_tile(float x, float y)
    {
        //Arrange
        using var map = new Map(".....", "#####", ".....", ".....", ".....");

        //Act
        using var area = map.Build(new PointF(x, y), 100);

        //Assert - the room and the wall to both sides
        IsLit(area, x, y, 20, 90).Should().BeTrue();
        IsLit(area, x, y, 140, 90).Should().BeTrue();
        IsLit(area, x, y, 20, 48).Should().BeTrue();
        IsLit(area, x, y, 140, 48).Should().BeTrue();
    }

    [Fact]
    public void Build_uses_the_width_and_the_height_of_tiles_that_are_not_square()
    {
        //Arrange - tiles of 40 x 16 pixels, on a layer that was moved
        using var map = new Map(40, 16, ".....", ".....", "..#..", ".....", ".....");
        map.Layer.OriginPx = new Point(10, 20);

        //Act - the pillar covers (70, 12) to (110, 28)
        using var area = map.Build(new PointF(90, -5), 200);

        //Assert
        IsLit(area, 90, -5, 71, 13).Should().BeTrue();
        IsLit(area, 90, -5, 109, 27).Should().BeTrue();
        IsLit(area, 90, -5, 90, 29).Should().BeFalse();
        IsLit(area, 90, -5, 50, 20).Should().BeTrue();
    }

    [Fact]
    public void Build_goes_on_across_the_edge_of_a_wrapped_layer()
    {
        //Arrange - 5 columns; the light at the right edge sees column 1 as column 6
        using var map = new Map(".#...", ".#...", ".#...");
        map.Layer.WrapHorizontally = true;
        map.Blockers.AddRectangle(new RectangleF(0, 0, 8, 32));

        //Act
        using var area = map.Build(new PointF(150, 48), 100);

        //Assert - the wall at 192, the rectangle at 160, and what is behind them
        IsLit(area, 150, 48, 185, 48).Should().BeTrue();
        IsLit(area, 150, 48, 223, 48).Should().BeTrue();
        IsLit(area, 150, 48, 226, 48).Should().BeFalse();
        IsLit(area, 150, 48, 164, 26).Should().BeTrue();
        IsLit(area, 150, 48, 175, 5).Should().BeFalse();
    }

    [Fact]
    public void Build_agrees_with_rays_to_single_points_on_random_maps()
    {
        //Arrange
        var random = new Random(20261231);
        int checkedPoints = 0, litPoints = 0, wrong = 0;
        string firstWrong = "";

        for (int round = 0; round < 300; round++)
        {
            using var map = Map.Random(random, 9, 9, random.NextDouble() * 0.6);

            // every third light on a corner, an edge or the middle of a tile; many of them inside a wall
            var light = round % 3 == 0
                ? new PointF(random.Next(4, 14) * Tile / 2f, random.Next(4, 14) * Tile / 2f)
                : new PointF((float)(random.NextDouble() * 9 * Tile), (float)(random.NextDouble() * 9 * Tile));

            //Act
            using var area = map.Build(light, 9 * Tile * 1.5f);
            var origins = map.ReferenceOrigins(light);

            for (int i = 0; i < 400; i++)
            {
                double x = random.NextDouble() * 9 * Tile, y = random.NextDouble() * 9 * Tile;
                bool expected = map.ReferenceIsLit(origins, light, x, y);

                // at the edge of a shadow the two may differ by a rounding error
                if (map.ReferenceIsLit(origins, light, x - 0.05, y - 0.05) != expected ||
                    map.ReferenceIsLit(origins, light, x + 0.05, y - 0.05) != expected ||
                    map.ReferenceIsLit(origins, light, x - 0.05, y + 0.05) != expected ||
                    map.ReferenceIsLit(origins, light, x + 0.05, y + 0.05) != expected)
                    continue;

                checkedPoints++;
                litPoints += expected ? 1 : 0;

                if (area is not null && IsLit(area, light.X, light.Y, (float)x, (float)y) != expected)
                {
                    wrong++;

                    if (firstWrong == "")
                        firstWrong = $"round {round}, light {light}, point ({x:0.00}, {y:0.00}), expected {expected}\n{map}";
                }
            }
        }

        //Assert
        firstWrong.Should().Be("");
        wrong.Should().Be(0);
        checkedPoints.Should().BeGreaterThan(80_000);
        litPoints.Should().BeInRange(checkedPoints / 10, checkedPoints * 9 / 10);
    }

    [Fact]
    public void Build_agrees_with_rays_to_single_points_between_overlapping_rectangles()
    {
        //Arrange - free rectangles that cross each other and the tiles
        var random = new Random(7);
        int wrong = 0, checkedPoints = 0;

        for (int round = 0; round < 200; round++)
        {
            using var map = Map.Random(random, 9, 9, 0.1);

            for (int i = random.Next(2, 9); i > 0; i--)
            {
                map.AddRectangle(new RectangleF(
                    (float)(random.NextDouble() * 250),
                    (float)(random.NextDouble() * 250),
                    (float)(random.NextDouble() * 90 + 2),
                    (float)(random.NextDouble() * 90 + 2)));
            }

            var light = new PointF((float)(random.NextDouble() * 9 * Tile), (float)(random.NextDouble() * 9 * Tile));

            if (map.IsBlocked(light.X, light.Y))
                continue;

            //Act
            using var area = map.Build(light, 9 * Tile * 1.5f);
            var origins = map.ReferenceOrigins(light);

            for (int i = 0; i < 400; i++)
            {
                double x = random.NextDouble() * 9 * Tile, y = random.NextDouble() * 9 * Tile;
                bool expected = map.ReferenceIsVisible(origins, x, y);

                if (map.IsBlocked(x, y) ||
                    map.ReferenceIsVisible(origins, x - 0.05, y - 0.05) != expected ||
                    map.ReferenceIsVisible(origins, x + 0.05, y - 0.05) != expected ||
                    map.ReferenceIsVisible(origins, x - 0.05, y + 0.05) != expected ||
                    map.ReferenceIsVisible(origins, x + 0.05, y + 0.05) != expected)
                    continue;

                checkedPoints++;

                if (area is not null && IsLit(area, light.X, light.Y, (float)x, (float)y) != expected)
                    wrong++;
            }
        }

        //Assert
        wrong.Should().Be(0);
        checkedPoints.Should().BeGreaterThan(20_000);
    }

    private static bool IsLit(GfxPath? area, float lightX, float lightY, float x, float y)
        => area!.Contains(x - lightX, y - lightY);

    /// <summary>
    /// A small layer with walls, and a slow, simple way to ask what a light reaches on it.
    /// </summary>
    [Theory]
    [InlineData(2f, false)]
    [InlineData(4f, false)]
    [InlineData(4f, true)]
    [InlineData(10f, false)]
    [InlineData(10f, true)]
    public void BuildSoft_agrees_with_the_average_of_many_points_of_the_light_on_random_maps(float size, bool withRectangles)
    {
        //Arrange
        var random = new Random(20 + (int)size);
        int compared = 0, soft = 0, wrong = 0, dark = 0, outside = 0;
        double largest = 0, sum = 0;
        string where = "";

        for (int run = 0; run < 60; run++)
        {
            using var map = Map.Random(random, 9, 9, 0.05 + random.NextDouble() * 0.25);

            for (int i = 0; withRectangles && i < 4; i++)
                map.AddRectangle(new RectangleF(random.Next(250), random.Next(250), 1 + random.Next(60), 1 + random.Next(60)));

            var light = new PointF(40 + random.NextSingle() * 208, 40 + random.NextSingle() * 208);

            // Near a wall the light is moved or made smaller; that has tests of its own.
            if (map.IsBlocked(light.X, light.Y) || map.DistanceToBlocker(light.X, light.Y) <= size)
                continue;

            //Act
            using var area = map.BuildSoft(light, 200, size);

            if (area is null)
                continue;

            for (int i = 0; i < 400; i++)
            {
                // The middle of a place of the grid, not in a wall.
                double x = random.Next(144) * 2 + 1, y = random.Next(144) * 2 + 1;

                if (map.DistanceToBlocker(x, y) < 1 || Math.Abs(x - light.X) > 195 || Math.Abs(y - light.Y) > 195)
                    continue;

                double expected = map.ReferenceShare(light, size, x, y);
                bool isInOutline = area.Outline.Contains((float)(x - light.X), (float)(y - light.Y));
                double actual = isInOutline ? area.ShareAt(x - light.X, y - light.Y) : 0;
                double difference = Math.Abs(actual - expected);
                compared++;
                sum += difference;
                soft += expected is > 0.02 and < 0.98 ? 1 : 0;

                if (expected == 0 && actual > 0 && IsDarkAround(map, light, size, x, y))
                    dark++;

                if (expected > 0.1 && !isInOutline)
                    outside++;

                if (difference > 0.1)
                {
                    wrong++;

                    if (difference > largest)
                    {
                        largest = difference;
                        where = $"light {light} place {x} {y} expected {expected:0.00} actual {actual:0.00} in outline {isInOutline}\n{map}";
                    }
                }
            }
        }

        //Assert - only where the edge is narrower than the grid can show may the two differ
        soft.Should().BeGreaterThan(100);
        dark.Should().Be(0);
        outside.Should().Be(0);
        wrong.Should().BeLessThan(compared / 200, where);
        (sum / compared).Should().BeLessThan(0.002);
    }

    [Fact]
    public void BuildSoft_makes_a_half_shadow_that_is_narrow_at_the_corner_and_wider_behind_it()
    {
        //Arrange - a wall ends at x = 128; the light shines past its end
        using var map = new Map("........", "........", "####....", "........", "........", "........", "........");
        var light = new PointF(90, 32);

        //Act
        using var area = map.BuildSoft(light, 250, 4);

        //Assert
        int near = Width(69), far = Width(130);
        near.Should().BeInRange(1, 5);
        far.Should().BeGreaterThan(near * 2);

        int Width(int y)
        {
            int count = 0;

            for (int x = 1; x < 256; x += 2)
            {
                if (area!.ShareAt(x - light.X, y - light.Y) is > 0.02f and < 0.98f)
                    count++;
            }

            return count;
        }
    }

    [Fact]
    public void BuildSoft_narrows_the_shadow_of_a_thin_pillar_and_fills_it_farther_away()
    {
        //Arrange - a light twice as large as the pillar
        using var map = new Map("..........", "..........", "..........");
        map.AddRectangle(new RectangleF(80, 46, 4, 4));
        var light = new PointF(40, 48);

        //Act
        using var area = map.BuildSoft(light, 250, 5);

        //Assert - the middle of the shadow is dark behind the pillar and always brighter behind that
        float previous = 0;

        for (int x = 91; x < 280; x += 8)
        {
            float middle = area!.ShareAt(x - light.X, 47 - light.Y);
            middle.Should().BeGreaterThanOrEqualTo(previous - 0.01f);
            previous = middle;

            // and nothing beside the shadow is darker than its middle
            for (int y = 1; y < 96; y += 2)
                area.ShareAt(x - light.X, y - light.Y).Should().BeGreaterThanOrEqualTo(middle - 0.02f);
        }

        area!.ShareAt(91 - light.X, 47 - light.Y).Should().BeLessThan(0.05f);
        previous.Should().BeGreaterThan(0.3f);
    }

    [Theory]
    [InlineData(4f)]
    [InlineData(16f)]
    [InlineData(1000f)]
    public void BuildSoft_lets_nothing_out_of_a_closed_room(float size)
    {
        //Arrange - with the light in the middle, at a wall, in the corners, and in a wall
        using var map = new Map(".........", ".######..", ".#....#..", ".#....#..", ".######..", ".........", ".........");

        foreach (var light in new PointF[]
                 {
                     new(120, 90), new(65, 100), new(64, 64), new(64.1f, 64.1f), new(191, 127), new(191.9f, 70), new(120, 127.5f), new(120, 50)
                 })
        {
            //Act
            using var area = map.BuildSoft(light, 300, size);

            //Assert
            for (int y = 1; y < 7 * Tile; y += 2)
            {
                for (int x = 1; x < 9 * Tile; x += 2)
                {
                    bool isOutside = x < 32 || x > 224 || y < 32 || y > 160;

                    // a light in the wall shines out of both sides of it
                    if (isOutside && light.Y != 50)
                        area!.Outline.Contains(x - light.X, y - light.Y).Should().BeFalse();

                    if (map.IsBlocked(x, y) || isOutside || light.Y == 50)
                        continue;

                    area!.ShareAt(x - light.X, y - light.Y).Should().Be(1);
                }
            }
        }
    }

    [Fact]
    public void BuildSoft_does_not_jump_when_the_light_comes_to_a_wall()
    {
        //Arrange
        using var map = new Map("..........", ".#........", "..........", "...#......", "..........", "..........");
        using var before = map.BuildSoft(new PointF(40, 70), 200, 4);
        float[] previous = Shares(before!, 70);

        for (float y = 69.5f; y >= 64; y -= 0.5f)
        {
            //Act
            using var area = map.BuildSoft(new PointF(40, y), 200, 4);
            float[] now = Shares(area!, y);

            //Assert - half a pixel of the light moves the edge of a shadow by little
            for (int i = 0; i < now.Length; i++)
                Math.Abs(now[i] - previous[i]).Should().BeLessThan(0.55f);

            previous = now;
        }

        float[] Shares(SoftLitArea area, float lightY)
        {
            var shares = new List<float>();

            for (int y = 97; y < 190; y += 2)
                for (int x = 129; x < 230; x += 2)
                    shares.Add(area.ShareAt(x - 40, y - lightY));

            return [.. shares];
        }
    }

    // No light arrives at a place or at any next to it.
    private static bool IsDarkAround(Map map, PointF light, float size, double x, double y)
    {
        for (int beside = 0; beside < 9; beside++)
        {
            if (map.ReferenceShare(light, size, x + (beside % 3 - 1) * 2, y + (beside / 3 - 1) * 2) > 0)
                return false;
        }

        return true;
    }

    private sealed class Map : IDisposable
    {
        private readonly Scene _scene = new();
        private readonly string[] _rows;
        private readonly List<RectangleF> _blocks = [];

        public Map(params string[] rows)
            : this(Tile, Tile, rows)
        {
        }

        public Map(int tileWidth, int tileHeight, params string[] rows)
        {
            _rows = rows;
            Layer = _scene.AddLayer(rows[0].Length, rows.Length, tileWidth, tileHeight);
            Blockers = new DirectLightBlockers(Layer, tile => rows[tile.GridCoordinatesAbs.Y][tile.GridCoordinatesAbs.X] == '#');

            for (int y = 0; y < rows.Length; y++)
                for (int x = 0; x < rows[y].Length; x++)
                    if (rows[y][x] == '#')
                        _blocks.Add(new RectangleF(x * tileWidth, y * tileHeight, tileWidth, tileHeight));
        }

        public SceneLayer Layer { get; }

        public DirectLightBlockers Blockers { get; }

        public static Map Random(Random random, int columns, int rows, double density)
        {
            var lines = new string[rows];

            for (int y = 0; y < rows; y++)
                lines[y] = string.Create(columns, random, (line, source) =>
                {
                    for (int x = 0; x < line.Length; x++)
                        line[x] = source.NextDouble() < density ? '#' : '.';
                });

            return new Map(lines);
        }

        public void AddRectangle(RectangleF bounds)
        {
            Blockers.AddRectangle(bounds);
            _blocks.Add(bounds);
        }

        public GfxPath? Build(PointF light, float radius) => LitAreaBuilder.Shared.Build(Blockers, light, radius);

        public SoftLitArea? BuildSoft(PointF light, float radius, float sourceSize)
            => LitAreaBuilder.Shared.BuildSoft(Blockers, light, radius, sourceSize);

        // How far a point is from the nearest edge of a blocker.
        public double DistanceToBlocker(double x, double y)
        {
            double nearest = double.PositiveInfinity;

            foreach (var block in _blocks)
            {
                double dx = x - Math.Clamp(x, block.Left, block.Right), dy = y - Math.Clamp(y, block.Top, block.Bottom);
                nearest = Math.Min(nearest, Math.Sqrt(dx * dx + dy * dy));
            }

            return nearest;
        }

        // The average over many points of a disc.
        public double ReferenceShare(PointF light, double size, double x, double y)
        {
            const int points = 400;
            int seen = 0;

            for (int i = 0; i < points; i++)
            {
                double distance = size * Math.Sqrt((i + 0.5) / points), angle = i * Math.PI * (3 - Math.Sqrt(5));

                if (ReferenceIsVisible((light.X + distance * Math.Cos(angle), light.Y + distance * Math.Sin(angle)), x, y))
                    seen++;
            }

            return seen / (double)points;
        }

        public bool IsBlocked(double x, double y)
        {
            foreach (var block in _blocks)
                if (x > block.Left && x < block.Right && y > block.Top && y < block.Bottom)
                    return true;

            return false;
        }

        // The rule for a light inside a wall: it shines from a point in front of every open side of its tiles.
        public List<(double X, double Y)> ReferenceOrigins(PointF light)
        {
            const double off = 0.25;
            var origins = new List<(double, double)>();

            if (IsOpen(light.X, light.Y))
            {
                AddOffTheWall(origins, light.X, light.Y);
                return origins;
            }

            foreach (var block in _blocks)
            {
                if (light.X < block.Left || light.X > block.Right || light.Y < block.Top || light.Y > block.Bottom)
                    continue;

                foreach (var (x, y) in new (double, double)[]
                         {
                             (block.Left - off, light.Y), (block.Right + off, light.Y),
                             (light.X, block.Top - off), (light.X, block.Bottom + off)
                         })
                {
                    if (IsOpen(x, y))
                        AddOffTheWall(origins, x, y);
                }
            }

            return origins;
        }

        public bool ReferenceIsLit(List<(double X, double Y)> origins, PointF light, double x, double y)
        {
            foreach (var block in _blocks)
            {
                if (x <= block.Left || x >= block.Right || y <= block.Top || y >= block.Bottom)
                    continue;

                // the tile the light is in
                if (!IsOpen(light.X, light.Y) && light.X >= block.Left && light.X <= block.Right && light.Y >= block.Top && light.Y <= block.Bottom)
                    return true;

                foreach (var origin in origins)
                {
                    // the point of each face in front of this point, seen from outside
                    const double e = 1e-6;

                    if ((origin.Y < block.Top && ReferenceIsVisible(origin, x, block.Top - e)) ||
                        (origin.Y > block.Bottom && ReferenceIsVisible(origin, x, block.Bottom + e)) ||
                        (origin.X < block.Left && ReferenceIsVisible(origin, block.Left - e, y)) ||
                        (origin.X > block.Right && ReferenceIsVisible(origin, block.Right + e, y)))
                        return true;

                    // the corner of a room: walls on two sides, open between them, and both walls seen up to the corner
                    foreach (var (cornerX, cornerY, sideX, sideY) in new (double, double, int, int)[]
                             {
                                 (block.Left, block.Top, -1, -1), (block.Right, block.Top, 1, -1),
                                 (block.Left, block.Bottom, -1, 1), (block.Right, block.Bottom, 1, 1)
                             })
                    {
                        const double near = 1e-3;

                        // a wall that is seen exactly from the side is not lit
                        if ((origin.X - cornerX) * sideX > 0 && (origin.Y - cornerY) * sideY > 0 &&
                            IsBlocked(cornerX + sideX, cornerY - sideY) && IsBlocked(cornerX - sideX, cornerY + sideY) &&
                            !IsBlocked(cornerX + sideX, cornerY + sideY) &&
                            ReferenceIsVisible(origin, cornerX + sideX * near, cornerY + sideY * e) &&
                            ReferenceIsVisible(origin, cornerX + sideX * e, cornerY + sideY * near))
                            return true;
                    }
                }

                return false;
            }

            return ReferenceIsVisible(origins, x, y);
        }

        public bool ReferenceIsVisible(List<(double X, double Y)> origins, double x, double y)
        {
            foreach (var origin in origins)
                if (ReferenceIsVisible(origin, x, y))
                    return true;

            return false;
        }

        public override string ToString() => string.Join('\n', _rows);

        public void Dispose() => _scene.Dispose();

        // A ray that goes through the inside of any block is stopped.
        private bool ReferenceIsVisible((double X, double Y) origin, double x, double y)
        {
            double dx = x - origin.X, dy = y - origin.Y;

            foreach (var block in _blocks)
            {
                double enter = 0, leave = 1;
                Clip(origin.X, dx, block.Left, block.Right, ref enter, ref leave);
                Clip(origin.Y, dy, block.Top, block.Bottom, ref enter, ref leave);

                if (leave - enter > 1e-12)
                    return false;
            }

            return true;

            static void Clip(double from, double delta, double low, double high, ref double enter, ref double leave)
            {
                if (delta == 0)
                {
                    if (from <= low || from >= high)
                        leave = -1;

                    return;
                }

                double a = (low - from) / delta, b = (high - from) / delta;
                enter = Math.Max(enter, Math.Min(a, b));
                leave = Math.Min(leave, Math.Max(a, b));
            }
        }

        private bool IsClear(double x, double y)
            => !IsBlocked(x - 1e-4, y - 1e-4) && !IsBlocked(x + 1e-4, y - 1e-4) && !IsBlocked(x - 1e-4, y + 1e-4) && !IsBlocked(x + 1e-4, y + 1e-4);

        private bool IsOpen(double x, double y)
            => !IsBlocked(x - 1e-4, y - 1e-4) || !IsBlocked(x + 1e-4, y - 1e-4) || !IsBlocked(x - 1e-4, y + 1e-4) || !IsBlocked(x + 1e-4, y + 1e-4);

        private void AddOffTheWall(List<(double X, double Y)> origins, double x, double y)
        {
            const double off = 0.25;
            double newX = x, newY = y;

            foreach (var block in _blocks)
            {
                if (x >= block.Left && x <= block.Right)
                {
                    if (y <= block.Top && y > block.Top - off) newY = block.Top - off;
                    if (y >= block.Bottom && y < block.Bottom + off) newY = block.Bottom + off;
                }

                if (y >= block.Top && y <= block.Bottom)
                {
                    if (x <= block.Left && x > block.Left - off) newX = block.Left - off;
                    if (x >= block.Right && x < block.Right + off) newX = block.Right + off;
                }
            }

            if (IsClear(newX, newY))
            {
                origins.Add((newX, newY));
                return;
            }

            // where two walls touch at a corner: on both sides of them
            foreach (var (sideX, sideY) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
                if (IsClear(x + sideX * 2e-4, y + sideY * 2e-4))
                    origins.Add((x + sideX * 2e-4, y + sideY * 2e-4));
        }
    }
}
