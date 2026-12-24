using System;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>
/// The anonymous block around a block-level image, by which layout places the image. It gets what the image says of
/// itself as a block or, in a grid or a column flex container, as an item: the item there is the block.
/// </summary>
/// <remarks>
/// <para>
/// An image's <c>align-self</c>, <c>justify-self</c>, <c>order</c>, <c>z-index</c> and most auto margins had no effect
/// there. With <c>justify-self: end</c> it stood at the start of its column, and with <c>order: 1</c> before what it
/// comes after.
/// </para>
/// <para>
/// A block that is aligned is as large as what is in it, but the percentages of an image refer to its grid area, or to
/// its column. In a grid with <c>justify-items: center</c>, an image with <c>width: 100%</c> was gone, and one with
/// <c>max-width: 100%</c> as wide as without. So the block takes over the percentages that layout can size an item by.
/// For others it is as wide as the area, and the image is aligned in it.
/// </para>
/// <para>
/// Two things that an image says as an item are not for the block. Its grid lines (<c>grid-area</c>) are layout's to
/// read from the image, and <c>flex</c> changes the height of the image itself.
/// </para>
/// </remarks>
internal static class ImageBlock
{
    private const string Ltr = "ltr", Stretch = "stretch";

    private enum Side { Left, Center, Right }

    /// <summary>Hands over what is the block's, while the image is a child of <paramref name="container"/> still.</summary>
    public static void HandOver(CssBox container, CssBox block, CssBox image)
    {
        bool isInGrid = container.Display is "grid" or "inline-grid";

        // The lengths that the block takes over can be in `em`. A font size that both inherit is left alone: it can
        // depend on the viewport, which is not known yet.
        if (image.FontSize != container.FontSize)
            block.FontSize = image.FontSize;

        if (!isInGrid && !container.IsColumnFlexContainer())
        {
            if (HasAutoSideMargin(image) && !HasNaturalWidth(image))
                HandOverWidth(block, image);

            return;
        }

        block.Order = image.Order;
        block.ZIndex = image.ZIndex;

        if (isInGrid)
        {
            AlignDownArea(container, block, image);
            AlignAcrossArea(container, block, image);
        }
        else
        {
            if (image.MarginTop == CssConstants.Auto)
                block.MarginTop = CssConstants.Auto;
            if (image.MarginBottom == CssConstants.Auto)
                block.MarginBottom = CssConstants.Auto;

            AlignAcrossColumn(container, block, image);
        }

        // Layout shifts an item by its offset, but not always what is in it. In a grid it does if the item is as wide as its
        // area. There the image is shifted in the item, which would reach further down, as it is as tall as the area, too.
        if (image.Position == CssConstants.Relative
            && !(isInGrid && FillsArea(AlignmentOf(block.JustifySelf, container.JustifyItems))))
        {
            (block.Position, image.Position) = (CssConstants.Relative, "static");
            (block.Left, block.Top, block.Right, block.Bottom) = (image.Left, image.Top, image.Right, image.Bottom);
        }
    }

    /// <summary>
    /// CSS2.1 §10.3.4: a block-level replaced element has its side margins by the rules for blocks, so an auto one centres
    /// it or pushes it to one side (WPT <c>c43-rpl-bbx-001</c>). The block has those margins and the width they are
    /// solved with, and the image fills it.
    /// </summary>
    private static void HandOverWidth(CssBox block, CssBox image)
    {
        (block.Width, block.MinWidth, block.MaxWidth) = (image.Width, image.MinWidth, image.MaxWidth);
        (block.MarginLeft, block.MarginRight) = (image.MarginLeft, image.MarginRight);
        image.Width = "100%";
        image.MarginLeft = image.MarginRight = "0";
    }

