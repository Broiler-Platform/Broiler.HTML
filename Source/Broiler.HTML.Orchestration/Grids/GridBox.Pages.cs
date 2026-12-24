using System;
using System.Linq;
using Broiler.Layout;

namespace Broiler.HTML.Orchestration.Grids;

// How the rows of a grid are spread over the pages of a document that is printed. Split out of GridBox.cs for size.
internal sealed partial class GridBox
{
    /// <summary>
    /// Sees to it that no line is cut in two by the end of a page. A row that fits on a page is on the next one as a whole. The items of a longer
    /// one are laid out once more where they are, and layout breaks them between two lines.
    /// </summary>
    /// <param name="rows">Where the rows begin and end. Those below a break are moved.</param>
    /// <returns>How much taller that makes the grid.</returns>
    private double BreakPages((double Start, double End)[] rows, Func<GridItem, double, double?, Area> areaOf, ILayoutEnvironment g)
    {
        double page = g.PageSize.Height, before = _grid.ClientTop - g.MarginTop, moved = 0;
        var (starting, ending) = (_items.ToLookup(static item => item.Rows.Start), _items.ToLookup(static item => item.Rows.End - 1));
        for (int i = 0; i < rows.Length; i++)
        {
            double top = rows[i].Start + moved, height = rows[i].End - rows[i].Start, onPage = (before + top) % page;
            bool isForced = starting[i].Any(static item => IsBreak(item.Box.BreakBefore)) || (i > 0 && ending[i - 1].Any(static item => IsBreak(item.Box.BreakAfter)));
            if (onPage > 0.01 && (isForced || (height <= page && onPage + height > page + 0.01)))
                (top, moved) = (top + page - onPage, moved + page - onPage);

            rows[i] = (top, top + height);
            foreach (var item in ending[i])
            {
                double start = rows[item.Rows.Start].Start, itemTop = (before + start + item.Margins.Top) % page;
                if (itemTop + item.OwnHeight <= page + 0.01)
                    continue;

                item.LaidOut = null;
                LayOut(item, areaOf(item, start, null), g);
                rows[i].End = Math.Max(rows[i].End, start + item.Margins.Down + item.OwnHeight);
            }

            moved += rows[i].End - top - height;
        }

        return moved;

        static bool IsBreak(string? value) => value?.Trim().ToLowerInvariant() is "page" or "always" or "left" or "right" or "recto" or "verso";
    }
}
