using System;
using System.Collections.Generic;
using System.Linq;

namespace Broiler.HTML.Orchestration.Grids;

/// <summary>How much room an item needs in the tracks that it takes, with its margins.</summary>
/// <param name="Minimum">The least that it can be. This is what keeps a track from being smaller (CSS Grid 2 §6.6).</param>
/// <param name="Narrow">How large it is if it breaks wherever it can.</param>
/// <param name="Wide">How large it is if it does not have to break.</param>
internal readonly record struct Need(GridSpan Tracks, double Minimum, double Narrow, double Wide);

/// <summary>For what the sizes of tracks are asked.</summary>
internal enum GridPurpose
{
    /// <summary>To lay the grid out.</summary>
    Layout,

    /// <summary>To find out how small the grid can be, or how large it is without a limit.</summary>
    Narrow, Wide,
}

/// <summary>The sizes of the columns or the rows of a grid (CSS Grid 2 §12).</summary>
internal sealed class TrackSizes
{
    /// <summary>Less than what counts.</summary>
    private const double Nothing = 0.0001;

    private readonly List<Track> _tracks;
    private readonly TrackSpace _space;
    private readonly GridPurpose _purpose;

    /// <summary>What each track has got, and what it takes at most without need.</summary>
    private readonly double[] _sizes, _limits;

    /// <summary>The tracks whose limit has only just been found, so that it may still grow.</summary>
    private readonly bool[] _isGrowing;

    private TrackSizes(List<Track> tracks, TrackSpace space, GridPurpose purpose)
    {
        (_tracks, _space, _purpose) = (tracks, space, purpose);
        (_sizes, _limits, _isGrowing) = (new double[tracks.Count], new double[tracks.Count], new bool[tracks.Count]);
        for (int i = 0; i < tracks.Count; i++)
        {
            _sizes[i] = tracks[i].Least.IsLength ? tracks[i].Least.Value : 0;
            _limits[i] = tracks[i].Most.IsLength ? Math.Max(tracks[i].Most.Value, _sizes[i]) : double.PositiveInfinity;
        }
    }

    /// <param name="fills">Whether the tracks take what is left: <c>justify-content</c> or <c>align-content</c> is <c>normal</c>.</param>
    public static double[] Find(List<Track> tracks, List<Need> needs, TrackSpace space, bool fills, GridPurpose purpose)
    {
        var sizes = new TrackSizes(tracks, space, purpose);
        sizes.FitContent(needs);
        sizes.Maximize();
        sizes.ShareRest(needs);
        if (fills && purpose == GridPurpose.Layout)
            sizes.Stretch(space.Size ?? space.Least);
        return sizes._sizes;
    }

    private double Gaps => GapsIn(_tracks.Count);

    private double GapsIn(int count) => Math.Max(0, count - 1) * _space.Gap;

    private bool IsFlexible(Need need) => _tracks.Exists(need.Tracks, static track => track.IsFlexible);

    /// <summary>Makes tracks as large as what is in them needs, first where that is in one track only, and then where it is in several (§12.5).</summary>
    private void FitContent(List<Need> needs)
    {
        // Shares are for all items at once that have a part in them. That matters only if one of these is in several tracks.
        bool isShared = needs.Exists(need => need.Tracks.Count > 1 && IsFlexible(need));
        foreach (var need in needs)
        {
            int i = need.Tracks.Start;
            if (need.Tracks.Count > 1 || (isShared && _tracks[i].IsFlexible))
                continue;

            var (from, to) = _tracks[i];
            _sizes[i] = Math.Max(_sizes[i], from.Kind switch
            {
                TrackSizeKind.MinContent => need.Narrow,
                TrackSizeKind.MaxContent => need.Wide,
                TrackSizeKind.Auto => need.Minimum,
                _ => 0,
            });

            if (to.IsOfContent)
            {
                double limit = to.Kind == TrackSizeKind.MinContent ? need.Narrow : to.Kind == TrackSizeKind.FitContent ? Math.Min(need.Wide, to.Value) : need.Wide;
                _limits[i] = double.IsPositiveInfinity(_limits[i]) ? limit : Math.Max(_limits[i], limit);
            }
        }

        RaiseLimits();
        if (needs.Exists(static need => need.Tracks.Count > 1))
        {
            foreach (var group in needs.Where(need => need.Tracks.Count > 1 && !IsFlexible(need)).GroupBy(static need => need.Tracks.Count).OrderBy(static group => group.Key))
                FitSpanning(group.ToList(), isFlexible: false);
            if (isShared)
                FitSpanning(needs.FindAll(IsFlexible), isFlexible: true);
        }

        for (int i = 0; i < _limits.Length; i++)
        {
            if (double.IsPositiveInfinity(_limits[i]))
                _limits[i] = _sizes[i];
        }
    }

