using System;
using System.Collections.Generic;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>
/// The runs of text and other inline boxes between the blocks in a box. Each gets a block of its own (CSS 2.1 §9.2.1.1). A
/// <c>&lt;br&gt;</c> is one of the blocks here.
/// </summary>
/// <remarks>
/// <para>
/// A float is no block of the flow, and ends no run. It stands beside the line it comes to (§9.5), so it is in the block with the
/// text before it on that line, and the text after it goes on there. It ended the run before: that text began a new line, the
/// float went down with it, and the box was a line too tall.
/// </para>
/// <para>
/// Nor is a positioned box (§9.6.1). It is on none of the lines, but where it is among them says where it is on the page.
/// </para>
/// <para>
/// A hidden box, as that of a script, makes no box at all (§9.2.4), and ends no run either.
/// </para>
/// </remarks>
internal static class InlineRuns
{
    /// <summary>
    /// Whether a run keeps the positioned blocks among its text, as layout keeps them off the lines. Broiler.Layout up to
    /// 0.1.0-preview.28 ends the line at one, and does not find the place that it would have in the flow unless it is a block between
    /// two runs. A positioned image is a word on the line there.
    /// </summary>
    /// <remarks>With a later version this is always so, and can go.</remarks>
    public static bool KeepPositionedBlocks { get; } = KeepsPositionedBlocksOffLines();

    private static bool KeepsPositionedBlocksOffLines()
    {
        var anywhere = new Uri("about:blank");
        var box = new CssBox(null, null, anywhere) { Display = CssConstants.Block };
        _ = new CssBox(box, null, anywhere) { Display = CssConstants.Inline };
        _ = new CssBox(box, null, anywhere) { Display = CssConstants.Block, Position = CssConstants.Absolute };
        return LayoutBoxUtils.LaysOutOnLines(box);
    }

    /// <summary>Puts each run in a box into a block.</summary>
    public static void Wrap(CssBox box, Uri baseUrl)
    {
        // The corrected children are collected in a list of their own. A box that changes its
        // parent is searched for in the list it leaves, which was quadratic for a long list of
        // siblings; here that list is empty by then.
        var children = box.Boxes.ToArray();
        var corrected = new List<CssBox>(children.Length);
        CssBox? run = null;
        bool isAfterText = false, holdsText = false;
        foreach (var child in children)
        {
            // A float at the start of a line stays before the block with the text of that line. So does a positioned block that has
            // none of the text before it.
            bool isInRun = IsOutOfTheLines(child)
                ? run != null && (child.Display == CssConstants.None || isAfterText && !LosesHeight(child, box, run))
                : child.IsInline || run != null && holdsText && KeepPositionedBlocks && CssBoxHelper.IsOutOfFlowPositioned(child);
            if (!isInRun)
            {
                corrected.Add(child);
                run = null;
                continue;
            }

            if (run == null)
            {
                corrected.Add(run = CssBoxHelper.CreateBlock(box, baseUrl));
                box.Boxes.Clear();
                isAfterText = holdsText = false;
            }

            child.ParentBox = run;
            isAfterText = EndsInLine(child) ?? isAfterText;
            holdsText |= !IsOutOfTheLines(child) && !CssBoxHelper.IsOutOfFlowPositioned(child);
        }

        box.Boxes.Clear();
        box.Boxes.AddRange(corrected);
    }

    /// <summary>
    /// Whether a float has a height in percent of the box around the run, and would have none in the run. The block of the run is
    /// no box as far as a percentage is concerned (CSS 2.1 §9.2.1.1), but Broiler.Layout may take it from there, as 0.1.0-preview.28
    /// does. The float ends the run then, and is a line too low, as before.
    /// </summary>
    private static bool LosesHeight(CssBox child, CssBox box, CssBox run)
    {
        if (!child.Height.Contains('%') || box.Height == CssConstants.Auto || box.Height.Contains('%'))
            return false;

        child.ParentBox = run;
        bool losesHeight = child.HeightPercentageResolvesToAuto();
        child.ParentBox = box;
        return losesHeight;
    }

