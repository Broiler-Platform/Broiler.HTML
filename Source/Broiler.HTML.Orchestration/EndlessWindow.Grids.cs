using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration;

// The rows of grids, and the boxes in a column. Split out of EndlessWindow.cs for size.
//
// Some rows share what is left of the height of a grid: minmax(0, 1fr). If that has no height any more, they are as tall as what
// is in them in browsers, but layout makes them as low as they may be. It can go by what is in them, too, but then it does not
// lay a grid out in columns if a line in one of these would be longer than the column. So a grid is laid out with low rows first,
// which shows how wide everything in it is. That is held then, and the rows go by what is in them.
internal sealed partial class EndlessWindow
{
    private static readonly Property
        Width = new(static box => box.Width, static (box, value) => box.Width = value),
        MinWidth = new(static box => box.MinWidth, static (box, value) => box.MinWidth = value),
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
            bool isOnlyOne = HasOneSharingRow(grid);
            Change(grid, GridTemplateRows, RowsThatCount(grid, grid.GridTemplateRows, isOnlyOne));
            Change(grid, GridAutoRows, RowsThatCount(grid, grid.GridAutoRows, isOnlyOne));
            HoldWidths(grid);
            _place = null;
        }

        return isAny;
    }

    /// <summary>Gives the boxes in a grid the width that they have got, if they would be too wide for their column otherwise.</summary>
    private void HoldWidths(CssBox grid)
    {
        bool isAny = false;
        foreach (var box in grid.Boxes.Where(MayGetWider))
        {
            // Layout adds the padding to the width that is given when it asks how wide a box would be, whatever that includes.
            isAny = true;
            Change(box, Width, Pixels(Math.Max(0, box.Size.Width - SidesOf(box))));
            if (IsBorderBox(box))
                Change(box, MinWidth, Pixels(box.Size.Width));
        }

        // The grid itself may be as wide as what is in it.
        if (isAny && (Given(grid.Width) is not { } width || width.Contains('%')))
            Change(grid, Width, Pixels(grid.Size.Width - (IsBorderBox(grid) ? 0 : SidesOf(grid))));
    }

    /// <summary>The borders and the padding beside the content of a box.</summary>
    private static double SidesOf(CssBox box) =>
        box.ActualBorderLeftWidth + box.ActualPaddingLeft + box.ActualPaddingRight + box.ActualBorderRightWidth;

    /// <summary>Whether a box in a grid would be wider if its column did not hold it: it has a line in it that is broken there.</summary>
    private static bool MayGetWider(CssBox box)
    {
        if (box.Display == CssConstants.None || box.Position is CssConstants.Absolute or CssConstants.Fixed
            || IsVertical(box) || IsPicture(box))
        {
            return false;
        }

        double most;
        if (box.Width?.Contains('%') == true)
            box.GetContentMinMaxWidth(out _, out most);
        else
            box.GetMinMaxWidth(out _, out most);
        return most > box.Size.Width + 0.5;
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

    /// <summary>
    /// The rows of a grid, with those as tall as what is in them that would share a height. A single one keeps its share: it takes
    /// what the others leave of a least height that the page gives. Several would all be as tall as the tallest of them.
    /// </summary>
    private static string RowsThatCount(CssBox grid, string rows, bool isOnlyOne) => SharingRows().Replace(rows ?? string.Empty, match =>
        LengthOf(grid, match.Groups["least"].Value) > 0 ? $"minmax({match.Groups["least"].Value}, auto)"
            : isOnlyOne ? match.Groups["share"].Value : CssConstants.Auto);

    /// <summary>Whether a grid has no more than one row that shares its height. A row that is repeated or added counts for several.</summary>
    private static bool HasOneSharingRow(CssBox grid) =>
        grid.GridTemplateRows is { } rows && SharingRows().Count(rows) == 1 && !rows.Contains("repeat(", StringComparison.OrdinalIgnoreCase)
        && !SharingRows().IsMatch(grid.GridAutoRows ?? string.Empty);

    /// <summary>Whether layout makes the boxes in a box as tall as that, or as the tallest of them.</summary>
    private static bool Stretches(CssBox box) =>
        box.Display is "flex" or "inline-flex" or "grid" or "inline-grid" || box.Display?.Contains("table", StringComparison.Ordinal) == true;

    /// <summary>
    /// A row that gets a share of the height that is left, and has another least height than that of its content. A share of
    /// nothing is there to hide what is in the row.
    /// </summary>
    [GeneratedRegex(@"\bminmax\(\s*(?<least>[+-]?[\d.][\w.+-]*)\s*,\s*(?<share>(?![0.]+fr)[\d.]+(e[+-]?\d+)?fr)\s*\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SharingRows();
}
