using System;
using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Dom;

/// <summary>
/// What the size of a picture goes by that is absolutely positioned, or that is in the flow of a box that is. A canvas has a shape
/// as well, and counts as a picture.
/// </summary>
/// <remarks>
/// A flex container puts pixels in the place of the width of its items while it lays them out, so it is kept here as the style has it.
/// </remarks>
internal sealed class PlacedPicture(CssBox box)
{
    public CssBox Box => box;

    public string StyleWidth { get; } = box.Width;

    /// <summary>Whether it gets wider with the box around it, while nobody knows how wide that is.</summary>
    /// <remarks>
    /// The box is far too wide then, or it has shrunk to nothing already. If layout has made the picture itself far too wide, the box
    /// may have a width that comes from that.
    /// </remarks>
    public bool GoesByUnknownWidth =>
        box.Words is [CssRectImage { Width: >= PlacedLayoutEnvironment.Far }, ..]
        || box.PercentageSizeBasisWidth() is >= PlacedLayoutEnvironment.Far or <= 0 && GetsWider(box, StyleWidth);

    /// <summary>
    /// Whether it is as tall as a part of the box that it is placed with, or at most so, while the box around that has no height yet.
    /// </summary>
    public bool GoesByUnknownHeight => GoesByHeight(out var placed) && !placed.TryGetPercentageBlockSizeBasis(out _);

    /// <summary>
    /// Whether layout can have it taller than it is: if it is as tall as a part of the box around it, or has the room that is left in the
    /// column of a flex container, where it is in an anonymous block. It counts no further than layout has reported then.
    /// </summary>
    public bool MayBeTooTall => HasPartOfHeight
        || box.ParentBox is { HtmlTag: null, ParentBox: { Display: "flex" or "inline-flex" } container } && !container.IsRowFlexContainer();

    /// <summary>Whether its width follows from a height that nobody knows yet.</summary>
    public bool HasWidthByUnknownHeight => LengthOf(box, StyleWidth, PlacedLayoutEnvironment.NoWidth) <= 0 && GoesByUnknownHeight;

    /// <summary>
    /// Whether it is an item of a flex container. Layout reports the place and the height that it has before the container gives it
    /// others.
    /// </summary>
    public bool IsItem => FlexGridItemBlockification.IsRowFlexItem(box);

    /// <summary>Its right and lower end, if it shows at all.</summary>
    public PointF End
    {
        get
        {
            // The line of an item has its size from before the flex container gave it another, and that of a float is not where it floats.
            var shown = box.Words is [CssRectImage word, ..] && !IsItem && box.Float == CssConstants.None
                ? word.Rectangle
                : RectangleF.FromLTRB(box.Location.X, box.Location.Y, (float)box.ActualRight, (float)box.ActualBottom);

            return shown.Width > 0 && shown.Height > 0 ? new PointF(shown.Right, shown.Bottom) : PointF.Empty;
        }
    }

    /// <summary>Whether a box is given a size, or a side of it a place.</summary>
    public static bool IsSet(string? value) => !IsAuto(value);

    /// <summary>
    /// What is left of the width of a box if percentages come to nothing, such as a <c>min-width</c> in pixels. It is 0 if a flex
    /// container has made the box as wide as a part of the unknown width.
    /// </summary>
    /// <param name="width">The width of its style.</param>
    public static double OwnWidthOf(CssBox box, string width) => WidthIn(box, width, 0) is < PlacedLayoutEnvironment.Far and var own ? own : 0;

    /// <summary>Whether its style makes a box wider in a wider one, however wide that is.</summary>
    /// <param name="width">The width of its style.</param>
    public static bool GetsWider(CssBox box, string width) =>
        WidthIn(box, width, 2 * PlacedLayoutEnvironment.NoWidth) > WidthIn(box, width, PlacedLayoutEnvironment.NoWidth);

    private bool HasPartOfHeight => box.Height.Contains('%') || box.MaxHeight.Contains('%');

    // Of a vertical picture this cannot be said, as layout takes its width for its height.
    private bool GoesByHeight(out CssBox placed)
    {
        placed = box;
        return (HasPartOfHeight || IsItem)
            && !CssWritingMode.IsVertical(box.WritingMode)
            && IsPartOfPlacedBox(out placed);
    }

    /// <summary>
    /// Whether each box between it and the placed one is as tall as a part of the next, and the placed one as a part of the box that it
    /// is placed in. A percentage of the height of a box that is as tall as its content is no height at all.
    /// </summary>
    private bool IsPartOfPlacedBox(out CssBox placed)
    {
        placed = box;
        while (placed.Position != CssConstants.Absolute)
        {
            placed = placed.ContainingBlock;
            if (placed.ParentBox is null)
                return false;

            bool isPart = placed.Height.Contains('%')
                || IsAuto(placed.Height) && (placed.Position == CssConstants.Absolute
                    ? IsSet(placed.Top) && IsSet(placed.Bottom)
                    : placed.HtmlTag is null || placed.IsBlockifiedInlineSplit);

            if (!isPart)
                return false;
        }

        return true;
    }

    private static bool IsAuto(string? value) => value is null or "" or CssConstants.Auto;

    /// <summary>A width of a box, or its <c>max-width</c> or <c>min-width</c> in another box of this width. All are those of its border.</summary>
    public static double HoldToLimits(CssBox box, double width, double around)
    {
        double most = WidthOf(box, box.MaxWidth, around);
        return Math.Max(most > 0 ? Math.Min(width, most) : width, WidthOf(box, box.MinWidth, around));
    }

    /// <summary>How wide its style makes a box in another of this width. It is 0 if the style leaves that open.</summary>
    private static double WidthIn(CssBox box, string style, double around) => HoldToLimits(box, WidthOf(box, style, around), around);

    /// <summary>How wide the border of a box is with this width. It is 0 if there is none.</summary>
    private static double WidthOf(CssBox box, string width, double around) =>
        LengthOf(box, width, around) is > 0 and var length ? box.ResolveSpecifiedWidthToBorderBox(length) : 0;

    /// <summary>A length in pixels, in a box of this width. Words such as <c>auto</c> are 0.</summary>
    private static double LengthOf(CssBox box, string length, double around) => CssLengthParser.ParseLength(length, around, box.GetEmHeight());
}
