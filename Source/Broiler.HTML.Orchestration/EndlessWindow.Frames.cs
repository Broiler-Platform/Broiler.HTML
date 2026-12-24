using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using Broiler.CSS;
using Broiler.HTML.Dom.Utils;
using Broiler.HTML.Orchestration.IR;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration;

// What boxes are placed in, how tall that has to be, and what else is in there. Split out of EndlessWindow.Placed.cs for size.
internal sealed partial class EndlessWindow
{
    /// <summary>
    /// Finds what an absolutely positioned or fixed box is placed in (CSS 2.1 §10.1): one of those around it, or the window, for
    /// which <paramref name="frame"/> is null.
    /// </summary>
    /// <returns>
    /// Whether that is known. A text has no height that a box in it could go by, and a document in the page has its own window.
    /// </returns>
    private bool TryFindFrame(CssBox box, out CssBox? frame)
    {
        frame = null;
        bool isFixed = box.Position == CssConstants.Fixed, isInTopLayer = box.IsTopLayerBox;
        for (var around = box.ParentBox; around?.ParentBox is not null; around = around.ParentBox)
        {
            if (around.IsNestedBrowsingContextRoot)
                return false;
            if (isInTopLayer)
                continue;

            bool holdsAll = around.EstablishesNonPositionAbsPosContainingBlock() && around.Display != CssConstants.Inline;
            if (isFixed ? holdsAll : IsPositioned(around) || (page.PlacesAnchoredBoxes && holdsAll))
            {
                frame = around;
                return around.Display != CssConstants.Inline;
            }

            // The text around the box has been split since there is a block in it.
            if (!isFixed && around.SplitPositionedAncestor is { } text && IsPositioned(text))
                return false;
        }

        return true;

        static bool IsPositioned(CssBox box) => box.Position is CssConstants.Relative or CssConstants.Absolute or CssConstants.Fixed;
    }

    /// <summary>Whether a box has its place beside another one (CSS Anchor Positioning), wherever that is.</summary>
    private static bool IsAnchored(CssBox box) =>
        box.PositionArea is not (null or "" or CssConstants.None)
        || new[] { box.Top, box.Bottom, box.Left, box.Right }.Any(static inset => inset?.Contains("anchor", StringComparison.OrdinalIgnoreCase) == true);

    /// <summary>Finds out about the placed boxes what can be seen only in a window with a height.</summary>
    /// <param name="usual">The page in a window of the usual height.</param>
    private void LookAtPlaced(PaintPlan usual)
    {
        foreach (var inFrame in _placed.ToLookup(static placed => placed.Value.Frame))
        {
            var frame = inFrame.Key;
            var contents = ContentsOf(frame, usual);
            foreach (var (box, place) in inFrame)
            {
                var bounds = usual.Moved(box, box.Bounds);
                bool isEmpty = bounds is not { Width: > 0, Height: > 0 };

                // The page can be scrolled to show what is below the window, but not a fixed box.
                double start = StartOf(frame), height = frame is null && box.Position != CssConstants.Fixed
                    ? Math.Max(place.UsualFrame, page.ActualSize.Height) : place.UsualFrame;
                bool isInFrame = isEmpty || (bounds.Bottom > start && bounds.Top < start + height
                    && bounds.Right > (frame?.Location.X ?? 0) && bounds.Left < (frame?.ActualRight ?? double.PositiveInfinity));

                place.Shows = box.Visibility == CssConstants.Visible && !IsInTransparentOne(box, frame)
                    && (isInFrame || (!Clips(frame) && bounds.Bottom > 0 && bounds.Right > 0));
                place.NeedsRoom = place.Shows && isInFrame;
                place.GoesByFrame = place.IsStretched || place.Height is not null || StartIn(box, place, usual).Share != 0;

                // In a page that goes on below the window, a box in the window lies over what has been scrolled there.
                if (place.NeedsRoom && place.GoesByFrame && (frame is not null || page.ActualSize.Height <= UsualHeight + 0.5))
                    place.Covers = CoversOf(contents.Placed[box], contents);
            }
        }
    }

