using System;
using System.Drawing;
using System.Numerics;
using Broiler.Layout.Engine;
using Broiler.Layout.IR;

namespace Broiler.HTML.Orchestration.IR;

// Where boxes lie that a transform has moved. Split out of PaintPlan.cs for size.
internal sealed partial class PaintPlan
{
    /// <summary>
    /// How far to the right and down those boxes reach that a transform has moved. The page has to go on that far: many
    /// scripts put a menu into its place with one. Layout does not see to that, as for it a box stays where it was.
    /// </summary>
    /// <remarks>
    /// Boxes count whether they show or not, and their shadows do not (CSS Overflow 3 §2.2). Those that lie before the
    /// <paramref name="start"/> of the page count for nothing, as nobody can scroll there. What is in a box that clips it
    /// reaches no farther than that one, and a fixed box has its place in the window and not on the page.
    /// </remarks>
    /// <returns>A point far above the page if there are none.</returns>
    public PointF ReachOfMovedBoxes(PointF start)
    {
        var reach = new Vector2(float.NegativeInfinity);
        Visit(Root, Matrix3x2.Identity);
        return new PointF(reach.X, reach.Y);

        void Visit(Layer layer, Matrix3x2 around)
        {
            if (layer.IsFixed || layer.Clip is not null)
                return;

            var matrix = layer.Transform * around;
            if (!matrix.IsIdentity)
                Add(layer.Fragment, matrix);

            foreach (var inner in layer.Layers)
                Visit(inner, matrix);
        }

        void Add(Fragment fragment, Matrix3x2 matrix)
        {
            // Inline boxes have no size, and no place either. They are in the block around them.
            if (fragment.Bounds is { Width: > 0, Height: > 0 } box)
            {
                var end = new Vector2(float.NegativeInfinity);
                foreach (var corner in (ReadOnlySpan<Vector2>)[new(box.Left, box.Top), new(box.Right, box.Top), new(box.Left, box.Bottom), new(box.Right, box.Bottom)])
                    end = Vector2.Max(end, Vector2.Transform(corner, matrix));
                if (end.X > start.X && end.Y > start.Y)
                    reach = Vector2.Max(reach, end);
            }

            if (PaintWalker.ClipsOverflow(fragment))
                return;

            foreach (var child in fragment.Children)
            {
                if (!IsLayer(child))
                    Add(child, matrix);
            }
        }
    }

    /// <summary>Whether a transform of its own moves a box.</summary>
    public bool IsMoved(CssBox box) => _layers.TryGetValue(box, out var layer) && !layer.Transform.IsIdentity;

    /// <summary>Where something in a box lies when the transform of that box has moved it.</summary>
    public RectangleF Moved(CssBox box, RectangleF place)
    {
        if (!IsMoved(box))
            return place;

        var (start, end) = (new Vector2(float.PositiveInfinity), new Vector2(float.NegativeInfinity));
        foreach (var corner in (ReadOnlySpan<Vector2>)[new(place.Left, place.Top), new(place.Right, place.Top), new(place.Left, place.Bottom), new(place.Right, place.Bottom)])
        {
            var moved = Vector2.Transform(corner, _layers[box].Transform);
            (start, end) = (Vector2.Min(start, moved), Vector2.Max(end, moved));
        }

        return RectangleF.FromLTRB(start.X, start.Y, end.X, end.Y);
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
