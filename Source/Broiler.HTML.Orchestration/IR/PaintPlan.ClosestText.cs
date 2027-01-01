using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Broiler.CSS;
using Broiler.HTML.Core;
using Broiler.HTML.Dom.Utils;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.IR;

// The closest text to a point where there is none. Split out of PaintPlan.cs for size.
//
// It goes from the outside in: to the closest box, in that to the closest line, and on that to the closest word. So beside a
// column, between its lines and below them, the text of that column counts, as in browsers. Vertical text is looked at as if it
// were horizontal (Turn). What cannot be seen is not there: a box that is cut off ends where it is, and so does its text.
internal sealed partial class PaintPlan
{
    /// <summary>The closest text in a box to a point.</summary>
    /// <param name="at">The point as seen from in the box.</param>
    /// <param name="clip">What clips the box.</param>
    /// <param name="beyond">Whether there is more text above the box and below it. Then a point there is between two lines.</param>
    private TextPoint? FindIn(CssBox box, Place at, Clip? clip, (bool Above, bool Below) beyond)
    {
        if (!CanHoldText(box))
            return null;

        clip = _clips.GetValueOrDefault(box) ?? clip;
        RectangleF shown = at.ShownIn(clip);
        List<Line> lines = [.. box.LineBoxes.Select(line => new Line(line, ItemsOn(line))).Where(static line => line.Items.Count > 0)];
        if (lines.Count > 0)
            return FindOn(lines, box, at, clip, beyond);

        PointF point = Turn(at.Point, box);
        var children = box.Boxes.Select(child => (Box: child, Place: Turn(PlaceOf(child, at, clip), box))).Where(static child => child.Place.Height > 0).ToList();

        // If nothing in the flow has a text, it can still be in columns that float, for example. And what does not go with the scrolled
        // page is on top of it: it counts where it is, and not beside that.
        return FindAmong(children.FindAll(child => IsInFlow(child.Box) && !IsMoved(child.Box)), AreSideBySide(box))
            ?? FindAmong(children.FindAll(child => !IsInFlow(child.Box) || IsMoved(child.Box)), areSideBySide: true);

        bool IsMoved(CssBox child) => _layers.TryGetValue(child, out var layer) && at.Scrolled.ShiftOf(layer.Mover) != at.Shift;

        List<Item> ItemsOn(CssLineBox line) =>
        [
            .. line.Words.Where(word => word.OwnerBox.Visibility == CssConstants.Visible && IsSeen(word.Rectangle, shown))
                .Select(word => new Item(word, null, Turn(word.Rectangle, box))),
            .. line.Rectangles.Keys.Where(static inner => CssBoxHelper.IsAtomicInlineLevel(inner.Display)).Select(inner => new Item(null, inner, Turn(PlaceOf(inner, at, clip), box)))
                .Where(static item => item.Place.Height > 0),
        ];

        TextPoint? FindAmong(List<(CssBox Box, RectangleF Place)> boxes, bool areSideBySide)
        {
            // A line that is empty after a <br> is one, too. There, the text before it has ended.
            int emptyLine = boxes.FindIndex(child => child.Box.IsBrElement && point.Y >= child.Place.Top && point.Y < child.Place.Bottom);
            for (int i = emptyLine - 1; i >= 0; i--)
            {
                if (EndOfChild(boxes[i].Box, at, clip, isEnd: true) is { } end)
                    return end;
            }

            var closestFirst = areSideBySide
                ? boxes.OrderBy(child => DistanceTo(child.Place, point))
                : boxes.OrderBy(child => Beyond(child.Place.Top, child.Place.Bottom, point.Y)).ThenBy(child => point.Y >= child.Place.Bottom);
            foreach (var (child, place) in closestFirst)
            {
                // Above and below a column, only what is in the same one counts.
                bool IsBeyond(Func<RectangleF, bool> isThere) => boxes.Exists(other => isThere(other.Place)
                    && (!areSideBySide || (other.Place.Left < place.Right && other.Place.Right > place.Left)) && EndOfChild(other.Box, at, clip, isEnd: false) is not null);

                bool above = (!areSideBySide && beyond.Above) || IsBeyond(other => other.Top < place.Top);
                bool below = (!areSideBySide && beyond.Below) || IsBeyond(other => other.Top > place.Top);
                if (Into(child, at) is { } inside && FindIn(child, inside, clip, (above, below)) is { } found)
                    return found;
            }

            return null;
        }
    }

    private TextPoint? FindOn(List<Line> lines, CssBox box, Place at, Clip? clip, (bool Above, bool Below) beyond)
    {
        // Above and below all text, it is the start or the end of that, whatever is seen there.
        PointF point = Turn(at.Point, box);
        if (point.Y < lines[0].Top && !beyond.Above)
            return EndOf(box, at, clip, isEnd: false);
        if (point.Y >= lines[^1].Bottom && !beyond.Below)
            return EndOf(box, at, clip, isEnd: true);

        // Of two words at the same place, the one that takes room counts. The other one is a line break that is kept.
        Line line = lines[Math.Min(lines.Count - 1, lines.Count(line => point.Y >= line.Bottom))];
        foreach (Item item in line.Items.OrderBy(item => Beyond(item.Place.Left, item.Place.Right, point.X)).ThenBy(static item => item.Place.Width == 0))
        {
            if (item.Word is { } word)
            {
                RectangleF shown = at.ShownIn(clip);
                return new TextPoint(word, new PointF(Math.Clamp(at.Point.X, shown.Left, shown.Right), Math.Clamp(at.Point.Y, shown.Top, shown.Bottom)));
            }

            if (Into(item.Box!, at) is not { } inside || FindIn(item.Box!, inside, clip, beyond: default) is not { } found)
                continue;

            // Beside a box that is not as high as its line, it is before or behind all of that box.
            bool isRight = point.X > item.Place.Right;
            return found.IsAtEnd is null || (!isRight && point.X >= item.Place.Left) ? found : EndOf(item.Box!, inside, clip, isEnd: isRight != line.IsRightToLeft);
        }

        return null;
    }

