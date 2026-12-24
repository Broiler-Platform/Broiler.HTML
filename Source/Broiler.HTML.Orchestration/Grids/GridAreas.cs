using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Grids;

/// <summary>
/// The areas of a grid that have a name, <c>grid-template-areas</c>, and the shorthands that they can be in, <c>grid-template</c> and
/// <c>grid</c> (CSS Grid 2 §7.3, §7.4 and §7.8).
/// </summary>
internal static class GridAreas
{
    private const string Areas = "grid-template-areas", Columns = "grid-template-columns", Rows = "grid-template-rows",
        Flow = "grid-auto-flow", AutoColumns = "grid-auto-columns", AutoRows = "grid-auto-rows";

    /// <summary>The rows of areas that a grid has.</summary>
    /// <remarks><see cref="CssBox"/> has no place for this. One there would be cleaner.</remarks>
    private static readonly ConditionalWeakTable<CssBox, string[]> Known = [];

    /// <summary>Gives a grid the areas of its <paramref name="style"/>.</summary>
    public static void Apply(CssBox box, IReadOnlyDictionary<string, string> style)
    {
        if (style.TryGetValue(Areas, out string? text) && StringsIn(text) is { Count: > 0 } rows)
            Known.AddOrUpdate(box, [.. rows]);
    }

    /// <summary>
    /// Names the lines around each area: a <c>menu</c> is between <c>menu-start</c> and <c>menu-end</c>. An item that asks for a name finds it there.
    /// </summary>
    public static void Name(CssBox grid, TrackList columns, TrackList rows)
    {
        if (!Known.TryGetValue(grid, out string[]? lines))
            return;

        var areas = new Dictionary<string, (int Left, int Top, int Right, int Bottom)>(StringComparer.Ordinal);
        int width = 0;
        for (int y = 0; y < lines.Length; y++)
        {
            string[] names = lines[y].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            width = Math.Max(width, names.Length);
            for (int x = 0; x < names.Length; x++)
            {
                if (names[x].Trim('.').Length > 0)
                {
                    areas[names[x]] = areas.TryGetValue(names[x], out var area)
                        ? (Math.Min(area.Left, x), area.Top, Math.Max(area.Right, x + 1), y + 1) : (x, y, x + 1, y + 1);
                }
            }
        }

        (columns.Count, rows.Count) = (width, lines.Length);
        foreach (var (name, (left, top, right, bottom)) in areas)
        {
            columns.NameLine(name + "-start", left);
            columns.NameLine(name + "-end", right);
            rows.NameLine(name + "-start", top);
            rows.NameLine(name + "-end", bottom);
        }
    }

    /// <summary>Writes a shorthand as what it stands for. Layout knows only those that list rows and columns.</summary>
    public static CssDeclaration[]? Expand(CssDeclaration declaration)
    {
        bool isGrid = declaration.Name.Equals("grid", StringComparison.OrdinalIgnoreCase);
        if (!isGrid && !declaration.Name.Equals("grid-template", StringComparison.OrdinalIgnoreCase))
            return null;

        var values = new Dictionary<string, string> { [Areas] = CssConstants.None, [Columns] = CssConstants.None, [Rows] = CssConstants.None };
        if (isGrid)
            (values[Flow], values[AutoColumns], values[AutoRows]) = ("row", CssConstants.Auto, CssConstants.Auto);

        var parts = TrackList.PartsOf(declaration.Value.Text);
        int slash = parts.IndexOf("/");
        var (rows, columns) = slash < 0 ? (parts, []) : (parts[..slash], parts[(slash + 1)..]);
        if (parts is ["none"])
            rows.Clear();

        if (isGrid && (TakeFlow(rows) ?? TakeFlow(columns)) is { } dense)
        {
            // One side lists its tracks, and the other one says how large those are that come up.
            bool goesDown = !parts[0].StartsWith("auto-flow", StringComparison.OrdinalIgnoreCase) && !parts[0].Equals("dense", StringComparison.OrdinalIgnoreCase);
            values[Flow] = (goesDown ? "column" : "row") + dense;
            Set(goesDown ? AutoColumns : AutoRows, goesDown ? columns : rows);
            Set(goesDown ? Rows : Columns, goesDown ? rows : columns);
        }
        else
        {
            if (rows.Exists(IsString))
            {
                values[Areas] = string.Join(' ', rows.Where(IsString));
                rows = WithSizes(rows);
            }

            Set(Rows, rows);
            Set(Columns, columns);
        }

        return [.. values.Select(value => new CssDeclaration(value.Key, new CssValue(value.Value), declaration.Important))];

        void Set(string name, List<string> tracks)
        {
            if (tracks.Count > 0)
                values[name] = string.Join(' ', tracks);
        }
    }

    /// <summary>Takes <c>auto-flow</c> out of one side of the shorthand. That returns whether <c>dense</c> was with it, or null if there is none.</summary>
    private static string? TakeFlow(List<string> parts)
    {
        if (parts.RemoveAll(static part => part.Equals("auto-flow", StringComparison.OrdinalIgnoreCase)) == 0)
            return null;
        return parts.RemoveAll(static part => part.Equals("dense", StringComparison.OrdinalIgnoreCase)) > 0 ? " dense" : "";
    }

    /// <summary>The rows of a list with areas in it. One without a size is <c>auto</c>.</summary>
    private static List<string> WithSizes(List<string> parts)
    {
        var rows = new List<string>();
        for (int i = 0; i < parts.Count; i++)
        {
            if (!IsString(parts[i]))
                rows.Add(parts[i]);
            else if (i + 1 == parts.Count || IsString(parts[i + 1]) || parts[i + 1][0] == '[')
                rows.Add(CssConstants.Auto);
        }

        return rows;
    }

    private static bool IsString(string part) => part[0] is '"' or '\'';

    private static List<string> StringsIn(string text) => TrackList.PartsOf(text).Where(IsString).Select(static part => part.Trim(part[0])).ToList();
}
