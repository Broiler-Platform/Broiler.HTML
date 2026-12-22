using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Broiler.CSS;
using Broiler.Layout.IR;

namespace Broiler.HTML.Orchestration.IR;

// The parts a box is painted in, and their round corners. Split out of PaintWalker.cs for size.
internal static partial class PaintWalker
{
    /// <summary>
    /// A part of a box that is painted by itself: all of it, or what of an inline box is on one line. The box is broken
    /// between two lines, and there it has neither border nor padding, and no corners (CSS Fragmentation 3,
    /// <c>box-decoration-break: slice</c>).
    /// </summary>
    /// <param name="Unbroken">
    /// What the background is placed in. It runs on from line to line, as though the parts lay side by side.
    /// </param>
    private readonly record struct BoxPart(RectangleF Rect, RectangleF Unbroken, bool HasLeft = true, bool HasRight = true)
    {
        /// <summary>The widths of a border or padding that this part has.</summary>
        public BoxEdges Of(BoxEdges edges) => HasLeft && HasRight
            ? edges
            : new BoxEdges(edges.Top, HasRight ? edges.Right : 0, edges.Bottom, HasLeft ? edges.Left : 0);
    }

    /// <summary>The parts of a box, but for those without any extent.</summary>
    private static IEnumerable<BoxPart> PartsOf(Fragment fragment)
    {
        var rects = GetPaintRects(fragment);
        float width = 0f;
        foreach (var rect in rects)
            width += rect.Width;

        bool isRtl = string.Equals(fragment.Style.Direction, "rtl", StringComparison.OrdinalIgnoreCase);
        float before = 0f;
        for (int i = 0; i < rects.Count; i++)
        {
            var rect = rects[i];
            bool isFirst = i == 0, isLast = i == rects.Count - 1;
            if (rect is { Width: > 0, Height: > 0 })
            {
                float toTheLeft = isRtl ? width - before - rect.Width : before;
                yield return new BoxPart(
                    rect, new RectangleF(rect.X - toTheLeft, rect.Y, width, rect.Height),
                    HasLeft: isRtl ? isLast : isFirst, HasRight: isRtl ? isFirst : isLast);
            }

            before += rect.Width;
        }
    }

    /// <summary>
    /// The parts of a box that its background is painted in. That of a row or column of a table shows behind its cells
    /// (<see cref="TableTrack"/>).
    /// </summary>
    private static IEnumerable<BoxPart> BackgroundPartsOf(Fragment fragment) => TableTrack.Of(fragment) is { } track
        ? track.Parts.Where(static cell => cell is { Width: > 0, Height: > 0 }).Select(cell => new BoxPart(cell, track.Box))
        : PartsOf(fragment);

    /// <summary>Whether any corner of a box has been given a radius.</summary>
    internal static bool HasRadius(ComputedStyle style)
    {
        return IsOne(style.CornerNwRadiusRaw) || IsOne(style.CornerNeRadiusRaw) || IsOne(style.CornerSeRadiusRaw) || IsOne(style.CornerSwRadiusRaw);

        static bool IsOne(string? radii) => !string.IsNullOrWhiteSpace(radii) && radii != "0";
    }

    /// <summary>The border box of each part of a box, with its round corners.</summary>
    internal static IEnumerable<RoundBox> ShapesOf(Fragment fragment) => PartsOf(fragment).Select(part => ShapeOf(fragment, part));

    /// <summary>The inner edge of the border of a box that is not in parts, with its round corners.</summary>
    internal static RoundBox PaddingEdgeOf(Fragment fragment) =>
        ShapeOf(fragment, new BoxPart(fragment.Bounds, fragment.Bounds)).Inset(fragment.Border);

