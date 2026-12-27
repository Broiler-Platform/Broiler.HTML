using System;
using System.Collections.Generic;
using System.Linq;
using Broiler.CSS;
using Broiler.HTML.Orchestration.IR;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration;

// Boxes that are not where the flow puts them, but at a place in the window, or in another box: their frame. Split out of
// EndlessWindow.cs for size.
//
// The page is first laid out with them at the start of their frame, each as tall as its content. Then the frame is made as tall
// as that takes, and they are put where they belong. The window gets as tall as the page, or taller if one of them needs that.
internal sealed partial class EndlessWindow
{
    private static readonly Property
        Top = new(static box => box.Top, static (box, value) => box.Top = value),
        Bottom = new(static box => box.Bottom, static (box, value) => box.Bottom = value),
        MarginTop = Margin(static box => box.MarginTop, static (box, value) => box.MarginTop = value),
        MarginBottom = Margin(static box => box.MarginBottom, static (box, value) => box.MarginBottom = value),
        MarginLeft = Margin(static box => box.MarginLeft, static (box, value) => box.MarginLeft = value),
        MarginRight = Margin(static box => box.MarginRight, static (box, value) => box.MarginRight = value);

    /// <summary>The boxes that wait for the height of their frame, the outer ones first.</summary>
    private readonly OrderedDictionary<CssBox, PlacedBox> _placed = [];

    /// <summary>
    /// The boxes that get the height of a frame, or a part of it, in the end: those of <see cref="_placed"/> that ask for it, and
    /// those in the flow that fill one of them.
    /// </summary>
    private readonly HashSet<CssBox> _filling = [];

    /// <summary>The frames that have been made taller for what is placed in them.</summary>
    private readonly HashSet<CssBox> _raised = [];

    /// <summary>The boxes that fill the window in quirks mode, and the <c>max-height</c> of each.</summary>
    private readonly Dictionary<CssBox, string> _fillers = [];

    /// <summary>The placed box that is looked at, or that has the one in it that is.</summary>
    private PlacedBox? _place;

    /// <summary>Whether there are boxes that layout itself places by where the window ends.</summary>
    private bool _hasBoxesAtEnd;

    /// <summary>How high the window has to be at least.</summary>
    private double _leastHeight;

    /// <summary>Where the window ends. It is null if nothing on the page goes by that.</summary>
    public float? End { get; private set; }

    /// <summary>Finds out how a box is placed.</summary>
    /// <returns>Null for a box in the flow, and for one that has nothing to do with the height of any frame.</returns>
    private PlacedBox? PlaceOf(CssBox box)
    {
        CssBox? frame;
        string? top = Given(box.Top), bottom = Given(box.Bottom);
        bool isInFlow = box.Position == CssConstants.Relative;
        if (isInFlow)
        {
            // It is moved by half of a height that is taken, for example. That would come to nothing.
            frame = ContainerOf(box);
            if (!GoesByWindow(top, isInTallBox: true) || !_tall.ContainsKey(frame) || LengthOf(box, top!, UsualHeight) <= 0)
                return null;
            bottom = null;
        }
        else if (box.Position is not (CssConstants.Absolute or CssConstants.Fixed))
        {
            _hasBoxesAtEnd |= bottom is not null && box.Position == "sticky";
            return null;
        }
        else if (page.PlacesAnchoredBoxes && IsAnchored(box))
        {
            _hasBoxesAtEnd = true;
            return null;
        }
        else if (!TryFindFrame(box, out frame))
        {
            return null;
        }

        // Vertical text is only put in its place. It is as tall as its lines are long.
        string? height = Given(HeightOf(box).Get(box));
        bool isVertical = IsVertical(box),
            hasHeight = !isInFlow && !isVertical && GoesByWindow(height, isInTallBox: true) && !IsShape(box),
            hasMinHeight = !isInFlow && GoesByWindow(box.MinHeight, isInTallBox: true);
        if (frame is null && bottom is null && !hasHeight && !hasMinHeight
            && !GoesByWindow(top, isInTallBox: true) && !GoesByWindow(box.MaxHeight, isInTallBox: true))
        {
            return null;
        }

        return new PlacedBox
        {
            Frame = frame,
            Around = _place,
            IsInFlow = isInFlow,
            Top = top,
            Bottom = bottom,
            Height = hasHeight ? height : null,
            MinHeight = hasMinHeight ? box.MinHeight : null,
            IsStretched = top is not null && bottom is not null && height is null && !isVertical && !box.IsReplaced
                && box.AlignSelf is null or "" or CssConstants.Auto or CssConstants.Normal or "stretch",
            UsualFrame = frame is null ? UsualHeight
                : _tall.TryGetValue(frame, out var tall) ? tall.Height + PaddingsOf(frame)
                : InnerHeightOf(frame),
        };
    }

