using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Broiler.CSS;
using Broiler.Layout;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>
/// An inline element with a position, for the boxes that are placed in it: badges, menus and the like. They count from the beginning of its first line
/// to the end of its last one (CSS 2.1 §10.1).
/// </summary>
/// <remarks>
/// Layout only looks at what stands on the lines of the element. It does not know of the blocks in it, and if there is nothing on the lines, it takes the
/// corner of the page. So the boxes are told where their frame is.
/// </remarks>
internal sealed class InlineFrame(CssBox element)
{
    private readonly List<CssBox> _placed = [];

    /// <summary>What the element consists of, in the order of the page: itself, or its copies on the lines and around the blocks.</summary>
    private readonly List<CssBox> _parts = [element];

    /// <summary>The box with its parts, if it has been broken.</summary>
    private CssBox? _brokenIn;

    private bool _isBesideBlock;

    /// <summary>Stands where the element begins.</summary>
    private Mark? _start;

    /// <summary>Finds the frame that a positioned box is placed in, if that is an inline element.</summary>
    /// <param name="frames">Gets it, if it is a new one.</param>
    public static void Find(CssBox box, Dictionary<CssBox, InlineFrame> frames)
    {
        var around = box.ParentBox;
        while (around is { Position: not (CssConstants.Relative or CssConstants.Absolute or CssConstants.Fixed) })
            around = around.ParentBox;
        if (box.Position != CssConstants.Absolute || around is not { Position: CssConstants.Relative, Display: CssConstants.Inline })
            return;

        if (!frames.TryGetValue(around, out var frame))
            frames.Add(around, frame = new InlineFrame(around));
        frame._placed.Add(box);
    }

    /// <summary>Takes the element apart. It has none of its boxes then, and ends behind all others in a box.</summary>
    /// <param name="isBesideBlock">Whether it is the first beside a block of that box.</param>
    public void BreakIn(CssBox box, bool isBesideBlock)
    {
        _parts.Clear();
        (_brokenIn, _isBesideBlock) = (box, isBesideBlock);
    }

    public void Add(CssBox part) => _parts.Add(part);

    /// <summary>Puts the marks at both ends of the element, once it is clear what it consists of.</summary>
    public void Complete(Uri baseUrl)
    {
        // A block is a frame that layout knows.
        if (_parts is not [{ Display: CssConstants.Inline } first, ..])
            return;

        // The first is in front of all that is there, in an empty box. To layout the element would only begin at its first word, and not at a blank.
        var start = first.Boxes.Count > 0 ? CssBoxHelper.CreateBox(first, baseUrl, before: first.Boxes[0]) : CssBoxHelper.CreateBox(first, baseUrl);
        _start = new Mark(start, baseUrl);
        _ = new PlacedAgain(_brokenIn ?? first, baseUrl, _placed, this);
    }

    /// <summary>Where the element is when layout comes to its end.</summary>
    public RectangleF Place()
    {
        RectangleF? first = null, last = null;
        foreach (var part in _parts)
        {
            foreach (var place in PlacesOf(part))
            {
                first ??= place;
                last = place;
            }

            // What stands on no line begins where it would stand.
            first ??= new(_start!.Location.X, IsBelowMargin() ? _parts[1].Bounds.Top : _start.Location.Y, 0, 0);
        }

        var (start, end) = (first!.Value, last ?? first.Value);
        return new(start.Left, start.Top, Math.Max(0, end.Right - start.Left), Math.Max(0, end.Bottom - start.Top));
    }

    /// <summary>
    /// Whether the element begins below the margin of the block that comes first in it. Beside another block, the line in front of that is in a box of its
    /// own (CSS 2.1 §9.2.1.1), and as nothing is on it, the margin goes through both (§8.3.1).
    /// </summary>
    private bool IsBelowMargin() => _isBesideBlock && _parts is [_, { Display: CssConstants.Block }, ..];