    /// <summary>
    /// Aligns an image down its grid area, by its auto margins before its <c>align-self</c> (CSS Grid §10.2). They take up
    /// the room there is, and none that there is not, which is a safe alignment.
    /// </summary>
    /// <remarks>
    /// By a baseline it is aligned as if it was the only one (CSS Align §4.2): layout does not know that of an image, and
    /// lays a whole grid out in one column for it.
    /// </remarks>
    private static void AlignDownArea(CssBox grid, CssBox block, CssBox image)
    {
        bool isAutoAbove = image.MarginTop == CssConstants.Auto, isAutoBelow = image.MarginBottom == CssConstants.Auto;

        block.AlignSelf = isAutoAbove ? (isAutoBelow ? "safe center" : "safe end")
            : isAutoBelow ? Stretch
            : Keyword(image.AlignSelf) switch
            {
                CssConstants.Normal or "start" or "flex-start" or "self-start" or "baseline" or "first baseline" => Stretch,
                "last baseline" => "end",
                _ => image.AlignSelf,
            };

        // In a block that is as tall as the area, the percentages of its height refer to that already.
        if (!FillsArea(AlignmentOf(block.AlignSelf, grid.AlignItems)))
            HandOverHeight(grid, block, image);
    }

    /// <summary>
    /// Makes a block that is not as tall as its area as tall as the image in it, if the height of that is a part of the area's.
    /// </summary>
    /// <remarks>
    /// Layout does not align an item whose height is a percentage, but it does if that is both its least and its greatest height.
    /// It takes the limits of an image for parts of the height of the grid, if the grid has one. In a single row, that is right.
    /// </remarks>
    private static void HandOverHeight(CssBox grid, CssBox block, CssBox image)
    {
        bool hasGridHeight = grid.Height is not (null or "" or CssConstants.Auto);

        if (IsPercentage(image.Height))
        {
            string height = image.MaxHeight is null or "" or CssConstants.None ? image.Height : $"min({image.Height}, {image.MaxHeight})";
            block.MinHeight = block.MaxHeight = IsNone(image.MinHeight) || image.MinHeight == CssConstants.Auto
                ? height : $"max({height}, {image.MinHeight})";
            image.Height = "100%";
        }
        else if (!hasGridHeight && (IsPercentage(image.MinHeight) || IsPercentage(image.MaxHeight)))
        {
            (block.MinHeight, block.MaxHeight) = (image.MinHeight, image.MaxHeight);

            if (IsPercentage(image.MinHeight))
                image.MinHeight = "100%";
        }
        else
        {
            return;
        }

        if (!hasGridHeight && IsPercentage(image.MaxHeight))
            image.MaxHeight = "100%";

        // Its margins are around the block then. A percentage is one of the width of the area, and stays.
        if (!IsNone(image.MarginTop) && !IsPercentage(image.MarginTop) && image.MarginTop != CssConstants.Auto)
            (block.MarginTop, image.MarginTop) = (image.MarginTop, "0");
        if (!IsNone(image.MarginBottom) && !IsPercentage(image.MarginBottom) && image.MarginBottom != CssConstants.Auto)
            (block.MarginBottom, image.MarginBottom) = (image.MarginBottom, "0");
    }

    /// <summary>Aligns an image across its grid area, by its auto margins before its <c>justify-self</c>.</summary>
    /// <remarks>
    /// The block is aligned in the area, and the image in the block, too, which can be wider than the image.
    /// </remarks>
    private static void AlignAcrossArea(CssBox grid, CssBox block, CssBox image)
    {
        if (HasAutoSideMargin(image))
        {
            PlaceInAreaByAutoMargins(grid, block, image);
            return;
        }

        string alignment = AlignmentOf(image.JustifySelf, grid.JustifyItems);

        if (FillsArea(alignment) || image.StretchesWidth)
        {
            block.JustifySelf = Stretch;

            if (alignment == Stretch && HasAutoWidth(image))
                image.Width = Stretch;

            return;
        }

        bool startsRight = grid.Direction == CssConstants.Rtl, refersToArea = RefersToArea(image);
        var side = SideOf(alignment, startsRight, startsRight, image);

        if (side != Side.Center)
        {
            PlaceAtSide(block, side);

            if (refersToArea)
            {
                block.JustifySelf = Stretch;
            }
            else
            {
                block.JustifySelf = "self-start";
                HoldToArea(grid, block, image);
            }
        }
        else if (refersToArea)
        {
            block.JustifySelf = Stretch;
            CenterIn(block, image, IsSafe(image.JustifySelf, grid.JustifyItems));
        }
        else if (!IsAuto(image.JustifySelf) || IsHeldToArea(image))
        {
            block.JustifySelf = image.JustifySelf;
            HoldToArea(grid, block, image);

            // The block can be wider than the image there. Auto margins count as none if it is not.
            if (IsLaidOutInAnother(grid))
                CenterIn(block, image, isSafe: true);
        }
    }

