using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Broiler.Layout.Engine;
using Broiler.Layout.IR;

namespace Broiler.HTML.Orchestration.IR;

/// <summary>
/// Where a row, a row group, a column or a column group of a table lies. Layout places the cells and gives none of
/// these a box, so their backgrounds had nowhere to show.
/// </summary>
/// <param name="Box">All of it. Background images are sized and placed by this.</param>
/// <param name="Parts">
/// The cells that begin in it and can be seen. Its background shows behind these, and neither in the spacing between
/// them nor where the table has no cell (CSS 2.1 §17.5.1, §17.6.1). Cells that touch are one part, in whole pixels:
/// both would paint the pixel they share, and a see-through colour would show a line there.
/// </param>
internal sealed record TableTrack(RectangleF Box, IReadOnlyList<RectangleF> Parts)
{
    /// <remarks><see cref="Fragment"/> has no place for this. One there would be cleaner.</remarks>
    private static readonly ConditionalWeakTable<Fragment, TableTrack> Found = [];

    /// <summary>A cell that has a size, and the columns it takes. The last of them is the one before the end.</summary>
    private readonly record struct Cell(Fragment Fragment, int Column, int EndColumn)
    {
        public RectangleF Bounds => Fragment.Bounds;
    }

    /// <summary>A row, and which of all the cells begin in it. If none do, it has no height.</summary>
    private readonly record struct Row(Fragment Fragment, Fragment? Group, float Top, float Bottom, Range Cells)
    {
        public bool HasCells => Bottom > Top;
    }

    /// <summary>Where <paramref name="fragment"/> lies, if it is such a part of a table and has anything to show.</summary>
    public static TableTrack? Of(Fragment fragment) =>
        IsOne(fragment) && Found.TryGetValue(fragment, out var track) ? track : null;

    public static bool IsOne(Fragment fragment) => fragment.Style.Display
        is "table-row" or "table-row-group" or "table-header-group" or "table-footer-group" or "table-column" or "table-column-group";

    /// <summary>
    /// Finds out where those that have anything to show lie, for all tables in <paramref name="tree"/>, which has just
    /// been built from <paramref name="root"/>.
    /// </summary>
    public static void FindAll(CssBox root, Fragment tree)
    {
        FindBelow(root, tree);

        // In print, fixed boxes appear on every page. After the fragments of the root's boxes come those for the second
        // and all further pages, first of one such box, then of the next.
        var repeated = tree.Children.Skip(root.Boxes.Count(HasFragment)).ToList();
        if (repeated.Count > 0 && FixedBoxesIn(root).ToList() is { Count: > 0 } boxes)
        {
            for (int i = 0; i < repeated.Count; i++)
                FindBelow(boxes[(int)((long)i * boxes.Count / repeated.Count)], repeated[i]);
        }

        static IEnumerable<CssBox> FixedBoxesIn(CssBox box) => box.Boxes.SelectMany(static child =>
            child.Position != "fixed" ? FixedBoxesIn(child) : child.Display != "none" && HasFragment(child) ? [child] : []);
    }

    private static void FindBelow(CssBox box, Fragment fragment)
    {
        if (fragment.Style.Display is "table" or "inline-table")
            FindIn(box, fragment);

        // As ChildrenOf, but without allocating anything for each box on the page.
        int next = 0;
        foreach (var child in box.Boxes)
        {
            if (HasFragment(child) && next < fragment.Children.Count)
                FindBelow(child, fragment.Children[next++]);
        }
    }

