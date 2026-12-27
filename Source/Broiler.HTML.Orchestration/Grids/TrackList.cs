using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Broiler.CSS;

namespace Broiler.HTML.Orchestration.Grids;

/// <summary>What a column or a row of a grid may be at least and at most (CSS Grid 2 §7.2).</summary>
internal readonly record struct Track(TrackSize Least, TrackSize Most)
{
    public static readonly Track Auto = new(TrackSize.Auto, TrackSize.Auto);

    /// <summary>Whether the track shares the space that others leave: it has a size in <c>fr</c>.</summary>
    public bool IsFlexible => Most.Kind == TrackSizeKind.Share;
}

/// <summary>A size of a track. The value is a number of pixels, or that of shares.</summary>
internal readonly record struct TrackSize(TrackSizeKind Kind, double Value = 0)
{
    public static readonly TrackSize Auto = new(TrackSizeKind.Auto);

    public bool IsLength => Kind == TrackSizeKind.Length;

    /// <summary>Whether it goes by what is in the track.</summary>
    public bool IsOfContent => Kind is TrackSizeKind.Auto or TrackSizeKind.MinContent or TrackSizeKind.MaxContent or TrackSizeKind.FitContent;
}

internal enum TrackSizeKind { Length, Auto, MinContent, MaxContent, FitContent, Share }

internal static class TrackExtensions
{
    /// <summary>Whether there is such a track among those that an item takes.</summary>
    public static bool Exists(this List<Track> tracks, GridSpan span, Predicate<Track> match) => tracks.FindIndex(span.Start, span.Count, match) >= 0;
}

/// <summary>The space that the columns or the rows of a grid are for.</summary>
/// <param name="Size">How large it is, or null if that goes by the content. Then a percentage has nothing to be a part of.</param>
/// <param name="Least">How large it is at least if it goes by the content.</param>
/// <param name="Most">How large it is at most then.</param>
/// <param name="Gap">The gap between two tracks.</param>
/// <param name="LengthOf">Resolves a length, with what 100% are.</param>
internal readonly record struct TrackSpace(double? Size, double Least, double Most, double Gap, Func<string, double, double> LengthOf)
{
    /// <summary>How often a part of the list is repeated that fills the space, if that is known already.</summary>
    public int? Times { get; init; }
}

/// <summary>
/// The columns or the rows that the style of a grid lists, and the names of the lines between them: <c>grid-template-columns</c>,
/// <c>grid-template-rows</c>, <c>grid-auto-columns</c> and <c>grid-auto-rows</c> (CSS Grid 2 §7).
/// </summary>
internal sealed class TrackList
{
    /// <summary>So many tracks a grid can list, and an item can span. Browsers have such a limit, too. A day has 1440 minutes.</summary>
    public const int Limit = 10000;

    private readonly List<Track> _tracks = [];
    private readonly Dictionary<string, List<int>> _lines = new(StringComparer.Ordinal);

    public IReadOnlyList<Track> Tracks => _tracks;

    /// <summary>How many tracks the style names. The areas of a grid can be more than it lists.</summary>
    public int Count { get => Math.Max(field, _tracks.Count); set; }

    /// <summary>How often a part of the list is repeated to fill the space, if one is.</summary>
    public int? Times { get; private set; }

    /// <summary>The tracks that take no room if there is nothing in them: <c>repeat(auto-fit, …)</c>.</summary>
    public Range Fitted { get; private set; } = 0..0;

    /// <summary>Reads a list. One that is not valid is empty.</summary>
    public static TrackList Read(string? text, TrackSpace space)
    {
        var list = new TrackList();
        if (string.IsNullOrWhiteSpace(text) || text.Trim().Equals("none", StringComparison.OrdinalIgnoreCase))
            return list;

        var parts = PartsOf(text);
        int repeated = parts.FindIndex(static part => RepeatedToFill(part) is not null);
        bool isValid = repeated < 0
            ? list.TryAdd(parts, space)
            : list.TryAddRepeated(parts, repeated, space);
        return isValid && list._tracks.Count <= Limit ? list : new TrackList();
    }