    /// <summary>
    /// Leaves an image to its auto margins in a block as wide as the area. A block that the grid aligns is not, and goes
    /// where they put the image.
    /// </summary>
    private static void PlaceInAreaByAutoMargins(CssBox grid, CssBox block, CssBox image)
    {
        if (!HasNaturalWidth(image))
        {
            HandOverWidth(block, image);
        }
        else if (!FillsArea(Keyword(grid.JustifyItems)))
        {
            bool isAutoLeft = image.MarginLeft == CssConstants.Auto, isAutoRight = image.MarginRight == CssConstants.Auto;

            block.JustifySelf = RefersToArea(image) ? Stretch
                : isAutoLeft && isAutoRight ? "center"
                : isAutoLeft == (grid.Direction == CssConstants.Rtl) ? "self-start" : "self-end";
            block.MaxWidth = Stretch;
        }
    }

    /// <summary>
    /// Aligns an image across a column flex container. Layout sizes the items there by percentages of the column, so the
    /// block takes over those of the image, if the image can fill the block with its padding and borders. A block that goes by
    /// its content cannot be filled by that.
    /// </summary>
    private static void AlignAcrossColumn(CssBox column, CssBox block, CssBox image)
    {
        if (HasAutoSideMargin(image))
        {
            if (HasNaturalWidth(image))
                block.AlignSelf = Stretch;
            else
                HandOverWidth(block, image);

            return;
        }

        string alignment = AlignmentOf(image.AlignSelf, column.AlignItems);

        if (FillsArea(alignment))
        {
            bool wraps = column.FlexWrap is "wrap" or "wrap-reverse";
            block.AlignSelf = Stretch;

            // A line of a column that wraps is as wide as what is in it, for which 100% of the line counts as nothing.
            if (wraps && FlexGridItemBlockification.IsStretchedColumnFlexItem(image))
                image.Width = "100%";
            else if (!wraps && HasAutoWidth(image))
                image.Width = block.MaxWidth = Stretch;

            return;
        }

        bool refersToColumn = IsPercentage(image.Width) || IsPercentage(image.MinWidth) || IsPercentage(image.MaxWidth);
        bool goesByContent = GoesByContent(image.Width) || GoesByContent(image.MaxWidth);
        bool fillsBlock = !goesByContent && (image.BoxSizing == "border-box" || !HasSideEdge(image));

        // A limit is a part of the block up to Broiler.Layout 0.1.0-preview.28, and of the column after that. It is the same if the
        // block is as wide as the column.
        bool hasPartialLimit = !IsPercentage(image.Width) && (IsPart(image.MinWidth) || IsPart(image.MaxWidth));

        if (HasPercentagePadding(image) || hasPartialLimit || (refersToColumn && !fillsBlock))
        {
            bool startsRight = column.Direction == CssConstants.Rtl, isReversed = column.FlexWrap == "wrap-reverse";
            var side = SideOf(alignment, startsRight, startsRight != isReversed, image);
            (block.AlignSelf, block.Width) = (Stretch, "100%");

            if (side == Side.Center)
                CenterIn(block, image, IsSafe(image.AlignSelf, column.AlignItems));
            else
                PlaceAtSide(block, side);

            return;
        }

        block.AlignSelf = image.AlignSelf;
        block.Direction = image.Direction;

        if (refersToColumn)
        {
            (block.Width, block.MinWidth, block.MaxWidth) = (image.Width, image.MinWidth, image.MaxWidth);

            if (!HasAutoWidth(image))
                image.Width = "100%";
            if (IsPercentage(image.MinWidth))
                image.MinWidth = "100%";
            if (IsPercentage(image.MaxWidth))
                image.MaxWidth = "100%";
        }

        (block.MarginTop, block.MarginRight, block.MarginBottom, block.MarginLeft) =
            (image.MarginTop, image.MarginRight, image.MarginBottom, image.MarginLeft);
        image.MarginTop = image.MarginRight = image.MarginBottom = image.MarginLeft = "0";

        static bool IsPart(string? limit) => IsPercentage(limit) && limit != "100%";
    }

