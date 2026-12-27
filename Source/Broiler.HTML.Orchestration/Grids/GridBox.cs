using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using Broiler.CSS;
using Broiler.HTML.Dom;
using Broiler.Layout;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.Grids;

/// <summary>
/// What is in a grid while a page is laid out: finds the sizes of the columns and the rows, and puts the items into them (CSS Grid 2).
/// </summary>
/// <remarks>
/// <para>
/// Layout has grids of its own. But it gives up on one in which a line does not fit into its column, or a flex box, a picture or a
/// button is in a row without a height, and puts all items below each other. A column that is <c>auto</c> is as wide as the longest line
/// in it there. So a grid is a plain block for layout, with this box in it, which has the items.
/// </para>
/// <para>
/// To an item, this box is its area: it has the place and the size of that while the item is laid out. So layout itself knows
/// what 50% are, and what an item without a width fills. That is in GridBox.Items.cs.
/// </para>
/// </remarks>
internal sealed partial class GridBox : CssBox
{
    /// <summary>The place of an item in the grid. The height is null as long as nobody knows it.</summary>
    private readonly record struct Area(double Left, double Top, double Width, double? Height);

    /// <summary>No length is taken for more than this, so that all places are numbers. Browsers have such a limit, too.</summary>
    private const double Longest = 1e7;

    private readonly CssBox _grid;
    private readonly List<CssBox> _children;
    private readonly List<GridItem> _items = [];

    /// <summary>The boxes in the grid that are not in the flow, with their own alignment.</summary>
    private readonly List<(CssBox Box, string JustifySelf, string AlignSelf)> _placed = [];

    private readonly string _display, _alignContent, _templateColumns, _templateRows, _autoColumns, _autoRows;

    /// <summary>The tracks that the style lists, and how many there are before them.</summary>
    private (TrackList Columns, int ColumnsBefore, TrackList Rows, int RowsBefore) _listed;

    /// <summary>Whether the grid stands on a line, as a letter does.</summary>
    private readonly bool _isOnLine;

    private bool _isLaidOut;

    /// <summary>Whether the words in here say how wide the grid is by itself.</summary>
    private bool _saysWidth;

    /// <summary>How far down the grid was when the boxes were placed in it that are not in the flow.</summary>

    /// <summary>How wide the grid is if everything in it breaks wherever it can, and if nothing has to.</summary>
    public OwnWidth? Own { get; private set; }

    /// <summary>Takes the items out of a grid, and takes their place.</summary>
    /// <remarks>It has a tag, as layout does not look for the height that a percentage is a part of in a box without one.</remarks>
    public GridBox(CssBox grid) : base(null, new HtmlTag("div", isSingle: false), grid.BaseUrl)
    {
        InheritStyle(grid);
        Display = "grid";
        Direction = "ltr";
        _grid = grid;
        (_display, _alignContent) = (grid.Display, grid.AlignContent);
        (_templateColumns, _templateRows, _autoColumns, _autoRows) = (grid.GridTemplateColumns, grid.GridTemplateRows, grid.GridAutoColumns, grid.GridAutoRows);

        grid.ApplyOrderModifiedDocumentOrder();
        _children = [.. grid.Boxes];
        SetAllBoxes(grid);
        ParentBox = grid;
        foreach (var child in _children)
        {
            if (child.Display == CssConstants.None)
                child.ParentBox = grid;
            else if (child.Position is CssConstants.Absolute or CssConstants.Fixed)
            {
                // Layout resolves grid lines for a direct child of the positioning grid.
                // Keep the child in this wrapper's layout order without changing that relationship.
                child.ParentBox = grid;
                grid.Boxes.Remove(child);
                _placed.Add((child, child.JustifySelf, child.AlignSelf));
            }
            else
                _items.Add(new GridItem(child, grid));
        }

        // In a line, a grid stands on the text of its first row, and not of its last one as a block does. So it stays one there, with one cell.
        _isOnLine = _display == "inline-grid" && grid.Float == CssConstants.None && grid.Position is not (CssConstants.Absolute or CssConstants.Fixed);
        if (!_isOnLine)
            grid.Display = "flow-root";
        else if (grid.VerticalAlign is CssConstants.Top or CssConstants.Bottom)
            grid.Display = CssConstants.InlineBlock;

        // Layout leaves an item without words for later, and then measures the words in it. If this box got its first ones only then, it was no such item
        // any more, and was not laid out at all. That was so in a grid with a width of its own, which nobody measures before. So it has a word from the start.
        if (_isOnLine)
            Words.Add(new CssRectWord(this, "", hasSpaceBefore: false, hasSpaceAfter: false));
        grid.AlignContent = CssConstants.Normal;
        grid.GridTemplateColumns = grid.GridTemplateRows = CssConstants.None;
        grid.GridAutoColumns = grid.GridAutoRows = CssConstants.Auto;
    }