    /// <summary>
    /// Whether a box in a run ends with something on a line, and what comes after it goes on there. After a line break that
    /// <c>white-space</c> keeps, it does not. Null if nothing in the box is on a line, and it depends on what is before the box.
    /// </summary>
    /// <remarks>
    /// A <c>&lt;br&gt;</c> or a block in an inline element counts as well. The run is broken there later (<see cref="InlineBreaker"/>),
    /// and what comes after it is in the next one.
    /// </remarks>
    public static bool? EndsInLine(CssBox box)
    {
        if (IsOutOfTheLines(box) || CssBoxHelper.IsOutOfFlowPositioned(box))
            return null;

        if (box.Words.Count > 0)
            return !box.Words[^1].IsLineBreak;

        if (!box.IsInline || CssBoxHelper.IsAtomicInlineLevel(box.Display))
            return true;

        for (int i = box.Boxes.Count - 1; i >= 0; i--)
        {
            if (EndsInLine(box.Boxes[i]) is { } endsInLine)
                return endsInLine;
        }

        return null;
    }

    /// <summary>
    /// Whether an image floats in text: in an inline element, or with text before it on its line. An image that is a block gets
    /// another one around it, and there it would end the run, and break the element in two.
    /// </summary>
    public static bool IsFloatInText(CssBox image)
    {
        if (image.Float == CssConstants.None || CssBoxHelper.IsOutOfFlowPositioned(image) || image.ParentBox is not { } parent
            || HasShareOfContentWidth(image))
        {
            return false;
        }

        if (parent.Display == CssConstants.Inline)
            return true;

        for (int i = image.SiblingIndex - 1; i >= 0; i--)
        {
            if (EndsInLine(parent.Boxes[i]) is { } endsInLine)
                return endsInLine && parent.Boxes[i].IsInline;
        }

        return false;
    }