    /// <summary>
    /// Centres an image in a block as wide as the area: by auto margins, and by moving the block, without changing its
    /// width, by half of what the image's own margins differ.
    /// </summary>
    /// <remarks>
    /// Auto margins are never negative, which is a safe alignment. By another, an image that says to be wider than the area
    /// reaches out of it on both sides, such as one with <c>width: calc(100% + 32px)</c> and margins of -16px.
    /// </remarks>
    private static void CenterIn(CssBox block, CssBox image, bool isSafe)
    {
        if (image.MarginLeft != image.MarginRight)
        {
            string left = Length(image.MarginLeft), right = Length(image.MarginRight);
            block.MarginLeft = $"calc(({left} - {right}) / 2)";
            block.MarginRight = $"calc(({right} - {left}) / 2)";
        }

        bool saysItsWidth = IsPercentage(image.Width) && (image.MaxWidth is null or "" or CssConstants.None)
            && (IsNone(image.MinWidth) || image.MinWidth == CssConstants.Auto)
            && (image.BoxSizing == "border-box" || !HasSideEdge(image));
        image.MarginLeft = image.MarginRight = isSafe || !saysItsWidth ? CssConstants.Auto : $"calc((100% - {image.Width}) / 2)";

        static string Length(string margin) => margin == "0" ? "0px" : margin;
    }

    /// <summary>Has the text of a block start at one side, where the image in it stands then, with its margins.</summary>
    private static void PlaceAtSide(CssBox block, Side side) => block.Direction = side == Side.Right ? CssConstants.Rtl : Ltr;

    /// <summary>
    /// Keeps a block that is aligned from being wider than its area, if the image in it is not to be, or in a grid whose items are
    /// as wide as the whole grid otherwise. In others, an image that is wider would not be where it belongs then.
    /// </summary>
    private static void HoldToArea(CssBox grid, CssBox block, CssBox image)
    {
        if (IsHeldToArea(image) || IsLaidOutInAnother(grid))
            block.MaxWidth = Stretch;
    }

    /// <summary>
    /// Whether a grid is on a line, or an item itself. Layout makes an item of such a grid that is aligned as wide as the
    /// whole grid at first, and then only as narrow as its area if its <c>max-width</c> says so.
    /// </summary>
    private static bool IsLaidOutInAnother(CssBox grid) =>
        grid.Display == "inline-grid"
        || (grid.ParentBox is { } parent && (parent.Display is "grid" or "inline-grid" || parent.IsColumnFlexContainer()));

    /// <summary>The side that an alignment along the text puts an image at, by whose text it goes (CSS Align §4.1).</summary>
    private static Side SideOf(string alignment, bool startsRight, bool flexStartsRight, CssBox image)
    {
        if (alignment is "center" or "left" or "right")
            return alignment == "center" ? Side.Center : alignment == "left" ? Side.Left : Side.Right;

        bool isAtEnd = alignment is "end" or "flex-end" or "self-end" or "last baseline";
        bool startIsRight = alignment switch
        {
            "self-start" or "self-end" => image.Direction == CssConstants.Rtl,
            "flex-start" or "flex-end" or "baseline" or "first baseline" or "last baseline" => flexStartsRight,
            _ => startsRight,
        };

        return isAtEnd != startIsRight ? Side.Right : Side.Left;
    }

