using System;
using System.Drawing;
using System.Linq;
using System.Numerics;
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
                shownIn = RectangleF.Intersect(shownIn, PlaceOf(clip.Rect, matrix));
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
                shownIn = RectangleF.Intersect(shownIn, PlaceOf(clip, matrix));

            for (int i = 0; i < fragment.Lines?.Count; i++)
            {
                var line = fragment.Lines[i];
                Count(new RectangleF(line.X, line.Y, line.Width, line.Height), matrix, shownIn);
            }

            for (int i = 0; i < fragment.Children.Count; i++)
            {
                var child = fragment.Children[i];
                if (IsLayer(child))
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
            var place = RectangleF.Intersect(PlaceOf(box, matrix), shownIn);
            if (place is { Width: > 0, Height: > 0 } && place.Right > start.X && place.Bottom > start.Y)
            {
                float most = windowWidth > 0 ? Math.Max(start.X + windowWidth, box.Right) : Far;
                shown = Vector2.Max(shown, new Vector2(Math.Min(place.Right, most), place.Bottom));
            }
        }

        // The box around a box that is moved, turned or scaled.
        static RectangleF PlaceOf(RectangleF box, Matrix3x2 matrix)
        {
            if (matrix.IsIdentity)
                return box;

            Vector2 least = new(float.PositiveInfinity), most = new(float.NegativeInfinity);
            foreach (var corner in (ReadOnlySpan<Vector2>)[new(box.Left, box.Top), new(box.Right, box.Top), new(box.Left, box.Bottom), new(box.Right, box.Bottom)])
            {
                var place = Vector2.Transform(corner, matrix);
                (least, most) = (Vector2.Min(least, place), Vector2.Max(most, place));
            }

            return RectangleF.FromLTRB(least.X, least.Y, most.X, most.Y);
        }
    }

    internal sealed partial class Layer
    {
        private Matrix3x2? _transform;

        /// <summary>How the box and all that is in it are moved, turned or scaled when they are painted.</summary>
        public Matrix3x2 Transform => _transform ??= PaintWalker.TransformOf(Fragment) is { } item
            ? Matrix3x2.CreateTranslation(-item.OriginX, -item.OriginY)
                * new Matrix3x2(item.Matrix[0], item.Matrix[1], item.Matrix[2], item.Matrix[3], item.Matrix[4], item.Matrix[5])
                * Matrix3x2.CreateTranslation(item.OriginX, item.OriginY)
            : Matrix3x2.Identity;
    }
}
