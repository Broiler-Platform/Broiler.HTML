using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;
using Broiler.CSS;
using Broiler.Layout.Engine;
using Broiler.Layout.IR;

namespace Broiler.HTML.Orchestration.IR;

// How large the page is. Split out of PaintPlan.cs for size.
internal sealed partial class PaintPlan
{
    /// <summary>A box that is so wide has no width of its own: layout was not told how wide the page is.</summary>
    private const float Unlimited = 90999f;

    /// <summary>
    /// How large the page is, by what shows on it in the end. Layout only notes how far it gets on its way. It does that for boxes
    /// with <c>display: none</c>, too, for what is hidden in a box that scrolls, for a grid in a fixed box, and for places that boxes
    /// do not keep: it first puts the items of a flex box below each other, for example. And it does not know where a transform moves
    /// a box, as many scripts do to put a menu into its place.
    /// </summary>
    /// <remarks>
    /// As for the area that browsers scroll (CSS Overflow 3 §2.2), boxes count whether they are visible or not, and their
    /// shadows do not. What lies before the <paramref name="start"/> of the page counts for nothing, as nobody can scroll
    /// there, and neither does a fixed box, which has its place in the window. In an image that ends with the page there is
    /// no window. Such a box does not make that larger, but keeps the room that layout has left.
    /// </remarks>
    /// <param name="laidOut">
    /// The size that layout has found. It counts only where layout looks for the width of a page that has been given none. Its boxes
    /// have no end there, and layout knows what has to be beside their content.
    /// </param>
    /// <param name="start">Where the page begins.</param>
    /// <param name="windowWidth">
    /// How wide the window is, or 0 if that is not known. The page is at least as wide, and it does not get wider than that
    /// for a box that a transform moves.
    /// </param>
    public SizeF SizeOfPage(SizeF laidOut, PointF start, float windowWidth)
    {
        var everything = RectangleF.FromLTRB(-Far, -Far, Far, Far);
        var inWindow = new List<Layer>();
        Vector2 laid = new(start.X + windowWidth, start.Y), shown = laid;
        foreach (var layer in Root.Layers.Concat(TopLayer))
            Visit(layer, Matrix3x2.Identity, outside: null, everything);
        AddInside(Root.Box!, Root.Fragment, Matrix3x2.Identity, everything);

        bool hasWidth = Root.Fragment.Bounds.Width < Unlimited;
        if (_windowEnd is null)
        {
            var end = hasWidth ? laid : new Vector2(start.X + laidOut.Width, start.Y + laidOut.Height);
            var room = RectangleF.FromLTRB(-Far, -Far, end.X, end.Y);
            for (int i = 0; i < inWindow.Count; i++)
                VisitIn(room, inWindow[i], Matrix3x2.Identity, outside: null);
        }

        // The margins of the page itself are on it, too.
        foreach (var box in Root.Box!.Boxes)
        {
            if (box.Display != CssConstants.None && !IsOutOfFlow(box, Root.Box))
                shown.Y = Math.Max(shown.Y, (float)(box.ActualBottom + box.ActualMarginBottom));
        }

        // Where nothing is hidden, the page is as wide as it has been laid out.
        float right = laid.X > shown.X + 0.5f ? shown.X : Math.Max(hasWidth ? Root.Fragment.Bounds.Right : start.X + laidOut.Width, shown.X);
        return new SizeF(right - start.X, shown.Y - start.Y);

        void Visit(Layer layer, Matrix3x2 matrix, Clip? outside, RectangleF area)
        {
            if (layer.IsFixed && layer.Fragment.Style.Position == "fixed")
                inWindow.Add(layer);
            else
                VisitIn(area, layer, matrix, outside);
        }

        // The clips around the last transform, from "outside" on, lie in other coordinates. Together they show "area".
        void VisitIn(RectangleF area, Layer layer, Matrix3x2 matrix, Clip? outside)
        {
            var shownIn = area;
            for (var clip = layer.Clip; clip is not null && clip != outside; clip = clip.Outer)
                shownIn = RectangleF.Intersect(shownIn, BoxTransform.PlaceOf(clip.Shape.Rect, matrix));
            if (!layer.Transform.IsIdentity)
                (matrix, outside, area) = (layer.Transform * matrix, layer.Clip, shownIn);

            Count(layer.Fragment.Bounds, matrix, shownIn);
            AddInside(layer.Box!, layer.Fragment, matrix, shownIn);
            foreach (var inner in layer.Layers)
                Visit(inner, matrix, outside, area);
        }

        void AddInside(CssBox box, Fragment fragment, Matrix3x2 matrix, RectangleF shownIn)
        {
            if (ClipOf(fragment) is { } clip)
                shownIn = RectangleF.Intersect(shownIn, BoxTransform.PlaceOf(clip.Rect, matrix));

            foreach (var line in box.LineBoxes)
                Count(PlaceOf(line, box), matrix, shownIn);
            if (box.ListItemMarkerBox is { } marker)
            {
                foreach (var word in marker.Words)
                    Count(word.Rectangle, matrix, shownIn);
            }

            // As ChildrenOf, but without allocating anything for each box on the page.
            int next = 0;
            foreach (var child in box.Boxes)
            {
                if (!HasFragment(child) || next >= fragment.Children.Count)
                    continue;

                var inside = fragment.Children[next++];
                if (IsLayer(inside) || inside.Style.Display == "none")
                    continue;

                Count(inside.Bounds, matrix, shownIn);
                AddInside(child, inside, matrix, shownIn);
            }
        }

        // Inline boxes have no size, and no place either. They are in the lines around them.
        void Count(RectangleF box, Matrix3x2 matrix, RectangleF shownIn)
        {
            if (box is not { Width: > 0 and < Unlimited, Height: > 0 })
                return;

            laid = Vector2.Max(laid, new Vector2(box.Right, box.Bottom));
            var place = RectangleF.Intersect(BoxTransform.PlaceOf(box, matrix), shownIn);
            if (place is { Width: > 0, Height: > 0 } && place.Right > start.X && place.Bottom > start.Y)
            {
                float most = windowWidth > 0 ? Math.Max(start.X + windowWidth, box.Right) : Far;
                shown = Vector2.Max(shown, new Vector2(Math.Min(place.Right, most), place.Bottom));
            }
        }
    }

