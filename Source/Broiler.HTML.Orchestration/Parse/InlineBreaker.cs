using System;
using System.Collections.Generic;
using System.Linq;
using Broiler.CSS;
using Broiler.HTML.Core;
using Broiler.HTML.Core.Entities;
using Broiler.HTML.Dom.Utils;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>
/// Gives the lines and the blocks in a box their places (CSS 2.1 §9.2.1.1). Lines beside a block get a box of their own, and an inline box
/// with a block in it is broken around that.
/// </summary>
/// <remarks>
/// <para>
/// All that is in the box is gone through once, in its order: text goes into the last line, and a block behind it, whole.
/// It was done in steps before, which found the place of a part by its number among the others. Where that was wrong, a
/// block came after all that follows it, a card in a link was torn apart, and words were lost.
/// </para>
/// <para>
/// Only a block ends a line, or a <c>&lt;br&gt;</c>. What is hidden, floats or is positioned lets it go on. All of that began a new line before,
/// so that a text with a picture beside it, or with a script in it, fell apart. A positioned block is not here by itself: it has been put
/// into something inline.
/// </para>
/// <para>
/// An inline element that is broken has a copy of its box in each of the lines, and one around each block. So a card is
/// still in its link: it can be clicked, and moves with it.
/// </para>
/// </remarks>
internal sealed class InlineBreaker
{
    private readonly CssBox _box;
    private readonly Uri _baseUrl;
    private readonly Dictionary<CssBox, InlineFrame> _frames;

    /// <summary>The inline elements around what is being placed, from the outside in.</summary>
    private readonly List<BrokenInline> _around = [];

    /// <summary>The line that is being filled, or null after a block or a <c>&lt;br&gt;</c>.</summary>
    private CssBox? _line;

    /// <summary>Whether there has been no line since the last block.</summary>
    private bool _isBehindBlock;

    /// <summary>
    /// Whether what comes next is the first beside a block of the box itself, and not of an inline element there. The lines beside such a block have a box of
    /// their own in CSS as well (§9.2.1.1), which begins with it.
    /// </summary>
    private bool _isBesideBlock;

    /// <summary>Whether there has been a line or a block already. Only the first line of all is indented (CSS 2.1 §16.1).</summary>
    private bool _hasBegun;

    /// <summary>Whether the line ends with a line break that <c>white-space</c> keeps. A float behind it is not beside that line.</summary>
    private bool _isLineOver;

    /// <summary>The hidden boxes after the last block. They are in the next line, if there is one before the next block.</summary>
    private readonly List<CssBox> _waiting = [];

    /// <summary>
    /// All that is in the box from now on. It gets that only in the end: a box that changes its parent is searched for among the children of
    /// the old one, which took very long where there are many.
    /// </summary>
    private readonly List<CssBox> _placed = [];

    /// <summary>The inline elements that something is placed in, and that ended with the last block. If a line comes next, they end at its beginning.</summary>
    private readonly List<(CssBox Box, InlineFrame Frame)> _ended = [];

    private InlineBreaker(CssBox box, Uri baseUrl, Dictionary<CssBox, InlineFrame> frames)
    {
        (_box, _baseUrl, _frames) = (box, baseUrl, frames);
        _isBesideBlock = box.Boxes.Exists(static child => !child.IsInline && !child.IsBrElement && IsInFlow(child));
    }

    /// <summary>
    /// Goes through a box and all that is in it, as what stands on a line may have lines of its own: an inline block, for example, or a float.
    /// </summary>
    /// <param name="frames">The inline elements that something is placed in.</param>
    public static void BreakAll(CssBox box, Uri baseUrl, Dictionary<CssBox, InlineFrame> frames)
    {
        try
        {
            foreach (var child in box.Boxes)
            {
                if (!LayoutTreeBuilder.IsNeverShown(child))
                    BreakAll(child, baseUrl, frames);
            }

            bool hasLines = box.Display != CssConstants.Inline && !LayoutTreeBuilder.HoldsItems(box);
            if (hasLines && (IsMixed(box) || IsMeasuredInParts(box) || HasFloatBehindText(box)))
                Break(box, baseUrl, frames);

            // Both are as high as the floats in them (§10.6.7), but layout only sees those that are their children. This is below all of them.
            bool isInlineBlock = box.Display == CssConstants.InlineBlock, isInColumn = box.ParentBox is { Display: "flex" or "inline-flex", FlexDirection: "column" or "column-reverse" };
            if ((isInlineBlock || isInColumn) && !LayoutBoxUtils.LaysOutOnLines(box) && box.Boxes.Exists(HoldsFloats))
                CssBoxHelper.CreateBlock(box, baseUrl).Clear = "both";
            if (isInlineBlock && !LayoutBoxUtils.LaysOutOnLines(box))
                PlacedAgain.AddTo(box, baseUrl);
        }
        catch (Exception ex)
        {
            ((IHtmlContainerInt)box.ContainerInt).ReportError(HtmlRenderErrorType.HtmlParsing, "Failed to find the lines in a box", ex);
        }
    }