    /// <summary>Takes from a placed box what it has of the height of its frame.</summary>
    private void TakePlace(CssBox box, PlacedBox place)
    {
        _placed.Add(box, place);
        if (place.IsInFlow)
        {
            TakeHeight(box, WholeOf(box));
            return;
        }

        if (place.IsStretched)
        {
            double insets = LengthOf(box, place.Top!, place.UsualFrame) + LengthOf(box, place.Bottom!, place.UsualFrame);
            _tall[box] = (Math.Max(0, place.UsualFrame - insets - box.ActualMarginTop - box.ActualMarginBottom - EdgesOf(box)), place);
            LetContentCount(box);
        }

        if (place.IsStretched || place.Height is not null)
            _filling.Add(box);
        TakeHeight(box, place.UsualFrame);
        (place.NaturalHeight, place.NaturalMinHeight) = (box.Height, box.MinHeight);
    }

    /// <summary>Puts a box at the start of its frame, where it waits until it is known how tall that is.</summary>
    private void Lift(CssBox box, PlacedBox place)
    {
        _place = place;
        if (place.IsInFlow)
        {
            Change(box, Top, CssConstants.Auto);
        }
        else
        {
            if (place.Top is not null || place.Bottom is not null)
            {
                Change(box, Top, "0");
                Change(box, Bottom, CssConstants.Auto);
            }

            Change(box, Height, place.NaturalHeight);
            Change(box, MinHeight, place.NaturalMinHeight);
            foreach (var (inner, _, minHeight) in place.AsTall)
                Change(inner, MinHeight, minHeight);
            if (box.IsSpecifiedMarginTopAuto)
                FreeMargins(MarginTop, MarginBottom);
            if (box.IsSpecifiedMarginLeftAuto)
                FreeMargins(MarginLeft, MarginRight);
        }

        _place = null;

        // The last layout has put the box in the middle by giving it other margins. It remembers only of the first one that this
        // was auto. If that has got a length, both were.
        void FreeMargins(Property first, Property second)
        {
            if (first.Get(box) != "0")
                Change(box, second, CssConstants.Auto);
            Change(box, first, CssConstants.Auto);
        }
    }

    /// <summary>
    /// Ends the window where the page ends that has been laid out in it, and has the boxes in their places that wait for that.
    /// </summary>
    /// <param name="height">How high the window counts as until then.</param>
    private void EndWithPage(float? height)
    {
        bool isAnyWaiting = _placed.Count > 0 || _hasBoxesAtEnd;
        LeaveOthers(place => IsTall(place.Frame!) || (place.Around is not { IsLeft: true } && InnerHeightOf(place.Frame!) < place.UsualFrame - 0.5));
        var plan = page.LookAtPage();
        for (bool isLast = false; ; isLast = true)
        {
            // A frame may itself be in a placed box, so that this goes on from the inner ones to the outer ones.
            for (int round = 0; round < 4 && MakeRoom(plan); round++)
                plan = LayOutAgain();

            if (!isAnyWaiting && _raised.Count == 0)
                return;

            End = Place(plan);
            ShareOut();
            page.LayOutPage(End, isAgain: true);
            if (isLast || !Loosen())
                return;

            ShareOut();
            plan = LayOutAgain();
        }

        PaintPlan LayOutAgain()
        {
            page.LayOutPage(height, isAgain: true);
            return page.LookAtPage();
        }
    }

