using System.Collections.Generic;
using System.Drawing;
using System.Numerics;
using System.Runtime.CompilerServices;
using Broiler.Layout.Engine;
using Broiler.Layout.IR;

namespace Broiler.HTML.Orchestration.IR;

// What does not simply go with the page when that is scrolled. Split out of PaintPlan.cs for size.
internal sealed partial class PaintPlan
{
    // Whether any box does so.
    private bool _movesBoxes;

    /// <summary>The boxes that go with an anchor, and the anchor of each, until all of the page has been added.</summary>
    private readonly List<(Mover Box, CssBox Anchor)> _anchored = [];

    /// <summary>
    /// What moves boxes otherwise than the page when that is scrolled: the window, which holds what is fixed in it, a box that
    /// sticks to the window, with all that is in it, or an anchor, which takes along what it has placed. Boxes that go with
    /// the page, as most do, have none.
    /// </summary>
    /// <param name="around">What moves what the box is in.</param>
    internal sealed class Mover(Mover? around, StickyPosition? sticky = null, AnchoredPosition? anchored = null, StrongBox<int?>? place = null)
    {
        /// <summary>The window, in which fixed boxes stay where they are.</summary>
        public static readonly Mover Window = new(null);

        public Mover? Around { get; } = around;

        public StickyPosition? Sticky { get; } = sticky;

        public AnchoredPosition? Anchored { get; } = anchored;

        /// <summary>Which of the places by its anchor the box has had last (<see cref="CssBox.AnchoredPlace"/>).</summary>
        public StrongBox<int?>? Place { get; } = place;

        /// <summary>What moves the anchor.</summary>
        public Mover? Anchor { get; set; }

        /// <summary>Whether what it moves is fixed in the window, or in something that is.</summary>
        public bool IsInWindow { get; } = around?.IsInWindow ?? (sticky is null && anchored is null);
    }

    /// <summary>How far boxes are from where layout has them, on a page that has been scrolled.</summary>
    /// <param name="window">What the window shows of the page. Nothing is known to move where that is empty.</param>
    internal sealed class Scrolled(RectangleF window)
    {
        private readonly Dictionary<Mover, SizeF> _shifts = [];

        /// <summary>How far what is moved by <paramref name="mover"/> is from there, before any transform.</summary>
        public SizeF ShiftOf(Mover? mover)
        {
            if (mover is null || window.Width <= 0 || window.Height <= 0)
                return SizeF.Empty;

            if (mover == Mover.Window)
                return new SizeF(window.X, window.Y);

            if (_shifts.TryGetValue(mover, out var shift))
                return shift;

            // Two boxes can be the anchors of each other. Then the second one finds the first one here.
            _shifts[mover] = shift = ShiftOf(mover.Around);
            if (mover.Sticky is { } sticky)
            {
                // It sticks from where it is by now.
                shift += sticky.ShiftIn(new RectangleF(window.Location - shift, window.Size)) - sticky.LaidOutBy;
            }

            if (mover is { Anchored: { } anchored, Place: { } place })
            {
                // An anchor that is fixed in the window does not take along a box on the page (Chromium, measured).
                var anchor = mover.IsInWindow || mover.Anchor?.IsInWindow != true ? ShiftOf(mover.Anchor) - shift : SizeF.Empty;
                shift += anchored.ShiftWith(anchor, ref place.Value);
            }

            return _shifts[mover] = shift;
        }
    }

    /// <summary>
    /// How a box is placed on the page from where layout has it: by the transforms of the boxes around it and of itself, and by what
    /// does not go with the page when that is scrolled.
    /// </summary>
    /// <param name="window">What the window shows of the page.</param>
    public Matrix3x2 PlacementOf(CssBox box, RectangleF window)
    {
        var scrolled = new Scrolled(window);
        var placement = Matrix3x2.Identity;
        for (CssBox? around = box; around is not null; around = around.ParentBox)
        {
            if (!_layers.TryGetValue(around, out var layer))
                continue;

            // What is in the top layer belongs to the viewport, wherever it stands.
            bool isInTopLayer = layer.Fragment.TopLayerOrder is not null;
            var outer = isInTopLayer || around.ParentBox is not { } parent ? null : LayerOf(parent);
            var shift = scrolled.ShiftOf(layer.Mover) - scrolled.ShiftOf(outer?.Mover);
            placement *= layer.Transform * Matrix3x2.CreateTranslation(shift.Width, shift.Height);
            if (isInTopLayer)
                break;
        }

        return placement;
    }

    /// <summary>What moves a box in a place, and so all that is in it.</summary>
    /// <param name="around">What moves the boxes there.</param>
    private Mover? MoverOf(CssBox box, Fragment fragment, Mover? around)
    {
        if (fragment.Sticky is { } sticky)
            return new Mover(around, sticky);

        if (fragment.Anchored is not { } anchored || box.DefaultAnchor is not { } anchor)
            return around;

        var mover = new Mover(around, anchored: anchored, place: box.AnchoredPlace);
        _anchored.Add((mover, anchor));
        return mover;
    }

    /// <summary>Finds out what moves the anchors, which can come after the box that goes with them.</summary>
    private void FindAnchors()
    {
        foreach (var (mover, anchor) in _anchored)
            mover.Anchor = LayerOf(anchor)?.Mover;

        _anchored.Clear();
    }

    /// <summary>What a box is painted with: itself, or the nearest box around it that is painted by itself.</summary>
    private Layer? LayerOf(CssBox box)
    {
        for (CssBox? around = box; around is not null; around = around.ParentBox)
        {
            if (_layers.TryGetValue(around, out var layer))
                return layer;
        }

        return null;
    }
}