    private static void Break(CssBox box, Uri baseUrl, Dictionary<CssBox, InlineFrame> frames)
    {
        // With nothing beside the block, the elements' own boxes can be the ones around it.
        if (HasNothingButABlock(box, frames))
        {
            for (var inline = box.Boxes[0]; inline.IsInline; inline = inline.Boxes[0])
                Blockify(inline);
            return;
        }

        var breaker = new InlineBreaker(box, baseUrl, frames);
        breaker.PlaceAll(box);
        breaker.PlaceWaiting(box);
        box.Boxes.InsertRange(0, breaker._placed);
    }

    /// <summary>
    /// Whether a block is all there is in a box, even if inline boxes lie around it, which have nothing else in them. If something is placed in one of
    /// those, that needs its line in front of the block.
    /// </summary>
    private static bool HasNothingButABlock(CssBox box, Dictionary<CssBox, InlineFrame> frames)
    {
        while (box.Boxes is [var only] && !frames.ContainsKey(only))
        {
            if (!only.IsInline)
                return true;
            box = only;
        }

        return false;
    }

    /// <summary>Whether there are both lines and blocks among the children of a box, or in the inline boxes there. What is positioned is neither.</summary>
    /// <remarks>
    /// Layout can end the lines in an inline block at a <c>&lt;br&gt;</c> itself, as long as nothing floats beside them, and the last one is not empty. If they
    /// were blocks, it would leave out what stands beside the inline block when it measures the width of all.
    /// </remarks>
    private static bool IsMixed(CssBox box)
    {
        bool hasLine = false, hasBlock = false, isLineOver = false;
        bool keepsBreaks = box.Display == CssConstants.InlineBlock && !box.Boxes.Exists(static child => child.Float != CssConstants.None)
            && box.Boxes.FindLast(IsVisible) is not { IsBrElement: true, Height: LayoutTreeBuilder.EmptyLineHeight };
        foreach (var child in box.Boxes)
        {
            if (child.Display == CssConstants.None || IsOutOfFlow(child) || (keepsBreaks && child.IsBrElement))
                continue;

            // A picture that floats is on a line to layout. What floats behind a line break that is kept comes below that line.
            bool isFloat = child.Float != CssConstants.None;
            hasLine |= child.IsInline || (isFloat && hasBlock);
            hasBlock |= isFloat ? isLineOver : !child.IsInline || (IsInFlow(child) && IsBroken(child));
            isLineOver = !isFloat && child.IsInline && EndsLine(child);
        }

        return hasLine && hasBlock;

        static bool IsVisible(CssBox child) => IsInFlow(child) && (child.Display != CssConstants.Inline || child.Words.Count > 0 || child.Boxes.Count > 0);
    }

    /// <summary>
    /// Whether layout makes a box as wide as the widest of its children, for which it measures each by itself. That is too narrow for a line of
    /// several, such as <c>Home &lt;a&gt;Products&lt;/a&gt;</c> in a float. The line is measured as a whole if it has a box of its own. Only
    /// inline blocks next to each other are added up anyway.
    /// </summary>
    private static bool IsMeasuredInParts(CssBox box)
    {
        bool isShrunk = box.Width is null or "" or CssConstants.Auto
            ? box.Float != CssConstants.None || IsOutOfFlow(box) || (!box.IsInline && (box.IsFormControl || box.IsRenderedLegend || BeginsVerticalText(box)))
            : box.Width.Contains("-content", StringComparison.OrdinalIgnoreCase);
        return isShrunk && box.Boxes.Exists(static child => child.IsInline && !LayoutTreeBuilder.IsAtomicInlineLevel(child))
            && box.Boxes.Count(static child => child.Display != CssConstants.None && !IsOutOfFlow(child)) > 1;
    }

