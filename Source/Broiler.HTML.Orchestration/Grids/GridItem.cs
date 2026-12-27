using System;
using System.Drawing;
using Broiler.CSS;
using Broiler.Layout;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Grids;

/// <summary>An item of a grid, with what has been found out about it. Its style may change while it is laid out, so all of that is read before.</summary>
internal sealed class GridItem
{
    /// <summary>What lies between the edge of an item and what is around it.</summary>
    internal readonly record struct Edges(double Left, double Top, double Right, double Bottom)
    {
        public double Across => Left + Right;

        public double Down => Top + Bottom;
    }

    private OwnWidth? _content;
    private double? _measuredFor;
    private bool? _isPart, _holdsPart;

    public GridItem(CssBox box, CssBox grid)
    {
        Box = box;
        Picture = box is { HtmlTag: null, Boxes: [CssBoxImage picture] } ? picture : null;
        var element = Picture ?? box;
        (Column, Row) = (element.GridColumn, element.GridRow);
        (Justify, Align) = (GridAlignment.Of(element.JustifySelf, grid.JustifyItems), GridAlignment.Of(element.AlignSelf, grid.AlignItems));

        // Margins that are auto take the room before any alignment does (CSS Box Alignment 3, 4.2). Those of a picture place it in the
        // block around it, so that is as wide as the area.
        if (Picture is { } inBlock && (inBlock.IsSpecifiedMarginLeftAuto || inBlock.IsSpecifiedMarginRightAuto))
            Justify = GridAlignment.Read("stretch");

        (Width, Height) = (box.Width, box.Height);
        IsField = IsFormField(box);
        IsButton = IsField && box.HtmlTag!.Name.Equals("button", StringComparison.OrdinalIgnoreCase);
        IsBorderBox = box.BoxSizing.Equals("border-box", StringComparison.OrdinalIgnoreCase);
        IsShaped = Picture is null && CssBox.TryParseAspectRatio(box.AspectRatio, out double ratio) && ratio > 0;
        IsAlignedByMargins = (box.IsSpecifiedMarginLeftAuto || box.IsSpecifiedMarginRightAuto, box.IsSpecifiedMarginTopAuto || box.IsSpecifiedMarginBottomAuto);
    }

    public CssBox Box { get; }

    /// <summary>The picture that the item is, if it is one. For layout, that is in a block, and this is the item.</summary>
    public CssBoxImage? Picture { get; }

    /// <summary>The <c>grid-column</c> and the <c>grid-row</c>.</summary>
    public string? Column { get; }

    public string? Row { get; }

    public GridAlignment Justify { get; }

    public GridAlignment Align { get; }

    public string Width { get; }

    public string Height { get; }

    /// <summary>Whether it is a form field or a button. Layout makes one as wide as its content if nobody says how wide it is.</summary>
    public bool IsField { get; }

    public bool IsButton { get; }

    public bool IsBorderBox { get; }

    /// <summary>Whether the style gives it a shape: an <c>aspect-ratio</c>.</summary>
    public bool IsShaped { get; }

    /// <summary>Whether its shape may say how wide it is.</summary>
    public bool HasShape => IsShaped && IsAuto(Width);

    /// <summary>Whether a margin that is <c>auto</c> says where the item goes, sideways and downwards.</summary>
    public (bool Across, bool Down) IsAlignedByMargins { get; }

    /// <summary>The height of the area, or null as long as nobody knows it.</summary>
    public double? AreaHeight { get; set; }

    public GridSpan Columns { get; set; }

    public GridSpan Rows { get; set; }

    /// <summary>The width and the height that the item has been laid out with. A height that is null is that of its content.</summary>
    public (double Width, double? Height)? LaidOut { get; set; }

    /// <summary>How tall the item is by itself.</summary>
    public double OwnHeight { get; set; }

    /// <summary>How wide the shape makes the item with the height that it has got from its style or from its rows.</summary>
    public double? WidthByShape { get; set; }

    /// <summary>How much lower the item is so that its text stands on one line with that of others.</summary>
    public double Lowered { get; set; }

