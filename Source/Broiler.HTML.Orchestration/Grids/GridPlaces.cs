using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Broiler.HTML.Orchestration.Grids;

/// <summary>The tracks that an item of a grid takes in one direction.</summary>
internal readonly record struct GridSpan(int Start, int Count)
{
    public int End => Start + Count;
}

/// <summary>
/// Finds the cells of the items of a grid: where <c>grid-column</c> and <c>grid-row</c> put them, or else the next free place
/// (CSS Grid 2 §8).
/// </summary>
internal sealed class GridPlaces
{
    /// <summary>What is taken of each line, in order and without gaps of nothing.</summary>
    private readonly Dictionary<int, List<(int Start, int End)>> _taken = [];

    private readonly bool _goesDown;

    /// <param name="goesDown">Whether the items fill one column after the other, and not one row after the other.</param>
    private GridPlaces(bool goesDown) => _goesDown = goesDown;

    /// <summary>Finds the columns and the rows of <paramref name="items"/>, which are in the order in which they get a place.</summary>
    /// <param name="flow">The <c>grid-auto-flow</c> of the grid.</param>
    /// <returns>How many tracks there are before those that the grid lists.</returns>
    public static (int Columns, int Rows) Find(IReadOnlyList<GridItem> items, TrackList columns, TrackList rows, string? flow)
    {
        flow ??= "";
        var asked = items.Select(item => (Columns: Read(item.Column, columns), Rows: Read(item.Row, rows))).ToList();

        // An item may be in front of the first line.
        int columnsBefore = -Math.Min(0, asked.Min(static place => place.Columns.Start) ?? 0);
        int rowsBefore = -Math.Min(0, asked.Min(static place => place.Rows.Start) ?? 0);
        var places = new GridPlaces(flow.Contains("column", StringComparison.OrdinalIgnoreCase));
        var wanted = asked.Select(place => places._goesDown
            ? new Wanted(place.Columns.Start + columnsBefore, place.Columns.Count, place.Rows.Start + rowsBefore, place.Rows.Count)
            : new Wanted(place.Rows.Start + rowsBefore, place.Rows.Count, place.Columns.Start + columnsBefore, place.Columns.Count)).ToList();
        int across = places._goesDown ? rows.Count + rowsBefore : columns.Count + columnsBefore;

        var found = places.Find(wanted, across, flow.Contains("dense", StringComparison.OrdinalIgnoreCase));
        for (int i = 0; i < items.Count; i++)
        {
            var (line, place) = (new GridSpan(found[i].Line, wanted[i].Lines), new GridSpan(found[i].Place, wanted[i].Places));
            (items[i].Columns, items[i].Rows) = places._goesDown ? (line, place) : (place, line);
        }

        return (columnsBefore, rowsBefore);
    }

    /// <summary>
    /// Finds the lines that a box is between that is not in the flow (§9). One that the grid does not have is null, as one that the style does not
    /// name.
    /// </summary>
    /// <param name="before">How many tracks there are before those that the grid lists.</param>
    /// <param name="count">How many tracks there are in all.</param>
    public static (int? Start, int? End) LinesOf(string? text, TrackList tracks, int before, int count)
    {
        var (start, end) = SidesOf(text);
        int? from = start.IsLine ? LineOf(start, "-start", tracks) : null, to = end.IsLine ? LineOf(end, "-end", tracks) : null;
        if (from > to)
            (from, to) = (to, from);
        return (Known(from), from == to ? null : Known(to));

        int? Known(int? line) => line + before is >= 0 and var known && known <= count ? known : null;
    }

    /// <summary>
    /// What an item asks for. A line is a row, and a place is a column in it. It is the other way around in a grid that is filled
    /// column by column. One that is null is up to the grid.
    /// </summary>
    private readonly record struct Wanted(int? Line, int Lines, int? Place, int Places);