    /// <summary>
    /// Whether layout would put a float at the very bottom of a box. That is where the last line ends to it if the box has a height of its own, and
    /// a float without room beside the text is below its line. In a box of its own the line ends where it should. But a float that is as
    /// high as a part of the box would have to leave the line then (<see cref="PlaceFloat"/>).
    /// </summary>
    private static bool HasFloatBehindText(CssBox box)
    {
        if (box.Height is null or "" or CssConstants.Auto)
            return false;

        int text = box.Boxes.FindIndex(static child => child.IsInline && IsInFlow(child));
        return text >= 0 && box.Boxes.FindIndex(text, IsFloatOnLine) >= 0;

        static bool IsFloatOnLine(CssBox child) => child.Float != CssConstants.None
            ? !child.Height.Contains('%')
            : child.Display == CssConstants.Inline && child.Boxes.Exists(IsFloatOnLine);
    }

    private static bool BeginsVerticalText(CssBox box) =>
        CssBoxProperties.IsVerticalWritingMode(box.WritingMode) && !CssBoxProperties.IsVerticalWritingMode(box.ParentBox?.WritingMode);

    private static bool HoldsFloats(CssBox box) =>
        !CssBoxHelper.EstablishesBfc(box) && box.Boxes.Exists(static child => child.Float != CssConstants.None || HoldsFloats(child));

    /// <summary>
    /// Whether an inline box has to be broken. One that stands on a line as a whole does not: the blocks in it are laid
    /// out inside.
    /// </summary>
    private static bool IsBroken(CssBox inline) =>
        inline.Display is not (CssConstants.InlineBlock or CssConstants.InlineTable or "inline-flex" or "inline-grid")
        && inline.Boxes.Exists(static child => IsInFlow(child) && (!child.IsInline || IsBroken(child)));

    /// <summary>
    /// Whether a box takes part in the lines and blocks around it. A hidden one has no box in CSS (§9.2.4), and floats
    /// and positioned boxes are out of the flow (§9.5, §9.6): none of them breaks the inline box it is in.
    /// </summary>
    private static bool IsInFlow(CssBox box) =>
        box.Display != CssConstants.None && box.Float == CssConstants.None && !IsOutOfFlow(box);

    private static bool IsOutOfFlow(CssBox box) => box.Position is CssConstants.Absolute or CssConstants.Fixed;

    /// <summary>
    /// Makes a block of an inline element's box. As far as CSS is concerned the element is inline still, which layout
    /// needs to know: a percentage does not resolve against such a box.
    /// </summary>
    private static void Blockify(CssBox box)
    {
        box.Display = CssConstants.Block;
        box.IsBlockifiedInlineSplit = true;
    }

    private void PlaceAll(CssBox parent)
    {
        var children = parent.Boxes.ToArray();
        parent.Boxes.Clear();
        foreach (var child in children)
        {
            Place(child);
            _placed.AddRange(_box.Boxes);
            _box.Boxes.Clear();
        }
    }

    private void Place(CssBox box)
    {
        if (box.Display == CssConstants.None)
        {
            // It is nowhere, and needs no line. It only keeps its place in the order.
            if (_line is null)
                _waiting.Add(box);
            else
                box.ParentBox = _around.FindLast(static inline => inline.InLine is not null)?.InLine ?? _line;
            return;
        }

        // With this, the elements around it go on after a <br>.
        _around.ForEach(static inline => inline.CutOffLast());
        bool isInFlow = IsInFlow(box);
        if (isInFlow && box.IsBrElement)
        {
            PlaceLineBreak(box);
        }
        else if (isInFlow && !box.IsInline)
        {
            EndLine(before: box);
            PlaceBlock(box);
        }
        else if (isInFlow && IsBroken(box))
        {
            var frame = _frames.GetValueOrDefault(box);
            _around.Add(new BrokenInline(box, frame));
            frame?.BreakIn(_box, _isBesideBlock);
            PlaceAll(box);
            _around.RemoveAt(_around.Count - 1);
            if (frame is not null && _isBehindBlock)
                _ended.Add((box, frame));
        }
        else if (isInFlow || IsOutOfFlow(box))
        {
            box.ParentBox = InLine();
            _isLineOver = isInFlow && EndsLine(box);
        }
        else
        {
            PlaceFloat(box);
        }
    }

    private static bool EndsLine(CssBox box) => box.Boxes.Count > 0 ? EndsLine(box.Boxes[^1]) : KeptLines.EndsLine(box);

    /// <summary>Whether layout knows a height of the box that a part can be taken of. That of a cell is the height of its row.</summary>
    private bool HasHeight => _box.Height != CssConstants.Auto || _box.Display == CssConstants.TableCell
        || _box is { Position: CssConstants.Absolute or CssConstants.Fixed, Top: not CssConstants.Auto, Bottom: not CssConstants.Auto };

