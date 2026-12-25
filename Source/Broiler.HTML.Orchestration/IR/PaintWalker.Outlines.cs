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

    internal static bool HasOutline(ComputedStyle style) => style.OutlineWidth > 0
        && !string.IsNullOrEmpty(style.OutlineStyle)
        && !style.OutlineStyle.Equals("none", StringComparison.OrdinalIgnoreCase)
        && !style.OutlineStyle.Equals("hidden", StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether it is up to the browser what the outline looks like, as it is for the ring around what has the focus.</summary>
    private static bool HasAutomaticOutline(ComputedStyle style) => string.Equals(style.OutlineStyle, "auto", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Paints the outlines of a box and of all that is painted together with it, once that is done: an outline lies over the text
    /// of the next block, too. Of two, that of the outer box is on top.
    /// </summary>
    /// <param name="layer">The box as one that is painted by itself, if it is.</param>
    private static void EmitOutlines(Fragment fragment, List<DisplayItem> items, Page page, PaintPlan.Layer? layer = null)
    {
        if (!page.Plan.HasOutlines)
            return;

        // A box cuts off the outlines in it, and not its own.
        PaintInClip(layer is null ? fragment : null, items, page, () =>
        {
            foreach (var child in fragment.Children)
            {
                if (!page.Plan.IsLayer(child) && !IsPaintedAtOnce(child, fragment))
                    EmitOutlines(child, items, page);
            }
        });

        if (page.Plan.OutlinedPartsOf(fragment) is not { Count: > 0 } parts || !IsVisible(fragment.Style))
            return;

        if (layer is not null)
            page.Clips.MoveTo(layer.Clip);
        EmitOutline(parts, parts.SelectMany(part => OutlinedBoxesOf(part, page.Plan)), items);
    }

    /// <param name="parts">The outlined box, or the parts of an inline box.</param>
    /// <param name="around">The boxes that it goes around.</param>
    private static void EmitOutline(IReadOnlyList<Fragment> parts, IEnumerable<RectangleF> around, List<DisplayItem> items)
    {
        // Where an inline box is broken, a part of it has only those corners that are at its beginning or end.
        var (left, right) = (PartWith(static style => style.CornerNwRadiusRaw, static style => style.CornerSwRadiusRaw), PartWith(static style => style.CornerNeRadiusRaw, static style => style.CornerSeRadiusRaw));
        var style = parts[0].Style;
        var color = style.ActualOutlineColor;
        bool isAutomatic = HasAutomaticOutline(style);
        float offset = WholePixels(style.OutlineOffset), width = WholePixels(style.OutlineWidth);

        // An automatic one is only around what has an area. Any other is around lines and points as well, but if there is nothing
        // else, only as far as it reaches out of them.
        var boxes = around.Where(box => !isAutomatic || !box.IsEmpty).Select(CornersOn).ToList();
        if (color.A == 0 || boxes.Count == 0 || (offset + width <= 0f && boxes.TrueForAll(static box => box.Rect.IsEmpty)))
            return;

        if (!isAutomatic)
        {
            EmitLines(items, boxes, offset, [.. LinesOf(style.OutlineStyle, width, color)]);
            return;
        }

        // As the ring around what has the focus: on the edge of the box, always as wide and with round corners. The white line
        // around it shows on a dark page.
        EmitLines(
            items, boxes.ConvertAll(box => EdgeAt(box, offset).Rounder(3f)), offset: -1f,
            [new OutlineLine(0f, 1f, BColor.White, BColor.White), new OutlineLine(1f, 2f, color, color)], joinsAt: 0f);

        Fragment PartWith(Func<ComputedStyle, string> top, Func<ComputedStyle, string> bottom) =>
            parts.FirstOrDefault(part => top(part.Style) is not (null or "" or "0") || bottom(part.Style) is not (null or "" or "0")) ?? parts[0];

        RoundBox CornersOn(RectangleF box)
        {
            var part = new BoxPart(box, box);
            var shape = ShapeOf(left, part);
            return left == right ? shape : (shape with { TopRight = ShapeOf(right, part).TopRight, BottomRight = ShapeOf(right, part).BottomRight }).Fit();
        }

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

    /// <summary>Paints lines around some boxes. Where they would touch, they go around both.</summary>
    /// <param name="offset">How far outside the edge of a box the innermost line ends.</param>
    /// <param name="joinsAt">How far outside two boxes have to touch, if that is not the outer edge of the lines.</param>
    private static void EmitLines(List<DisplayItem> items, List<RoundBox> boxes, float offset, OutlineLine[] lines, float? joinsAt = null)
    {
        float width = lines[^1].From + lines[^1].Width, outside = offset + width, joined = joinsAt ?? outside;
        var contours = boxes.Count == 1
            ? []
            : Contour.Around(boxes.ConvertAll(box => LineAround(box, joined).Rect)).ConvertAll(contour => contour.Inset(joined - outside));

        foreach (var line in lines)
        {
            float edge = outside - line.From;
            if (boxes.Count == 1)
                Emit(boxes[0]);

            foreach (var contour in contours)
            {
                if (contour.Box is { } box)
                    Emit(boxes[0] with { Rect = RectangleF.Inflate(box, -outside, -outside) });
                else
                    EmitAlong(items, contour.Inset(line.From), line, LineAround(boxes[0], edge));
            }

            void Emit(RoundBox box) => EmitFrame(items, LineAround(box, edge), line.Width, line.Color, line.Style, line.BottomRight);
        }

        RoundBox LineAround(RoundBox box, float distance) => EdgeAt(box, offset).Grow(distance - offset, keepsSquare: true);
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

    /// <summary>
    /// Paints a line inside the edge of several boxes: a rectangle for each side, and a part of a round border for each round
    /// corner.
    /// </summary>
    /// <param name="round">
    /// Has the radii of the corners: at the outer edge of the line where they point away from the boxes, and at the inner edge where
    /// two of these meet.
    /// </param>
    private static void EmitAlong(List<DisplayItem> items, Contour contour, OutlineLine line, RoundBox round)
    {
        var corners = contour.Corners;
        bool isDashed = line.Style != "solid", hasOneColor = line.Color == line.BottomRight;
        var radii = isDashed || !hasOneColor ? new SizeF[corners.Length] : RadiiAlong(corners, line.Width, round);
        for (int index = 0; index < corners.Length; index++)
        {
            int next = (index + 1) % corners.Length;
            var (corner, way) = (corners[index], corners[index].Out);
            bool isHorizontal = way.Height == 0f;
            var start = corner.Point + (way * TakenBy(index, isHorizontal));
            var end = corners[next].Point - (way * TakenBy(next, isHorizontal)) + (Contour.ToTheRight(way) * line.Width);
            var side = Between(start, end);
            var color = way.Width > 0f || way.Height < 0f ? line.Color : line.BottomRight;
            if (side is { Width: > 0f, Height: > 0f } && (((end.X - start.X) * way.Width) + ((end.Y - start.Y) * way.Height)) > 0f)
                items.Add(isDashed ? DashedLine(side, isHorizontal, color) : new FillRectItem { Bounds = side, Color = color });

            if (!radii[index].IsEmpty)
                EmitCorner(corner, radii[index]);
        }

        // How much of a side is left to the corner at its end. A square one belongs to the horizontal side, so that a see-through
        // colour is not painted twice there, but both have a dash in it.
        float TakenBy(int index, bool isHorizontal)
        {
            bool isConvex = corners[index].IsConvex;
            if (!radii[index].IsEmpty)
                return Math.Max(line.Width, isHorizontal ? radii[index].Width : radii[index].Height) - (isConvex ? 0f : line.Width);
            if (isConvex)
                return isHorizontal || isDashed ? 0f : line.Width;
            return isHorizontal || isDashed ? -line.Width : 0f;
        }

        DrawBorderItem DashedLine(RectangleF side, bool isHorizontal, BColor color) => new()
        {
            Bounds = side,
            Widths = isHorizontal ? new BoxEdges(line.Width, 0, 0, 0) : new BoxEdges(0, 0, 0, line.Width),
            TopColor = color,
            LeftColor = color,
            Style = line.Style,
            TopStyle = line.Style,
            RightStyle = line.Style,
            BottomStyle = line.Style,
            LeftStyle = line.Style,
        };

        void EmitCorner(Contour.Corner corner, SizeF radius)
        {
            // From its outer corner on. At one where two boxes meet, that is the one inside.
            var diagonal = corner.Out - corner.In;
            var outer = corner.IsConvex ? corner.Point : corner.Point + ((Contour.ToTheRight(corner.In) + Contour.ToTheRight(corner.Out)) * line.Width);
            var size = new SizeF(Math.Max(line.Width, radius.Width), Math.Max(line.Width, radius.Height));
            var (part, whole) = (Between(outer, Along(1f)), Between(outer, Along(3f)));
            items.Add(new RoundBox(part).ToClip());
            EmitFrame(
                items, new RoundBox(
                    whole, diagonal is { Width: > 0f, Height: > 0f } ? radius : default, diagonal is { Width: < 0f, Height: > 0f } ? radius : default,
                    diagonal is { Width: < 0f, Height: < 0f } ? radius : default, diagonal is { Width: > 0f, Height: < 0f } ? radius : default),
                line.Width, line.Color);
            items.Add(new RestoreItem { Bounds = part });

            PointF Along(float times) => new(outer.X + (diagonal.Width * size.Width * times), outer.Y + (diagonal.Height * size.Height * times));
        }

        static RectangleF Between(PointF one, PointF other) => RectangleF.FromLTRB(
            Math.Min(one.X, other.X), Math.Min(one.Y, other.Y), Math.Max(one.X, other.X), Math.Max(one.Y, other.Y));
    }

    /// <summary>
    /// The radii of the corners along an edge, in whole pixels. Two that have not enough room on the side between them share it,
    /// and if there is no more than for a square one, they are.
    /// </summary>
    private static SizeF[] RadiiAlong(Contour.Corner[] corners, float width, RoundBox round)
    {
        SizeF[] radii = Array.ConvertAll(corners, corner => RadiusOf(corner.Out - corner.In));
        var share = new float[corners.Length];
        Array.Fill(share, 1f);
        ForEachSide((index, next, length, taken) => (share[index], share[next]) = (Math.Min(share[index], length / taken), Math.Min(share[next], length / taken)));
        for (int index = 0; index < radii.Length; index++)
            radii[index] = new SizeF(MathF.Floor(radii[index].Width * share[index]), MathF.Floor(radii[index].Height * share[index]));

        ForEachSide((index, next, _, _) => (radii[index], radii[next]) = (default, default));
        return Array.ConvertAll(radii, static radius => radius is { Width: >= 1f, Height: >= 1f } ? radius : default);

        // Those sides that are too short for their corners.
        void ForEachSide(Action<int, int, float, float> change)
        {
            for (int index = 0; index < corners.Length; index++)
            {
                int next = (index + 1) % corners.Length;
                var (from, to) = (corners[index].Point, corners[next].Point);
                bool isHorizontal = corners[index].Out.Height == 0f;
                float length = Math.Abs(isHorizontal ? to.X - from.X : to.Y - from.Y), taken = TakenBy(index, isHorizontal) + TakenBy(next, isHorizontal);
                if (taken > length)
                    change(index, next, length, taken);
            }
        }

        float TakenBy(int index, bool isHorizontal) => radii[index].IsEmpty
            ? 0f
            : Math.Max(width, isHorizontal ? radii[index].Width : radii[index].Height) - (corners[index].IsConvex ? 0f : width);

        SizeF RadiusOf(SizeF diagonal) => diagonal.Width > 0f
            ? diagonal.Height > 0f ? round.TopLeft : round.BottomLeft
            : diagonal.Height > 0f ? round.TopRight : round.BottomRight;
    }

    /// <summary>
    /// The boxes that the outline of a box goes around, in whole pixels, so that it is as wide on all sides. For an inline box these
    /// are its parts on the lines, and the pictures and other boxes that stand on them like letters, but not larger letters in it.
    /// An automatic one goes around all that is in the box, even if that hangs out.
    /// </summary>
    private static List<RectangleF> OutlinedBoxesOf(Fragment fragment, PaintPlan plan)
    {
        List<RectangleF> boxes = [];
        if (IsInlineBox(fragment))
        {
            AddUnits(fragment);
            boxes = [.. OwnLinesOf(fragment, boxes), .. boxes];
        }
        else if (!plan.IsStandIn(fragment))
        {
            boxes.Add(BoundsOf(fragment));
        }

        if (HasAutomaticOutline(fragment.Style))
            AddContent(fragment);
        return boxes.ConvertAll(ToPixels);

        void AddUnits(Fragment inline)
        {
            foreach (var child in ShownIn(inline))
            {
                if (IsInlineBox(child))
                    AddUnits(child);
                else
                    Add(PlaceOf(child));
            }
        }

        void AddContent(Fragment box)
        {
            if (plan.ClipOf(box) is not null)
                return;

            foreach (var child in ShownIn(box))
            {
                if (IsInlineBox(child))
                {
                    foreach (var part in child.InlineRects ?? [])
                        Add(part);
                }
                else if (child.Style.TagName is not null && !plan.IsStandIn(child))
                {
                    Add(PlaceOf(child));
                }

                if (TransformOf(child) is null)
                    AddContent(child);
            }
        }

        void Add(RectangleF box)
        {
            if (box is { Width: > 0f, Height: > 0f } && !boxes.Exists(other => other.Contains(box)))
                boxes.Add(box);
        }

        static IEnumerable<Fragment> ShownIn(Fragment box) =>
            box.Children.Where(static child => child.Style.Display != "none" && child.Style.Position is not ("absolute" or "fixed"));

        static RectangleF PlaceOf(Fragment box) =>
            TransformOf(box) is { } transform ? BoxTransform.PlaceOf(BoundsOf(box), BoxTransform.MatrixOf(transform)) : BoundsOf(box);

        static RectangleF ToPixels(RectangleF box) => RectangleF.FromLTRB(
            MathF.Floor(box.Left + 0.5f), MathF.Floor(box.Top + 0.5f), MathF.Floor(box.Right + 0.5f), MathF.Floor(box.Bottom + 0.5f));
    }

    /// <summary>
    /// The parts of an inline box on the lines. Layout has made them as high as all that is in them, but they are as high as the
    /// letters of the box, or else of those in it. Where there are none, they join what stands there.
    /// </summary>
    private static IEnumerable<RectangleF> OwnLinesOf(Fragment inline, List<RectangleF> units)
    {
        float above = (float)(inline.Border.Top + inline.Padding.Top), below = (float)(inline.Border.Bottom + inline.Padding.Bottom);
        foreach (var part in inline.InlineRects ?? [])
        {
            var (top, bottom) = HeightOf(OnLine(LettersIn(inline, nested: false))) ?? HeightOf(OnLine(LettersIn(inline, nested: true)))
                ?? CommonHeightOf(OnLine(units)) ?? (part.Top, part.Bottom);
            yield return RectangleF.FromLTRB(part.Left, Math.Max(part.Top, top), part.Right, Math.Min(part.Bottom, bottom));

            List<RectangleF> OnLine(IEnumerable<RectangleF> boxes) => [.. boxes.Where(box => box.Top + (box.Height / 2f) is var middle && middle >= part.Top && middle < part.Bottom)];
        }

        (float Top, float Bottom)? HeightOf(List<RectangleF> letters) =>
            letters.Count == 0 ? null : (letters.Min(static box => box.Top) - above, letters.Max(static box => box.Bottom) + below);

        static (float Top, float Bottom)? CommonHeightOf(List<RectangleF> units) => units.Count > 0
            && (units.Max(static box => box.Top), units.Min(static box => box.Bottom)) is var (top, bottom) && top < bottom ? (top, bottom) : null;

        static IEnumerable<RectangleF> LettersIn(Fragment box, bool nested) => box.Children.Where(IsInlineBox).SelectMany(child =>
            child.Style.TagName is null ? child.InlineRects ?? [] : nested ? LettersIn(child, nested) : []);
    }
}
