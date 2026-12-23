using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.IR;

// Where the boxes are when the page is scrolled. Split out of PaintPlan.cs, as the layout does not know about it.
internal sealed partial class PaintPlan
{
    /// <summary>The layers that do not just go with what is around them when the page is scrolled, each after those around it.</summary>
    private readonly List<Layer> _movers = [];

    private List<Layer>? _moversFromTheTop;
    private PointF? _corner;

    /// <summary>
    /// Puts the boxes where they are when the page is scrolled. A host scrolls it without a new layout, and that has them where
    /// they are on a page that is not scrolled.
    /// </summary>
    /// <remarks>
    /// Most boxes just go with the page. The others take along what is in them (all as Chromium has it, measured):
    /// <list type="bullet">
    /// <item>What is fixed in the window stays there.</item>
    /// <item>
    /// What sticks to the window goes with the page until it comes too close to an edge of the window, and stays there for as
    /// long as the block that it is in is around it (<see cref="StickyRange"/>).
    /// </item>
    /// <item>
    /// What an anchor places in the window, as a button does its menu, goes with that: with the page, or with a header that
    /// sticks (<see cref="CssBox.AnchoredPlace"/>). A menu that is on the page itself goes with such a header as well.
    /// </item>
    /// </list>
    /// </remarks>
    /// <param name="corner">Where the corner of the window is on the page.</param>
    public void ScrollTo(PointF corner)
    {
        if (corner == _corner)
            return;

        _corner = corner;
        foreach (var mover in _movers)
            mover.IsInPlace = false;
        foreach (var mover in _movers)
            PutInPlace(mover);
    }

    private SizeF PutInPlace(Layer mover)
    {
        if (mover.IsInPlace)
            return mover.Shift;

        // Of two boxes that are the anchors of each other, one has to go by where the layout has the other.
        mover.IsInPlace = true;
        mover.OwnShift = default;
        var corner = _corner ?? default;
        var along = mover.TakenAlongBy is { } around ? PutInPlace(around) : default;
        return mover.OwnShift = mover.Sticks is { } range ? Stuck(range, corner, along)
            : mover.Anchored is { } place ? along + Placed(place, corner, place.IsInWindow ? ShiftOf(place.Anchor) : ShiftBesides(mover.TakenAlongBy, place.Anchor))
            : mover.IsFixed ? new SizeF(corner)
            : along;
    }

    private static SizeF Placed(CssBox.AnchoredPlace place, PointF corner, SizeF anchorShift)
    {
        place.ScrollTo(corner, anchorShift);
        return place.MoveIn(corner, anchorShift);
    }

    /// <summary>
    /// How far the anchor of a box on the page has gone besides what takes both of them along. That is by how much it sticks.
    /// One in a box that is fixed counts for how far it has gone in the window (measured), which is nowhere for most.
    /// </summary>
    /// <param name="around">What takes the box along, or null for the page.</param>
    private SizeF ShiftBesides(Layer? around, CssBox? anchor)
    {
        var mover = MoverOf(anchor);
        while (mover != around && mover is { IsFixed: false })
            mover = mover.TakenAlongBy;

        return mover == around ? ShiftOf(anchor) - (around?.Shift ?? default)
            : around is null ? ShiftOf(anchor) - new SizeF(_corner ?? default)
            : default;
    }

    /// <summary>
    /// How far a box is moved that sticks. It is at whole pixels of the window then (measured), which an inset such as 10% of
    /// that is not.
    /// </summary>
    private static SizeF Stuck(in StickyRange range, PointF corner, SizeF along)
    {
        var shift = along + range.MoveIn(corner, along);
        var fromFlow = range.LaidOutBy + shift - along;
        var place = range.Box.Location + range.LaidOutBy + shift - new SizeF(corner);
        return shift + new SizeF(ToWhole(place.X, fromFlow.Width), ToWhole(place.Y, fromFlow.Height));

        static float ToWhole(float place, float fromFlow) => fromFlow == 0 ? 0 : MathF.Floor(place + 0.5f) - place;
    }

    /// <summary>How far a box is from where the layout has it, before any transform.</summary>
    public SizeF ShiftOf(CssBox? box) => MoverOf(box) is { } mover ? PutInPlace(mover) : default;

    /// <summary>The layer that a box goes with, or null for the page.</summary>
    private Layer? MoverOf(CssBox? box)
    {
        for (; box is not null; box = box.ParentBox)
        {
            if (_layers.TryGetValue(box, out var layer))
                return layer.Mover;
        }

        return null;
    }

    /// <summary>
    /// The parts of the page that are not where they were laid out beside the others, from the top down, each with how far it
    /// is from there. The page itself is the last one.
    /// </summary>
    public IEnumerable<(CssBox Box, SizeF Shift)> Parts
    {
        get
        {
            _moversFromTheTop ??= [.. TopLayer.Reverse().Append(Root).SelectMany(FromTheTop).Where(static layer => layer.IsMover)];
            foreach (var mover in _moversFromTheTop)
            {
                if (mover is { IsApart: true, Box: { } box })
                    yield return (box, mover.Shift);
            }

            if (Root.Box is { } page)
                yield return (page, default);

            static IEnumerable<Layer> FromTheTop(Layer layer) => layer.Layers.Reverse().Where(static inner => inner.Level >= 0).SelectMany(FromTheTop)
                .Append(layer)
                .Concat(layer.Layers.Reverse().Where(static inner => inner.Level < 0).SelectMany(FromTheTop));
        }
    }

    /// <summary>Whether a box is one of the <see cref="Parts"/>, and is not to be looked for in the one around it.</summary>
    public bool IsApart(CssBox box) => _layers.TryGetValue(box, out var layer) && layer.IsApart;

    internal sealed partial class Layer
    {
        /// <summary>Whether it stays in the window while the page is scrolled, or where its anchor has it there.</summary>
        public bool IsFixed { get; init; }

        /// <summary>By what it sticks to the window, if it does.</summary>
        public StickyRange? Sticks { get; init; }

        /// <summary>Where its anchors have it, in the window or on the page, if one of them has a say in that.</summary>
        public CssBox.AnchoredPlace? Anchored { get; init; }

        /// <summary>Whether it does not just go with the box around it when the page is scrolled.</summary>
        public bool IsMover { get; init; }

        /// <summary>The closest box around it that is a <see cref="IsMover">mover</see>.</summary>
        public Layer? MoverAround { get; init; }

        /// <summary>The same if it takes this one along. What is fixed in the window, or in the top layer, goes with none on the page.</summary>
        public Layer? TakenAlongBy { get; init; }

        /// <summary>The one that it goes with: the layer itself, or one around it, or null for the page.</summary>
        public Layer? Mover => IsMover ? this : TakenAlongBy;

        /// <summary>Whether <see cref="OwnShift"/> is for where the page is scrolled to now.</summary>
        public bool IsInPlace { get; set; } = true;

        /// <summary>How far a mover is from where the layout has it.</summary>
        public SizeF OwnShift { get; set; }

        /// <summary>How far it is from where the layout has it, with all that is around it and before any transform.</summary>
        public SizeF Shift => Mover?.OwnShift ?? default;

        /// <summary>Whether it is not where it was laid out in what is around it.</summary>
        public bool IsApart => IsMover && Shift != (MoverAround?.Shift ?? default);
    }
}