    /// <summary>
    /// How tall a frame has to be for a box to show in it, and not to cover what it is below of. The frame gets no taller for that
    /// than in a window of the usual height, unless the box would be cut off. It sticks out there, too.
    /// </summary>
    /// <param name="height">How tall the frame is.</param>
    private double RoomFor(CssBox box, PlacedBox place, double height, Contents contents)
    {
        if (!place.NeedsRoom)
            return 0;

        bool isCutOff = Clips(place.Frame) || place.IsStretched || place.Height is not null;
        if (place is { Top: { } top, Bottom: { } bottom })
        {
            var (before, after) = (PartsOf(box, top), PartsOf(box, bottom));
            return RoomOf(before.Rest + box.ActualMarginTop + box.Size.Height + box.ActualMarginBottom + after.Rest, 1 - before.Share - after.Share);
        }

        var (_, start, bounds, words) = contents.Placed[box];
        var heightInFrame = place.Height is null ? default(Parts?) : PartsOf(box, place.Height);
        double room = Math.Max(RoomOf(start.Rest + bounds.Height, 1 - start.Share), RoomAbove(start));

        // With a part of the height of the frame, a box at the end starts farther up.
        if (place is { Top: null, Bottom: not null } && heightInFrame is { Share: < 1 } part)
            room = Math.Max(room, RoomAbove(new Parts(start.Share - part.Share, start.Rest + bounds.Height - part.Rest - EdgesNotInHeight(box))));
        return room;

        double RoomAbove(Parts start)
        {
            // Whether a box covers something does not depend on the frame if it is always at the same place, or as tall as that.
            // Nor is there anything to be done if the page wants it to.
            double room = RoomOf(-start.Rest, start.Share);
            if (start.Share <= 0 || place.Covers.Box || heightInFrame is { Share: >= 1 })
                return room;

            // The words of a box may be wider than it is.
            float left = words.Aggregate(bounds.Left, static (left, word) => Math.Min(left, word.Left)),
                right = words.Aggregate(bounds.Right, static (right, word) => Math.Max(right, word.Right));
            foreach (var word in contents.Words)
            {
                if (word.Right > left && word.Left < right)
                    room = Math.Max(room, RoomOf(Math.Min(word.Bottom - StartOf(place.Frame), height) - start.Rest, start.Share));
            }

            foreach (var other in contents.Placed.Values)
            {
                if (other.Place != place && other.Place.NeedsRoom && other.Bounds.Right > left && other.Bounds.Left < right)
                    room = Math.Max(room, RoomOf(other.Start.Rest + other.Bounds.Height - start.Rest, start.Share - other.Start.Share));
            }

            return room;
        }

        double RoomOf(double pixels, double share) => share < 0.001 ? 0
            : Math.Min(pixels / share, isCutOff ? Math.Max(pixels, place.UsualFrame) : place.UsualFrame);
    }

    /// <summary>Where a box starts in its frame, as its transform leaves it.</summary>
    private Parts StartIn(CssBox box, PlacedBox place, PaintPlan plan)
    {
        double moved = plan.Moved(box, box.Bounds).Top - box.Location.Y;
        if (place.Top is not null)
        {
            var top = PartsOf(box, place.Top);
            return top with
            {
                Rest = top.Rest + moved + (place.IsInFlow
                    ? box.Location.Y - StartOf(place.Frame) - (top.Share * PaddingsOf(place.Frame!))
                    : box.ActualMarginTop),
            };
        }

        if (place.Bottom is not null)
        {
            var bottom = PartsOf(box, place.Bottom);
            return new Parts(1 - bottom.Share, moved - box.Size.Height - box.ActualMarginBottom - bottom.Rest);
        }

        return new Parts(0, box.Location.Y - StartOf(place.Frame) + moved);
    }

    /// <summary>
    /// What a length comes to in a frame. All of the window is all of the frame here. Less of it, such as the <c>50vh</c> of a
    /// dialog, is what it would be in a window of the usual height.
    /// </summary>
    private Parts PartsOf(CssBox box, string length)
    {
        double rest = LengthOf(box, length), share = (LengthOf(box, length, UsualHeight) - rest) / UsualHeight;
        return IsAllOfWindow(box, length) ? new Parts(share + 1, rest - UsualHeight) : new Parts(share, rest);
    }

    private bool IsAllOfWindow(CssBox box, string length) =>
        GoesByWindow(length) && LengthOf(box, length) - LengthOf(box, WithoutWindow(length, isInTallBox: false, "0px")) > UsualHeight - 1;

    private string InsetIn(double frame, CssBox box, string? inset) =>
        inset is null ? CssConstants.Auto : IsAllOfWindow(box, inset) ? Pixels(PartsOf(box, inset).In(frame)) : inset;

