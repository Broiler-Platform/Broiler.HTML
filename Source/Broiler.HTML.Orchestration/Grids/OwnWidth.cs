using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Grids;

/// <summary>
/// How wide a box is by itself, from border to border: if its content breaks wherever it can, and if it does not have to (CSS Sizing 3 §5).
/// </summary>
/// <remarks>
/// Layout can say that of a line of text and of a table. In a box with others in it, it leaves out their margins, takes a line that does
/// not break for one that does, and adds up blocks that are below each other if they do not wrap.
/// </remarks>
internal readonly record struct OwnWidth(double Narrow, double Wide)
{
    /// <summary>The width of the content of a box, whatever its style says.</summary>
    public static OwnWidth OfContent(CssBox box)
    {
        if (box is GridBox { Own: { } grid })
            return grid;
        if (box.Display == CssConstants.Table || GridItem.IsFormField(box))
        {
            box.GetContentMinMaxWidth(out double least, out double most);
            return new(IsUnbroken(box) ? most : least, Math.Max(least, most));
        }

        double frame = Of(box.PaddingLeft, box.ActualPaddingLeft) + Of(box.PaddingRight, box.ActualPaddingRight) + box.ActualBorderLeftWidth + box.ActualBorderRightWidth;
        bool isRow = box.IsRowFlexContainer(), wraps = !isRow || box.FlexWrap is "wrap" or "wrap-reverse";
        if (!isRow && !box.Boxes.Exists(IsBelow))
            return OfLines(box, frame);

        double narrow = 0, wide = 0, line = 0, before = 0;
        double gap = isRow && box.ColumnGap?.Contains('%') == false && CssLengthParser.IsValidLength(box.ColumnGap) ? LengthOf(box, box.ColumnGap) : 0;
        foreach (var child in box.Boxes.Where(IsInFlow))
        {
            var own = OfPart(child, isRow, wraps);
            if (isRow || child.Float != CssConstants.None)
            {
                line += before + own.Wide;
                wide = Math.Max(wide, line);
            }
            else
            {
                line = 0;
                wide = Math.Max(wide, own.Wide);
            }

            narrow = wraps ? Math.Max(narrow, own.Narrow) : narrow + before + own.Narrow;
            before = gap;
        }

        return new(narrow + frame, Math.Max(narrow, wide) + frame);
    }

    /// <summary>The width of a box in another one, with its margins. What its style says about it counts, but not what is a part of something else.</summary>
    /// <param name="isInRow">Whether it is an item in a row of a flex box.</param>
    /// <param name="wraps">Whether that row wraps.</param>
    private static OwnWidth OfPart(CssBox box, bool isInRow = false, bool wraps = false)
    {
        double frame = Of(box.PaddingLeft, box.ActualPaddingLeft) + Of(box.PaddingRight, box.ActualPaddingRight) + box.ActualBorderLeftWidth + box.ActualBorderRightWidth;
        double margins = (box.IsSpecifiedMarginLeftAuto ? 0 : Of(box.MarginLeft, box.ActualMarginLeft)) + (box.IsSpecifiedMarginRightAuto ? 0 : Of(box.MarginRight, box.ActualMarginRight));
        var own = Given(box.Width) is { } width ? new(width, width) : OfContent(box);
        if (isInRow && Given(box.FlexBasis) is { } basis)
        {
            // It is that wide at least if it does not shrink, and at most if it does not grow (CSS Flexbox 1 §9.9). Without a min-width it is no narrower than
            // its content (§4.5). One that scrolls has been given one. In a row that wraps, the least width is that of the content.
            double from = IsNothing(box.FlexShrink) ? basis : 0, to = IsNothing(box.FlexGrow) ? basis : double.PositiveInfinity;
            from = Math.Max(from, box.IsMinWidthSpecified && Given(box.MinWidth) is not null ? 0 : own.Narrow);
            own = new(wraps ? own.Narrow : Math.Max(from, Math.Min(own.Narrow, to)), Math.Max(from, Math.Min(own.Wide, to)));
        }

        double least = Given(box.MinWidth) ?? 0, most = Given(box.MaxWidth) ?? double.PositiveInfinity;
        return new(Limited(own.Narrow), Limited(own.Wide));

        double Limited(double width) => Math.Max(0, Math.Max(least, Math.Min(width, most)) + margins);

        double? Given(string? size) => size is null or "" or CssConstants.Auto or CssConstants.None || size.Contains('%') || !CssLengthParser.IsValidLength(size) ? null
            : box.BoxSizing.Equals("border-box", StringComparison.OrdinalIgnoreCase) ? Math.Max(LengthOf(box, size), frame) : LengthOf(box, size) + frame;
    }

    /// <summary>What the borders, the padding and the margins add to a width in the style of a box.</summary>
    public static double Around(CssBox box) => box.ActualMarginLeft + box.ActualMarginRight
        + (box.BoxSizing.Equals("border-box", StringComparison.OrdinalIgnoreCase) ? 0 : box.ActualBorderLeftWidth + box.ActualPaddingLeft + box.ActualPaddingRight + box.ActualBorderRightWidth);

    /// <summary>The width of a box with nothing in it but text, and what stands or floats in that.</summary>
    private static OwnWidth OfLines(CssBox box, double frame)
    {
        // A picture that is a part of what is around it can be as small as that gets.
        var pictures = new List<(CssRect Word, double Width)>();
        AddPicturesIn(box);
        box.GetContentMinMaxWidth(out double narrow, out double wide);
        if (pictures.Count > 0)
        {
            foreach (var (word, _) in pictures)
                word.Width = 0;
            box.GetContentMinMaxWidth(out narrow, out _);
            foreach (var (word, width) in pictures)
                word.Width = width;
        }

        // A line that does not break may still be below what floats in it.
        if (IsUnbroken(box))
            narrow = wide - FloatsIn(box);
        narrow = Math.Max(narrow, frame + WidestIn(box));
        return new(narrow, Math.Max(narrow, wide));

        void AddPicturesIn(CssBox part)
        {
            if (part is CssBoxImage && GridItem.IsPart(part.Width, part.MaxWidth))
                pictures.AddRange(part.Words.Select(static word => (word, word.Width)));
            foreach (var child in part.Boxes)
                AddPicturesIn(child);
        }
    }

    private static double FloatsIn(CssBox text) =>
        text.Boxes.Where(IsInFlow).Sum(static child => child.Float != CssConstants.None ? OfPart(child).Wide : child.Display == CssConstants.Inline ? FloatsIn(child) : 0);

    /// <summary>The widest thing in a text that does not break.</summary>
    private static double WidestIn(CssBox text)
    {
        double widest = 0;
        foreach (var child in text.Boxes.Where(IsInFlow))
        {
            double width = child.Display != CssConstants.Inline || child.Float != CssConstants.None ? OfPart(child).Narrow
                : IsUnbroken(child) && child is not CssBoxImage ? OfContent(child).Wide
                : WidestIn(child);
            widest = Math.Max(widest, width);
        }

        return widest;
    }

    private static bool IsUnbroken(CssBox box) => box.WhiteSpace is CssConstants.NoWrap or "pre";

    private static bool IsInFlow(CssBox box) => box.Display != CssConstants.None && box.Position is not (CssConstants.Absolute or CssConstants.Fixed);

    /// <summary>Whether a box begins below the one before it.</summary>
    private static bool IsBelow(CssBox box) => IsInFlow(box) && !box.IsInline && !box.IsBrElement && box.Float == CssConstants.None;

    /// <summary>A margin or a padding. One that is a part of something that is not known yet is nothing.</summary>
    private static double Of(string? given, double actual) => given?.Contains('%') == true ? 0 : actual;

    /// <summary>Whether a box gets no share of what is left in a flex box, or of what is too much.</summary>
    private static bool IsNothing(string? share) => double.TryParse(share, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) && number <= 0;

    private static double LengthOf(CssBox box, string length) => CssLengthParser.ParseLength(length, 0, box.GetEmHeight());
}