    /// <summary>The border box of a part with its round corners. Rows and columns have none (CSS Backgrounds 3, "Effect on Tables").</summary>
    private static RoundBox ShapeOf(Fragment fragment, BoxPart part)
    {
        var style = fragment.Style;
        if (TableTrack.IsOne(fragment))
            return new RoundBox(part.Rect);

        var (topLeft, topRight, bottomRight, bottomLeft) = RadiiOf(style);
        return new RoundBox(
            part.Rect,
            part.HasLeft ? Corner(topLeft, style.ActualCornerNw) : default,
            part.HasRight ? Corner(topRight, style.ActualCornerNe) : default,
            part.HasRight ? Corner(bottomRight, style.ActualCornerSe) : default,
            part.HasLeft ? Corner(bottomLeft, style.ActualCornerSw) : default).Fit();

        // Layout works out the radius across if it is a length. It has no size for an inline box that a percentage could go
        // by, and does not look into functions.
        SizeF Corner(string? radii, double across)
        {
            if (string.IsNullOrWhiteSpace(radii) || radii == "0")
                return default;

            var values = SplitOnTopLevelSpaces(radii);
            string horizontal = values[0], vertical = values[^1];
            bool isLength = !horizontal.Contains('%') && !horizontal.Contains('(');
            double resolved = Resolve(horizontal, part.Rect.Width);
            if (!isLength)
                across = resolved;

            // The length that layout worked out includes the zoom of the page, which the other one needs as well.
            double down = Resolve(vertical, part.Rect.Height);
            if (isLength && resolved > 0 && !vertical.Contains('%'))
                down *= across / resolved;
            return new SizeF(Limited(across), Limited(down));
        }

        double Resolve(string value, float side) => CssLengthParser.IsValidLength(value)
            ? CssLengthParser.ParseLength(value, side, GetPositionEmSize(style), defaultUnit: null)
            : 0;

        // Larger ones than any box come out the same, and can still be added up.
        static float Limited(double radius) => (float)Math.Clamp(radius, 0, 1e6);
    }

    /// <summary>
    /// The radii of the corners as declared, clockwise from the top left. The style engine splits a <c>border-radius</c> at
    /// every space, also in a function: <c>calc(1em - 2px)</c> comes as three values for the four corners. Such a one is put
    /// together again. Its calculator does not know <c>infinity</c> either, which others make round ends of.
    /// </summary>
    private static (string? TopLeft, string? TopRight, string? BottomRight, string? BottomLeft) RadiiOf(ComputedStyle style)
    {
        string? topLeft = style.CornerNwRadiusRaw, topRight = style.CornerNeRadiusRaw, bottomRight = style.CornerSeRadiusRaw, bottomLeft = style.CornerSwRadiusRaw;
        if (topLeft is not null && topLeft.Count(static c => c == '(') != topLeft.Count(static c => c == ')'))
        {
            string whole = bottomLeft != topRight ? $"{topLeft} {topRight} {bottomRight} {bottomLeft}"
                : bottomRight != topLeft ? $"{topLeft} {topRight} {bottomRight}"
                : $"{topLeft} {topRight}";
            var values = SplitOnTopLevelSpaces(whole);
            topLeft = values[0];
            topRight = values.Count > 1 ? values[1] : topLeft;
            bottomRight = values.Count > 2 ? values[2] : topLeft;
            bottomLeft = topRight;
        }

        return (Known(topLeft), Known(topRight), Known(bottomRight), Known(bottomLeft));

        static string? Known(string? radii) => radii?.Replace("infinity", "1000000", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Paints what a box has of its own: its shadow, background and border. The background of the element that gave it to
    /// the canvas has been painted there.
    /// </summary>
    private static void EmitOwnBox(Fragment fragment, List<DisplayItem> items, Page page)
    {
        if (!ReferenceEquals(fragment, page.PropagatedFrom))
        {
            EmitBoxShadow(fragment, items, inset: false, mayLieUnder: !page.IsFading);
            EmitBackground(fragment, items, page.Viewport);
            EmitBoxShadow(fragment, items, inset: true);
        }

        EmitBorders(fragment, items);
    }
}
