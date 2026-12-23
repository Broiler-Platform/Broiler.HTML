using System.Collections.Generic;
using Broiler.Layout;
using Broiler.Layout.Engine;
using Broiler.Layout.IR;

namespace Broiler.HTML.Orchestration.IR;

// What is outlined on a page. Split out of PaintPlan.cs, as it is not about the order.
internal sealed partial class PaintPlan
{
    private readonly Dictionary<Fragment, List<Fragment>> _outlined = [];
    private readonly Dictionary<HtmlTag, List<Fragment>> _outlinedInlineBoxes = [];
    private readonly HashSet<Fragment> _standIns = [];

    /// <summary>Whether there is any outline on the page.</summary>
    public bool HasOutlines => _outlined.Count > 0;

    /// <summary>
    /// What the outline of a box goes around: the box itself, or all parts of an inline box that a line break or a block in it has
    /// split. These have one in common, which is painted with the first of them. For the others, and for a box without an outline,
    /// there is nothing here.
    /// </summary>
    public IReadOnlyList<Fragment> OutlinedPartsOf(Fragment fragment) => _outlined.GetValueOrDefault(fragment) ?? [];

    /// <summary>
    /// Whether a box only stands for an inline box, around a block in it. That is on no line, and the inline box has no place there
    /// by itself.
    /// </summary>
    public bool IsStandIn(Fragment fragment) => _standIns.Contains(fragment);

    private void AddOutline(CssBox box, Fragment fragment)
    {
        bool isStandIn = box.IsBlockifiedInlineSplit;
        if (isStandIn)
            _standIns.Add(fragment);

        if (!PaintWalker.HasOutline(fragment.Style))
            return;

        if (box.HtmlTag is { } tag && (isStandIn || PaintWalker.IsInlineBox(fragment)))
        {
            if (_outlinedInlineBoxes.TryGetValue(tag, out var parts))
            {
                parts.Add(fragment);
                return;
            }

            _outlinedInlineBoxes.Add(tag, _outlined[fragment] = [fragment]);
        }
        else
        {
            _outlined[fragment] = [fragment];
        }
    }
}
