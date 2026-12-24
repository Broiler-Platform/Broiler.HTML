using System;
using System.Drawing;
using Broiler.CSS;
using Broiler.Layout;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Grids;

// How the items of a grid are laid out in their areas, and how they are aligned there. Split out of GridBox.cs for size.
internal sealed partial class GridBox
{
    /// <summary>Lays an item out in its area. That happens again if its height was not known before, and something goes by it.</summary>
    private void LayOut(GridItem item, Area area, ILayoutEnvironment g)
    {
        var (box, height) = (item.Box, area.Height);
        box.GridAreaWidth = area.Width;
        bool isKnown = item.LaidOut is { } last && last.Width == area.Width;
        if (height is null && isKnown)
            return;

        // To layout, a picture that is a part of nothing is as large as it is by itself.
        Location = new PointF((float)(_grid.ClientLeft + area.Left), (float)(_grid.ClientTop + area.Top));
        Size = new SizeF((float)(area.Width <= 0 && HoldsPartOfWidth(box) ? 0.001 : area.Width), (float)(height ?? 0));
        Height = height is { } known ? Pixels(known, this) : CssConstants.Auto;

        double? given = null;
        item.AreaHeight = height;
        if (height is { } rows)
        {
            given = item.HeightIn(rows);

            // In most items, everything is at the top, however tall they are.
            if (isKnown && !item.IsPartDown && (Math.Abs((given ?? item.OwnHeight) - item.OwnHeight) < 0.01 || !GoesByHeight(item)))
            {
                box.Size = new SizeF(box.Size.Width, (float)(given ?? item.OwnHeight));
                if (item.IsButton)
                    MoveContent(item, (box.Size.Height - item.OwnHeight) / 2);
                return;
            }

            if (isKnown && item.LaidOut!.Value.Height == height)
                return;
        }

        // Only this item is in here now, so that layout does not go through all that are before it each time.
        Boxes.Clear();
        Boxes.Add(box);
        LayOutAlone(item, area.Width, given, g);
        if (given is not null && !item.FillsDown)
            box.Size = new SizeF(box.Size.Width, (float)(item.Picture!.Words[0].Height + item.Picture.ActualMarginTop + item.Picture.ActualMarginBottom));

        item.LaidOut = (area.Width, height);
        item.Moved = 0;
        if (given is null)
            item.OwnHeight = float.IsFinite(box.Size.Height) ? box.Size.Height : 0;

        static bool HoldsPartOfWidth(CssBox box) => (box is CssBoxImage && GridItem.IsPart(box.Width, box.MaxWidth)) || box.Boxes.Exists(HoldsPartOfWidth);
    }

    /// <summary>Has layout lay out an item. Its style says for so long what is only known here.</summary>
    /// <param name="height">The height that the item gets, or null if it has its own.</param>
    private void LayOutAlone(GridItem item, double area, double? height, ILayoutEnvironment g)
    {
        var (box, picture) = (item.Box, item.Picture);
        var (width, tall, justify, overflow, page) = (box.SpecifiedWidth, box.SpecifiedHeight, box.JustifySelf, box.Overflow, g.ActualSize);
        var (above, aboveStyle, below, belowStyle) = (box.BorderTopWidth, box.BorderTopStyle, box.BorderBottomWidth, box.BorderBottomStyle);
        string? pictureWidth = picture?.SpecifiedWidth;
        try
        {
            if (picture is not null && GridItem.IsPart(pictureWidth) && !item.FillsAcross)
            {
                // It is a part of the area, and not of the block around it, which is as wide as the picture.
                double part = LengthOf(pictureWidth!, area);
                picture.Width = Pixels(part, picture);
                box.Width = Pixels(part + OwnWidth.Around(picture), box);
            }
            else if (WidthOf(item, area, g) is { } own)
            {
                box.Width = Pixels(item.InStyle(own, item.Frame.Across), box);
            }

            if (height is { } given)
                box.Height = Pixels(item.InStyle(given, item.Frame.Down), box);
            box.JustifySelf = CssConstants.Normal;

            // What is only cut off, and cannot be scrolled, is as tall as its content at least. Layout knows that of what is not cut off.
            if (overflow == "clip")
                box.Overflow = CssConstants.Visible;

            g.ActualSize = SizeF.Empty;
            box.PerformLayout(g);
            item.Extent = new SizeF(g.ActualSize.Width + g.RootLocation.X - box.Location.X, g.ActualSize.Height + g.RootLocation.Y - box.Location.Y);
        }
        finally
        {
            (box.Width, box.Height, box.JustifySelf, box.Overflow, g.ActualSize) = (width, tall, justify, overflow, page);
            if (picture is not null)
                picture.Width = pictureWidth!;

            // Layout gives a thin rule a border, which would hide it, and leaves room beside one that has some.
            if (box is CssBoxHr)
            {
                (box.BorderTopWidth, box.BorderTopStyle, box.BorderBottomWidth, box.BorderBottomStyle) = (above, aboveStyle, below, belowStyle);
                if (item.FillsAcross)
                    box.Size = new SizeF((float)(area - item.Margins.Across), box.Size.Height);
            }
        }
    }

