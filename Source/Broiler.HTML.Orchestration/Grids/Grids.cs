using System;
using System.Collections.Generic;
using Broiler.CSS;
using Broiler.HTML.Dom;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Grids;

/// <summary>Lays out the grids of a page. See <see cref="GridBox"/>.</summary>
internal static class Grids
{
    private const string Stretch = "stretch";

    /// <summary>Lays out a page, with a <see cref="GridBox"/> in every grid for as long as that takes.</summary>
    public static void LayOut(CssBox root, HtmlLayoutEnvironment environment)
    {
        // Those around another one are before that.
        var grids = new List<GridBox>();
        var stretched = new List<CssBox>();
        Open(root);
        try
        {
            root.PerformLayout(environment);

            // Layout makes the items of a flex box as tall as that when it has laid them out.
            foreach (var grid in grids)
                grid.FitHeight(environment);
            foreach (var grid in grids)
                grid.Centre();
        }
        finally
        {
            environment.IsWithoutPages = false;
            foreach (var grid in grids)
                grid.Close();
            foreach (var box in stretched)
                box.Width = CssConstants.Auto;
        }

        void Open(CssBox box)
        {
            var children = box.Boxes;
            if (IsTaken(box))
            {
                StretchAround(box);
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

        void StretchAround(CssBox grid)
        {
            // Layout knows the shape of a box only if that has a width.
            if (grid.Display == "grid" && !string.IsNullOrEmpty(grid.AspectRatio) && grid.AspectRatio != CssConstants.Auto && GridItem.IsAuto(grid.Height) && IsBlock(grid))
                Widen(grid);

            // It finds how tall a column of flex items is before they are as wide as that. A grid with as many columns as there is room for
            // is not so tall any more then.
            if (grid.GridTemplateColumns?.Contains("auto-fi", StringComparison.OrdinalIgnoreCase) != true && !GridItem.IsPart(grid.GridTemplateColumns))
                return;

            for (var box = grid; box.ParentBox is { } around; box = around)
            {
                if (IsStretchedInColumn(box, around))
                    Widen(box);
            }
        }

        void Widen(CssBox box)
        {
            if (!GridItem.IsAuto(box.Width))
                return;

            box.Width = Stretch;
            stretched.Add(box);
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

    private static bool IsInFlow(CssBox box) => box.Float == CssConstants.None && box.Position is not (CssConstants.Absolute or CssConstants.Fixed);

    /// <summary>Whether a box is below the one before it, and as wide as what is around it.</summary>
    private static bool IsBlock(CssBox box) => IsInFlow(box) && box.ParentBox?.Display is CssConstants.Block or "flow-root" or CssConstants.ListItem;

    /// <summary>Whether a box is an item in a column of flex items, and gets as wide as that.</summary>
    private static bool IsStretchedInColumn(CssBox box, CssBox around) =>
        around.Display is "flex" or "inline-flex" && !around.IsRowFlexContainer() && IsInFlow(box) && !IsVertical(around)
        && !box.IsSpecifiedMarginLeftAuto && !box.IsSpecifiedMarginRightAuto && GridAlignment.Of(box.AlignSelf, around.AlignItems).IsStretch;
}
