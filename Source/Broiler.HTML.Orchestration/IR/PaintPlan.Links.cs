using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;
using Broiler.CSS;
using Broiler.Layout.Engine;
using Broiler.Layout.IR;

namespace Broiler.HTML.Orchestration.IR;

// Which link shows at a point. Split out of PaintPlan.cs, as it is not about painting.
internal sealed partial class PaintPlan
{
    private readonly Dictionary<CssBox, Fragment> _roundBoxes = [];

    /// <summary>
    /// The link that shows at a point. It is looked for from the top down, so that a menu comes before the links it
    /// covers, and with the clips that are painted.
    /// </summary>
    /// <param name="onPage">The point on the page as it was laid out.</param>
    /// <param name="window">What the window shows of the page.</param>
    public CssBox? LinkAt(PointF onPage, RectangleF window)
    {
        var place = new Place(onPage, new Scrolled(window));
        foreach (var layer in TopLayer.Reverse())
        {
            if (In(layer, place) is { } link)
                return link;
        }

        return In(Root, place);

        CssBox? In(Layer layer, Place at)
        {
            at = at.MovedBy(layer.Mover);

            bool isShown = at.IsShownIn(layer.Clip);
            if (!layer.Transform.IsIdentity)
            {
                // It clips all that is in it, and with a scale of 0 there is nothing to see.
                if (!isShown || !Matrix3x2.Invert(layer.Transform, out var back))
                    return null;

                at = at with { Point = (PointF)Vector2.Transform(at.Point.ToVector2(), back), Outside = layer.Clip };
            }

            int next = layer.Layers.Count - 1;
            for (; next >= 0 && layer.Layers[next].Level >= 0; next--)
            {
                if (In(layer.Layers[next], at) is { } above)
                    return above;
            }

            if (isShown && layer.Box is { } box && LinkOf(box, at) is { } link)
                return link;

            for (; next >= 0; next--)
            {
                if (In(layer.Layers[next], at) is { } below)
                    return below;
            }

            return null;
        }
    }

    /// <summary>A point as seen from inside the transforms around it, in the coordinates that layout uses there.</summary>
    /// <param name="Shift">How far what is looked at there is from where layout has it.</param>
    /// <param name="Outside">
    /// The innermost clip around the last of these transforms. It and those around it lie in other coordinates, and the
    /// point is known to be in them.
    /// </param>
    private readonly record struct Place(PointF Point, Scrolled Scrolled, SizeF Shift = default, Clip? Outside = null)
    {
        /// <summary>The same point as seen from what <paramref name="mover"/> has moved.</summary>
        public Place MovedBy(Mover? mover)
        {
            var shift = Scrolled.ShiftOf(mover);
            return this with { Point = Point + Shift - shift, Shift = shift };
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
    }

    /// <summary>The link at a point of a box that is painted by itself. It may be around the box, wherever that is placed.</summary>
    private CssBox? LinkOf(CssBox box, Place at)
    {
        if (LinkIn(box, at) is { } link)
            return link;

        var around = box.ParentBox;
        while (around is { IsClickable: false })
            around = around.ParentBox;

        return around is not null && ShowsAt(box, at) ? around : null;
    }

    /// <summary>
    /// The box itself, if it is a link, or one in it that shows at a point. Where several do, the last in tree order lies
    /// on top.
    /// </summary>
    private CssBox? LinkIn(CssBox box, Place at)
    {
        if (box.IsClickable && ShowsAt(box, at))
            return box;

        if (HidesContentAt(box, at))
            return null;

        for (int i = box.Boxes.Count - 1; i >= 0; i--)
        {
            if (!_layers.ContainsKey(box.Boxes[i]) && LinkIn(box.Boxes[i], at) is { } link)
                return link;
        }

        return null;
    }

    /// <summary>Whether a box shows at a point, by itself or with what is painted with it.</summary>
    private bool ShowsAt(CssBox box, Place at)
    {
        if (box.Visibility == CssConstants.Visible && IsIn(box, at.Point))
            return true;

        return !HidesContentAt(box, at) && box.Boxes.Exists(child => !_layers.ContainsKey(child) && ShowsAt(child, at));
    }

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