    private void FitSpanning(List<Need> needs, bool isFlexible)
    {
        Raise(needs, _sizes, static need => need.Minimum, static track => track.Least.IsOfContent, static track => track.Most.IsOfContent, isFlexible);
        Raise(needs, _sizes, static need => need.Narrow, static track => track.Least.Kind is TrackSizeKind.MinContent or TrackSizeKind.MaxContent, static track => track.Most.IsOfContent, isFlexible);
        Raise(needs, _sizes, static need => need.Wide, static track => track.Least.Kind == TrackSizeKind.MaxContent, IsWide, isFlexible);
        RaiseLimits();
        if (isFlexible)
            return;

        Raise(needs, _limits, static need => need.Narrow, static track => track.Most.IsOfContent, static _ => true, isFlexible);
        Raise(needs, _limits, static need => need.Wide, IsWide, static _ => true, isFlexible);
        Array.Clear(_isGrowing);

        static bool IsWide(Track track) => track.Most.Kind is TrackSizeKind.Auto or TrackSizeKind.MaxContent or TrackSizeKind.FitContent;
    }

    private void RaiseLimits()
    {
        for (int i = 0; i < _sizes.Length; i++)
            _limits[i] = Math.Max(_limits[i], _sizes[i]);
    }

    /// <summary>
    /// Has tracks grow until each item has the room that it needs (§12.5.1). The tracks of an item share what is missing. No item sees
    /// what the others have added.
    /// </summary>
    /// <param name="values">What grows: the sizes of the tracks or their limits.</param>
    /// <param name="grows">Which tracks grow.</param>
    /// <param name="growsOn">Which of them grow beyond their limits.</param>
    private void Raise(List<Need> needs, double[] values, Func<Need, double> amount, Predicate<Track> grows, Predicate<Track> growsOn, bool isFlexible)
    {
        var added = new double[_tracks.Count];
        var isAsked = new bool[_tracks.Count];
        bool isLimit = values == _limits;
        foreach (var need in needs)
        {
            var tracks = new List<int>(need.Tracks.Count);
            double missing = amount(need) - GapsIn(need.Tracks.Count);
            for (int i = need.Tracks.Start; i < need.Tracks.End; i++)
            {
                missing -= ValueOf(i);
                if (grows(_tracks[i]) && (!isFlexible || _tracks[i].IsFlexible))
                {
                    tracks.Add(i);
                    isAsked[i] = true;
                }
            }

            if (tracks.Count == 0 || missing <= Nothing)
                continue;

            var shares = new double[tracks.Count];
            missing = isFlexible ? ShareByFlex(tracks, shares, missing) : Share(tracks, shares, missing, RoomIn);
            if (missing > Nothing)
                missing = Share(tracks, shares, missing, i => growsOn(_tracks[i]) ? RoomInFit(i) : 0);
            if (missing > Nothing && !isLimit)
                Share(tracks, shares, missing, static _ => double.PositiveInfinity);
            for (int k = 0; k < tracks.Count; k++)
                added[tracks[k]] = Math.Max(added[tracks[k]], shares[k]);
        }

        for (int i = 0; i < added.Length; i++)
        {
            if (isLimit && isAsked[i] && double.IsPositiveInfinity(values[i]))
                (values[i], _isGrowing[i]) = (_sizes[i], true);
            if (added[i] > 0)
                values[i] += added[i];
        }

        double RoomIn(int i)
        {
            double limit = !isLimit || (!double.IsPositiveInfinity(values[i]) && !_isGrowing[i]) ? _limits[i] : double.PositiveInfinity;
            return Math.Min(limit - ValueOf(i), RoomInFit(i));
        }

        // At the size in its fit-content(), a track is one with a fixed size.
        double RoomInFit(int i) => _tracks[i].Most is { Kind: TrackSizeKind.FitContent, Value: var most } ? Math.Max(0, most - ValueOf(i)) : double.PositiveInfinity;

        double ValueOf(int i) => double.IsPositiveInfinity(values[i]) ? _sizes[i] : values[i];
    }

    /// <summary>Shares an amount equally among tracks that have only so much room.</summary>
    /// <returns>What is left over.</returns>
    private static double Share(List<int> tracks, double[] shares, double amount, Func<int, double> roomIn)
    {
        var open = Enumerable.Range(0, tracks.Count).ToList();
        while (open.Count > 0 && amount > Nothing)
        {
            double each = amount / open.Count;
            var full = open.FindAll(k => roomIn(tracks[k]) - shares[k] <= each);
            if (full.Count == 0)
            {
                foreach (int k in open)
                    shares[k] += each;
                return 0;
            }

            foreach (int k in full)
            {
                double room = Math.Max(0, roomIn(tracks[k]) - shares[k]);
                shares[k] += room;
                amount -= room;
                open.Remove(k);
            }
        }

        return amount;
    }

