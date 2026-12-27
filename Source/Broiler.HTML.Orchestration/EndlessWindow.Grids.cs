using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration;

// The rows of grids, and the boxes in a column. Split out of EndlessWindow.cs for size.
//
// Some rows share what is left of the height of a grid: minmax(0, 1fr). If that has no height any more, browsers make all of them as
// tall as the tallest. That would leave a lot of room below the others, so each of them goes by what is in it.
internal sealed partial class EndlessWindow
{
    private static readonly Property
        FlexBasis = new(static box => box.FlexBasis, static (box, value) => box.FlexBasis = value),
        GridTemplateRows = new(static box => box.GridTemplateRows, static (box, value) => box.GridTemplateRows = value),
        GridAutoRows = new(static box => box.GridAutoRows, static (box, value) => box.GridAutoRows = value);

    /// <summary>The grids with rows that share a height, each with the placed box that it is in.</summary>
    private readonly List<(CssBox Grid, PlacedBox? Place)> _sharing = [];

    /// <summary>Lets the rows of a grid and the boxes in a column be as tall as their content if they go by the window.</summary>
    private void TakeTracks(CssBox box)
    {
        if (GoesByWindow(box.GridTemplateRows))
            Change(box, GridTemplateRows, RowsOfContent(box.GridTemplateRows));
        if (GoesByWindow(box.GridAutoRows))
            Change(box, GridAutoRows, RowsOfContent(box.GridAutoRows));
        if (GoesByWindow(box.FlexBasis) && IsInColumn(box))
            Change(box, FlexBasis, CssConstants.Auto);

        if (box.Display is "grid" or "inline-grid" && !IsVertical(box)
            && (SharingRows().IsMatch(box.GridTemplateRows ?? string.Empty) || SharingRows().IsMatch(box.GridAutoRows ?? string.Empty)))
        {
            _sharing.Add((box, _place));
        }
    }

    private string RowsOfContent(string rows)
    {
        rows = Calculations().Replace(rows, match => _lengths.IsMatch(match.Value) ? CssConstants.Auto : match.Value);
        return _lengths.Replace(rows, CssConstants.Auto).Replace("fit-content(auto)", CssConstants.Auto, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Has the rows of grids go by what is in them if they would share a height that has been taken, now that the page has been
    /// laid out.
    /// </summary>
    /// <returns>Whether the page has to be laid out again for that.</returns>
    private bool LetRowsCount()
    {
        bool isAny = false;
        foreach (var (grid, place) in _sharing)
        {
            if (!HasNothingToShare(grid))
                continue;

            isAny = true;
            _place = place;

            // A row that has nobody to share with still gets all that a least height of the grid leaves.
            bool isAlone = !SharingRows().IsMatch(grid.GridAutoRows ?? string.Empty) && grid.GridTemplateRows?.Contains("repeat(", StringComparison.OrdinalIgnoreCase) == false
                && SharingRows().Count(grid.GridTemplateRows) == 1;
            Change(grid, GridTemplateRows, RowsThatCount(grid, grid.GridTemplateRows ?? string.Empty, isAlone ? "1fr" : CssConstants.Auto));
            Change(grid, GridAutoRows, RowsThatCount(grid, grid.GridAutoRows ?? string.Empty, CssConstants.Auto));
            _place = null;
        }

        return isAny;
    }

    /// <summary>
    /// Whether the rows of a grid have no height to share, and what is in them would be lost for that: the page would not go on so
    /// far any more, as the grid is in a box that has lost its height, or is one.
    /// </summary>
    private bool HasNothingToShare(CssBox grid)
    {
        // The window has nothing to do with a height that the page gives, or with a part of one.
        var sized = grid;
        while (sized.ParentBox is not null && Given(sized.Height)?.Contains('%') == true)
            sized = ContainerOf(sized);
        if (Given(sized.Height) is not null)
            return false;

        for (CssBox? box = grid; box is not null; box = box.ParentBox)
        {
            if (IsTall(box) || box.MaxHeight == NoLimit)
                return true;
        }

        return false;
    }

    /// <summary>The box with a height from the window that another one gets, or a part of it. It is null if there is none.</summary>
    private CssBox? TallAround(CssBox box)
    {
        for (var around = box.ParentBox; around is not null && Fills(box, around); (box, around) = (around, around.ParentBox))
        {
            if (IsTall(around))
                return around;
        }

        return null;
    }

    /// <summary>Whether layout makes a box as tall as the one around it, or gives it a part of that height.</summary>
    private static bool Fills(CssBox box, CssBox around)
    {
        if (box.Position is CssConstants.Absolute or CssConstants.Fixed)
            return false;
        if (Given(box.Height) is { } height)
            return height.Contains('%');
        if (IsInColumn(box))
            return Grows(box);
        return Stretches(around) && around.Display != CssConstants.TableCell
            && (Given(box.AlignSelf) ?? around.AlignItems) is null or "" or CssConstants.Normal or "stretch";
    }

    private static string RowsThatCount(CssBox grid, string rows, string share) => SharingRows().Replace(rows, match =>
        match.Groups["least"] is { Success: true, Value: var least } && LengthOf(grid, least) > 0 ? $"minmax({least}, {share})" : share);

    /// <summary>Whether layout makes the boxes in a box as tall as that, or as the tallest of them.</summary>
    private static bool Stretches(CssBox box) =>
        box.Display is "flex" or "inline-flex" or "grid" or "inline-grid" || box.Display?.Contains("table", StringComparison.Ordinal) == true;

    /// <summary>
    /// A row that gets a share of the height that is left. A share of nothing is there to hide what is in the row.
    /// </summary>
    [GeneratedRegex(@"\bminmax\(\s*(?<least>[+-]?[\d.][\w.+-]*)\s*,\s*(?![0.]+fr)[\d.]+(e[+-]?\d+)?fr\s*\)|(?<![\w.,+-]\s*)(?![0.]+fr)[\d.]+(e[+-]?\d+)?fr\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SharingRows();
}
