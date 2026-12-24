using System;
using System.Drawing;
using System.Runtime.CompilerServices;
using Broiler.CSS;
using Broiler.Layout.Engine;
using Broiler.Layout.IR;

namespace Broiler.HTML.Orchestration.IR;

/// <summary>
/// The captions of a table are above and below its border (CSS 2.1 §17.4). Layout has them in the box of the table, and so
/// its shadow, background and border went around them, too.
/// </summary>
internal static class TableCaptions
{
    /// <remarks><see cref="Fragment"/> has no place for this. One there would be cleaner.</remarks>
    private static readonly ConditionalWeakTable<Fragment, StrongBox<RectangleF>> Frames = [];

    /// <summary>
    /// What the shadow, background and border of a table are painted on: all of it but its captions. A table without any has
    /// none, and neither has any other box.
    /// </summary>
    public static RectangleF? FrameOf(Fragment table) => Frames.TryGetValue(table, out var frame) ? frame.Value : null;

    /// <summary>Finds out where the frame of <paramref name="table"/> is, once it has been laid out.</summary>
    public static void FindFrame(CssBox table, Fragment tableFragment)
    {
        var bounds = tableFragment.Bounds;
        double? top = null, bottom = null;
        foreach (var box in table.Boxes)
        {
            if (!IsCaption(box))
                continue;

            if (IsBelow(box))
                bottom ??= box.Location.Y - box.ActualMarginTop;
            else
                top = box.ActualBottom + box.ActualMarginBottom;
        }

        if (top is null && bottom is null)
            return;

        // By where they are, and not by how tall: a table with a height ends before the captions below it, and others after.
        double start = top ?? bounds.Top, end = bottom ?? bounds.Bottom;
        Frames.AddOrUpdate(tableFragment, new(bounds with { Y = (float)start, Height = (float)Math.Max(0, end - start) }));
    }

    /// <summary>
    /// Moves the captions above the tables in <paramref name="box"/> up to the edges of these. Layout begins with them inside
    /// of the upper border, as if that were around them. What is below them is in its place.
    /// </summary>
    public static void RaiseIn(CssBox box)
    {
        if (box.Display is CssConstants.Table or CssConstants.InlineTable)
            Raise(box, box.ActualBorderTopWidth);

        foreach (var child in box.Boxes)
            RaiseIn(child);
    }

    private static void Raise(CssBox table, double border)
    {
        bool isFirst = true;
        foreach (var box in table.Boxes)
        {
            if (!IsCaption(box) || IsBelow(box))
                continue;

            // They are at the edge already if the page has been looked at before.
            if (isFirst && box.Location.Y - box.ActualMarginTop - table.Location.Y <= border / 2)
                return;

            isFirst = false;
            box.OffsetTop(-border);
        }
    }

    /// <summary>Whether this is a caption. One that floats or is positioned by itself is not, as for screen readers alone.</summary>
    private static bool IsCaption(CssBox box) => box.Display == CssConstants.TableCaption
        && box.Float == CssConstants.None && box.Position is not (CssConstants.Absolute or CssConstants.Fixed);

    private static bool IsBelow(CssBox caption) => caption.CaptionSide.Equals(CssConstants.Bottom, StringComparison.OrdinalIgnoreCase);
}