    private static void FindIn(CssBox table, Fragment tableFragment)
    {
        var rowsOf = new List<(CssBox Box, Fragment Fragment, Fragment? Group)>();
        var columns = new List<(Fragment Fragment, int First, int Count)>();
        int columnCount = 0;
        foreach (var (box, fragment) in ChildrenOf(table, tableFragment))
        {
            switch (fragment.Style.Display)
            {
                case "table-row":
                    rowsOf.Add((box, fragment, null));
                    break;
                case "table-row-group" or "table-header-group" or "table-footer-group":
                    foreach (var (rowBox, row) in ChildrenOf(box, fragment))
                    {
                        if (row.Style.Display == "table-row")
                            rowsOf.Add((rowBox, row, fragment));
                    }

                    break;
                case "table-column":
                    AddColumns(box, fragment);
                    break;
                case "table-column-group":
                    int first = columnCount;
                    foreach (var (columnBox, column) in ChildrenOf(box, fragment))
                    {
                        if (column.Style.Display == "table-column")
                            AddColumns(columnBox, column);
                    }

                    if (columnCount == first)
                        AddColumns(box, fragment);
                    else
                        columns.Add((fragment, first, columnCount - first));
                    break;
            }
        }

        if (!rowsOf.Exists(static row => NeedsBox(row.Fragment) || (row.Group is { } group && NeedsBox(group)))
            && !columns.Exists(static column => NeedsBox(column.Fragment)))
        {
            return;
        }

        var cells = new List<Cell>();
        var rows = PlaceRows(rowsOf, cells);
        if (cells.Count == 0)
            return;

        // Rows are as wide as the table, also where they have no cells, and columns as tall.
        float left = cells.Min(static cell => cell.Bounds.Left), right = cells.Max(static cell => cell.Bounds.Right);
        AddRows(rows, cells, left, right);
        AddColumnsOf(columns, cells, rows.Find(static row => row.HasCells).Top, rows.FindLast(static row => row.HasCells).Bottom);

        void AddColumns(CssBox box, Fragment fragment)
        {
            int count = HtmlTableSpans.ParseColSpan(box.GetAttribute("span"));
            columns.Add((fragment, columnCount, count));
            columnCount += count;
        }
    }

    /// <summary>Lists the cells of a table, row by row, and settles which columns each takes and how tall the rows are.</summary>
    private static List<Row> PlaceRows(List<(CssBox Box, Fragment Fragment, Fragment? Group)> rowsOf, List<Cell> cells)
    {
        // For how many rows, from the present one on, each column is taken by a cell that began further up.
        var taken = new List<int>();
        var rows = new List<Row>(rowsOf.Count);
        for (int i = 0; i < rowsOf.Count; i++)
        {
            var (rowBox, row, group) = rowsOf[i];
            if (i > 0 && !ReferenceEquals(group, rowsOf[i - 1].Group))
                taken.Clear(); // No cell reaches into the next row group.

            int firstCell = cells.Count, column = 0;
            float top = float.MaxValue, bottom = float.MinValue, nearest = float.MaxValue;
            foreach (var (box, cell) in ChildrenOf(rowBox, row))
            {
                if (cell.Style.Display != "table-cell")
                    continue;

                while (column < taken.Count && taken[column] > 0)
                    column++;

                int end = column + HtmlTableSpans.GetColSpan(box), down = HtmlTableSpans.GetRowSpan(box);
                while (taken.Count < end)
                    taken.Add(0);
                for (int k = column; k < end; k++)
                    taken[k] = down;

                if (cell.Bounds is { Width: > 0, Height: > 0 } bounds)
                {
                    // A row ends with those of its cells that do not reach into the next.
                    top = Math.Min(top, bounds.Top);
                    bottom = Math.Max(bottom, down == 1 ? bounds.Bottom : float.MinValue);
                    nearest = Math.Min(nearest, bounds.Bottom);
                    cells.Add(new Cell(cell, column, end));
                }

                column = end;
            }

            for (int k = 0; k < taken.Count; k++)
                taken[k] = Math.Max(0, taken[k] - 1);

            rows.Add(new Row(row, group, top, bottom > top ? bottom : nearest, firstCell..cells.Count));
        }

        return rows;
    }