    /// <summary>How far what is in a button has been moved down so that it is in the middle.</summary>
    public double Moved { get; set; }

    /// <summary>How far everything in it reaches to the right and down from its place.</summary>
    public SizeF Extent { get; set; }

    /// <summary>Whether the style says how small it can be. It is not smaller than its content otherwise. One that can be scrolled has 0 there.</summary>
    public bool HasLeastWidth => Box.IsMinWidthSpecified && !IsAuto(Box.MinWidth);

    public bool HasLeastHeight => Box.IsMinHeightSpecified && !IsAuto(Box.MinHeight);

    /// <summary>Whether the style gives it a width that is not a part of its area.</summary>
    public bool IsWidthKnown => !IsAuto(Width) && !IsOfContent(Width) && !Width.Contains('%');

    public bool IsHeightKnown => !IsAuto(Height) && !IsOfContent(Height) && !Height.Contains('%');

    /// <summary>A margin that is <c>auto</c> takes what is left, and that is nothing at first.</summary>
    public Edges Margins => new(
        Box.IsSpecifiedMarginLeftAuto ? 0 : Box.ActualMarginLeft,
        Box.IsSpecifiedMarginTopAuto ? 0 : Box.ActualMarginTop,
        Box.IsSpecifiedMarginRightAuto ? 0 : Box.ActualMarginRight,
        Box.IsSpecifiedMarginBottomAuto ? 0 : Box.ActualMarginBottom);

    /// <summary>The borders and the padding.</summary>
    public Edges Frame => new(
        Box.ActualBorderLeftWidth + Box.ActualPaddingLeft,
        Box.ActualBorderTopWidth + Box.ActualPaddingTop,
        Box.ActualBorderRightWidth + Box.ActualPaddingRight,
        Box.ActualBorderBottomWidth + Box.ActualPaddingBottom);

    /// <summary>
    /// Whether the item is as wide as its area by itself. So is the block around a picture. One with a shape goes by a height that the style asks for.
    /// </summary>
    public bool FillsAcross => IsAuto(Width) && !IsAlignedByMargins.Across && Justify.IsStretch && !(WidthByShape is not null && (IsHeightKnown || Align.Name == "stretch"));

    public bool FillsDown => IsAuto(Height) && !IsAlignedByMargins.Down && Align.IsStretch && (!IsShaped || Align.Name == "stretch");

    /// <summary>Whether the item, or a box in it, has a height or a place that is a part of the height around it.</summary>
    public bool IsPartDown => _isPart ??= HoldsPictureOfHeight || IsPartOfHeight(Box) || Box.Boxes.Exists(HoldsPartOfHeight);

    /// <summary>Whether a picture is in the item, or is it, whose height is a part of that of the area. That says how wide it is.</summary>
    public bool HoldsPictureOfHeight => _holdsPart ??= HoldsPicture(Box);

    /// <summary>How wide the item is if its content breaks wherever it can, and if it does not have to.</summary>
    public OwnWidth Content
    {
        get
        {
            // The borders and the padding may be a part of a width that is not known at first.
            var content = _content ?? throw new InvalidOperationException("The item has not been measured.");
            double frame = Frame.Across;
            return new(content.Narrow + frame, content.Wide + frame);
        }
    }

    /// <summary>Measures how wide the content is, if nobody has yet in an area of this height.</summary>
    public void Measure(ILayoutEnvironment g)
    {
        if (_content is not null && (_measuredFor == AreaHeight || !HoldsPictureOfHeight))
            return;

        // Nobody knows yet what a width in percent is a part of.
        double? area = Box.GridAreaWidth;
        string height = Box.SpecifiedHeight;
        Box.GridAreaWidth = 0;
        if (HoldsPictureOfHeight && AreaHeight is { } rows && HeightIn(rows) is { } own)
            Box.Height = GridBox.Pixels(InStyle(own, Frame.Down), Box);

        MeasureWords(Box);
        double frame = Frame.Across;
        var width = OwnWidth.OfContent(Box);
        _content = new(Math.Max(0, width.Narrow - frame), Math.Max(0, width.Wide - frame));
        _measuredFor = AreaHeight;
        (Box.GridAreaWidth, Box.Height) = (area, height);

        void MeasureWords(CssBox part)
        {
            // A picture that is a part of what is around it is as wide as it is by itself while nobody knows how wide that is.
            var (width, most) = (part.SpecifiedWidth, part.SpecifiedMaxWidth);
            bool isPart = part is CssBoxImage && IsPart(width, most);
            if (isPart)
                (part.Width, part.MaxWidth) = (CssConstants.Auto, CssConstants.None);
            part.MeasureWordsSize(g);
            if (isPart)
                (part.Width, part.MaxWidth) = (width, most);
            if (part is GridBox)
                return;

            foreach (var child in part.Boxes)
                MeasureWords(child);
        }
    }

