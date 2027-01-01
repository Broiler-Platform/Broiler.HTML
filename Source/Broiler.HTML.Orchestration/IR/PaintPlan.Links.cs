using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;
using Broiler.CSS;
using Broiler.Layout.Engine;
using Broiler.Layout.IR;

namespace Broiler.HTML.Orchestration.IR;

// What shows at a point. Split out of PaintPlan.cs, as it is not about painting.
internal sealed partial class PaintPlan
{
    private readonly Dictionary<CssBox, Fragment> _roundBoxes = [];

    /// <summary>The link that shows at a point.</summary>
    /// <param name="onPage">The point on the page as it was laid out.</param>
    /// <param name="window">What the window shows of the page.</param>
    public CssBox? LinkAt(PointF onPage, RectangleF window) => Find(onPage, window, isForLink: true)?.Link;

    /// <summary>What moves that which shows at a point. It is null for all that goes with the page.</summary>
    public Mover? WhatMovesAt(PointF onPage, RectangleF window) =>
        _movesBoxes ? Find(onPage, window, isForLink: false)?.In.Mover : null;

    /// <summary>What shows at a point.</summary>
    /// <param name="isForLink">
    /// Whether a link is looked for. It is found behind other boxes as well, but not behind one that does not go with the
    /// page: everything on that goes by behind a header that sticks to the window.
    /// </param>
    /// <returns>The link, or null for what is not one or hides it, and what that is painted with.</returns>
    private (CssBox? Link, Layer In)? Find(PointF onPage, RectangleF window, bool isForLink)
    {
        (CssBox? Link, Layer In)? found = null;
        LookFromTop(onPage, window, (layer, box, at, isBackground) =>
        {
            if (!isBackground)
                found = isForLink && LinkOf(box, at) is { } link ? (link, layer) : null;
            else if ((!isForLink || layer.Mover is not null) && ShowsAt(box, at))
                found = (null, layer);

            return found is not null;
        });
        return found;
    }

    /// <summary>
    /// The innermost box at a point, of those that take clicks. It is not looked for behind a box with a background, or behind one that does
    /// not go with the page (<see cref="Find"/>), and is not there where a box cuts it off. What has faded away still takes clicks, as in
    /// browsers, but hides nothing here.
    /// </summary>
    /// <param name="onPage">The point on the page as it was laid out.</param>
    /// <param name="window">What the window shows of the page.</param>
    /// <param name="isCovered">Whether there can be one behind a box with a background.</param>
    public CssBox? ClickedBoxAt(PointF onPage, RectangleF window, Predicate<CssBox> takesClicks, out bool isCovered)
    {
        CssBox? found = null;
        bool isHidden = false;
        LookFromTop(onPage, window, (layer, box, at, isBackground) =>
        {
            if (!isBackground)
                found = BoxOf(box, at, takesClicks, isInnermost: true);

            isHidden = found is null
                && (HidesWhatIsBelow(layer, box, at, isBackground) || (isBackground && layer.Mover is not null && ShowsAt(box, at)));
            return found is not null || isHidden;
        });
        isCovered = isHidden;
        return found;
    }

    /// <summary>Looks for something in a box that is painted by itself.</summary>
    /// <param name="at">The point as seen from that box.</param>
    /// <param name="isBackground">
    /// Whether it is about the box itself. Before that, it was about what is painted with it, and then about the layers between the
    /// two.
    /// </param>
    /// <returns>Whether there is nothing left to look for below.</returns>
    private delegate bool Look(Layer layer, CssBox box, Place at, bool isBackground);

