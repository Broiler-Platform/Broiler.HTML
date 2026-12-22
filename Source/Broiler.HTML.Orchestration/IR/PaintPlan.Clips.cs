using System;
using System.Collections.Generic;
using System.Drawing;
using Broiler.Layout.Engine;
using Broiler.Layout.IR;

namespace Broiler.HTML.Orchestration.IR;

// Which boxes clip what is in them, and where. Split out of PaintPlan.cs for size.
internal sealed partial class PaintPlan
{
    private readonly Dictionary<CssBox, Clip> _clips = [];
    private readonly Dictionary<Fragment, RectangleF> _clipRects = [];

    /// <summary>Where a box shows what is in it, if it clips that.</summary>
    public RectangleF? ClipOf(Fragment fragment) => _clipRects.TryGetValue(fragment, out var rect) ? rect : null;

    /// <summary>
    /// Where a box clips the content that overflows it: at its padding box. It does so with the values of <c>overflow</c>
    /// that scroll or clip, and with paint containment (<c>contain: paint</c>, and <c>strict</c> and <c>content</c>, which
    /// include that; CSS Containment §3.1). The rows and columns of a table clip nothing, and neither do inline boxes of
    /// text: it does not apply to them.
    /// </summary>
    /// <remarks>
    /// <c>overflow-clip-margin</c> moves the edge outward for boxes that clip without scrolling (CSS Overflow 4 §3.2). It
    /// has no effect on scroll containers (<c>overflow: hidden/scroll/auto</c>).
    /// </remarks>
    private static RectangleF? ClipRectOf(Fragment fragment)
    {
        if (TableTrack.IsOne(fragment) || PaintWalker.IsInlineText(fragment))
            return null;

        var style = fragment.Style;
        if (!Clips(style.Overflow) && !ContainsPaint(style.Contain))
            return null;

        var (bounds, border) = (fragment.Bounds, fragment.Border);
        var rect = RectangleF.FromLTRB(
            bounds.Left + (float)border.Left, bounds.Top + (float)border.Top, bounds.Right - (float)border.Right, bounds.Bottom - (float)border.Bottom);
        if (style.OverflowClipMargin > 0 && !Scrolls(style.Overflow))
            rect.Inflate((float)style.OverflowClipMargin, (float)style.OverflowClipMargin);

        return rect;
    }

    private static bool Scrolls(string overflow) => overflow is "hidden" or "auto" or "scroll";

    private static bool Clips(string overflow) => Scrolls(overflow) || overflow == "clip";

    private static bool ContainsPaint(string? contain) => IsSet(contain)
        && (contain!.Contains("paint", StringComparison.OrdinalIgnoreCase)
            || contain.Equals("strict", StringComparison.OrdinalIgnoreCase)
            || contain.Equals("content", StringComparison.OrdinalIgnoreCase));

    /// <summary>A box that clips what overflows it, and the next one around that clips the same content.</summary>
    /// <param name="rect">Where it shows its content, in the coordinates of the box.</param>
    internal sealed class Clip(Fragment box, RectangleF rect, Clip? outer)
    {
        private readonly int _depth = (outer?._depth ?? 0) + 1;

        public Fragment Box { get; } = box;

        public RectangleF Rect { get; } = rect;

        public Clip? Outer { get; } = outer;

        /// <summary>The innermost clip that two contents share.</summary>
        public static Clip? Common(Clip? one, Clip? other)
        {
            while (one != other)
            {
                if ((one?._depth ?? 0) >= (other?._depth ?? 0))
                    one = one!.Outer;
                else
                    other = other!.Outer;
            }

            return one;
        }
    }
}