    /// <summary>
    /// The boxes that may be less tall than in a window with a height: those that a height has been taken from, those that have
    /// one of them in the flow, and those beside it that layout makes as tall as it.
    /// </summary>
    private HashSet<CssBox> BoxesThatMayShrink()
    {
        var shrunk = new HashSet<CssBox>();
        if (_placed.Count > 0 || _growing.Count > 0)
            Visit(root, isStretched: false);
        return shrunk;

        bool Visit(CssBox box, bool isStretched)
        {
            bool isTall = isStretched || IsTall(box) || FillsWindow(box);
            bool stretches = Stretches(box), holdsOne = false;
            foreach (var child in box.Boxes)
                holdsOne |= Visit(child, isTall && stretches) && child.Position is not (CssConstants.Absolute or CssConstants.Fixed);

            if (holdsOne && stretches && !isTall)
            {
                foreach (var child in box.Boxes)
                    Visit(child, isStretched: true);
            }

            if (isTall || holdsOne)
                shrunk.Add(box);
            return isTall || holdsOne;
        }
    }

    /// <summary>Whether a box has its height, or its least height, from the window.</summary>
    private bool IsTall(CssBox box) => UsualHeightOf(box) is not null;

    /// <summary>How tall the content of a box is in a window of the usual height. It is null if the box does not go by the window.</summary>
    private double? UsualHeightOf(CssBox box)
    {
        double? height = _tall.TryGetValue(box, out var tall) && tall.By is not { IsLeft: true } ? tall.Height : null;
        return _atLeastTall.TryGetValue(box, out var least) && least.By is not { IsLeft: true } ? Math.Max(height ?? 0, least.Height) : height;
    }

    /// <summary>
    /// Gives their place back to the boxes in a frame that is as tall as it would be in a window with a height. That window has
    /// nothing to do with them.
    /// </summary>
    /// <param name="hasShrunk">Whether the frame of a box may be less tall than it would be there.</param>
    /// <returns>Whether there are any.</returns>
    private bool LeaveOthers(Predicate<PlacedBox> hasShrunk)
    {
        var placed = _placed.ToList();
        _placed.Clear();
        foreach (var (box, place) in placed)
        {
            if (place.Frame is null || hasShrunk(place))
            {
                _placed.Add(box, place);
                continue;
            }

            place.IsLeft = true;
            for (int i = place.Changes.Count - 1; i >= 0; i--)
            {
                // What goes by the window itself, and not by the frame, stays as it is.
                var (changed, property, value) = _changes[place.Changes[i]];
                if (GoesByWindow(value) && property != Top && property != Bottom)
                    continue;

                property.Set(changed, value);
            }
        }

        return _placed.Count < placed.Count;
    }

    /// <summary>
    /// Makes boxes tall enough for what is in them, now that the page has been laid out. A frame that is as tall as the window
    /// often has nothing in it but a text in its middle.
    /// </summary>
    /// <returns>Whether the page has to be laid out again for that.</returns>
    private bool MakeRoom(PaintPlan plan)
    {
        int before = _changes.Count;
        foreach (var inFrame in _placed.Where(static placed => placed.Value.Frame is not null).ToLookup(static placed => placed.Value.Frame!))
        {
            var frame = inFrame.Key;
            var contents = ContentsOf(frame, plan);
            double height = InnerHeightOf(frame), room = inFrame.Max(placed => RoomFor(placed.Key, placed.Value, height, contents));
            if (IsBehindNothing(inFrame, contents))
                room = Math.Max(room, inFrame.First().Value.UsualFrame);
            if (room <= height + 0.5)
                continue;

            // This is not the first time if there are words in the middle of the frame. They go down by half of what is added.
            Raise(frame, _raised.Contains(frame) ? room + room - height : room);
        }

        foreach (var shape in _shapes)
        {
            if (ContentsOf(shape, plan).Words.Exists(word => word.Bottom > shape.ActualBottom + 0.5))
            {
                Change(shape, MinHeight, shape.Height);
                Change(shape, Height, CssConstants.Auto);
            }
        }

        foreach (var (box, usual) in _growing)
        {
            if (box.Size.Height < usual - 0.5)
                Change(box, Height, CssConstants.Auto);
        }

        foreach (var backdrop in _backdrops)
        {
            if (backdrop.Size.Height < 0.5 && TallAround(backdrop) is { } around && !_raised.Contains(around))
                Raise(around, UsualHeightOf(around)!.Value + PaddingsOf(around));
        }

        return _changes.Count > before;
    }

    /// <summary>
    /// Whether there are only pictures in the background of a frame, and nothing before them. They would not show if it were as
    /// tall as its content.
    /// </summary>
    private static bool IsBehindNothing(IEnumerable<KeyValuePair<CssBox, PlacedBox>> inFrame, Contents contents) =>
        contents.Words.Count == 0 && inFrame.Any(static placed => placed.Value.Shows && IsBackdrop(placed.Key));

