using System.Drawing;
using System.Linq;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Orchestration.IR;

// Which link shows at a point. Split out of PaintPlan.cs, as it is not about painting.
internal sealed partial class PaintPlan
{
    /// <summary>
    /// The link that shows at a point. It is looked for from the top down, so that a menu comes before the links it
    /// covers, and with the clips that are painted.
    /// </summary>
    /// <param name="onPage">The point on the page as it was laid out.</param>
    /// <param name="inViewport">The same point where nothing is scrolled, as for boxes with a fixed position.</param>
    public CssBox? LinkAt(PointF onPage, PointF inViewport)
    {
        foreach (var layer in TopLayer.Reverse())
        {
            if (In(layer, onPage) is { } link)
                return link;
        }

        return In(Root, onPage);

        CssBox? In(Layer layer, PointF point)
        {
            if (layer.IsFixed)
                point = inViewport;

            int next = layer.Layers.Count - 1;
            for (; next >= 0 && layer.Layers[next].Level >= 0; next--)
            {
                if (In(layer.Layers[next], point) is { } above)
                    return above;
            }

            if (layer.Clip?.Shows(point) != false && layer.Box is { } box && LinkOf(box, point) is { } link)
                return link;

            for (; next >= 0; next--)
            {
                if (In(layer.Layers[next], point) is { } below)
                    return below;
            }

            return null;
        }
    }

    /// <summary>The link at a point of a box that is painted by itself. It may be around the box, wherever that is placed.</summary>
    private CssBox? LinkOf(CssBox box, PointF point)
    {
        if (LinkIn(box, point) is { } link)
            return link;

        var around = box.ParentBox;
        while (around is { IsClickable: false })
            around = around.ParentBox;

        return around is not null && ShowsAt(box, point) ? around : null;
    }

    /// <summary>
    /// The box itself, if it is a link, or one in it that shows at a point. Where several do, the last in tree order lies
    /// on top.
    /// </summary>
    private CssBox? LinkIn(CssBox box, PointF point)
    {
        if (box.IsClickable && ShowsAt(box, point))
            return box;

        if (HidesContentAt(box, point))
            return null;

        for (int i = box.Boxes.Count - 1; i >= 0; i--)
        {
            if (!_layers.ContainsKey(box.Boxes[i]) && LinkIn(box.Boxes[i], point) is { } link)
                return link;
        }

        return null;
    }

    /// <summary>Whether a box shows at a point, by itself or with what is painted with it.</summary>
    private bool ShowsAt(CssBox box, PointF point)
    {
        // A box laid out as a block (display: block, flex, grid...) has no line rectangles of its own. Its whole border
        // box counts, as in browsers: a link that fills a menu item can be clicked beside its text as well.
        if (box.Visibility == CssConstants.Visible
            && (box.Rectangles.Count == 0 ? box.Bounds.Contains(point) : box.Rectangles.Values.Any(part => part.Contains(point))))
        {
            return true;
        }

        return !HidesContentAt(box, point) && box.Boxes.Exists(child => !_layers.ContainsKey(child) && ShowsAt(child, point));
    }

    private bool HidesContentAt(CssBox box, PointF point) => _clips.TryGetValue(box, out var clip) && !clip.Shows(point);
}
