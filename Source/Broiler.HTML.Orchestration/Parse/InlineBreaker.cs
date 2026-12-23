using System;
using System.Collections.Generic;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>
/// Breaks the inline boxes in a box around the blocks in them (CSS 2.1 §9.2.1.1). A block then has its place between
/// the lines that come before and after it.
/// </summary>
/// <remarks>
/// <para>
/// All that is in the box is gone through once, in its order: text goes into the last line, and a block behind it, whole.
/// It was done in steps before, which found the place of a part by its number among the others. Where that was wrong, a
/// block came after all that follows it, a card in a link was torn apart, and words were lost.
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

    /// <summary>The inline elements around what is being placed, from the outside in.</summary>
    private readonly List<BrokenInline> _around = [];

    /// <summary>The line that is being filled, or null after a block.</summary>
    private CssBox? _line;

    /// <summary>
    /// The floats after the last block, and hidden boxes. They are in the next line, if there is one before the next block: a cell
    /// is wide enough for both then. Without one they are in the box itself, as only then is an inline block as high as a float.
    /// </summary>
    private readonly List<CssBox> _waiting = [];

    private InlineBreaker(CssBox box, Uri baseUrl) => (_box, _baseUrl) = (box, baseUrl);

    /// <param name="box">A box with inline children, and blocks somewhere in them (<see cref="HoldsBrokenInlines"/>).</param>
    public static void Break(CssBox box, Uri baseUrl)
    {
        // With nothing beside the block, the element's own box can be the one around it.
        if (HasNothingButABlock(box))
            Blockify(box.Boxes[0]);
        else
        {
            var breaker = new InlineBreaker(box, baseUrl);
            breaker.PlaceAll(box);
            breaker.PlaceWaiting(box);
        }
    }

    /// <summary>Whether a block is all there is in a box, even if inline boxes lie around it, which have nothing else in them.</summary>
    private static bool HasNothingButABlock(CssBox box)
    {
        while (box.Boxes is [var only])
        {
            if (!only.IsInline)
                return true;
            box = only;
        }

        return false;
    }

    /// <summary>Whether there are inline boxes among the children of a box that have to be broken.</summary>
    public static bool HoldsBrokenInlines(CssBox box) => box.Boxes.Exists(static child => IsInFlow(child) && child.IsInline && IsBroken(child));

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
    /// Whether a box out of the flow is below the line it is in, as the block it was: nothing else says where it is.
    /// </summary>
    private static bool IsBelowLine(CssBox box) =>
        IsOutOfFlow(box) && !box.IsInline && box is { Display: not CssConstants.None, Top: CssConstants.Auto, Bottom: CssConstants.Auto };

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
            Place(child);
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
        else if (IsBelowLine(box))
        {
            // The line goes on around it.
            PlaceBlock(box);
        }
        else if (isInFlow && IsBroken(box))
        {
            _around.Add(new BrokenInline(box));
            PlaceAll(box);
            _around.RemoveAt(_around.Count - 1);
        }
        else if (_line is null && _around.Count == 0 && box.Float != CssConstants.None && !IsOutOfFlow(box))
        {
            _waiting.Add(box);
        }
        else
        {
            box.ParentBox = InLine();
        }
    }

    /// <summary>
    /// A <c>&lt;br&gt;</c> ends the line before it. If there is none it makes an empty one, and has been given its height for
    /// that.
    /// </summary>
    private void PlaceLineBreak(CssBox lineBreak)
    {
        EndLine();
        lineBreak.ParentBox = _box;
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
        var parent = _box;
        if (HasCopiesAround(block))
        {
            foreach (var inline in _around)
            {
                parent = CopyOf(inline.Box, parent, isWhole: false, isNamed: !inline.IsBody);
                Blockify(parent);
            }
        }

        block.ParentBox = parent;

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
            PlaceWaiting(_line);
        }

        var parent = _line;
        foreach (var inline in _around)
        {
            if (inline.InLine is null)
            {
                inline.InLine = CopyOf(inline.Box, parent, isWhole: true, isNamed || inline.IsBody);
                if (inline.HadLine)
                    CutOff(inline.InLine, left: !inline.IsRightToLeft);
                if (inline.IsPositioned)
                    inline.Box.AddSplitFragment(inline.InLine);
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
        if (begun.Count > 0)
            InLine(isNamed: before is null || !HasCopiesAround(before));

        // There is nothing in these that an outline could go around.
        foreach (var inline in begun)
            inline.InLine!.OutlineStyle = CssConstants.None;

        _line = null;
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
        var copy = CssBoxHelper.CreateBox(parent, _baseUrl, isNamed ? inline.HtmlTag : null);
        copy.InheritStyle(inline, isWhole);
        (copy.Opacity, copy.Filter, copy.MixBlendMode, copy.WillChange) = (inline.Opacity, inline.Filter, inline.MixBlendMode, inline.WillChange);
        (copy.Position, copy.ZIndex) = (inline.Position, inline.ZIndex);
        (copy.Top, copy.Right, copy.Bottom, copy.Left) = (inline.Top, inline.Right, inline.Bottom, inline.Left);

        // An automatic outline goes around the block as well, and any outline has the corners of the element on all lines.
        (copy.OutlineStyle, copy.OutlineWidth, copy.OutlineColor, copy.OutlineOffset) = (inline.OutlineStyle, inline.OutlineWidth, inline.OutlineColor, inline.OutlineOffset);
        (copy.CornerNwRadius, copy.CornerNeRadius, copy.CornerSeRadius, copy.CornerSwRadius) = (inline.CornerNwRadius, inline.CornerNeRadius, inline.CornerSeRadius, inline.CornerSwRadius);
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
    private sealed class BrokenInline(CssBox box)
    {
        /// <summary>
        /// The box it had. It is not among the boxes of its parent any more, but still has that parent: layout places by
        /// both what is positioned in the element.
        /// </summary>
        public CssBox Box => box;

        public bool IsPositioned => box.Position == CssConstants.Relative;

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