    /// <summary>
    /// Where a line is, with the room above and below its text. Its fragment does not say that: when a box is moved, the boxes on its
    /// lines move as well, but not the line that the fragment goes by.
    /// </summary>
    private static RectangleF PlaceOf(CssLineBox line, CssBox block)
    {
        RectangleF? place = null;
        foreach (var box in line.Rectangles.Keys)
        {
            // What is placed elsewhere counts there.
            if (!IsOutOfFlow(box, block) && box.Rectangles.TryGetValue(line, out var part))
                place = place is { } others ? RectangleF.Union(others, part) : part;
        }

        // A picture that is a block stands on no line in browsers.
        if (place is not { } text || line.Baseline + line.BelowBaseline is not { } end || CssWritingMode.IsVertical(block.WritingMode)
            || CssLayoutEngine.WrappedImageOf(block) is not null)
        {
            return place ?? RectangleF.Empty;
        }

        return RectangleF.FromLTRB(text.Left, text.Top, text.Right, Math.Max(text.Bottom, (float)end));
    }

    /// <summary>Whether a transform of its own moves a box.</summary>
    public bool IsMoved(CssBox box) => _layers.TryGetValue(box, out var layer) && !layer.Transform.IsIdentity;

    /// <summary>Where something in a box lies when the transform of that box has moved it.</summary>
    public RectangleF Moved(CssBox box, RectangleF place) => IsMoved(box) ? BoxTransform.PlaceOf(place, _layers[box].Transform) : place;

    internal sealed partial class Layer
    {
        private Matrix3x2? _transform;

        /// <summary>How the box and all that is in it are moved, turned or scaled when they are painted.</summary>
        public Matrix3x2 Transform => _transform ??= PaintWalker.TransformOf(Fragment) is { } item ? BoxTransform.MatrixOf(item) : Matrix3x2.Identity;
    }
}