    private bool IsReversed => _grid.Direction == "rtl";

    /// <summary>The borders and the padding of the grid.</summary>
    private (double Across, double Down) Frame => (
        _grid.ActualBorderLeftWidth + _grid.ActualPaddingLeft + _grid.ActualPaddingRight + _grid.ActualBorderRightWidth,
        _grid.ActualBorderTopWidth + _grid.ActualPaddingTop + _grid.ActualPaddingBottom + _grid.ActualBorderBottomWidth);

    /// <summary>Gives the grid back what it had.</summary>
    public void Close()
    {
        _grid.Boxes.Clear();
        Boxes.Clear();
        foreach (var child in _children)
            child.ParentBox = _grid;
        foreach (var (box, justifySelf, alignSelf) in _placed)
            (box.JustifySelf, box.AlignSelf) = (justifySelf, alignSelf);
        (_grid.Display, _grid.AlignContent) = (_display, _alignContent);
        (_grid.GridTemplateColumns, _grid.GridTemplateRows, _grid.GridAutoColumns, _grid.GridAutoRows) = (_templateColumns, _templateRows, _autoColumns, _autoRows);
    }

    /// <summary>
    /// Finds out how wide the grid is by itself. Layout adds up words for that, and it does not look at what is in a box that has some.
    /// So this one has, until it is laid out: the widest is as wide as the grid is at least, and all of them are as wide as it is at most.
    /// </summary>
    internal override void MeasureWordsSize(ILayoutEnvironment g)
    {
        if (_saysWidth)
            return;

        _saysWidth = true;
        Words.Clear();
        bool isInRow = _grid.ParentBox?.IsRowFlexContainer() == true;
        if (Own is null)
        {
            var across = SpaceOf(null, _grid.MinWidth, _grid.MaxWidth, _grid.ColumnGap, Frame.Across);
            var down = SpaceOf(_grid.Height, _grid.MinHeight, _grid.MaxHeight, _grid.RowGap, Frame.Down);
            var (columns, rows) = Arrange(across, down);
            TakeHeights(rows, down.Gap, g);
            double least = WidthFor(GridPurpose.Narrow);
            Own = new(least, Math.Max(least, WidthFor(GridPurpose.Wide)));

            // To layout, a cell is as wide as the longest word in it, whatever the style of the box around that says. It only looks at a min-width in a flex row.
            double WidthFor(GridPurpose purpose) => Math.Max(isInRow ? 0 : across.Least,
                Math.Min(SumOf(ColumnsFor(columns, across, purpose, g), across.Gap), InContent(_grid.Width, Frame.Across) ?? across.Most));
        }

        const int most = 1000;
        var (narrow, rest) = Own.Value;
        if (_grid.Width == "min-content")
            rest = narrow;

        // In a flex row, layout adds the border of an item to its least width twice.
        if (isInRow)
            narrow -= _grid.ActualBorderLeftWidth + _grid.ActualBorderRightWidth;
        for (double word = Math.Max(narrow, rest / most); rest > 0; rest -= word)
            Words.Add(new CssRectWord(this, "", hasSpaceBefore: false, hasSpaceAfter: false) { Width = Math.Min(word, rest) });
    }

    /// <summary>Lays the grid out again if it has got another height since then.</summary>
    public void FitHeight(ILayoutEnvironment g)
    {
        double height = Math.Max(0, _grid.Size.Height - Frame.Down);
        if (_isLaidOut && Math.Abs(height - Size.Height) > 0.01)
            LayOut(SpaceOf(height, height, height, _grid.RowGap), g);
    }