    /// <summary>
    /// Whether the width of an image is a percentage of that of a box which is as wide as its content. Broiler.Layout up to
    /// 0.1.0-preview.28 measures the content while such a box still has all the width there is, and takes the percentage of that. In
    /// a block of its own, the image has none of it yet.
    /// </summary>
    /// <remarks>With a later version, this only makes the text after the image begin a new line, and can go.</remarks>
    private static bool HasShareOfContentWidth(CssBox image)
    {
        if (!image.Width.Contains('%') && !image.MinWidth.Contains('%') && (!image.MaxWidth.Contains('%') || image.MaxWidth == "100%"))
            return false;

        var box = image.ContainingBlock;
        return box.Width == CssConstants.Auto
            ? box.Float != CssConstants.None || CssBoxHelper.IsOutOfFlowPositioned(box)
            : box.Width.EndsWith("-content", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Wraps the runs in every box with a floated image in its text, also where there is no block between them, and in those that
    /// are left to layout otherwise: an inline block, and all that is in a flex or grid container.
    /// </summary>
    /// <remarks>
    /// The text beside such an image has always been in blocks of its own, because the image was in one, and has to stay there.
    /// Broiler.Layout up to 0.1.0-preview.28 has two faults with a float beside other text: the lines after a <c>&lt;br&gt;</c> are
    /// under it if it is on the left, and if it does not fit on the last line of a box with a height, it is at the bottom of the
    /// box, and not below that line.
    /// </remarks>
    public static void WrapBesideImages(CssBox box, Uri baseUrl)
    {
        foreach (var child in box.Boxes)
            WrapBesideImages(child, baseUrl);

        if (box.Display is CssConstants.Block or CssConstants.InlineBlock or CssConstants.ListItem or CssConstants.TableCell
                or CssConstants.TableCaption or "flow-root"
            && HoldsFloatedImage(box))
        {
            Wrap(box, baseUrl);
        }
    }

    private static bool HoldsFloatedImage(CssBox box) =>
        box.Boxes.Exists(static child => child is CssBoxImage
            ? child.Float != CssConstants.None && child.Display != CssConstants.None
            : child.Display == CssConstants.Inline && HoldsFloatedImage(child));

    /// <summary>
    /// Whether the white space at <paramref name="index"/> is all that parts the words on both sides of it, where a float or a
    /// hidden box is beside it. The two words would be one without it, as neither of those is on a line.
    /// </summary>
    public static bool PartsWords(CssBox box, int index) => FindsWord(box, index, step: -1) && FindsWord(box, index, step: 1);

    /// <summary>
    /// Whether the white space at <paramref name="index"/> is between two inline-level boxes, or between one and an end of the inline
    /// box it is in, or alone in that, with nothing else but positioned blocks beside it. These are on no line, and it is there without
    /// them: after a space, the line breaks after it, and leaves the padding of the inline box that it begins behind.
    /// </summary>
    /// <remarks>
    /// Not where it does not wrap. Layout takes the white space for something on the line there, and what comes after it would stay
    /// on that line, however long it is.
    /// </remarks>
    public static bool IsBesideInlines(CssBox box, int index)
    {
        if (!KeepPositionedBlocks || box.Boxes[index].WhiteSpace == CssConstants.NoWrap)
            return false;

        CssBox before = NextInText(box, index, step: -1) ?? box, after = NextInText(box, index, step: 1) ?? box;
        return before.IsInline && after.IsInline;
    }

    /// <summary>What comes after <paramref name="index"/> in one direction, past the positioned blocks, or null for the end of the box.</summary>
    private static CssBox? NextInText(CssBox box, int index, int step)
    {
        for (int i = index + step; i >= 0 && i < box.Boxes.Count; i += step)
        {
            if (box.Boxes[i] is not ({ IsInline: false, Display: not CssConstants.None } next) || !CssBoxHelper.IsOutOfFlowPositioned(next))
                return box.Boxes[i];
        }

        return null;
    }

    /// <summary>
    /// Whether the text goes on with a word from <paramref name="index"/> in one direction, also outside of the inline boxes that
    /// end there. If it is white space, that does for both (CSS Text 3 §4.1.1), and at the end of a line there is none.
    /// </summary>
    private static bool FindsWord(CssBox box, int index, int step)
    {
        while (true)
        {
            for (int i = index + step; i >= 0 && i < box.Boxes.Count; i += step)
            {
                if (StartsWithWord(box.Boxes[i], step) is { } isWord)
                    return isWord;
            }

            if (box.Display != CssConstants.Inline || CssBoxHelper.IsOutOfFlowPositioned(box) || box.ParentBox is not { } parent)
                return false;

            index = box.SiblingIndex;
            box = parent;
        }
    }

    /// <summary>
    /// Whether a word, or what stands on a line like one, is the first thing in a box in one direction, and not white space that
    /// collapses, nor a block. Null if nothing in the box is on a line.
    /// </summary>
    private static bool? StartsWithWord(CssBox box, int step)
    {
        if (IsOutOfTheLines(box))
            return null;

        if (!box.Text.IsEmpty)
        {
            char character = box.Text.Span[step > 0 ? 0 : ^1];
            return !char.IsWhiteSpace(character) || character == '\u00a0' || box.WhiteSpace is CssConstants.Pre or CssConstants.PreWrap;
        }

        if (CssBoxHelper.IsOutOfFlowPositioned(box))
            return null;

        if (!box.IsInline)
            return false;

        if (box.Words.Count > 0 || CssBoxHelper.IsAtomicInlineLevel(box.Display))
            return true;

        for (int i = step > 0 ? 0 : box.Boxes.Count - 1; i >= 0 && i < box.Boxes.Count; i += step)
        {
            if (StartsWithWord(box.Boxes[i], step) is { } isWord)
                return isWord;
        }

        return null;
    }

    /// <summary>Whether a box is neither on a line nor a block between two: a float, or a hidden box.</summary>
    private static bool IsOutOfTheLines(CssBox box) => box.Display == CssConstants.None || box.Float != CssConstants.None;
}
