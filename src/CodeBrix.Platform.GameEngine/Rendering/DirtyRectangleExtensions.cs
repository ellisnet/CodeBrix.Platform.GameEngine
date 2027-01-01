using System.Drawing;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.Platform.GameEngine.Rendering; //was previously: Gondwana.Rendering;
internal static class DirtyRectangleExtensions
{
    internal static void AddDeduped(this List<Rectangle> rects, Rectangle rect)
    {
        // If an existing rect fully contains this one, skip it
        for (int i = 0; i < rects.Count; i++)
        {
            if (rects[i].Contains(rect))
                return;
        }

        // Merge with any overlapping rects
        for (int i = rects.Count - 1; i >= 0; i--)
        {
            if (rect.IntersectsWith(rects[i]))
            {
                rect = Rectangle.Union(rect, rects[i]);
                rects.RemoveAt(i);
            }
        }

        rects.Add(rect);
    }

    //CodeBrix (not from Gondwana)
    /// <summary>
    /// Makes rectangles that cover the same pixels, but no pixel twice. A union that
    /// <see cref="AddDeduped"/> made can overlap a rectangle it had compared before; such a rectangle
    /// loses the common part and becomes up to four smaller ones.
    /// </summary>
    /// <param name="rects">The rectangles, which may overlap.</param>
    /// <returns>The rectangles without an overlap; the same list when there was none.</returns>
    internal static List<Rectangle> WithoutOverlaps(this List<Rectangle> rects)
    {
        List<Rectangle>? result = null;

        for (int i = 1; i < rects.Count; i++)
        {
            bool overlaps = false;

            for (int j = 0; j < i && !overlaps; j++)
                overlaps = rects[i].IntersectsWith(rects[j]);

            if (overlaps && result is null)
                result = rects.GetRange(0, i);

            if (result is not null)
                AddOutside(result, rects[i], 0, result.Count);
        }

        return result ?? rects;
    }

    // Adds the part of a rectangle that lies outside the first count rectangles of the list.
    private static void AddOutside(List<Rectangle> rects, Rectangle rect, int start, int count)
    {
        for (int i = start; i < count; i++)
        {
            var common = Rectangle.Intersect(rect, rects[i]);

            if (common.IsEmpty)
                continue;

            AddPart(rect.Left, rect.Top, rect.Right, common.Top);
            AddPart(rect.Left, common.Top, common.Left, common.Bottom);
            AddPart(common.Right, common.Top, rect.Right, common.Bottom);
            AddPart(rect.Left, common.Bottom, rect.Right, rect.Bottom);
            return;

            void AddPart(int left, int top, int right, int bottom)
            {
                if (left < right && top < bottom)
                    AddOutside(rects, Rectangle.FromLTRB(left, top, right, bottom), i + 1, count);
            }
        }

        rects.Add(rect);
    }
}