    protected override void PerformLayoutImp(ILayoutEnvironment g)
    {
        _saysWidth = false;
        Words.Clear();
        LayOut(SpaceDown(), g);
        _isLaidOut = true;
    }

    /// <param name="down">The space for the rows.</param>
    private void LayOut(TrackSpace down, ILayoutEnvironment g)
    {
        // At first, nobody knows where on a page something is.
        var environment = (HtmlLayoutEnvironment)g;
        bool hasPages = environment.HasPages;
        environment.IsWithoutPages |= hasPages;
        double width = Math.Max(0, _grid.AvailableWidth);
        var across = SpaceOf(width, 0, double.PositiveInfinity, _grid.ColumnGap);
        var (columns, rows) = Arrange(across, down);
        TakeHeights(rows, down.Gap, g);

        (double Start, double End)[] columnEdges;
        double[] heights;
        double? first = null;
        for (bool isAgain = false; ; isAgain = true)
        {
            columnEdges = EdgesOf(ColumnsFor(columns, across, GridPurpose.Layout, g), across.Gap, width, GridAlignment.Read(_grid.JustifyContent), IsReversed);
            foreach (var item in _items)
                LayOut(item, AreaOf(item, 0, item.IsButton ? null : HeightOf(rows, item.Rows, down.Gap)), g);
            AlignBaselines();
            heights = HeightsFor(rows, down);
            first ??= SumOf(heights, down.Gap);

            // What goes by the height of its rows may have another width now. Then the columns have to be found again, but only once (§12.1).
            if (isAgain || !AreWider(heights, down.Gap, g))
                break;
        }

        // What is wider then may be taller, too. In browsers, the grid is not.
        double tall = down.Size ?? Math.Clamp(first.Value, down.Least, Math.Max(down.Least, down.Most));
        if (down.Size is null && (GridItem.IsPart(_grid.RowGap, _templateRows) || GridItem.IsPart(_autoRows)))
        {
            // Now there is something to have a part of. That does not make the grid taller, and the items keep their places.
            down = SpaceOf(tall, down.Least, down.Most, _grid.RowGap) with { Times = _listed.Rows.Times };
            (_, rows) = Arrange(across, down);
            heights = HeightsFor(rows, down);
        }

        var rowEdges = EdgesOf(heights, down.Gap, tall, GridAlignment.Read(_alignContent), isReversed: false);
        if (hasPages)
        {
            environment.IsWithoutPages = false;
            double more = BreakPages(rowEdges, AreaOf, g);
            if (down.Size is null)
                tall += more;
        }

        foreach (var item in _items)
        {
            var (top, bottom) = (rowEdges[item.Rows.Start].Start, rowEdges[item.Rows.End - 1].End);
            var area = AreaOf(item, top, bottom - top);
            LayOut(item, area, g);
            Put(item, area, g);
        }

        Location = new PointF((float)_grid.ClientLeft, (float)_grid.ClientTop);
        Size = new SizeF((float)width, (float)Math.Max(tall, 0));
        Height = CssConstants.Auto;
        foreach (var (box, justifySelf, alignSelf) in _placed)
            Place(box, justifySelf, alignSelf, columnEdges, rowEdges, g);

        // All of them are in here now, as the grid may be moved.
        Boxes.Clear();
        foreach (var item in _items)
            Boxes.Add(item.Box);
        foreach (var (box, _, _) in _placed)
            Boxes.Add(box);
        if (_isOnLine)
            StandOnLine();

        double[] HeightsFor(List<Track> rows, TrackSpace space) =>
            TrackSizes.Find(rows, _items.ConvertAll(item => NeedDown(item, rows, space.Gap)), space, GridAlignment.Read(_alignContent).IsStretch, GridPurpose.Layout);

        Area AreaOf(GridItem item, double top, double? height)
        {
            var (left, right) = (columnEdges[item.Columns.Start].Start, columnEdges[item.Columns.End - 1].End);
            return new(IsReversed ? width - right : left, top, right - left, height);
        }
    }