    /// <summary>Where a part of the element is, line by line, without its border. How high it is on a line goes by its font, whatever stands in it.</summary>
    private IEnumerable<RectangleF> PlacesOf(CssBox part)
    {
        if (part.Display != CssConstants.Inline)
        {
            yield return part.Bounds;
            yield break;
        }

        foreach (var (line, place) in part.Rectangles.OrderBy(static line => line.Value.Top))
        {
            double font = part.ActualFont.Height, top = place.Top + part.ActualBorderTopWidth, bottom = place.Bottom - part.ActualBorderBottomWidth;
            var inlineBlocks = line.Rectangles.Where(entry => LayoutTreeBuilder.IsAtomicInlineLevel(entry.Key) && IsIn(entry.Key, part)).ToList();
            if (inlineBlocks.Exists(static entry => StandsTooHigh(entry.Key)))
                (top, bottom) = (inlineBlocks.Min(static entry => entry.Value.Top), inlineBlocks.Max(static entry => entry.Value.Bottom));
            else if (IsOnBaseline(part) && line.Baseline + OffsetOf(part) is { } baseline)
                (top, bottom) = (baseline - (font * 0.8) - part.ActualPaddingTop, baseline + (font * 0.2) + part.ActualPaddingBottom);
            yield return RectangleF.FromLTRB((float)(place.Left + part.ActualBorderLeftWidth), (float)top, (float)(place.Right - part.ActualBorderRightWidth), (float)bottom);
        }
    }

    /// <summary>Whether the text of a part stands on the baseline of the line, and is not raised with an element around it, as in a <c>&lt;sup&gt;</c>.</summary>
    private static bool IsOnBaseline(CssBox part)
    {
        for (var box = part; box is { Display: CssConstants.Inline }; box = box.ParentBox)
        {
            if (box.VerticalAlign is not (null or "" or CssConstants.Baseline))
                return false;
        }

        return true;
    }

    private static bool IsIn(CssBox box, CssBox part)
    {
        for (var around = box.ParentBox; around is { Display: CssConstants.Inline }; around = around.ParentBox)
        {
            if (around == part)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Whether layout has put the bottom of an inline block on the baseline, and not the last line in it, as that has no words but only other inline
    /// blocks. The baseline is too low then, and says nothing about where the element is.
    /// </summary>
    private static bool StandsTooHigh(CssBox box) =>
        box is { Display: CssConstants.InlineBlock, Overflow: null or "" or CssConstants.Visible, UsesBottomMarginEdgeBaseline: true } && HoldsInlineBlocks(box);

    private static bool HoldsInlineBlocks(CssBox box) =>
        box.Boxes.Exists(static child => child.Position is not (CssConstants.Absolute or CssConstants.Fixed) && (LayoutTreeBuilder.IsAtomicInlineLevel(child) || HoldsInlineBlocks(child)));

    /// <summary>
    /// How far down a part has been moved from its line by the <c>top</c> of the elements around it. Layout does so when it is through with the line. By then
    /// it has been at the end of an element that has not been broken, and moves what is placed there with it.
    /// </summary>
    private double OffsetOf(CssBox part)
    {
        double offset = 0;
        for (var box = part; _brokenIn is not null && box is { Display: CssConstants.Inline }; box = box.ParentBox)
        {
            if (box.Position == CssConstants.Relative)
                offset += box.RelativePositionOffset().Y;
        }

        return offset;
    }

    /// <summary>Knows where it stands on a line, and moves with that.</summary>
    private sealed class Mark : CssBox
    {
        public Mark(CssBox parent, Uri baseUrl) : base(parent, null, baseUrl)
        {
            InheritStyle();
            Position = CssConstants.Absolute;
        }

        protected override void PerformLayoutImp(ILayoutEnvironment g)
        {
            if (InlineStaticPosition is { } place)
                Location = new PointF((float)place.X, (float)place.Y);
            InlineStaticPosition = null;
        }
    }
}