    /// <summary>
    /// How high the item is in an area of that height, from border to border, or null if it has its own height. The block around a picture is as
    /// high as the area if the picture is a part of that.
    /// </summary>
    public double? HeightIn(double area)
    {
        if (!FillsDown && (Picture is null || !HoldsPictureOfHeight))
            return null;

        double frame = Frame.Down;
        return frame + LimitsDown(frame).Clamp(Math.Max(0, area - Margins.Down - frame));
    }

    /// <summary>How high the style lets the content be.</summary>
    public ReplacedBoxSizing.Bounds LimitsDown(double frame) => Box.ToContentBoxBounds(Box.ResolveBlockSizeBounds(), frame);

    /// <summary>A width that goes by the content, or null if it does not, or if it also goes by a room that is not known.</summary>
    public double? SizeByContent(string? size, double? room) =>
        !IsOfContent(size) ? null
        : size!.Contains("min-content", StringComparison.OrdinalIgnoreCase) ? Content.Narrow
        : size.Contains("max-content", StringComparison.OrdinalIgnoreCase) ? Content.Wide
        : room is { } width ? Math.Min(Content.Wide, Math.Max(Content.Narrow, width)) : null;

    /// <summary>Has the item be as wide as its shape says, but not less wide than it can be.</summary>
    /// <returns>Whether that is possible.</returns>
    public bool TakeWidthByShape(double height, ILayoutEnvironment g)
    {
        if (!Box.TryResolveAspectRatioInlineWidth(height, out double width))
            return false;

        Measure(g);
        WidthByShape = HasLeastWidth ? width : Math.Max(width, Content.Narrow);
        return true;
    }

    /// <summary>A size from border to border.</summary>
    public double BorderBoxOf(double size, double frame) => IsBorderBox ? Math.Max(size, frame) : size + frame;

    /// <summary>What a size from border to border is in the style.</summary>
    public double InStyle(double size, double frame) => IsBorderBox ? size : Math.Max(0, size - frame);

    public static bool IsFormField(CssBox box) => box.HtmlTag?.Name.ToLowerInvariant() is "input" or "select" or "textarea" or "button";

    public static bool IsAuto(string? size) => size is null or "" or CssConstants.Auto;

    /// <summary>Whether a size goes by the content: <c>min-content</c>, <c>max-content</c> or <c>fit-content</c>, also with a prefix.</summary>
    public static bool IsOfContent(string? size) => size?.Contains("-content", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>Whether one of these sizes is a part of another one.</summary>
    public static bool IsPart(string? size, string? other = null) => size?.Contains('%') == true || other?.Contains('%') == true;

    private static bool HoldsPicture(CssBox box) => box.Boxes.Exists(static child => child is CssBoxImage
        ? IsPart(child.SpecifiedHeight, child.SpecifiedMinHeight) || IsPart(child.SpecifiedMaxHeight)
        : (child.HtmlTag is null || child.IsInline || IsPart(child.Height)) && HoldsPicture(child));

    private static bool IsPartOfHeight(CssBox box) => IsPart(box.Height, box.MinHeight) || IsPart(box.MaxHeight) || (box.Position == CssConstants.Relative && IsPart(box.Top, box.Bottom));

    private static bool HoldsPartOfHeight(CssBox box) => IsPartOfHeight(box) || (box.HtmlTag is null && box.Boxes.Exists(HoldsPartOfHeight));
}