    /// <summary>What a box says of its alignment, or if it says nothing, what the container says for its items.</summary>
    private static string AlignmentOf(string? ownAlignment, string? itemAlignment) =>
        Keyword(IsAuto(ownAlignment) ? itemAlignment : ownAlignment);

    private static bool IsAuto(string? alignment) => Keyword(alignment) is "" or CssConstants.Auto;

    /// <summary>Whether an alignment puts what is larger than the room it has at the start of that.</summary>
    private static bool IsSafe(string? ownAlignment, string? itemAlignment) =>
        (IsAuto(ownAlignment) ? itemAlignment : ownAlignment)?.TrimStart().StartsWith("safe ", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>An alignment without <c>safe</c> or <c>unsafe</c>.</summary>
    private static string Keyword(string? alignment)
    {
        string keyword = alignment?.Trim().ToLowerInvariant() ?? "";
        int qualifier = keyword.StartsWith("safe ", StringComparison.Ordinal) ? 5
            : keyword.StartsWith("unsafe ", StringComparison.Ordinal) ? 7 : 0;
        return keyword[qualifier..].TrimStart();
    }

    /// <summary>Whether an alignment leaves a block as wide as the area or the column, or as tall as the area.</summary>
    private static bool FillsArea(string alignment) =>
        alignment is "" or CssConstants.Auto or CssConstants.Normal or "legacy" or Stretch;

    /// <summary>
    /// Whether an image has a percentage that a grid does not size an item by, or not that of its area. That can be one of its
    /// height, for its width follows from that.
    /// </summary>
    private static bool RefersToArea(CssBox image) =>
        IsPercentage(image.Width) || IsPercentage(image.MinWidth) || (IsPercentage(image.MaxWidth) && !IsHeldToArea(image))
        || IsPercentage(image.Height) || IsPercentage(image.MaxHeight)
        || IsPercentage(image.MarginLeft) || IsPercentage(image.MarginRight)
        || IsPercentage(image.MarginTop) || IsPercentage(image.MarginBottom)
        || HasPercentagePadding(image);

    private static bool IsHeldToArea(CssBox image) => image.MaxWidth == "100%";

    private static bool HasAutoWidth(CssBox image) => string.IsNullOrEmpty(image.Width) || image.Width == CssConstants.Auto;

    /// <summary>
    /// Whether an image is as wide as it is by itself, or no wider than that. Layout places it by its own auto margins then. In a
    /// block that has its width instead, it would be nothing.
    /// </summary>
    private static bool HasNaturalWidth(CssBox image) =>
        HasAutoWidth(image) || GoesByContent(image.Width) || GoesByContent(image.MaxWidth);

    private static bool HasAutoSideMargin(CssBox image) =>
        image.MarginLeft == CssConstants.Auto || image.MarginRight == CssConstants.Auto;

    private static bool HasSideEdge(CssBox image) =>
        !IsNone(image.PaddingLeft) || !IsNone(image.PaddingRight)
        || image.BorderLeftStyle is not (CssConstants.None or "hidden" or "")
        || image.BorderRightStyle is not (CssConstants.None or "hidden" or "");

    private static bool HasPercentagePadding(CssBox image) =>
        IsPercentage(image.PaddingLeft) || IsPercentage(image.PaddingRight)
        || IsPercentage(image.PaddingTop) || IsPercentage(image.PaddingBottom);

    /// <summary>
    /// Whether a size is that of the content, such as <c>max-content</c>. For a block that is nothing, if the image in it is to be
    /// as wide as the block.
    /// </summary>
    private static bool GoesByContent(string? size) => size?.EndsWith("-content", StringComparison.OrdinalIgnoreCase) == true;

    private static bool IsNone(string? length) => length is null or "" or "0" or "0px";

    private static bool IsPercentage(string? size) => CssBox.IsPercentageWidth(size);
}
