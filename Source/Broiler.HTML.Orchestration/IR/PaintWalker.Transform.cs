using System;
using Broiler.Layout.IR;

namespace Broiler.HTML.Orchestration.IR;

// The transforms of boxes.
internal static partial class PaintWalker
{
    /// <summary>
    /// The transform that a box is painted with, around its <c>transform-origin</c>. There is none if it does not apply to
    /// the box, which is an inline one of text, or cannot be read.
    /// </summary>
    internal static TransformItem? TransformOf(Fragment fragment)
    {
        var style = fragment.Style;
        if (string.IsNullOrEmpty(style.Transform) || style.Transform.Equals("none", StringComparison.OrdinalIgnoreCase) || IsInlineText(fragment))
            return null;

        var bounds = BoundsOf(fragment);
        if (TransformList.Read(style.Transform, bounds.Size, GetPositionEmSize(style)) is not { IsIdentity: false } matrix)
            return null;

        // CSS Transforms 1 §8: the transform is applied about `transform-origin`, whose
        // initial value is the box centre. The centre was used unconditionally here, so
        // every declared origin was ignored and the painted position disagreed with the
        // one the box's own script measured: `transform-origin: 0 0; transform: scale(0.5)`
        // on a 100x100 box reports a rect at (0, 0) from getBoundingClientRect and painted
        // it at (25, 25). The grammar lives in Broiler.Layout so the bridge's transform
        // chain, the SVG renderer and this all read it the same way.
        var origin = CssTransformOrigin.Resolve(style.TransformOrigin, bounds, initialIsBoxCorner: false);
        return new TransformItem { Bounds = bounds, Matrix = [matrix.M11, matrix.M12, matrix.M21, matrix.M22, matrix.M31, matrix.M32], OriginX = origin.X, OriginY = origin.Y };
    }
}