    /// <summary>
    /// Goes through what shows at a point, from the top down, so that a menu comes before the links it covers, and with the clips
    /// that are painted.
    /// </summary>
    private void LookFromTop(PointF onPage, RectangleF window, Look look)
    {
        var place = new Place(onPage, new Scrolled(window));
        if (!TopLayer.Reverse().Any(layer => In(layer, place)))
            In(Root, place);

        bool In(Layer layer, Place around)
        {
            bool isShown = around.MovedBy(layer.Mover).IsShownIn(layer.Clip);
            if ((!isShown && layer.ClipsAll) || around.In(layer) is not { } at || layer.IsCutAwayAt(at.Point))
                return false;

            int next = layer.Layers.Count - 1;
            for (; next >= 0 && layer.Layers[next].Level >= 0; next--)
            {
                if (In(layer.Layers[next], at))
                    return true;
            }

            if (isShown && layer.Box is { } box && look(layer, box, at, isBackground: false))
                return true;

            for (; next >= 0; next--)
            {
                if (In(layer.Layers[next], at))
                    return true;
            }

            return isShown && layer.Box is { } own && look(layer, own, at, isBackground: true);
        }
    }

    /// <summary>
    /// The same, but only for what can be seen. What has faded away cannot, and neither can what lies below a box with a background.
    /// </summary>
    /// <param name="look">Looks for something in a box and in what is painted with it, and says whether it is there.</param>
    private void LookAtWhatCanBeSeen(PointF onPage, RectangleF window, Func<Layer, CssBox, Place, bool> look) =>
        LookFromTop(onPage, window, (layer, box, at, isBackground) =>
            (!isBackground && !layer.IsInvisible && look(layer, box, at)) || HidesWhatIsBelow(layer, box, at, isBackground));

    /// <summary>Whether a box that is painted by itself has a background at a point, or something that is painted with it has one.</summary>
    /// <inheritdoc cref="Look"/>
    private bool HidesWhatIsBelow(Layer layer, CssBox box, Place at, bool isBackground) =>
        !layer.IsInvisible && (isBackground
            ? layer != Root && ShowsAt(box, at, HasBackground)
            : layer.HasLayersBelow && ContentShowsAt(box, at, HasBackground));

    /// <summary>A point as seen from inside the transforms around it, in the coordinates that layout uses there.</summary>
    /// <param name="Shift">How far what is looked at there is from where layout has it.</param>
    /// <param name="Outside">
    /// The innermost clip around the last of these transforms. It and those around it lie in other coordinates, and the
    /// point is known to be in them.
    /// </param>
    /// <param name="Area">What these clips show, as seen from there. Null if there is none.</param>
    private readonly record struct Place(PointF Point, Scrolled Scrolled, SizeF Shift = default, Clip? Outside = null, RectangleF? Area = null)
    {
        /// <summary>The same point as seen from what <paramref name="mover"/> has moved.</summary>
        public Place MovedBy(Mover? mover)
        {
            var shift = Scrolled.ShiftOf(mover);
            return this with { Point = Point + Shift - shift, Shift = shift };
        }

        /// <summary>The same point as seen from in a layer. With a scale of 0 there is nothing to see there, and it is null.</summary>
        public Place? In(Layer layer)
        {
            var at = MovedBy(layer.Mover);
            if (!layer.ClipsAll)
                return at;
            if (!Matrix3x2.Invert(layer.Transform, out var back))
                return null;

            var area = BoxTransform.PlaceOf(at.ShownIn(layer.Clip), back);
            return at with
            {
                Point = (PointF)Vector2.Transform(at.Point.ToVector2(), back),
                Outside = layer.Clip,
                Area = layer.ClipPath is { } clip ? RectangleF.Intersect(area, clip.ClipRect) : area,
            };
        }

        /// <summary>Whether what is in a clip can be seen here.</summary>
        public bool IsShownIn(Clip? clip)
        {
            for (; clip is not null && clip != Outside; clip = clip.Outer)
            {
                if (!clip.Shape.Contains(MovedBy(clip.Mover).Point))
                    return false;
            }

            return true;
        }

        /// <summary>The part of what is in a clip that can be seen, as seen from here.</summary>
        public RectangleF ShownIn(Clip? clip)
        {
            var area = Area ?? RectangleF.FromLTRB(-Far, -Far, Far, Far);
            for (; clip is not null && clip != Outside; clip = clip.Outer)
            {
                var shown = clip.Shape.Rect;
                shown.Offset((Scrolled.ShiftOf(clip.Mover) - Shift).ToPointF());
                area = RectangleF.Intersect(area, shown);
            }

            return area;
        }
    }

