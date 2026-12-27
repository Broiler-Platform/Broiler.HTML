using System;
using System.Collections.Generic;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>
/// Text that stands in a flex box or a grid without an element around it. It is one item, whatever line breaks are in it, and with a script in
/// the middle (CSS Flexbox 1 §4). Layout would make an item of each line, and one of the line break.
/// </summary>
internal static class LooseText
{
    /// <summary>Puts a block around each text of that kind.</summary>
    public static void Join(CssBox box)
    {
        if (LayoutTreeBuilder.HoldsItems(box) && box.Boxes.Exists(IsBetween))
        {
            var children = new List<CssBox>(box.Boxes);
            box.Boxes.Clear();
            for (int start = 0; start < children.Count;)
            {
                int end = start;
                while (end < children.Count && (IsText(children[end]) || IsBetween(children[end])))
                    end++;

                var run = children.GetRange(start, Math.Max(1, end - start));
                bool isItem = run.Count > 1 && run.Exists(static child => IsText(child) && !child.Text.Span.IsWhiteSpace());
                var place = box;
                if (isItem)
                {
                    place = CssBoxHelper.CreateBox(box, box.BaseUrl);
                    place.Display = CssConstants.Block;
                }

                foreach (var child in run)
                    child.ParentBox = place;
                start += run.Count;
            }
        }

        foreach (var child in box.Boxes)
            Join(child);
    }

    private static bool IsText(CssBox box) => box is { HtmlTag: null, Boxes.Count: 0, Text.IsEmpty: false } && box.Display != CssConstants.None;

    /// <summary>Whether text goes on after a box as if nothing was there, or in another line.</summary>
    private static bool IsBetween(CssBox box) =>
        box.HtmlTag is { } tag && (box.Display == CssConstants.None || box.IsBrElement || tag.Name.Equals("wbr", StringComparison.OrdinalIgnoreCase));
}