    /// <summary>
    /// A float is in the line with the text around it. One that is as high as a part of the box would have no height there. So it is in front of
    /// that line, in the box itself.
    /// </summary>
    private void PlaceFloat(CssBox box)
    {
        if (_isLineOver)
            EndLine();
        if (!box.Height.Contains('%') || !HasHeight)
        {
            box.ParentBox = InLine();
            return;
        }

        box.ParentBox = _box;
        if (_line is null)
            return;

        _box.Boxes.Remove(box);
        var boxes = _box.Boxes.Contains(_line) ? _box.Boxes : _placed;
        boxes.Insert(boxes.LastIndexOf(_line), box);
    }

    /// <summary>
    /// A <c>&lt;br&gt;</c> ends the line before it. If there is none it makes an empty one, and has been given its height for
    /// that.
    /// </summary>
    private void PlaceLineBreak(CssBox lineBreak)
    {
        EndLine();
        lineBreak.ParentBox = _box;
        _hasBegun = true;
        _isBesideBlock = false;
    }

    private void PlaceWaiting(CssBox parent)
    {
        foreach (var box in _waiting)
            box.ParentBox = parent;
        _waiting.Clear();
    }

    /// <summary>
    /// Whether a block stands in copies of the elements around it. Layout takes a percentage of the height of the box around the
    /// block. None of the copies has a height, so where the broken box has one, the block stands in that itself.
    /// </summary>
    private bool HasCopiesAround(CssBox block) => !block.Height.Contains('%') || _box.Height == CssConstants.Auto;

    /// <summary>A block goes behind the last line, into a copy of each of the elements around it.</summary>
    private void PlaceBlock(CssBox block)
    {
        _ended.Clear();
        var parent = _box;
        if (HasCopiesAround(block))
        {
            foreach (var inline in _around)
            {
                parent = CopyOf(inline.Box, parent, isWhole: false, isNamed: !inline.IsBody);
                Blockify(parent);
                inline.Frame?.Add(parent);
            }
        }
        else
        {
            _around.ForEach(inline => inline.Frame?.Add(block));
        }

        block.ParentBox = parent;
        _hasBegun = _isBehindBlock = true;
        _isBesideBlock = _around.Count == 0;

        // It is out of the positioned box that contains it, and this is how layout finds that.
        if (_around.FindLast(static inline => inline.IsPositioned) is { } container)
            block.SplitPositionedAncestor ??= container.Box;
    }

    /// <summary>The box for what is inline: the last line, or the innermost of the copies in it.</summary>
    /// <param name="isNamed">Whether the copies that are made for it are found as the element.</param>
    private CssBox InLine(bool isNamed = true)
    {
        if (_line is null)
        {
            _line = CssBoxHelper.CreateBlock(_box, _baseUrl);
            _isBehindBlock = false;
            if (_hasBegun)
                _line.TextIndent = "0";
            _hasBegun = true;
            PlaceWaiting(_line);
            foreach (var (box, frame) in _ended)
                frame.Add(CopyOf(box, _line, isWhole: false, isNamed: false));
            _ended.Clear();
        }

        var parent = _line;
        foreach (var inline in _around)
        {
            if (inline.InLine is null)
            {
                inline.InLine = CopyOf(inline.Box, parent, isWhole: true, isNamed || inline.IsBody);
                inline.Frame?.Add(inline.InLine);
                if (inline.HadLine)
                    CutOff(inline.InLine, left: !inline.IsRightToLeft);
                inline.HadLine = true;
            }

            parent = inline.InLine;
        }

        return parent;
    }

    /// <summary>
    /// Ends the line. Every element has a copy in a line before its first block, even if that is empty: it has the beginning of
    /// the frame, and is where a box positioned in the element is placed from. But the element is looked up by the copies around
    /// the block, as the empty one has no size. Only an inline <c>&lt;body&gt;</c> is not.
    /// </summary>
    private void EndLine(CssBox? before = null)
    {
        PlaceWaiting(_box);
        var begun = _around.FindAll(static inline => !inline.HadLine);
        bool isEmptyBeforeBlock = _line is null && before is not null;
        if (begun.Count > 0)
            InLine(isNamed: before is null || !HasCopiesAround(before));

        // There is nothing in these that an outline could go around.
        foreach (var inline in begun)
        {
            var piece = inline.InLine!;
            piece.OutlineStyle = CssConstants.None;
            if (!isEmptyBeforeBlock || inline.IsBody || inline.Frame is not null)
                continue;

            CutOff(piece, left: true);
            CutOff(piece, left: false);
            piece.BorderTopStyle = piece.BorderBottomStyle = CssConstants.None;
            piece.PaddingTop = piece.PaddingBottom = "0";
            piece.BackgroundColor = "transparent";
            piece.BackgroundImage = CssConstants.None;
        }

        (_line, _isLineOver) = (null, false);
        foreach (var inline in _around)
        {
            (inline.Last, inline.InLine) = (inline.InLine, null);

            // It goes on after a block, but may end with a <br>.
            if (before is not null)
                inline.CutOffLast();
        }
    }