    /// <summary>The start or the end of the text in a box, as far as that shows.</summary>
    private TextPoint? EndOf(CssBox box, Place at, Clip? clip, bool isEnd)
    {
        if (!CanHoldText(box))
            return null;

        clip = _clips.GetValueOrDefault(box) ?? clip;
        if (box.Words.Count > 0)
        {
            RectangleF shown = at.ShownIn(clip);
            bool IsShown(CssRect word) => box.Visibility == CssConstants.Visible && IsSeen(word.Rectangle, shown) && (word.Line is not { } line || box.Rectangles.ContainsKey(line));
            return (isEnd ? box.Words.FindLast(IsShown) : box.Words.Find(IsShown)) is { } word ? EdgeOf(word, isEnd, shown) : null;
        }

        for (int i = 0; i < box.Boxes.Count; i++)
        {
            CssBox child = box.Boxes[isEnd ? box.Boxes.Count - 1 - i : i];
            if (IsInFlow(child) && EndOfChild(child, at, clip, isEnd) is { } end)
                return end;
        }

        return null;
    }

    private TextPoint? EndOfChild(CssBox child, Place at, Clip? clip, bool isEnd) => Into(child, at) is { } inside ? EndOf(child, inside, clip, isEnd) : null;

    /// <summary>The start or the end of a word. If that is cut off, it is the place where the rest of the word starts or ends.</summary>
    private static TextPoint EdgeOf(CssRect word, bool isEnd, RectangleF shown)
    {
        var (left, top, right, bottom) = (Math.Max(shown.Left, word.Rectangle.Left), Math.Max(shown.Top, word.Rectangle.Top), Math.Min(shown.Right, word.Rectangle.Right), Math.Min(shown.Bottom, word.Rectangle.Bottom));
        bool isAlong = isEnd != TextRun.StartsAtRight(word);
        PointF edge = word.Vertical switch
        {
            null => new PointF(isAlong ? right : left, top),
            { RotationDeg: < 0 } => new PointF(left, isAlong ? top : bottom),
            _ => new PointF(left, isAlong ? bottom : top),
        };

        return new TextPoint(word, edge, Math.Abs(word.OffsetOf(edge) - (isAlong ? word.Extent : 0)) < 0.5 ? isEnd : null);
    }

    /// <summary>Whether more than a hair of something can be seen. What takes no room, as a line break that is kept, can be seen if its place can.</summary>
    private static bool IsSeen(RectangleF place, RectangleF shown) =>
        Math.Min(place.Right, shown.Right) - Math.Max(place.Left, shown.Left) >= Math.Min(1f, place.Width)
        && Math.Min(place.Bottom, shown.Bottom) - Math.Max(place.Top, shown.Top) >= Math.Min(1f, place.Height);

    private static bool CanHoldText(CssBox box) =>
        box is not PlaceholderBox && box.Display != CssConstants.None && HasFragment(box) && !IsFadedAway(box);

    /// <summary>Whether the boxes in a box can be beside each other, and not only on top of each other.</summary>
    private static bool AreSideBySide(CssBox box) => box.Display switch
    {
        "flex" or "inline-flex" => !box.FlexDirection.StartsWith("column", StringComparison.OrdinalIgnoreCase),
        "grid" or "inline-grid" or "table-row" => true,
        _ => box.ColumnCount != CssConstants.Auto || box.ColumnWidth != CssConstants.Auto,
    };

    private static bool IsInFlow(CssBox box) => box.Float == CssConstants.None && !CssBoxHelper.IsOutOfFlowPositioned(box);

    /// <summary>A point as seen from in a box of the one that it has been looked at from, or null if there is nothing to see.</summary>
    private Place? Into(CssBox box, Place at) => _layers.TryGetValue(box, out var layer) ? at.In(layer) : at;

    /// <summary>
    /// Where a box shows, as seen from in the one around it. Layout gives the rows of a table no place, and a box is not higher by what
    /// floats in it: that is where their content is. So is a box that a transform has moved out of sight, if not all that is in it is.
    /// </summary>
    /// <param name="clip">What clips the box.</param>
    private RectangleF PlaceOf(CssBox box, Place at, Clip? clip)
    {
        if (box.Display == CssConstants.None || Into(box, at) is not { } inside)
            return RectangleF.Empty;

        var place = RectangleF.Intersect(box.Bounds, inside.ShownIn(clip));
        if (place.Height <= 0 && !_clips.ContainsKey(box))
        {
            foreach (CssBox child in box.Boxes)
            {
                if (PlaceOf(child, inside, clip) is { Height: > 0 } inner)
                    place = place.Height > 0 ? RectangleF.Union(place, inner) : inner;
            }
        }

        if (_layers.TryGetValue(box, out var layer))
        {
            place = BoxTransform.PlaceOf(place, layer.Transform);
            place.Offset((at.Scrolled.ShiftOf(layer.Mover) - at.Shift).ToPointF());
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
        public Line(CssLineBox line, List<Item> items)
        {
            IsRightToLeft = line.IsRightToLeft;
            Items = items;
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