    /// <summary>Makes a frame at least so tall between its borders.</summary>
    private void Raise(CssBox frame, double height)
    {
        _raised.Add(frame);
        Change(frame, frame.Display == CssConstants.TableCell ? Height : MinHeight, Pixels(HeightFor(frame, height)));
    }

    /// <summary>Puts all boxes where they belong, in a window that reaches to the end of the page.</summary>
    /// <returns>Where the window ends. That is below the page if a box in the window needs it.</returns>
    private float Place(PaintPlan plan)
    {
        double end = page.Location.Y + page.ActualSize.Height, window = Math.Max(end, _leastHeight);
        var inWindow = _placed.Where(static placed => placed.Value.Frame is null).ToList();
        if (inWindow.Count > 0)
        {
            var contents = ContentsOf(frame: null, plan);
            window = Math.Max(window, IsBehindNothing(inWindow, contents) ? UsualHeight : 0);
            window = Math.Max(window, inWindow.Max(placed => RoomFor(placed.Key, placed.Value, end, contents)));
        }

        foreach (var (box, place) in _placed)
            place.Start = box.Location.Y - StartOf(place.Frame);

        var heights = new Dictionary<CssBox, double>();
        foreach (var (box, place) in _placed)
        {
            double frame = place.Frame is null ? window
                : InnerHeightOf(place.Frame) + (heights.TryGetValue(place.Frame, out double height) ? height - place.Frame.Size.Height : 0);
            heights[box] = PlaceIn(frame, box, place);
        }

        // A grid or a column shares out only a height that it has been given, and not a least height.
        foreach (var frame in _raised)
        {
            if (Given(frame.Height) is null && !IsVertical(frame))
                Change(frame, Height, Pixels(HeightFor(frame, InnerHeightOf(frame))));
        }

        // The window ends where html and body do. They need not fill it once more, which would come on top of their margins.
        foreach (var box in root.Boxes.SelectMany(static box => box.Boxes.Prepend(box)).Where(FillsWindow))
        {
            _fillers.TryAdd(box, box.MaxHeight);
            Change(box, MaxHeight, Pixels(HeightFor(box, InnerHeightOf(box))));
        }

        return (float)window;
    }

    /// <summary>Puts a box where it belongs in a frame of a height, and gives it the part of that height that it asks for.</summary>
    /// <returns>How tall it is then.</returns>
    private double PlaceIn(double frame, CssBox box, PlacedBox place)
    {
        double height = box.Size.Height;
        if (place.IsInFlow)
        {
            Change(box, Top, Pixels(PartsOf(box, place.Top!).In(frame - PaddingsOf(place.Frame!))));
            return height;
        }

        double before = place.Top is { } top ? PartsOf(box, top).In(frame) + box.ActualMarginTop : place.Bottom is null ? place.Start : 0,
            after = place.Bottom is { } bottom ? PartsOf(box, bottom).In(frame) + box.ActualMarginBottom : 0;
        if (place.Top is not null || place.Bottom is not null)
        {
            Change(box, Top, InsetIn(frame, box, place.Top));
            Change(box, Bottom, InsetIn(frame, box, place.Bottom));
        }

        double most = frame - before - after, edges = EdgesNotInHeight(box), least = place.Shows ? height : 0;
        if (place.IsStretched || place.Height is not null)
        {
            height = Math.Max(least, place.IsStretched ? most : Math.Min(PartsOf(box, place.Height!).In(frame) + edges, most));
            Change(box, Height, Pixels(Math.Max(0, height - edges)));

            // What is left is for the box in it that would be as tall as the window. It holds a dialog in its middle, for example.
            if (place.AsTall is [var (inner, length, _)])
            {
                double rest = inner.Size.Height + height - box.Size.Height;
                Change(inner, MinHeight, Pixels(Math.Min(rest - EdgesNotInHeight(inner), PartsOf(inner, length).In(frame))));
            }
        }

        if (place.MinHeight is not null && Math.Min(PartsOf(box, place.MinHeight).In(frame) + edges, most) is var min && min > height)
        {
            height = min;
            Change(box, MinHeight, Pixels(height - edges));
        }

        return height;
    }