    /// <summary>Shares an amount among tracks as they share the space that is left. If all of them are less than one share, the rest is for all alike.</summary>
    private double ShareByFlex(List<int> tracks, double[] shares, double amount)
    {
        double sum = tracks.Sum(i => _tracks[i].Most.Value);
        double part = Math.Min(1, sum) * amount;
        for (int k = 0; k < shares.Length; k++)
            shares[k] = (sum > 0 ? part * _tracks[tracks[k]].Most.Value / sum : 0) + ((amount - part) / shares.Length);
        return 0;
    }

    /// <summary>Has all tracks grow up to their limits as long as there is space (§12.6).</summary>
    private void Maximize()
    {
        if (_purpose == GridPurpose.Narrow)
            return;

        if (_space.Size is not { } size || _purpose == GridPurpose.Wide)
        {
            _limits.CopyTo(_sizes, 0);
            return;
        }

        double left = size - Gaps - _sizes.Sum();
        if (left <= Nothing || _limits.AsSpan().SequenceEqual(_sizes))
            return;

        var shares = new double[_sizes.Length];
        Share(Enumerable.Range(0, _sizes.Length).ToList(), shares, left, i => _limits[i] - _sizes[i]);
        for (int i = 0; i < _sizes.Length; i++)
            _sizes[i] += shares[i];
    }

    /// <summary>Shares the space that is left among the tracks with a size in <c>fr</c> (§12.7).</summary>
    private void ShareRest(List<Need> needs)
    {
        if (_purpose == GridPurpose.Narrow || !_tracks.Exists(static track => track.IsFlexible))
            return;

        var all = new GridSpan(0, _tracks.Count);
        double share = 0;
        if (_space.Size is { } whole && _purpose == GridPurpose.Layout)
        {
            share = ShareIn(all, whole - Gaps);
        }
        else
        {
            // It is so large that everything fits.
            for (int i = 0; i < _sizes.Length; i++)
            {
                if (_tracks[i].IsFlexible)
                    share = Math.Max(share, _sizes[i] / Math.Max(1, _tracks[i].Most.Value));
            }

            foreach (var need in needs)
            {
                if (IsFlexible(need))
                    share = Math.Max(share, ShareIn(need.Tracks, need.Wide - GapsIn(need.Tracks.Count)));
            }

            double size = Gaps + Enumerable.Range(0, _sizes.Length).Sum(i => SizeOf(i, share));
            if (_purpose == GridPurpose.Layout && (size < _space.Least || size > _space.Most))
                share = ShareIn(all, (size < _space.Least ? _space.Least : _space.Most) - Gaps);
        }

        for (int i = 0; i < _sizes.Length; i++)
            _sizes[i] = SizeOf(i, share);

        double SizeOf(int i, double share) => _tracks[i].IsFlexible ? Math.Max(_sizes[i], share * _tracks[i].Most.Value) : _sizes[i];
    }

    /// <summary>How large one <c>fr</c> is if tracks have to fill a space (§12.7.1).</summary>
    private double ShareIn(GridSpan tracks, double space)
    {
        // A track that needs more than its share is out of it. That leaves less for the others. In each round, one more is out, or it is the last.
        double share = double.PositiveInfinity;
        for (int round = 0; round <= tracks.Count; round++)
        {
            double left = space, sum = 0;
            for (int i = tracks.Start; i < tracks.End; i++)
            {
                if (_tracks[i].IsFlexible && share * _tracks[i].Most.Value >= _sizes[i] - Nothing)
                    sum += _tracks[i].Most.Value;
                else
                    left -= _sizes[i];
            }

            double next = Math.Max(0, left) / Math.Max(1, sum);
            if (next >= share - Nothing)
                break;

            share = next;
        }

        return share;
    }

    /// <summary>Gives the tracks that are <c>auto</c> what is left (§12.8).</summary>
    private void Stretch(double space)
    {
        double left = space - Gaps - _sizes.Sum();
        int count = _tracks.Count(static track => track.Most.Kind == TrackSizeKind.Auto);
        if (left <= 0 || count == 0)
            return;

        for (int i = 0; i < _sizes.Length; i++)
        {
            if (_tracks[i].Most.Kind == TrackSizeKind.Auto)
                _sizes[i] += left / count;
        }
    }
}