    /// <summary>
    /// A copy of an inline element's box: a whole one for a line, or one for a block in the element. That has none of the
    /// element's frame, but all that holds for everything in it.
    /// </summary>
    /// <param name="isNamed">Whether the copy is found as the element.</param>
    private CssBox CopyOf(CssBox inline, CssBox parent, bool isWhole, bool isNamed)
    {
        var copy = isNamed && inline.HtmlTag is { } tag ? new BrokenInlineBox(parent, tag, _baseUrl, inline.SourceElement) : CssBoxHelper.CreateBox(parent, _baseUrl);
        copy.InheritStyle(inline, isWhole);
        (copy.Opacity, copy.Filter, copy.MixBlendMode, copy.WillChange) = (inline.Opacity, inline.Filter, inline.MixBlendMode, inline.WillChange);
        (copy.Position, copy.ZIndex) = (inline.Position, inline.ZIndex);
        (copy.Top, copy.Right, copy.Bottom, copy.Left) = (inline.Top, inline.Right, inline.Bottom, inline.Left);

        // An automatic outline goes around the block as well, and any outline has the corners of the element on all lines.
        (copy.OutlineStyle, copy.OutlineWidth, copy.OutlineColor, copy.OutlineOffset) = (inline.OutlineStyle, inline.OutlineWidth, inline.OutlineColor, inline.OutlineOffset);
        (copy.CornerNwRadius, copy.CornerNeRadius, copy.CornerSeRadius, copy.CornerSwRadius) = (inline.CornerNwRadius, inline.CornerNeRadius, inline.CornerSeRadius, inline.CornerSwRadius);

        // Layout has to know that they belong together: they contain what is positioned in them, and stick, as one.
        if (inline.Position is CssConstants.Relative or "sticky")
            inline.AddSplitFragment(copy);
        return copy;
    }

    /// <summary>Takes the frame off one side of a copy, where the element goes on in another one.</summary>
    private static void CutOff(CssBox copy, bool left)
    {
        if (left)
        {
            copy.MarginLeft = copy.PaddingLeft = copy.CornerNwRadius = copy.CornerSwRadius = "0";
            copy.BorderLeftStyle = CssConstants.None;
        }
        else
        {
            copy.MarginRight = copy.PaddingRight = copy.CornerNeRadius = copy.CornerSeRadius = "0";
            copy.BorderRightStyle = CssConstants.None;
        }
    }

    /// <summary>An inline element while it is being broken.</summary>
    private sealed class BrokenInline(CssBox box, InlineFrame? frame)
    {
        /// <summary>Is told of the boxes that the element gets, if something is placed in it.</summary>
        public InlineFrame? Frame => frame;

        /// <summary>
        /// The box it had. It is not among the boxes of its parent any more, but still has that parent: layout places by
        /// both what is positioned in the element.
        /// </summary>
        public CssBox Box => box;

        public bool IsPositioned => box.IsPositioned;

        public bool IsRightToLeft => box.Direction == "rtl";

        /// <summary>Whether the page looks for it by its tag, to take the background from it. It is to find a whole copy.</summary>
        public bool IsBody => box.HtmlTag?.Name.Equals("body", StringComparison.OrdinalIgnoreCase) == true;

        /// <summary>Its copy in the line that is being filled.</summary>
        public CssBox? InLine { get; set; }

        /// <summary>Whether it has had a copy in a line, this one or another.</summary>
        public bool HadLine { get; set; }

        /// <summary>Its copy in the line before, as long as the element may end there.</summary>
        public CssBox? Last { get; set; }

        /// <summary>Takes the end of the frame off the last copy, as the element goes on.</summary>
        public void CutOffLast()
        {
            if (Last is { } piece)
                CutOff(piece, left: IsRightToLeft);
            Last = null;
        }
    }
}