    /// <summary>
    /// Gives a frame the height that it has in a window of the usual height, if boxes have got into each other's way in less. The
    /// page has been made for that.
    /// </summary>
    /// <returns>Whether that is so. All boxes wait for their places again then.</returns>
    private bool Loosen()
    {
        PaintPlan? plan = null;
        var tight = new List<PlacedBox>();
        foreach (var inFrame in _placed.ToLookup(static placed => placed.Value.Frame))
        {
            var first = inFrame.First().Value;
            if ((inFrame.Key is null ? End!.Value : InnerHeightOf(inFrame.Key)) >= first.UsualFrame - 0.5)
                continue;

            var contents = ContentsOf(inFrame.Key, plan ??= page.LookAtPage());
            if (contents.Placed.Values.Any(box => box.Place is { NeedsRoom: true, GoesByFrame: true } && CoversOf(box, contents) is var covers
                && ((covers.Box && !box.Place.Covers.Box) || (covers.Words && !box.Place.Covers.Words))))
            {
                tight.Add(first);
            }
        }

        if (tight.Count == 0)
            return false;

        foreach (var frame in _raised)
        {
            if (!IsVertical(frame))
                Change(frame, Height, CssConstants.Auto);
        }

        foreach (var (box, place) in _placed)
            Lift(box, place);
        foreach (var (box, limit) in _fillers)
            Change(box, MaxHeight, limit);
        foreach (var place in tight)
        {
            if (place.Frame is null)
                _leastHeight = place.UsualFrame;
            else
                Raise(place.Frame, place.UsualFrame);
        }

        return true;
    }

    /// <summary>Whether layout makes a box as tall as the window in quirks mode, if the page does not give it another height.</summary>
    private bool FillsWindow(CssBox box) => page.IsQuirksMode && box.HtmlTag?.Name.ToLowerInvariant() is "html" or "body";

    private static Property Margin(Func<CssBox, string> get, Action<CssBox, string> set) => new(get, (box, value) =>
    {
        set(box, value);
        box.InvalidateActualMargins();
    });

    /// <summary>What the page says about where a box is placed, and what is known of that.</summary>
    private sealed class PlacedBox
    {
        /// <summary>What the box is placed in. It is null for the window.</summary>
        public CssBox? Frame { get; init; }

        /// <summary>The placed box that this one is in.</summary>
        public PlacedBox? Around { get; init; }

        /// <summary>Whether the box is only moved from its place in the flow.</summary>
        public bool IsInFlow { get; init; }

        public string? Top { get; init; }

        public string? Bottom { get; init; }

        /// <summary>The height of the box, if that goes by the frame or the window.</summary>
        public string? Height { get; init; }

        /// <inheritdoc cref="Height"/>
        public string? MinHeight { get; init; }

        /// <summary>Whether the box reaches from one place in the frame to another.</summary>
        public bool IsStretched { get; init; }

        /// <summary>How tall the frame is in a window of the usual height, not counting its borders.</summary>
        public double UsualFrame { get; init; }

        /// <summary>Whether the box shows in such a window.</summary>
        public bool Shows { get; set; } = true;

        /// <summary>Whether it shows, and does so in the frame.</summary>
        public bool NeedsRoom { get; set; } = true;

        /// <summary>Whether the box is elsewhere in a taller frame, or taller there.</summary>
        public bool GoesByFrame { get; set; }

        /// <summary>Whether the box, and whether its words lie over others in such a window. The page wants that then.</summary>
        public (bool Box, bool Words) Covers { get; set; }

        /// <summary>The height that the box has while it waits.</summary>
        public string NaturalHeight { get; set; } = CssConstants.Auto;

        /// <inheritdoc cref="NaturalHeight"/>
        public string NaturalMinHeight { get; set; } = CssConstants.Auto;

        /// <summary>
        /// The boxes in the flow of a box in the window that would themselves be as tall as the window, each with the length that
        /// says so and its least height while it waits.
        /// </summary>
        public List<(CssBox Box, string Length, string MinHeight)> AsTall { get; } = [];

        /// <summary>How far the box is from the start of the frame while it waits.</summary>
        public double Start { get; set; }

        /// <summary>Whether the box has got its place back, as the window has nothing to do with its frame.</summary>
        public bool IsLeft { get; set; }

        /// <summary>What has been changed for the box and in it.</summary>
        public List<int> Changes { get; } = [];
    }
}