    /// <summary>The link at a point of a box that is painted by itself.</summary>
    private CssBox? LinkOf(CssBox box, Place at) => BoxOf(box, at, static box => box.IsClickable, isInnermost: false);

    /// <summary>
    /// The box that is meant at a point of one that is painted by itself. It may be around that, wherever that is placed.
    /// </summary>
    /// <inheritdoc cref="BoxIn"/>
    private CssBox? BoxOf(CssBox box, Place at, Predicate<CssBox> isMeant, bool isInnermost)
    {
        if (BoxIn(box, at, isMeant, isInnermost) is { } found)
            return found;

        var around = box.ParentBox;
        while (around is not null && !isMeant(around))
            around = around.ParentBox;

        return around is not null && ShowsAt(box, at) ? around : null;
    }

    /// <summary>
    /// The box itself, if it is meant, or one in it that shows at a point. Where several do, the last in tree order lies
    /// on top.
    /// </summary>
    /// <param name="isInnermost">Whether one in the box comes before the box itself.</param>
    private CssBox? BoxIn(CssBox box, Place at, Predicate<CssBox> isMeant, bool isInnermost)
    {
        var itself = isMeant(box) ? box : null;
        if (itself is not null)
        {
            // If it does not show, nothing in it does.
            if (!ShowsAt(box, at))
                return null;
            if (!isInnermost)
                return itself;
        }

        if (HidesContentAt(box, at))
            return itself;

        for (int i = box.Boxes.Count - 1; i >= 0; i--)
        {
            if (!_layers.ContainsKey(box.Boxes[i]) && BoxIn(box.Boxes[i], at, isMeant, isInnermost) is { } inner)
                return inner;
        }

        return itself;
    }

    /// <summary>
    /// Whether a box shows at a point, by itself or with what is painted with it. One with <c>pointer-events: none</c> is
    /// looked through.
    /// </summary>
    /// <param name="counts">Which boxes are meant, if not all.</param>
    private bool ShowsAt(CssBox box, Place at, Predicate<CssBox>? counts = null) =>
        (IsForMouse(box) && IsIn(box, at.Point) && counts?.Invoke(box) != false) || ContentShowsAt(box, at, counts);

    /// <summary>The same for what is painted with a box, without that itself.</summary>
    private bool ContentShowsAt(CssBox box, Place at, Predicate<CssBox>? counts = null) =>
        !HidesContentAt(box, at) && box.Boxes.Exists(child => !_layers.ContainsKey(child) && ShowsAt(child, at, counts));

    private static bool HasBackground(CssBox box) => box.ActualBackgroundColor.A > 0 || IsSet(box.BackgroundImage);

    private static bool IsForMouse(CssBox box) =>
        box.Visibility == CssConstants.Visible && !box.PointerEvents.Equals(CssConstants.None, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Whether a point is in a box, or in a part of it on some line. Where a round corner is cut away it is not (CSS
    /// Backgrounds 3 §5.3).
    /// </summary>
    private bool IsIn(CssBox box, PointF point)
    {
        if (_roundBoxes.TryGetValue(box, out var fragment))
            return PaintWalker.ShapesOf(fragment).Any(shape => shape.Contains(point));

        // A box laid out as a block (display: block, flex, grid...) has no line rectangles of its own. Its whole border
        // box counts, as in browsers: a link that fills a menu item can be clicked beside its text as well.
        return box.Rectangles.Count == 0 ? box.Bounds.Contains(point) : box.Rectangles.Values.Any(part => part.Contains(point));
    }

    private bool HidesContentAt(CssBox box, Place at) => _clips.TryGetValue(box, out var clip) && !at.IsShownIn(clip);
}
