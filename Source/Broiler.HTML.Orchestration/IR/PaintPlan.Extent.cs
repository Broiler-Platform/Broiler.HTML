using System;
using System.Drawing;
using System.Linq;
using System.Numerics;
using Broiler.Layout.Engine;
using Broiler.Layout.IR;

namespace Broiler.HTML.Orchestration.IR;

// How large the page is. Split out of PaintPlan.cs for size.
internal sealed partial class PaintPlan
{
    /// <summary>A box that is so wide has no width of its own: layout was not told how wide the page is.</summary>
    private const float Unlimited = 90999f;

    /// <summary>
    /// How large the page is, by what shows on it. Layout counts each box where it has put it, also if a transform moves it
    /// elsewhere, as many scripts do to put a menu into its place, and if it is hidden in a box that scrolls.
    /// </summary>
    /// <remarks>
    /// As for the area that browsers scroll (CSS Overflow 3 §2.2), boxes count whether they are visible or not, and their
    /// shadows do not. What lies before the <paramref name="start"/> of the page counts for nothing, as nobody can scroll
    /// there, and neither does a fixed box, which has its place in the window. In an image that ends with the page there is
    /// no window. Such a box does not make that larger, but keeps the room that layout has left.
    /// </remarks>
    /// <param name="laidOut">The size that layout has found.</param>
    /// <param name="start">Where the page begins.</param>
    /// <param name="windowWidth">
    /// How wide the window is, or 0 if that is not known. The page is at least as wide, and it does not get wider than that
    /// for a box that a transform moves.
    /// </param>
    public SizeF SizeOfPage(SizeF laidOut, PointF start, float windowWidth)
    {
        var everything = RectangleF.FromLTRB(-Far, -Far, Far, Far);
        Vector2 laid = new(start.X + windowWidth, start.Y), shown = laid;
        foreach (var layer in Root.Layers.Concat(TopLayer))
            Visit(layer, Matrix3x2.Identity, outside: null, everything);
        AddInside(Root.Fragment, Matrix3x2.Identity, everything);

        return new SizeF(Settled(laidOut.Width, laid.X - start.X, shown.X - start.X), Settled(laidOut.Height, laid.Y - start.Y, shown.Y - start.Y));

        // Where nothing is hidden, layout may know more: it counts margins, too.
        static float Settled(float laidOut, float laid, float shown) => laid > shown + 0.5f ? shown : Math.Max(laidOut, shown);

        // The clips around the last transform, from "outside" on, lie in other coordinates. Together they show "area".
        void Visit(Layer layer, Matrix3x2 matrix, Clip? outside, RectangleF area)
        {
            if (layer.IsFixed && layer.Fragment.Style.Position == "fixed")
            {
                if (_windowEnd is not null)
                    return;

                area = RectangleF.FromLTRB(-Far, -Far, start.X + laidOut.Width, start.Y + laidOut.Height);
            }

            var shownIn = area;
            for (var clip = layer.Clip; clip is not null && clip != outside; clip = clip.Outer)
                shownIn = RectangleF.Intersect(shownIn, BoxTransform.PlaceOf(clip.Shape.Rect, matrix));
            if (!layer.Transform.IsIdentity)
                (matrix, outside, area) = (layer.Transform * matrix, layer.Clip, shownIn);

            Count(layer.Fragment.Bounds, matrix, shownIn);
            AddInside(layer.Fragment, matrix, shownIn);
            foreach (var inner in layer.Layers)
                Visit(inner, matrix, outside, area);
        }

        void AddInside(Fragment fragment, Matrix3x2 matrix, RectangleF shownIn)
        {
            if (ClipOf(fragment) is { } clip)
                shownIn = RectangleF.Intersect(shownIn, BoxTransform.PlaceOf(clip.Rect, matrix));

            for (int i = 0; i < fragment.Lines?.Count; i++)
            {
                // What is placed elsewhere comes last on a line, and counts there. So this one has nothing else.
                var line = fragment.Lines[i];
                if (line.Inlines is not [{ Style.Position: "absolute" or "fixed" }, ..])
                    Count(new RectangleF(line.X, line.Y, line.Width, line.Height), matrix, shownIn);
            }

            for (int i = 0; i < fragment.Children.Count; i++)
            {
                var child = fragment.Children[i];
                if (IsLayer(child) || child.Style.Display == "none")
                    continue;

                Count(child.Bounds, matrix, shownIn);
                AddInside(child, matrix, shownIn);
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
                // A page that runs from right to left is scrolled to its left, and never to what sticks out at its right.
                float most = windowWidth == 0 ? Far : IsRightToLeft ? start.X + windowWidth : Math.Max(start.X + windowWidth, box.Right);
                shown = Vector2.Max(shown, new Vector2(Math.Min(place.Right, most), place.Bottom));
            }
        }
    }

    /// <summary>Whether a transform of its own moves a box.</summary>
    public bool IsMoved(CssBox box) => _layers.TryGetValue(box, out var layer) && !layer.Transform.IsIdentity;

    /// <summary>Where something in a box lies when the transform of that box has moved it.</summary>
    public RectangleF Moved(CssBox box, RectangleF place) => IsMoved(box) ? BoxTransform.PlaceOf(place, _layers[box].Transform) : place;

    private bool? _isRightToLeft;

    /// <summary>Whether the page runs from right to left. Its body says that, or its root element if it has none (CSS Writing Modes 4 §8).</summary>
    private bool IsRightToLeft => _isRightToLeft ??= Root.Box!.Boxes.Find(static box => box.IsRootElement) is { } html
        && (html.Boxes.Find(static box => box.HtmlTag?.Name == "body") ?? html).Direction == "rtl";

    internal sealed partial class Layer
    {
        private Matrix3x2? _transform;

        /// <summary>How the box and all that is in it are moved, turned or scaled when they are painted.</summary>
        public Matrix3x2 Transform => _transform ??= PaintWalker.TransformOf(Fragment) is { } item ? BoxTransform.MatrixOf(item) : Matrix3x2.Identity;
    }
}
