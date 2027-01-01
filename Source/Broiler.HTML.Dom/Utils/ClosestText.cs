using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Dom.Utils;

/// <summary>Finds the text that a point of the page stands for where there is none, as a selection goes on there with the mouse.</summary>
/// <remarks>
/// It goes from the outside in: to the closest box, in that to the closest line, and on that to the closest word. So beside a
/// column, between its lines and below them, the text of that column counts, as in browsers. Vertical text is looked at as if it
/// were horizontal (<see cref="Turn"/>).
/// </remarks>
internal static class ClosestText
{
    /// <summary>
    /// The word, and whether the point stands for its start or its end. Null for that where it depends on the side of the word
    /// that the point is on.
    /// </summary>
    public static (CssRect Word, bool? IsAtEnd)? Find(CssBox root, PointF location)
    {
        // What floats or is positioned is on top of other boxes, wherever it is in the tree. It counts only where it is, and not if
        // the mouse goes through it. Where a transform has moved it to, layout does not know.
        var onTop = new List<CssBox>();
        AddBoxesOnTop(root);
        for (int i = onTop.Count - 1; i >= 0; i--)
        {
            if (FindIn(onTop[i], location, default) is { } found)
                return found;
        }

        return FindIn(root, location, default);

        void AddBoxesOnTop(CssBox box)
        {
            foreach (CssBox child in box.Boxes)
            {
                if (child.Display == CssConstants.None || child.Transform != CssConstants.None)
                    continue;
                if (!IsInFlow(child) && child.PointerEvents != CssConstants.None && child.Bounds.Contains(location))
                    onTop.Add(child);

                AddBoxesOnTop(child);
            }
        }
    }

    /// <param name="beyond">Whether there is more text above the box and below it. Then a point there is between two lines.</param>
    private static (CssRect Word, bool? IsAtEnd)? FindIn(CssBox box, PointF location, (bool Above, bool Below) beyond)
    {
        if (box is PlaceholderBox || box.Display == CssConstants.None)
            return null;

        List<Line> lines = [.. box.LineBoxes.Select(line => new Line(line, box)).Where(static line => line.Items.Count > 0)];
        if (lines.Count > 0)
            return FindOn(lines, box, location, beyond);

        PointF point = Turn(location, box);
        var children = box.Boxes.Select(child => (Box: child, Place: Turn(PlaceOf(child), box))).Where(static child => child.Place.Height > 0).ToList();

        // If nothing in the flow has a text, it can still be in columns that float, for example.
        return FindAmong(children.FindAll(static child => IsInFlow(child.Box)), AreSideBySide(box))
            ?? FindAmong(children.FindAll(static child => !IsInFlow(child.Box)), areSideBySide: true);

        (CssRect Word, bool? IsAtEnd)? FindAmong(List<(CssBox Box, RectangleF Place)> boxes, bool areSideBySide)
        {
            // A line that is empty after a <br> is one, too. There, the text before it has ended.
            int emptyLine = boxes.FindIndex(child => child.Box.IsBrElement && point.Y >= child.Place.Top && point.Y < child.Place.Bottom);
            for (int i = emptyLine - 1; i >= 0; i--)
            {
                if (EndOf(boxes[i].Box, isEnd: true) is { } end)
                    return end;
            }

            var closestFirst = areSideBySide
                ? boxes.OrderBy(child => DistanceTo(child.Place, point))
                : boxes.OrderBy(child => Beyond(child.Place.Top, child.Place.Bottom, point.Y)).ThenBy(child => point.Y >= child.Place.Bottom);
            foreach (var (child, place) in closestFirst)
            {
                // Above and below a column, only what is in the same one counts.
                bool IsBeyond(Func<RectangleF, bool> isThere) => boxes.Exists(other => isThere(other.Place)
                    && (!areSideBySide || (other.Place.Left < place.Right && other.Place.Right > place.Left)) && EndOf(other.Box, isEnd: false) is not null);

                bool above = (!areSideBySide && beyond.Above) || IsBeyond(other => other.Top < place.Top);
                bool below = (!areSideBySide && beyond.Below) || IsBeyond(other => other.Top > place.Top);
                if (FindIn(child, location, (above, below)) is { } found)
                    return found;
            }

            return null;
        }
    }

    private static (CssRect Word, bool? IsAtEnd)? FindOn(List<Line> lines, CssBox box, PointF location, (bool Above, bool Below) beyond)
    {
        // Above and below all text, it is the start or the end of that, whatever is seen there.
        PointF point = Turn(location, box);
        if (point.Y < lines[0].Top && !beyond.Above)
            return EndOf(box, isEnd: false);
        if (point.Y >= lines[^1].Bottom && !beyond.Below)
            return EndOf(box, isEnd: true);

        // Of two words at the same place, the one that takes room counts. The other one is a line break that is kept.
        Line line = lines[Math.Min(lines.Count - 1, lines.Count(line => point.Y >= line.Bottom))];
        foreach (Item item in line.Items.OrderBy(item => Beyond(item.Place.Left, item.Place.Right, point.X)).ThenBy(static item => item.Place.Width == 0))
        {
            if (item.Word is { } word)
                return (word, null);
            if (FindIn(item.Box!, location, default) is not { } found)
                continue;

            // Beside a box that is not as high as its line, it is before or behind all of that box.
            bool isRight = point.X > item.Place.Right;
            return found.IsAtEnd is null || (!isRight && point.X >= item.Place.Left) ? found : EndOf(item.Box!, isEnd: isRight != line.IsRightToLeft);
        }

        return null;
    }