    /// <summary>Gives the items their places in the order of §8.5: those that ask for one, those that ask for a line, and the others.</summary>
    private (int Line, int Place)[] Find(List<Wanted> items, int width, bool isDense)
    {
        var found = new (int Line, int Place)[items.Count];
        foreach (var item in items)
            width = Math.Max(width, (item.Place ?? 0) + item.Places);

        for (int i = 0; i < items.Count; i++)
        {
            if (items[i] is { Line: { } line, Place: { } place })
                Take(i, line, place);
        }

        // In a line, an item is behind the one before it that asked for that line.
        var ends = new Dictionary<int, int>();
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i] is not { Line: { } line, Place: null })
                continue;

            int place = isDense ? 0 : ends.GetValueOrDefault(line);
            while (!IsFree(items[i], line, place))
                place++;
            Take(i, line, place);
            ends[line] = place + items[i].Places;
        }

        foreach (var (at, item) in found.Zip(items))
        {
            if (item.Line is not null)
                width = Math.Max(width, at.Place + item.Places);
        }

        var (nextLine, nextPlace) = (0, 0);
        for (int i = 0; i < items.Count; i++)
        {
            var item = items[i];
            if (item.Line is not null)
                continue;

            var (line, place) = isDense ? (0, 0) : (nextLine, nextPlace);
            if (item.Place is { } given)
            {
                if (given < place)
                    line++;
                place = given;
                while (!IsFree(item, line, place))
                    line++;
            }
            else
            {
                while (place + item.Places > width || !IsFree(item, line, place))
                    (line, place) = place + item.Places >= width ? (line + 1, 0) : (line, place + 1);
            }

            Take(i, line, place);
            (nextLine, nextPlace) = (line, place);
        }

        return found;

        void Take(int i, int line, int place)
        {
            found[i] = (line, place);
            for (int number = line; number < line + items[i].Lines; number++)
                TakeIn(number, new GridSpan(place, items[i].Places));
        }
    }

    private void TakeIn(int line, GridSpan places)
    {
        if (!_taken.TryGetValue(line, out var taken))
            _taken[line] = taken = [];

        int first = 0;
        while (first < taken.Count && taken[first].End < places.Start)
            first++;

        // What it touches becomes one with it.
        var (start, end, last) = (places.Start, places.End, first);
        for (; last < taken.Count && taken[last].Start <= end; last++)
            (start, end) = (Math.Min(start, taken[last].Start), Math.Max(end, taken[last].End));
        taken.RemoveRange(first, last - first);
        taken.Insert(first, (start, end));
    }

    private bool IsFree(Wanted item, int line, int place)
    {
        for (int i = line; i < line + item.Lines; i++)
        {
            if (!_taken.TryGetValue(i, out var taken))
                continue;

            foreach (var (start, end) in taken)
            {
                if (start < place + item.Places && place < end)
                    return false;
            }
        }

        return true;
    }

    /// <summary>Reads a <c>grid-column</c> or a <c>grid-row</c>: <c>2</c>, <c>1 / 3</c>, <c>span 2</c>, <c>1 / -1</c>, or names.</summary>
    /// <returns>The number of the first line, or null if the grid may choose, and how many tracks the item takes.</returns>
    private static (int? Start, int Count) Read(string? text, TrackList tracks)
    {
        var (start, end) = SidesOf(text);
        if (start.IsLine && end.IsLine)
        {
            int from = LineOf(start, "-start", tracks), to = LineOf(end, "-end", tracks);
            return Limited(Math.Min(from, to), from == to ? 1 : Math.Abs(to - from));
        }

        if (start.IsLine)
        {
            int from = LineOf(start, "-start", tracks);
            return Limited(from, end.IsSpan ? CountFrom(from, end, 1) : 1);
        }

        if (end.IsLine)
        {
            int to = LineOf(end, "-end", tracks), count = start.IsSpan ? CountFrom(to, start, -1) : 1;
            return Limited(to - count, count);
        }

        // A span up to a name counts as one track if there is no line to start from.
        var span = start.IsSpan ? start : end;
        return (null, span is { IsSpan: true, Name: null } ? Math.Clamp(span.Number ?? 1, 1, TrackList.Limit) : 1);

        static (int?, int) Limited(int from, int count)
        {
            from = Math.Clamp(from, -TrackList.Limit, TrackList.Limit - 1);
            return (from, Math.Clamp(count, 1, TrackList.Limit - from));
        }

        int CountFrom(int line, Side side, int direction)
        {
            int number = side.Number ?? 1;
            if (side.Name is not { } name)
                return number;

            var lines = tracks.LinesNamed(name).Where(named => (named - line) * direction > 0).ToList();
            if (number <= lines.Count)
                return Math.Abs(lines[direction > 0 ? number - 1 : ^number] - line);
            return Math.Max(1, direction > 0 ? Math.Max(tracks.Count, line) + number - lines.Count - line : line + number - lines.Count);
        }
    }

    /// <summary>The number of a line. Every line that the grid does not list is taken for one with the name that is asked for.</summary>
    private static int LineOf(Side side, string suffix, TrackList tracks)
    {
        if (side is { Name: { } area, Number: null } && tracks.LinesNamed(area + suffix) is [var edge, ..])
            return edge;

        int number = side.Number ?? 1, last = tracks.Count;
        if (side.Name is not { } name)
            return number > 0 ? number - 1 : last + 1 + number;

        var lines = tracks.LinesNamed(name);
        if (Math.Abs(number) <= lines.Count)
            return number > 0 ? lines[number - 1] : lines[^-number];
        return number > 0 ? last + number - lines.Count : number + lines.Count;
    }

    private static (Side Start, Side End) SidesOf(string? text)
    {
        string[] sides = (text ?? "").Split('/');
        var start = Side.Read(sides[0]);

        // A name alone is for both sides.
        return (start, sides.Length > 1 ? Side.Read(sides[1]) : start is { Name: not null, Number: null, IsSpan: false } ? start : default);
    }

    /// <summary>One side of an item: a line with a number, a name, or both, or a number of tracks. By default it is up to the grid.</summary>
    private readonly record struct Side(int? Number, string? Name, bool IsSpan)
    {
        public bool IsLine => !IsSpan && (Number is not null || Name is not null);

        public static Side Read(string text)
        {
            var side = default(Side);
            foreach (string word in text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                if (word.Equals("auto", StringComparison.OrdinalIgnoreCase))
                    return default;
                if (word.Equals("span", StringComparison.OrdinalIgnoreCase))
                    side = side with { IsSpan = true };
                else if (int.TryParse(word, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int number))
                    side = side with { Number = number };
                else
                    side = side with { Name = word };
            }

            // There is no line 0, and no span of nothing.
            return side.Number == 0 || (side.IsSpan && side.Number < 0) ? default : side.IsSpan && side is { Number: null, Name: null } ? default : side;
        }
    }
}