    /// <summary>The width of an item if neither its style says it, nor layout finds it: that knows what fills an area, but not much of what is as wide as its content.</summary>
    private static double? WidthOf(GridItem item, double area, ILayoutEnvironment g)
    {
        var box = item.Box;
        if (!GridItem.IsAuto(item.Width) && !GridItem.IsOfContent(item.Width))
            return null;

        double room = area - item.Margins.Across, frame = item.Frame.Across;
        bool hasLimits = GridItem.IsOfContent(box.MinWidth) || GridItem.IsOfContent(box.MaxWidth);
        if (item.FillsAcross && !hasLimits && !item.IsField && !item.HasShape && box.Display != CssConstants.Table && room >= frame)
            return null;

        if (!item.FillsAcross || hasLimits)
            item.Measure(g);
        double width = item.FillsAcross ? room : item.WidthByShape ?? item.SizeByContent(GridItem.IsAuto(item.Width) ? "fit-content" : item.Width, room) ?? room;
        double least = item.SizeByContent(box.MinWidth, room) ?? 0, most = item.SizeByContent(box.MaxWidth, room) ?? double.PositiveInfinity;
        return Math.Max(Math.Max(least, frame), Math.Min(width, most));
    }

    /// <summary>Whether something in an item has another place or another height if the item gets taller.</summary>
    private static bool GoesByHeight(GridItem item)
    {
        var box = item.Box;
        return box.Display is "flex" or CssConstants.Table || (item.IsField && !item.IsButton) || box.Boxes.Exists(static child => child is GridBox)
            || box.AlignContent is not (null or "" or CssConstants.Normal) || (box.Position != "static" && HoldsPlaced(box));

        static bool HoldsPlaced(CssBox box) => box.Boxes.Exists(static child => child.Position == CssConstants.Absolute || HoldsPlaced(child));
    }

    /// <summary>Has the content of a button be so much lower than it is by itself.</summary>
    private static void MoveContent(GridItem item, double down)
    {
        var place = item.Box.Location;
        item.Box.OffsetTop(down - item.Moved);
        item.Box.Location = place;
        item.Moved = down;
    }

    /// <summary>Moves an item to its place in its area.</summary>
    private void Put(GridItem item, Area area, ILayoutEnvironment g)
    {
        var box = item.Box;
        var margins = item.Margins;
        double beside = area.Width - margins.Across - box.Size.Width, below = (area.Height ?? 0) - margins.Down - box.Size.Height;
        double fromStart = item.Justify.OffsetIn(beside, IsReversed, box.Direction == "rtl");
        double left = item.IsAlignedByMargins.Across
            ? ByMargins(box.IsSpecifiedMarginLeftAuto, box.IsSpecifiedMarginRightAuto, beside, IsReversed)
            : IsReversed ? beside - fromStart : fromStart;
        double down = item.IsAlignedByMargins.Down
            ? ByMargins(box.IsSpecifiedMarginTopAuto, box.IsSpecifiedMarginBottomAuto, below, isReversed: false)
            : item.Lowered + item.Align.OffsetIn(below);

        var (byLeft, byTop) = box.RelativePositionOffset();
        double x = _grid.ClientLeft + area.Left + margins.Left + left + byLeft - box.Location.X;
        double y = _grid.ClientTop + area.Top + margins.Top + down + byTop - box.Location.Y;
        if (Math.Abs(x) > 0.001)
            box.OffsetLeftInFlow(x);
        if (Math.Abs(y) > 0.001)
            box.OffsetTopInFlow(y);

        // The page is as large as what is on it.
        g.ActualSize = new SizeF(
            Math.Max(g.ActualSize.Width, box.Location.X - g.RootLocation.X + item.Extent.Width),
            Math.Max(g.ActualSize.Height, box.Location.Y - g.RootLocation.Y + Math.Max(item.Extent.Height, box.Size.Height)));

        // Margins that are auto take what is left. An item that is too large stays at the start.
        static double ByMargins(bool isBefore, bool isAfter, double free, bool isReversed) =>
            free <= 0 ? (isReversed ? free : 0) : !isBefore ? 0 : isAfter ? free / 2 : free;
    }
}