    /// <summary>The start or the end of the text in a box.</summary>
    private static (CssRect Word, bool? IsAtEnd)? EndOf(CssBox box, bool isEnd)
    {
        if (box is PlaceholderBox || box.Display == CssConstants.None)
            return null;

        if (box.Words.Count > 0)
            return box.Visibility == CssConstants.Visible ? (isEnd ? box.Words[^1] : box.Words[0], isEnd) : null;

        for (int i = 0; i < box.Boxes.Count; i++)
        {
            CssBox child = box.Boxes[isEnd ? box.Boxes.Count - 1 - i : i];
            if (IsInFlow(child) && EndOf(child, isEnd) is { } end)
                return end;
        }

        return null;
    }

    /// <summary>Whether the boxes in a box can be beside each other, and not only on top of each other.</summary>
    private static bool AreSideBySide(CssBox box) => box.Display switch
    {
        "flex" or "inline-flex" => !box.FlexDirection.StartsWith("column", StringComparison.OrdinalIgnoreCase),
        "grid" or "inline-grid" or "table-row" => true,
        _ => box.ColumnCount != CssConstants.Auto || box.ColumnWidth != CssConstants.Auto,
    };

    private static bool IsInFlow(CssBox box) => box.Float == CssConstants.None && !CssBoxHelper.IsOutOfFlowPositioned(box);

    /// <summary>The place of a box. Layout gives the rows of a table none, and a box is not higher by what floats in it: that is where their content is.</summary>
    private static RectangleF PlaceOf(CssBox box)
    {
        RectangleF place = box.Bounds;
        if (place.Height > 0 || box.Display == CssConstants.None)
            return place;

        foreach (CssBox child in box.Boxes)
        {
            if (PlaceOf(child) is { Height: > 0 } inner)
                place = place.Height > 0 ? RectangleF.Union(place, inner) : inner;
        }

        return place;
    }

    /// <summary>
    /// The place of something in a box as if its text were horizontal. Then its lines go from left to right, and the next one is
    /// below.
    /// </summary>
    private static RectangleF Turn(RectangleF place, CssBox box) => !CssBoxProperties.IsVerticalWritingMode(box.WritingMode) ? place
        : new RectangleF(place.Top, box.WritingMode.EndsWith("-rl", StringComparison.OrdinalIgnoreCase) ? -place.Right : place.Left, place.Height, place.Width);

    private static PointF Turn(PointF point, CssBox box) => Turn(new RectangleF(point, SizeF.Empty), box).Location;

    private static double DistanceTo(RectangleF place, PointF point) =>
        Math.Pow(Beyond(place.Left, place.Right, point.X), 2) + Math.Pow(Beyond(place.Top, place.Bottom, point.Y), 2);

    private static double Beyond(double start, double end, double place) => Math.Max(0, Math.Max(start - place, place - end));

    /// <summary>A word on a line, or a box with a text of its own, and its place.</summary>
    private readonly record struct Item(CssRect? Word, CssBox? Box, RectangleF Place);

    /// <summary>A line with the text on it that can be selected.</summary>
    private readonly struct Line
    {
        public Line(CssLineBox line, CssBox box)
        {
            IsRightToLeft = line.IsRightToLeft;
            Items =
            [
                .. line.Words.Where(static word => word.OwnerBox.Visibility == CssConstants.Visible).Select(word => new Item(word, null, Turn(word.Rectangle, box))),
                .. line.Rectangles.Keys.Where(static inner => CssBoxHelper.IsAtomicInlineLevel(inner.Display)).Select(inner => new Item(null, inner, Turn(inner.Bounds, box))),
            ];
            if (Items.Count == 0)
                return;

            // A line can be higher than what is on it, by as much above that as below. Only its height is taken from where layout has
            // put it: a line can have been moved since with the box that it is in, and then its own places stay behind.
            float top = Items.Min(static item => item.Place.Top), bottom = Items.Max(static item => item.Place.Bottom);
            double leading = Math.Max(0, (line.FlowBottom - line.FlowTop ?? 0) - (bottom - top)) / 2;
            (Top, Bottom) = (top - leading, bottom + leading);
        }

        public bool IsRightToLeft { get; }

        public List<Item> Items { get; }

        public double Top { get; }

        public double Bottom { get; }
    }
}
