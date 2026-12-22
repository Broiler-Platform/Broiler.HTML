using System.Collections.Generic;
using Broiler.Layout;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Parse;

/// <summary>What boxes do with content that overflows them.</summary>
internal static class OverflowDirections
{
    private const string Visible = "visible";

    /// <summary>
    /// Lays out a page. If layout knew of an item of a grid that it clips, it would put all items below each other in most
    /// grids. So it does not get to know until it is done.
    /// </summary>
    public static void LayOut(CssBox root, ILayoutEnvironment environment)
    {
        var items = new List<(CssBox Box, string Overflow)>();
        AddGridItemsIn(root);
        foreach (var (box, _) in items)
            box.Overflow = Visible;

        try
        {
            root.PerformLayout(environment);
        }
        finally
        {
            foreach (var (box, overflow) in items)
                box.Overflow = overflow;
        }

        void AddGridItemsIn(CssBox box)
        {
            foreach (var child in box.Boxes)
            {
                if (child.Overflow != Visible && ContainerOf(child)?.Display is "grid" or "inline-grid")
                    items.Add((child, child.Overflow));
                AddGridItemsIn(child);
            }
        }
    }

    /// <summary>The box that a box is an item of, if it is in the flow.</summary>
    private static CssBox? ContainerOf(CssBox box)
    {
        if (box.Position is "absolute" or "fixed")
            return null;

        var parent = box.ParentBox;
        while (parent?.Display == "contents")
            parent = parent.ParentBox;

        return parent;
    }
}
