using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration;

// The rows of grids, and the boxes in a column. Split out of EndlessWindow.cs for size.
//
// Some rows share what is left of the height of a grid: 1fr, or minmax(0, 1fr). If it has none, all of them are as tall as the
// tallest, in browsers and in layout. That is right for a grid that goes by its content in any window. One that would be as tall
// as the window does not, and the page would go on for several times as long as there is anything on it. So each row of that is as
// tall as what is in it, until the grid gets a height to share. A single one keeps its share: it is no taller than that by itself,
// and if a menu beside all the rows is, it gets what is left of the height of that, and not the header above it.
//
// Layout up to Broiler.Layout 0.1.0-preview.28 does not lay a grid out in columns if a line in a row that goes by its content would
// be longer than the column. So a grid is laid out with the rows of the page first, which shows how wide everything in it is. That
// is held then.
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

    /// <summary>Those of them that wait for a height to share, each with its rows as the page gives them.</summary>
    private readonly List<(CssBox Grid, PlacedBox? Place, string Rows, string AutoRows)> _waiting = [];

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
            && (HasSharingRows(box) || HasSeveralShares(box.GridTemplateRows, box.GridAutoRows)))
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
        // How tall a grid is may depend on the rows of another one that it is in. So all are looked at before any is changed.
        _waiting.AddRange(_sharing.Where(one => HasNothingToShare(one.Grid))
            .Select(static one => (one.Grid, one.Place, one.Grid.GridTemplateRows, one.Grid.GridAutoRows)));
        ShareOut();
        foreach (var (grid, place, _, _) in _waiting)
        {
            _place = place;
            HoldWidths(grid);
            _place = null;
        }

        return _waiting.Count > 0;
    }

    /// <summary>
    /// Has the rows of the grids that wait for a height share it if their grid has got one by now, and be as tall as what is in each
    /// of them if not. None is lower than that. A box that scrolls would be cut off otherwise.
    /// </summary>
    private void ShareOut()
    {
        foreach (var (grid, place, rows, autoRows) in _waiting.Where(static one => one.Place is not { IsLeft: true }))
        {
            bool hasHeight = HasHeight(grid), hasSeveral = HasSeveralShares(rows, autoRows);
            _place = place;
            Change(grid, GridTemplateRows, RowsNow(rows));
            Change(grid, GridAutoRows, RowsNow(autoRows));
            _place = null;

            string RowsNow(string rows) => hasHeight
                ? Shares().Replace(rows ?? string.Empty, "minmax(min-content, ${share})")
                : RowsThatCount(grid, rows, hasSeveral);
        }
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
    /// Whether the rows of a grid have no height to share, as that would be the one of the window, or a part of it, whatever is in the
    /// grid. One that has it for its least height only gets taller than a window that is too low for its content.
    /// </summary>
    private bool HasNothingToShare(CssBox grid)
    {
        // The window has nothing to do with a height that the page gives, or with a part of one.
        if (HasHeight(grid))
            return false;

        var box = grid;
        while (!_tall.ContainsKey(box))
        {
            if (box.ParentBox is not { } around || !Fills(box, around) || IsAsTallAsContent(box, around))
                return false;
            box = around;
        }

        return _tall[box].By is not { IsLeft: true };
    }

    /// <summary>Whether a box has a height, or a part of one.</summary>
    private static bool HasHeight(CssBox box)
    {
        while (box.ParentBox is not null && Given(box.Height)?.Contains('%') == true)
            box = ContainerOf(box);
        return Given(box.Height) is not null;
    }

    /// <summary>
    /// Whether a box that gets the height of the one around it, or a part of that, is as tall as its content at least. A box in a
    /// column or a grid is, unless the page lets it be lower, or cuts it off.
    /// </summary>
    private static bool IsAsTallAsContent(CssBox box, CssBox around)
    {
        if (Given(box.Height) is not null)
            return false;

        bool mayBeLower = box.IsMinHeightSpecified || box.Overflow is "hidden" or "auto" or "scroll";
        return around.Display switch
        {
            "flex" or "inline-flex" => IsInColumn(box) ? !mayBeLower : around.FlexWrap is "wrap" or "wrap-reverse",
            "grid" or "inline-grid" => !mayBeLower && !HasSharingRows(around),
            _ => true,
        };
    }

    /// <summary>Whether a grid has rows that share its height, and may be lower than what is in them.</summary>
    private static bool HasSharingRows(CssBox grid) =>
        SharingRows().IsMatch(grid.GridTemplateRows ?? string.Empty) || SharingRows().IsMatch(grid.GridAutoRows ?? string.Empty);

    /// <summary>Whether a grid may have several rows that share its height. How often some are repeated, only layout knows.</summary>
    private static bool HasSeveralShares(string? rows, string? autoRows)
    {
        rows ??= string.Empty;
        return Shares().IsMatch(autoRows ?? string.Empty)
            || Shares().Count(rows) >= (rows.Contains("repeat(", StringComparison.OrdinalIgnoreCase) ? 1 : 2);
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

    // Several rows not by their shares: without a height to share, all with one are as tall as the tallest of them (CSS Grid §12.7.1).
    private static string RowsThatCount(CssBox grid, string rows, bool hasSeveral)
    {
        rows = SharingRows().Replace(rows ?? string.Empty, match =>
        {
            string least = match.Groups["least"].Value, share = hasSeveral ? CssConstants.Auto : match.Groups["share"].Value;
            return LengthOf(grid, least) > 0 ? $"minmax({least}, {share})" : share;
        });
        return hasSeveral ? Shares().Replace(rows, CssConstants.Auto) : rows;
    }

    /// <summary>Whether layout makes the boxes in a box as tall as that, or as the tallest of them.</summary>
    private static bool Stretches(CssBox box) =>
        box.Display is "flex" or "inline-flex" or "grid" or "inline-grid" || box.Display?.Contains("table", StringComparison.Ordinal) == true;

    /// <summary>
    /// A row that gets a share of the height that is left, and has another least height than that of its content. A share of
    /// nothing is there to hide what is in the row.
    /// </summary>
    [GeneratedRegex(@"\bminmax\(\s*(?<least>[+-]?[\d.][\w.+-]*)\s*,\s*(?<share>" + Share + @")\s*\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SharingRows();

    /// <summary>A row that gets a share of the height that is left, whatever it is at least.</summary>
    [GeneratedRegex(@"\bminmax\(\s*([^(),]|\(([^()]|\([^()]*\))*\))+?\s*,\s*(?<share>" + Share + @")\s*\)|(?<share>" + Share + ")", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Shares();

    private const string Share = @"(?<![\w.-])(?![0.]+fr)[\d.]+(e[+-]?\d+)?fr(?![\w-])";
}
