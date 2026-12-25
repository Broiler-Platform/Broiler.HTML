using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Broiler.HTML.Orchestration.IR;

/// <summary>
/// The dashes or dots along a straight side of a border. CSS leaves open how long they are; these are those of Chromium. The
/// side begins and ends with one, so that two sides meet in their corner.
/// </summary>
/// <seealso cref="RingDashes"/>
internal static class DashedSide
{
    /// <summary>Whether dots are round. Small ones are squares.</summary>
    public static bool HasRoundDots(double width, bool isDotted) => isDotted && width > 3;

    /// <param name="side">The whole side, with both corners.</param>
    public static IEnumerable<RectangleF> PartsOf(RectangleF side, bool isHorizontal, double width, bool isDotted)
    {
        var (start, end) = isHorizontal ? (side.Left, side.Right) : (side.Top, side.Bottom);
        var parts = isDotted && width is 1 or 2 or 3 ? SmallDots(start, end, (int)width) : Dashes(start, end, (float)width, isDotted);
        return parts.Select(part => isHorizontal ? side with { X = part.Start, Width = part.Length } : side with { Y = part.Start, Height = part.Length });
    }

    private static IEnumerable<(float Start, float Length)> Dashes(float start, float end, float width, bool isDotted)
    {
        float length = end - start;
        float dash = isDotted ? width : width >= 3f ? width * 2f : width * 3f, gap = isDotted || width >= 3f ? width : width * 2f;
        if (isDotted ? length < dash * 2f : length <= dash * 2f)
            return [(start, isDotted ? Math.Min(dash, length) : length)];

        // Two dashes that are short of room get shorter, and so does their gap.
        if (!isDotted && length < (dash * 2f) + gap)
            (dash, gap) = (dash * length / ((dash * 2f) + gap), gap * length / ((dash * 2f) + gap));

        // As many as leave gaps that come closest to those.
        int few = Math.Max(2, (int)MathF.Floor((length + gap + 0.001f) / (dash + gap)));
        float wide = GapOf(few), narrow = GapOf(few + 1);
        int count = narrow > 0f && Math.Abs(narrow - gap) <= Math.Abs(wide - gap) ? few + 1 : few;
        return Enumerable.Range(0, count).Select(index => (start + (index * (dash + GapOf(count))), dash));

        float GapOf(int dashes) => (length - (dashes * dash)) / (dashes - 1);
    }

    /// <summary>
    /// Dots that would blur if they did not lie in whole pixels. What is left over or missing is made up for at the ends of the
    /// side.
    /// </summary>
    private static IEnumerable<(float Start, float Length)> SmallDots(float start, float end, int width)
    {
        start = MathF.Floor(start + 0.5f);
        int length = (int)(MathF.Floor(end + 0.5f) - start), count = (length + width) / (2 * width), rest = length - (((2 * count) - 1) * width);
        bool hasLongEnds = rest == width && width != 2;
        if (rest >= width && !hasLongEnds)
            (count, rest) = (count + 1, rest - (2 * width));
        if (count < 2)
        {
            yield return (start, length);
            yield break;
        }

        int first = (rest + Math.Sign(rest)) / 2, longer = hasLongEnds ? 1 : 0;
        for (int index = 0; index < count; index++)
        {
            float place = start + (index * 2 * width);
            if (index == 0)
                yield return (place, width + longer);
            else if (index < count - 1)
                yield return (place + (hasLongEnds ? 1 : first), width);
            else
                yield return (start + length - width - (hasLongEnds ? width / 2 : 0), width + (hasLongEnds ? width / 2 : 0));
        }
    }
}