    private static void AddRows(List<Row> rows, List<Cell> cells, float left, float right)
    {
        var all = CollectionsMarshal.AsSpan(cells);
        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (row.HasCells && NeedsBox(row.Fragment))
                Add(row.Fragment, RectangleF.FromLTRB(left, row.Top, right, row.Bottom), all[row.Cells]);

            // The rows of a group follow each other, and the first of them stands for it.
            if (row.Group is not { } group || (i > 0 && ReferenceEquals(rows[i - 1].Group, group)) || !NeedsBox(group))
                continue;

            var (top, bottom) = (float.MaxValue, float.MinValue);
            int end = i;
            for (; end < rows.Count && ReferenceEquals(rows[end].Group, group); end++)
            {
                if (rows[end].HasCells)
                    (top, bottom) = (Math.Min(top, rows[end].Top), Math.Max(bottom, rows[end].Bottom));
            }

            if (bottom > top)
                Add(group, RectangleF.FromLTRB(left, top, right, bottom), all[row.Cells.Start..rows[end - 1].Cells.End]);
        }
    }

    private static void AddColumnsOf(List<(Fragment Fragment, int First, int Count)> columns, List<Cell> cells, float top, float bottom)
    {
        if (!columns.Exists(static column => NeedsBox(column.Fragment)))
            return;

        var beginningIn = cells.ToLookup(static cell => cell.Column);
        var endingBefore = cells.ToLookup(static cell => cell.EndColumn);
        int count = cells.Max(static cell => cell.EndColumn);
        foreach (var (fragment, first, span) in columns)
        {
            int end = Math.Min(first + span, count);
            if (first >= end || !NeedsBox(fragment))
                continue;

            var own = Enumerable.Range(first, end - first).SelectMany(column => beginningIn[column]).ToArray();
            if (own.Length == 0)
                continue;

            float left = own.Min(static cell => cell.Bounds.Left);
            float right = endingBefore[end].Select(static cell => cell.Bounds.Right).DefaultIfEmpty(own.Max(static cell => cell.Bounds.Right)).Max();
            Add(fragment, RectangleF.FromLTRB(left, top, right, bottom), own);
        }
    }

    private static void Add(Fragment fragment, RectangleF box, ReadOnlySpan<Cell> cells)
    {
        var parts = new List<RectangleF>();
        foreach (var cell in cells)
        {
            if (cell.Fragment.Style.Visibility != "visible")
                continue;

            // Cells join to a strip, and strips to a block.
            parts.Add(cell.Bounds);
            while (parts.Count > 1 && ShareASide(parts[^2], parts[^1]))
            {
                parts[^2] = RectangleF.Union(parts[^2], parts[^1]);
                parts.RemoveAt(parts.Count - 1);
            }
        }

        for (int i = 0; i < parts.Count; i++)
        {
            var part = parts[i];
            parts[i] = RectangleF.FromLTRB(MathF.Round(part.Left), MathF.Round(part.Top), MathF.Round(part.Right), MathF.Round(part.Bottom));
        }

        Found.AddOrUpdate(fragment, new TableTrack(box, parts));

        static bool ShareASide(RectangleF one, RectangleF other) =>
            (Meet(one.Top, other.Top) && Meet(one.Bottom, other.Bottom) && (Meet(one.Right, other.Left) || Meet(one.Left, other.Right)))
            || (Meet(one.Left, other.Left) && Meet(one.Right, other.Right) && (Meet(one.Bottom, other.Top) || Meet(one.Top, other.Bottom)));

        static bool Meet(float one, float other) => Math.Abs(one - other) < 0.01f;
    }

    /// <summary>Whether a box makes a difference to what is painted. For most rows and columns it does not.</summary>
    private static bool NeedsBox(Fragment fragment)
    {
        var style = fragment.Style;
        return PaintWalker.HasBackground(fragment)
            || IsSet(style.BoxShadow) || IsSet(style.OutlineStyle) || IsSet(style.Transform) || IsSet(style.ClipPath);

        static bool IsSet(string? value) => !string.IsNullOrEmpty(value) && !value.Equals("none", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The children of a box, each with its fragment.</summary>
    private static IEnumerable<(CssBox Box, Fragment Fragment)> ChildrenOf(CssBox box, Fragment fragment) =>
        box.Boxes.Where(HasFragment).Zip(fragment.Children);

    /// <summary>Whether <see cref="FragmentTreeBuilder"/> takes a box over.</summary>
    private static bool HasFragment(CssBox box) => !box.PositionHidden && !box.ClampedAway;
}