    /// <summary>Finds the tracks of the grid, and gives the items their places in them.</summary>
    private (List<Track> Columns, List<Track> Rows) Arrange(TrackSpace across, TrackSpace down)
    {
        var (columns, rows) = (TrackList.Read(_templateColumns, across), TrackList.Read(_templateRows, down));
        GridAreas.Name(_grid, columns, rows);
        var (columnsBefore, rowsBefore) = GridPlaces.Find(_items, columns, rows, _grid.GridAutoFlow);
        _listed = (columns, columnsBefore, rows, rowsBefore);
        return (
            AllOf(columns, columnsBefore, TrackList.Read(_autoColumns, across), static item => item.Columns, static (item, span) => item.Columns = span),
            AllOf(rows, rowsBefore, TrackList.Read(_autoRows, down), static item => item.Rows, static (item, span) => item.Rows = span));
    }

    /// <summary>Puts the tracks that the items need besides those that the grid lists around them (§7.5).</summary>
    private List<Track> AllOf(TrackList listed, int before, TrackList others, Func<GridItem, GridSpan> spanOf, Action<GridItem, GridSpan> setSpan)
    {
        int count = before + listed.Count;
        foreach (var item in _items)
            count = Math.Max(count, spanOf(item).End);

        var pattern = others.Tracks.Count > 0 ? others.Tracks : [Track.Auto];
        var tracks = new List<Track>(count);
        for (int i = 0; i < count; i++)
        {
            int number = i - before;
            tracks.Add(number < 0 ? pattern[^(((-number - 1) % pattern.Count) + 1)]
                : number < listed.Tracks.Count ? listed.Tracks[number]
                : pattern[(number - listed.Tracks.Count) % pattern.Count]);
        }

        // A track that is there to fill the grid goes if nothing is in it, and its gap goes with it.
        var (start, length) = listed.Fitted.GetOffsetAndLength(listed.Tracks.Count);
        if (length == 0)
            return tracks;

        var isUsed = new bool[count];
        foreach (var item in _items)
            Array.Fill(isUsed, true, spanOf(item).Start, spanOf(item).Count);
        var kept = Enumerable.Range(0, count).Where(i => isUsed[i] || i < before + start || i >= before + start + length).ToList();
        foreach (var item in _items)
            setSpan(item, spanOf(item) with { Start = kept.BinarySearch(spanOf(item).Start) });
        return kept.ConvertAll(i => tracks[i]);
    }

    private double[] ColumnsFor(List<Track> columns, TrackSpace space, GridPurpose purpose, ILayoutEnvironment g) => TrackSizes.Find(
        columns, _items.ConvertAll(item => NeedAcross(item, columns, space.Gap, purpose, g)), space, GridAlignment.Read(_grid.JustifyContent).IsStretch, purpose);

    /// <summary>What an item needs in its columns.</summary>
    private Need NeedAcross(GridItem item, List<Track> columns, double gap, GridPurpose purpose, ILayoutEnvironment g)
    {
        // What is in a column with a fixed width does not matter, nor in one that takes a share of what is left.
        if (!columns.Exists(item.Columns, track => !track.Least.IsLength || !(track.Most.IsLength || (track.IsFlexible && purpose != GridPurpose.Wide))))
            return new Need(item.Columns, 0, 0, 0);

        item.Measure(g);
        var box = item.Box;
        box.GridAreaWidth = 0;
        double margins = item.Margins.Across, frame = item.Frame.Across;
        var (narrow, wide) = item.Content;
        double? own = item.IsWidthKnown ? item.BorderBoxOf(LengthOf(item.Width, 0), frame) : item.WidthByShape ?? item.SizeByContent(item.Width, null);
        if (own is { } given)
            (narrow, wide) = (given, given);

        double least = LimitOf(box.MinWidth, 0), most = LimitOf(box.MaxWidth, double.PositiveInfinity);
        (narrow, wide) = (Math.Max(least, Math.Min(narrow, most)), Math.Max(least, Math.Min(wide, most)));
        double minimum = own is not null && item.WidthByShape is null ? narrow
            : item.HasLeastWidth ? Math.Max(least, frame)
            : MinimumIn(columns, item.Columns, narrow, frame, margins, gap);
        return new Need(item.Columns, minimum + margins, narrow + margins, wide + margins);

        double LimitOf(string? size, double none) => GridItem.IsOfContent(size) ? item.SizeByContent(size, null) ?? none
            : GridItem.IsAuto(size) || size == CssConstants.None || GridItem.IsPart(size) ? none
            : item.BorderBoxOf(LengthOf(size!, 0), frame);
    }

