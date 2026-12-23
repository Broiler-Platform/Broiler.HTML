using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Broiler.Graphics.Color;
using Broiler.Layout.IR;
using Bevel = Broiler.Layout.Engine.BorderBevel;

namespace Broiler.HTML.Orchestration.IR;

// Outlines (CSS UI 4 §3). CSS leaves open much of what they look like, and Chromium is followed there.
internal static partial class PaintWalker
{
    /// <summary>One of the lines that an outline consists of.</summary>
    /// <param name="From">How far inside the outer edge of the outline it begins.</param>
    /// <param name="Color">The colour of the sides at the top and on the left.</param>
    /// <param name="BottomRight">That of the others.</param>
    private readonly record struct OutlineLine(float From, float Width, BColor Color, BColor BottomRight, string Style = "solid");

    private static bool HasOutline(ComputedStyle style) => style.OutlineWidth > 0
        && !string.IsNullOrEmpty(style.OutlineStyle)
        && !style.OutlineStyle.Equals("none", StringComparison.OrdinalIgnoreCase)
        && !style.OutlineStyle.Equals("hidden", StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether it is up to the browser what the outline looks like, as it is for the ring around what has the focus.</summary>
    private static bool HasAutomaticOutline(ComputedStyle style) => string.Equals(style.OutlineStyle, "auto", StringComparison.OrdinalIgnoreCase);

    private static void EmitOutline(Fragment fragment, List<DisplayItem> items)
    {
        var style = fragment.Style;
        var color = style.ActualOutlineColor;
        bool isAutomatic = HasAutomaticOutline(style);
        float offset = WholePixels(style.OutlineOffset), width = WholePixels(style.OutlineWidth);

        // Around a box without an area there is one only if it reaches out of that, and never an automatic one.
        var place = ToPixels(BoundsOf(fragment));
        if (color.A == 0 || (place.IsEmpty && (isAutomatic || offset + width <= 0f)))
            return;

        var box = ShapeOf(fragment, new BoxPart(place, place));
        if (!isAutomatic)
        {
            EmitLines(items, box, offset, [.. LinesOf(style.OutlineStyle, width, color)]);
            return;
        }

        // As the ring around what has the focus: on the edge of the box, always as wide and with round corners. The white line
        // around it shows on a dark page.
        EmitLines(
            items, EdgeAt(box, offset).Rounder(3f), offset: -1f, [new OutlineLine(0f, 1f, BColor.White, BColor.White), new OutlineLine(1f, 2f, color, color)]);

        // As for borders, a part of a pixel does not count, but there is at least one.
        static float WholePixels(double length) => length == 0 ? 0f : (float)(Math.Sign(length) * Math.Max(1d, Math.Floor(Math.Abs(length))));
    }

    private static IEnumerable<OutlineLine> LinesOf(string style, float width, BColor color)
    {
        if (style is "dotted" or "dashed")
            return [new OutlineLine(0f, width, color, color, style)];

        if (style == "double" && width >= 3f)
        {
            float line = RGraphicsRasterBackend.DoubleLine(width);
            return [new OutlineLine(0f, line, color, color), new OutlineLine(width - line, line, color, color)];
        }

        // A grooved one has two halves, which have their shades the other way around.
        float outer = (float)Bevel.HalfWidth(style, width, outerHalf: true), inner = (float)Bevel.HalfWidth(style, width, outerHalf: false);
        OutlineLine[] halves = [Half(0f, outer, outerHalf: true), Half(outer, inner, outerHalf: false)];
        return halves.Where(static half => half.Width > 0f);

        OutlineLine Half(float from, float size, bool outerHalf) => new(
            from, size, Bevel.HalfColor(style, isTopOrLeft: true, color, width, outerHalf), Bevel.HalfColor(style, isTopOrLeft: false, color, width, outerHalf));
    }

    /// <summary>Paints lines around a box.</summary>
    /// <param name="offset">How far outside its edge the innermost line ends.</param>
    private static void EmitLines(List<DisplayItem> items, RoundBox box, float offset, OutlineLine[] lines)
    {
        float outside = lines[^1].From + lines[^1].Width;
        foreach (var line in lines)
            EmitFrame(items, EdgeAt(box, offset).Grow(outside - line.From, keepsSquare: true), line.Width, line.Color, line.Style, line.BottomRight);
    }

    /// <summary>
    /// The edge of a box moved outwards, or inwards if by less than 0. If there is not enough room for that, it is a line or a
    /// point in the middle.
    /// </summary>
    private static RoundBox EdgeAt(RoundBox box, float distance)
    {
        if (distance >= 0f)
            return box.Grow(distance, keepsSquare: true);

        double across = Math.Min(-distance, MathF.Floor(box.Rect.Width / 2f)), down = Math.Min(-distance, MathF.Floor(box.Rect.Height / 2f));
        return box.Inset(across, down, across, down);
    }

    /// <summary>In whole pixels, so that it is as wide on all sides.</summary>
    private static RectangleF ToPixels(RectangleF box) => RectangleF.FromLTRB(
        MathF.Floor(box.Left + 0.5f), MathF.Floor(box.Top + 0.5f), MathF.Floor(box.Right + 0.5f), MathF.Floor(box.Bottom + 0.5f));
}
