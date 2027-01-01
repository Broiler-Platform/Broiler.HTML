using System;
using System.Collections.Generic;
using System.Drawing;
using Broiler.HTML.Orchestration.Parse;
using Broiler.Layout.Engine;
using Broiler.Layout.IR;

namespace Broiler.HTML.Orchestration.IR;

// Which boxes clip what is in them, and where. Split out of PaintPlan.cs for size.
internal sealed partial class PaintPlan
{
    /// <summary>Beyond the end of any page. A box that clips in one direction only shows that much in the other one.</summary>
    private const float Far = 1_000_000f;

    /// <summary>Where the window ends when nothing is scrolled, if it has a height.</summary>
    private readonly float? _windowEnd;

    private readonly Dictionary<CssBox, Clip> _clips = [];
    private readonly Dictionary<Fragment, RoundBox> _clipShapes = [];

    /// <summary>Whether a box, or one in it, hides what is wider than itself however wide the page is.</summary>
    /// <param name="hasWidth">Whether a box around it has a width.</param>
    public static bool HidesSideways(CssBox box, bool hasWidth = false)
    {
        hasWidth |= HasOwnWidth(box);
        if (hasWidth && Clips(OverflowDirections.Of(box, box.Overflow).Across))
            return true;

        foreach (var child in box.Boxes)
        {
            if (HidesSideways(child, hasWidth))
                return true;
        }

        return false;
    }

    private static bool HasOwnWidth(CssBox box) => IsSet(box.Width, initial: "auto") || IsSet(box.MaxWidth);

    /// <summary>Where a box shows what is in it, if it clips that.</summary>
    public RoundBox? ClipOf(Fragment fragment) => _clipShapes.TryGetValue(fragment, out var shape) ? shape : null;

    /// <summary>
    /// Where a box clips the content that overflows it: at its padding box, whose corners are round if those of the box are.
    /// It does so with the values of <c>overflow</c> that scroll or clip, and with paint containment (<c>contain: paint</c>,
    /// and <c>strict</c> and <c>content</c>, which include that; CSS Containment §3.1). The rows and columns of a table clip
    /// nothing, and neither do inline boxes of text: it does not apply to them.
    /// </summary>
    /// <remarks>
    /// <c>overflow-clip-margin</c> moves the edge outward for boxes that clip without scrolling (CSS Overflow 4 §3.2). It
    /// has no effect on scroll containers (<c>overflow: hidden/scroll/auto</c>).
    /// </remarks>
    /// <param name="hasWidth">
    /// Whether the box has a width. As long as the page has none, that takes one for the box or for one around it. Without, it
    /// will be as wide as its content.
    /// </param>
    private RoundBox? ClipShapeOf(CssBox box, Fragment fragment, bool hasWidth)
    {
        if (TableTrack.IsOne(fragment) || PaintWalker.IsInlineText(fragment))
            return null;

        var style = fragment.Style;
        var (across, down) = OverflowDirections.Of(box, style.Overflow);
        bool isContained = ContainsPaint(style.Contain), clipsAcross = isContained || Clips(across), clipsDown = isContained || Clips(down);
        if (!clipsAcross && !clipsDown)
            return null;

        var shape = PaintWalker.PaddingEdgeOf(fragment);
        if (style.OverflowClipMargin > 0 && !Scrolls(across) && !Scrolls(down))
            shape = shape.Outset((float)style.OverflowClipMargin);

        // It takes two sides to make a corner.
        if (!clipsAcross || !clipsDown)
            shape = new RoundBox(shape.Rect);

        var rect = shape.Rect;
        if (!clipsDown)
            rect = rect with { Y = -Far, Height = 2 * Far };

        if (!clipsAcross || !hasWidth)
            rect = rect with { X = -Far, Width = 2 * Far };

        // Many pages are a frame as high as the window, in which a box scrolls. Where that ends with the window, nobody can
        // see whether it clips. So it does not, and one who can only scroll the page gets to the rest of it.
        if (down is "auto" or "scroll" && _windowEnd is { } end && Math.Abs(rect.Bottom - end) < 0.5f)
            rect.Height = Far;

        return shape with { Rect = rect };
    }

    private static bool Scrolls(string overflow) => overflow is "hidden" or "auto" or "scroll";

    private static bool Clips(string overflow) => Scrolls(overflow) || overflow == "clip";

    private static bool ContainsPaint(string? contain) => IsSet(contain)
        && (contain!.Contains("paint", StringComparison.OrdinalIgnoreCase)
            || contain.Equals("strict", StringComparison.OrdinalIgnoreCase)
            || contain.Equals("content", StringComparison.OrdinalIgnoreCase));

    internal sealed partial class Layer
    {
        private bool _isClipPathKnown;
        private ClipItem? _clipPath;

        /// <summary>
        /// What a <c>clip-path</c> leaves of the box and all that is in it. One that refers to a drawing on the page is not known here:
        /// that can be gone by now.
        /// </summary>
        public ClipItem? ClipPath
        {
            get
            {
                if (!_isClipPathKnown && IsSet(Fragment.Style.ClipPath) && !Fragment.Style.ClipPath.TrimStart().StartsWith("url(", StringComparison.OrdinalIgnoreCase))
                    _clipPath = PaintWalker.ClipPathOf(Fragment, viewport: default);

                _isClipPathKnown = true;
                return _clipPath;
            }
        }

        /// <summary>Whether all that is in the box is cut off by what clips the box itself, wherever it is placed.</summary>
        public bool ClipsAll => !Transform.IsIdentity || ClipPath is not null;

        /// <summary>Whether a <c>clip-path</c> cuts a point of the box away, and with it all that is in the box there.</summary>
        public bool IsCutAwayAt(PointF point)
        {
            if (ClipPath is not { } clip)
                return false;
            if (clip.Polygon is not { } corners)
                return !RoundBox.Of(clip).Contains(point);

            // A line from the point to the right crosses an odd number of its sides if that is inside.
            bool isCutAway = true;
            for (int i = 0; i < corners.Length; i++)
            {
                var (one, other) = (corners[i], corners[(i + 1) % corners.Length]);
                if (one.Y > point.Y != other.Y > point.Y && point.X < one.X + ((other.X - one.X) * (point.Y - one.Y) / (other.Y - one.Y)))
                    isCutAway = !isCutAway;
            }

            return isCutAway;
        }
    }

    /// <summary>A box that clips what overflows it, and the next one around that clips the same content.</summary>
    /// <param name="shape">Where it shows its content, in the coordinates of the box.</param>
    /// <param name="mover">What moves the box when the page is scrolled.</param>
    internal sealed class Clip(Fragment box, RoundBox shape, Clip? outer, Mover? mover)
    {
        private readonly int _depth = (outer?._depth ?? 0) + 1;

        /// <summary>Whether it has no room to show anything in, or one around it has none.</summary>
        public bool IsClosed { get; } = shape.Rect is { Width: <= 0 } or { Height: <= 0 } || outer?.IsClosed == true;

        public Fragment Box { get; } = box;

        public RoundBox Shape { get; } = shape;

        public Clip? Outer { get; } = outer;

        public Mover? Mover { get; } = mover;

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