    private static Need NeedDown(GridItem item, List<Track> rows, double gap)
    {
        double height = item.OwnHeight, margins = item.Margins.Down + item.Lowered, frame = item.Frame.Down;
        double minimum = item.IsHeightKnown ? height
            : item.HasLeastHeight ? frame + item.LimitsDown(frame).Min
            : MinimumIn(rows, item.Rows, height, frame, margins, gap);
        return new Need(item.Rows, minimum + margins, height + margins, height + margins);
    }

    /// <summary>How small an item can be whose style does not say it (§6.6).</summary>
    private static double MinimumIn(List<Track> tracks, GridSpan span, double content, double frame, double margins, double gap)
    {
        if (!tracks.Exists(span, static track => track.Least.Kind == TrackSizeKind.Auto) || (span.Count > 1 && tracks.Exists(span, static track => track.IsFlexible)))
            return frame;

        return SizeOf(tracks, span, gap, static track => track.Most) is { } most ? Math.Max(frame, Math.Min(content, most - margins)) : content;
    }

    /// <summary>The height of rows that do not go by what is in them, or null.</summary>
    private static double? HeightOf(List<Track> rows, GridSpan span, double gap) =>
        rows.Exists(span, static row => row.Least != row.Most) ? null : SizeOf(rows, span, gap, static row => row.Most);

    /// <summary>How long some tracks are, or null if they have no fixed size.</summary>
    private static double? SizeOf(List<Track> tracks, GridSpan span, double gap, Func<Track, TrackSize> sizeOf)
    {
        double sum = (span.Count - 1) * gap;
        for (int i = span.Start; i < span.End; i++)
        {
            if (!sizeOf(tracks[i]).IsLength)
                return null;
            sum += sizeOf(tracks[i]).Value;
        }

        return sum;
    }

    /// <summary>Has the items of a row that ask for it stand on one line. What is above that is in the way of the others.</summary>
    private void AlignBaselines()
    {
        foreach (var row in _items.Where(static item => item.Align.IsBaseline && !item.IsAlignedByMargins.Down).GroupBy(static item => item.Rows.Start))
        {
            var lines = row.Select(static item => (Item: item, Line: item.Margins.Top + LineOf(item.Box))).ToList();
            double lowest = lines.Max(static found => found.Line);
            foreach (var (item, line) in lines)
                item.Lowered = lowest - line;
        }

    }

    /// <summary>
    /// Has the grid stand on its first item if it is in a line itself, or on the first one in that row that asks for it (§10.6). Layout looks for a word in here
    /// that stands there. With no item, the grid stands on its end.
    /// </summary>
    private void StandOnLine()
    {
        double line = Location.Y + Size.Height + _grid.ActualPaddingBottom + _grid.ActualBorderBottomWidth + _grid.ActualMarginBottom;
        if (_items.Count > 0)
        {
            int row = _items.Min(static item => item.Rows.Start);
            var first = _items.Where(item => item.Rows.Start == row).MinBy(static item => (!item.Align.IsBaseline, item.Columns.Start))!.Box;
            line = first.Location.Y + LineOf(first);
        }

        Words.Clear();
        Words.Add(new CssRectWord(this, "", hasSpaceBefore: false, hasSpaceAfter: false) { Top = line - (ActualFont.Height * 0.8) });
    }

    /// <summary>How far down the first line in an item is. Without one, an item stands on its end.</summary>
    private static double LineOf(CssBox box) => (CssLayoutEngine.FirstLineBaseline(box) ?? box.ActualBottom) - box.Location.Y;

    /// <summary>Tells the items what is known of their heights before they are laid out. How wide some of them are goes by that.</summary>
    private void TakeHeights(List<Track> rows, double gap, ILayoutEnvironment g)
    {
        foreach (var item in _items)
        {
            item.AreaHeight = HeightOf(rows, item.Rows, gap);
            item.WidthByShape = null;
            if (item is { HasShape: true, IsHeightKnown: true })
                item.TakeWidthByShape(item.BorderBoxOf(LengthOf(item.Height, 0), item.Frame.Down), g);
        }
    }