    /// <summary>Looks at what shows in a frame.</summary>
    private Contents ContentsOf(CssBox? frame, PaintPlan plan)
    {
        var contents = new Contents();
        Visit(frame ?? root, contents.Words);
        return contents;

        void Visit(CssBox box, List<RectangleF> words)
        {
            int first = words.Count;
            if (box.Visibility == CssConstants.Visible)
            {
                foreach (var word in box.Words)
                {
                    if (word.IsImage || !(word.IsSpaces || word.IsLineBreak))
                        words.Add(word.Rectangle);
                }

                if (box.IsReplaced && box.Words.Count == 0)
                    words.Add(box.Bounds);
            }

            foreach (var child in box.Boxes)
            {
                if (child.Display == CssConstants.None || child is PlaceholderBox || IsTransparent(child))
                    continue;

                if (_placed.TryGetValue(child, out var place) && place.Frame == frame)
                {
                    var placed = new PlacedContents(place, StartIn(child, place, plan), plan.Moved(child, child.Bounds), []);
                    contents.Placed.Add(child, placed);
                    Visit(child, placed.Words);
                }
                else
                {
                    Visit(child, words);
                }
            }

            if (plan.IsMoved(box))
            {
                for (int i = first; i < words.Count; i++)
                    words[i] = plan.Moved(box, words[i]);
            }
        }
    }

    /// <summary>Whether a box lies over words that are not its own, and whether its words do.</summary>
    /// <param name="contents">What is in the frame of the box.</param>
    private static (bool Box, bool Words) CoversOf(PlacedContents box, Contents contents)
    {
        (bool Box, bool Words) covers = default;
        LookAt(contents.Words);
        foreach (var other in contents.Placed.Values)
        {
            if (other != box)
                LookAt(other.Words);
        }

        return covers;

        void LookAt(List<RectangleF> others)
        {
            foreach (var other in others)
            {
                covers.Box |= Meet(other, box.Bounds);
                foreach (var word in box.Words)
                    covers.Words |= Meet(other, word);
            }
        }

        static bool Meet(RectangleF one, RectangleF other) => RectangleF.Intersect(one, other) is { Width: > 1, Height: > 1 };
    }

    /// <summary>Whether what sticks out of a frame is cut off. That is so for the window.</summary>
    private static bool Clips(CssBox? frame) => frame is not { Overflow: null or "" or CssConstants.Visible };

    private static bool IsInTransparentOne(CssBox box, CssBox? frame)
    {
        for (var around = box; around is not null && around != frame; around = around.ParentBox)
        {
            if (IsTransparent(around))
                return true;
        }

        return false;
    }

    private static bool IsTransparent(CssBox box) =>
        box.Opacity != "1" && double.TryParse(box.Opacity, NumberStyles.Float, CultureInfo.InvariantCulture, out double opacity) && opacity <= 0;

    private static double StartOf(CssBox? frame) => frame is null ? 0 : frame.Location.Y + frame.ActualBorderTopWidth;

    /// <summary>How tall a box is between its borders.</summary>
    private static double InnerHeightOf(CssBox box) => box.Size.Height - box.ActualBorderTopWidth - box.ActualBorderBottomWidth;

    /// <summary>The <c>height</c> of a box that is so tall between its borders.</summary>
    private static double HeightFor(CssBox box, double innerHeight) =>
        innerHeight + box.ActualBorderTopWidth + box.ActualBorderBottomWidth - EdgesNotInHeight(box);

    private static double PaddingsOf(CssBox box) => box.ActualPaddingTop + box.ActualPaddingBottom;

    /// <summary>What is in a frame.</summary>
    private sealed class Contents
    {
        /// <summary>Where the words and pictures are, apart from those in the placed boxes.</summary>
        public List<RectangleF> Words { get; } = [];

        public Dictionary<CssBox, PlacedContents> Placed { get; } = [];
    }

    /// <summary>A placed box in its frame.</summary>
    /// <param name="Start">Where it starts there, whatever the height of the frame.</param>
    /// <param name="Bounds">Where it is now, as its transform leaves it.</param>
    /// <param name="Words">Where its words and pictures are.</param>
    private sealed record PlacedContents(PlacedBox Place, Parts Start, RectangleF Bounds, List<RectangleF> Words);

    /// <summary>A length that is a share of the height of a frame, and some pixels.</summary>
    private readonly record struct Parts(double Share, double Rest)
    {
        public double In(double frame) => (Share * frame) + Rest;
    }
}
