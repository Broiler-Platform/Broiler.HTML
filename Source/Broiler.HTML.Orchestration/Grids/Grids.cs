using System;
using System.Collections.Generic;
using Broiler.CSS;
using Broiler.Layout;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Grids;

/// <summary>Lays out the grids of a page. See <see cref="GridBox"/>.</summary>
internal static class Grids
{
    /// <summary>Lays out a page, with a <see cref="GridBox"/> in every grid for as long as that takes.</summary>
    public static void LayOut(CssBox root, ILayoutEnvironment environment)
    {
        var grids = new List<GridBox>();
        Open(root);
        try
        {
            root.PerformLayout(environment);
            foreach (var grid in grids)
                grid.Centre();
        }
        finally
        {
            foreach (var grid in grids)
                grid.Close();
        }

        void Open(CssBox box)
        {
            var children = box.Boxes;
            if (IsTaken(box))
            {
                var inside = new GridBox(box);
                grids.Add(inside);
                foreach (var child in children)
                {
                    if (child != inside)
                        Open(child);
                }

                children = inside.Boxes;
            }

            foreach (var child in children)
                Open(child);
        }
    }

    /// <summary>
    /// Whether a grid is one that is laid out here. Layout has those whose tracks are those of the grid around them, and those with vertical text.
    /// </summary>
    private static bool IsTaken(CssBox box) =>
        box.Display is "grid" or "inline-grid" && !HasOtherTracks(box) && !IsVertical(box) && !box.Boxes.Exists(static child => HasOtherTracks(child) || IsVertical(child));

    private static bool IsVertical(CssBox box) => CssWritingMode.IsVertical(box.WritingMode);

    private static bool HasOtherTracks(CssBox box) =>
        box.Display is "grid" or "inline-grid" && (IsOther(box.GridTemplateColumns) || IsOther(box.GridTemplateRows));

    private static bool IsOther(string? tracks) => tracks?.TrimStart() is { } text
        && (text.StartsWith("subgrid", StringComparison.OrdinalIgnoreCase) || text.StartsWith("masonry", StringComparison.OrdinalIgnoreCase));
}