    /// <summary>Whether an item with a shape, or with a picture in it that is a part of its height, may be wider now that its rows have one.</summary>
    private bool AreWider(double[] heights, double gap, ILayoutEnvironment g)
    {
        bool isAny = false;
        foreach (var item in _items)
        {
            double height = SumOf(heights.AsSpan(item.Rows.Start, item.Rows.Count), gap);
            if (item.HasShape && item.WidthByShape is null && !item.IsHeightKnown && !item.IsAlignedByMargins.Down && item.Align.IsStretch
                && item.TakeWidthByShape(height - item.Margins.Down, g))
            {
                isAny = true;
                if (!item.FillsAcross)
                    item.LaidOut = null;
            }

            if (item.AreaHeight is null && item.HoldsPictureOfHeight)
                (item.AreaHeight, isAny) = (height, true);
        }

        return isAny;
    }

    /// <summary>The height of the content of the grid, which layout has found if it does not go by what is in it.</summary>
    private TrackSpace SpaceDown()
    {
        double frame = Frame.Down;
        var limits = _grid.ToContentBoxBounds(_grid.ResolveBlockSizeBounds(), frame);
        double? height = GridAlignment.Read(_grid.AlignSelf).IsStretch && _grid.TryGetInsetDerivedContentHeight(out double between) ? between
            : _grid.TryGetAspectRatioBlockHeight(out double byShape) ? limits.Clamp(Math.Max(0, byShape - frame))
            : _grid.HeightPercentageResolvesToAuto() ? null
            : !GridItem.IsPart(_grid.Height) ? InContent(_grid.Height, frame) is { } given ? limits.Clamp(given) : null
            : _grid.Size.Height > 0 ? limits.Clamp(Math.Max(0, _grid.Size.Height - frame)) : null;
        return SpaceOf(height, limits.Min, limits.Max, _grid.RowGap);
    }

    /// <summary>What the style says about the space for the tracks. What is a part of something else is not known before that is laid out.</summary>
    private TrackSpace SpaceOf(string? size, string? least, string? most, string? gap, double frame) =>
        SpaceOf(InContent(size, frame), InContent(least, frame) ?? 0, InContent(most, frame) ?? double.PositiveInfinity, gap);

    private TrackSpace SpaceOf(double? size, double least, double most, string? gap) => new(
        size, least, most, string.IsNullOrEmpty(gap) || gap == CssConstants.Normal ? 0 : Math.Max(0, LengthOf(gap, size ?? 0)), LengthOf);

    /// <summary>A size in the style of the grid without the borders and the padding, or null if it is not a length.</summary>
    private double? InContent(string? size, double frame) =>
        GridItem.IsAuto(size) || size == CssConstants.None || GridItem.IsOfContent(size) || GridItem.IsPart(size) ? null
        : Math.Max(0, LengthOf(size!, 0) - (_grid.BoxSizing.Equals("border-box", StringComparison.OrdinalIgnoreCase) ? frame : 0));

    /// <summary>Where the tracks begin and end, counted from where the first line is by default.</summary>
    private static (double Start, double End)[] EdgesOf(double[] sizes, double gap, double space, GridAlignment alignment, bool isReversed)
    {
        var edges = new (double, double)[sizes.Length];
        var (at, between) = alignment.Spread(space - SumOf(sizes, gap), sizes.Length, isReversed);
        for (int i = 0; i < sizes.Length; i++)
        {
            edges[i] = (at, at + sizes[i]);
            at += sizes[i] + gap + between;
        }

        return edges;
    }

    private static double SumOf(ReadOnlySpan<double> sizes, double gap)
    {
        double sum = Math.Max(0, sizes.Length - 1) * gap;
        foreach (double size in sizes)
            sum += size;
        return sum;
    }

    private double LengthOf(string length, double all) => Math.Clamp(ParseLengthWithLineHeight(length, all), -Longest, Longest);

    /// <summary>A size in the style of a box. The zoom of the box comes on top of what is there.</summary>
    internal static string Pixels(double size, CssBox box) =>
        string.Create(CultureInfo.InvariantCulture, $"{size / (box.EffectiveZoom > 0 ? box.EffectiveZoom : 1):0.####}px");
}