    /// <summary>The numbers of the lines with a name, in their order. The first line has the number 0.</summary>
    public IReadOnlyList<int> LinesNamed(string name) => _lines.TryGetValue(name, out var lines) ? lines : [];

    public void NameLine(string name, int line)
    {
        if (!_lines.TryGetValue(name, out var lines))
            _lines[name] = lines = [];

        int index = lines.BinarySearch(line);
        if (index < 0)
            lines.Insert(~index, line);
    }

    private bool TryAdd(List<string> parts, TrackSpace space)
    {
        foreach (string part in parts)
        {
            if (part[0] == '[')
            {
                foreach (string name in part.Trim('[', ']').Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
                    NameLine(name, _tracks.Count);
            }
            else if (ArgumentsOf(part, "repeat") is [var times, var repeated])
            {
                if (!int.TryParse(times, NumberStyles.None, CultureInfo.InvariantCulture, out int count) || count < 1)
                    return false;

                var inside = PartsOf(repeated);
                for (int i = 0; i < count; i++)
                {
                    if (_tracks.Count > Limit || !TryAdd(inside, space))
                        return false;
                }
            }
            else if (TryReadTrack(part, space, out var track))
            {
                _tracks.Add(track);
            }
            else
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Adds a list with a part that is repeated as often as it fits (§7.2.3.2).</summary>
    private bool TryAddRepeated(List<string> parts, int repeated, TrackSpace space)
    {
        // A percentage is a part of what the space can be at most, or is at least, if nobody knows how large it is.
        var (inside, isFitted) = RepeatedToFill(parts[repeated])!.Value;
        double size = space.Size ?? Math.Max(space.Least, space.Most);
        var filled = space with { Size = double.IsFinite(size) ? size : space.Least };
        var (before, one, after) = (new TrackList(), new TrackList(), new TrackList());
        if (!before.TryAdd(parts[..repeated], filled) || !one.TryAdd(PartsOf(inside), filled) || !after.TryAdd(parts[(repeated + 1)..], filled) || one._tracks.Count == 0)
            return false;

        // It is not valid beside a track that goes by its content, or by what others leave.
        if (before._tracks.Concat(one._tracks).Concat(after._tracks).Any(static track => !track.Least.IsLength && !track.Most.IsLength))
            return false;

        double around = SizeOf(before) + SizeOf(after) + ((before._tracks.Count + after._tracks.Count - 1) * space.Gap);
        double each = SizeOf(one) + (one._tracks.Count * space.Gap);
        double times = 1;
        if (each > 0)
            times = double.IsFinite(size) ? Math.Floor(((size - around) / each) + 0.0001) : Math.Ceiling(((space.Least - around) / each) - 0.0001);

        int count = space.Times ?? (int)Math.Clamp(times, 1, Math.Max(1, (Limit - before._tracks.Count - after._tracks.Count) / one._tracks.Count));
        Times = count;
        TryAdd(parts[..repeated], space);
        int start = _tracks.Count;
        for (int i = 0; i < count; i++)
            TryAdd(PartsOf(inside), space);
        if (isFitted)
            Fitted = start.._tracks.Count;
        return TryAdd(parts[(repeated + 1)..], space);

        // A track counts for its most if that is a length, or else for its least. One of the two is a length in a list that is valid.
        static double SizeOf(TrackList list)
        {
            double sum = 0;
            foreach (var track in list._tracks)
                sum += track.Most.IsLength ? Math.Max(track.Least.IsLength ? track.Least.Value : 0, track.Most.Value) : track.Least.IsLength ? track.Least.Value : 0;
            return sum;
        }
    }

    /// <summary>What a part repeats until the space is full, and whether tracks that are empty then go. It is null if the part does not do that.</summary>
    private static (string Inside, bool IsFitted)? RepeatedToFill(string part)
    {
        if (ArgumentsOf(part, "repeat") is not [var times, var inside])
            return null;

        bool isFitted = times.Equals("auto-fit", StringComparison.OrdinalIgnoreCase);
        return isFitted || times.Equals("auto-fill", StringComparison.OrdinalIgnoreCase) ? (inside, isFitted) : null;
    }

    private static bool TryReadTrack(string part, TrackSpace space, out Track track)
    {
        track = Track.Auto;
        if (ArgumentsOf(part, "minmax") is [var least, var most])
        {
            if (!TryReadSize(least, space, out var from) || from.Kind == TrackSizeKind.Share || !TryReadSize(most, space, out var to))
                return false;

            track = new(from, to);
            return true;
        }

        if (ArgumentsOf(part, "fit-content") is [var limit])
        {
            if (!TryReadSize(limit, space, out var size) || size.Kind is not (TrackSizeKind.Length or TrackSizeKind.Auto))
                return false;

            // A part of a space that is not known is no limit.
            track = new(TrackSize.Auto, size.IsLength ? size with { Kind = TrackSizeKind.FitContent } : new(TrackSizeKind.MaxContent));
            return true;
        }

        if (!TryReadSize(part, space, out var both))
            return false;

        track = new(both.Kind == TrackSizeKind.Share ? TrackSize.Auto : both, both);
        return true;
    }

    private static bool TryReadSize(string text, TrackSpace space, out TrackSize size)
    {
        size = TrackSize.Auto;
        switch (text.ToLowerInvariant())
        {
            case "auto":
                return true;
            case "min-content":
                size = new(TrackSizeKind.MinContent);
                return true;
            case "max-content":
                size = new(TrackSizeKind.MaxContent);
                return true;
        }

        if (text.EndsWith("fr", StringComparison.OrdinalIgnoreCase))
        {
            size = new(TrackSizeKind.Share, Number(text[..^2]));
            return size.Value >= 0;
        }

        if (!CssLengthParser.IsValidLength(text) || text[0] == '-')
            return false;
        if (space.Size is null && text.Contains('%'))
            return true;

        size = new(TrackSizeKind.Length, Math.Max(0, space.LengthOf(text, space.Size ?? 0)));
        return double.IsFinite(size.Value);

        static double Number(string number) =>
            double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) && double.IsFinite(value) ? value : -1;
    }

    /// <summary>The arguments of a function, or null if the part is not that function. Only the first comma counts, as others belong to a list of tracks.</summary>
    private static string[]? ArgumentsOf(string part, string function)
    {
        if (!part.StartsWith(function, StringComparison.OrdinalIgnoreCase) || part.Length < function.Length + 2 || part[function.Length] != '(' || part[^1] != ')')
            return null;

        string inside = part[(function.Length + 1)..^1];
        int depth = 0;
        for (int i = 0; i < inside.Length; i++)
        {
            depth += inside[i] switch { '(' => 1, ')' => -1, _ => 0 };
            if (inside[i] == ',' && depth == 0)
                return [inside[..i].Trim(), inside[(i + 1)..].Trim()];
        }

        return [inside.Trim()];
    }

    /// <summary>Takes a list apart at the blanks that are not in brackets or in a string.</summary>
    internal static List<string> PartsOf(string text)
    {
        var parts = new List<string>();
        int start = 0;
        while (start < text.Length)
        {
            if (char.IsWhiteSpace(text[start]))
            {
                start++;
                continue;
            }

            int end = EndOf(text, start);
            parts.Add(text[start..end]);
            start = end;
        }

        return parts;
    }

    /// <summary>Where the part ends that begins at <paramref name="start"/>.</summary>
    private static int EndOf(string text, int start)
    {
        if (text[start] is '"' or '\'' or '[')
        {
            int end = text.IndexOf(text[start] == '[' ? ']' : text[start], start + 1);
            return end < 0 ? text.Length : end + 1;
        }

        if (text[start] == '/')
            return start + 1;

        int depth = 0;
        for (int i = start; i < text.Length; i++)
        {
            char letter = text[i];
            if (depth == 0 && i > start && (char.IsWhiteSpace(letter) || letter is '/' or '"' or '\'' or '['))
                return i;
            depth += letter switch { '(' => 1, ')' => -1, _ => 0 };
        }

        return text.Length;
    }
}
