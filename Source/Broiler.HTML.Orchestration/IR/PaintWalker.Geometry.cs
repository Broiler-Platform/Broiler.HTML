using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using Broiler.CSS;
using Broiler.Graphics.Color;
using Broiler.Layout.IR;


namespace Broiler.HTML.Orchestration.IR;

// Paint-rect, background-clip/origin geometry, and clip-path helpers.
// Split out of PaintWalker.cs for size.
internal static partial class PaintWalker
{
    /// <summary>
    /// Returns the list of rectangles to paint for a fragment. For inline elements
    /// that have per-line-box rectangles, returns those; for a fieldset with a rendered legend,
    /// the border box from its block-start border down (see
    /// <see cref="GetFieldsetLegendGap"/>); otherwise the single <see cref="Fragment.Bounds"/>
    /// rectangle.
    /// </summary>
    private static IReadOnlyList<RectangleF> GetPaintRects(Fragment fragment)
    {
        if (fragment.InlineRects != null && fragment.InlineRects.Count > 0)
            return fragment.InlineRects;
        if (GetFieldsetLegendGap(fragment) is { } gap)
            return [gap.BorderBox];
        return [BoundsOf(fragment)];
    }

    /// <summary>
    /// The border box of a fragment. Layout gives the rows and columns of a table none, and a picture that is a block has
    /// only the part on its line.
    /// </summary>
    private static RectangleF BoundsOf(Fragment fragment) => TableTrack.Of(fragment)?.Box
        ?? (fragment.InlineRects is [var part] && !IsInlineText(fragment) ? part : fragment.Bounds);

    /// <summary>
    /// Where a fieldset with a rendered legend draws its border and background: the border box
    /// from the block-start border down, that border centred on the legend's border box, and the
    /// span of it the legend interrupts.
    /// </summary>
    private readonly record struct FieldsetLegendGap(RectangleF BorderBox, float Left, float Right);

    /// <summary>
    /// HTML §15.3.13: a fieldset's block-start border runs through the middle of its rendered
    /// legend and stops behind it, and its background starts at that border, as Chromium draws
    /// them. Layout puts a legend taller than the border at the top of the fieldset's border box
    /// (and one thinner than it in the middle of the border), so the border is lowered by however
    /// far the legend's middle is below the border's; <c>null</c> for any other box.
    /// </summary>
    private static FieldsetLegendGap? GetFieldsetLegendGap(Fragment fragment)
    {
        if (!string.Equals(fragment.Style.TagName, "fieldset", StringComparison.OrdinalIgnoreCase)
            || RenderedLegend(fragment) is not { } legend)
        {
            return null;
        }

        var bounds = fragment.Bounds;
        var legendBox = legend.Bounds;
        float border = (float)fragment.Border.Top;
        float lowered = Math.Clamp(
            legendBox.Top + (legendBox.Height / 2) - (border / 2) - bounds.Top,
            0,
            Math.Max(0, bounds.Height - border));
        return new FieldsetLegendGap(
            new RectangleF(bounds.X, bounds.Y + lowered, bounds.Width, bounds.Height - lowered),
            legendBox.Left,
            legendBox.Right);
    }

    /// <summary>
    /// A fieldset's rendered legend: its first in-flow child, when that is a block-level
    /// <c>&lt;legend&gt;</c> — the rule Layout's <c>CssBox.RenderedLegend</c> places it by.
    /// </summary>
    private static Fragment? RenderedLegend(Fragment fieldset)
    {
        foreach (var child in fieldset.Children)
        {
            var style = child.Style;
            if (style.Display == CssConstants.None
                || style.Position is CssConstants.Absolute or CssConstants.Fixed
                || (!string.IsNullOrEmpty(style.Float) && style.Float != CssConstants.None))
            {
                continue;
            }

            return string.Equals(style.TagName, "legend", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrEmpty(style.Display)
                && !style.Display.StartsWith(CssConstants.Inline, StringComparison.OrdinalIgnoreCase)
                    ? child
                    : null;
        }

        return null;
    }

    /// <summary>
    /// The widths of a box's borders. CSS gives a hidden one none, the layout the width that is declared for it.
    /// </summary>
    private static BoxEdges GetUsedBorder(Fragment fragment)
    {
        var (style, border) = (fragment.Style, fragment.Border);
        return new BoxEdges(
            HasBorder(style.BorderTopStyle, border.Top) ? border.Top : 0,
            HasBorder(style.BorderRightStyle, border.Right) ? border.Right : 0,
            HasBorder(style.BorderBottomStyle, border.Bottom) ? border.Bottom : 0,
            HasBorder(style.BorderLeftStyle, border.Left) ? border.Left : 0);
    }

    /// <summary>
    /// Whether a box's borders hide all that is under them. The gaps of a dashed one show it, and so does the one
    /// that a legend leaves in the border of a fieldset. That of a table row or column is not drawn at all.
    /// </summary>
    private static bool HidesWhatIsUnderBorder(Fragment fragment)
    {
        var (style, border) = (fragment.Style, fragment.Border);
        return !TableTrack.IsOne(fragment)
            && Hides(style.BorderTopStyle, border.Top, style.ActualBorderTopColor)
            && Hides(style.BorderRightStyle, border.Right, style.ActualBorderRightColor)
            && Hides(style.BorderBottomStyle, border.Bottom, style.ActualBorderBottomColor)
            && Hides(style.BorderLeftStyle, border.Left, style.ActualBorderLeftColor)
            && GetFieldsetLegendGap(fragment) is null;

        static bool Hides(string? borderStyle, double width, BColor color) =>
            !HasBorder(borderStyle, width) || (color.A == 255 && borderStyle is not ("dashed" or "dotted" or "double"));
    }

    private static RectangleF GetBackgroundPositioningAreaRect(RectangleF borderBoxRect, Fragment fragment, string backgroundOrigin)
    {
        if (string.IsNullOrEmpty(backgroundOrigin) ||
            backgroundOrigin.Equals("padding-box", StringComparison.OrdinalIgnoreCase))
        {
            var border = GetUsedBorder(fragment);
            return new RectangleF(
                borderBoxRect.X + (float)border.Left,
                borderBoxRect.Y + (float)border.Top,
                borderBoxRect.Width - (float)(border.Left + border.Right),
                borderBoxRect.Height - (float)(border.Top + border.Bottom));
        }

        if (backgroundOrigin.Equals("border-box", StringComparison.OrdinalIgnoreCase))
            return borderBoxRect;

        if (backgroundOrigin.Equals("content-box", StringComparison.OrdinalIgnoreCase))
        {
            var border = GetUsedBorder(fragment);
            var padding = fragment.Padding;
            return new RectangleF(
                borderBoxRect.X + (float)border.Left + (float)padding.Left,
                borderBoxRect.Y + (float)border.Top + (float)padding.Top,
                borderBoxRect.Width - (float)(border.Left + border.Right + padding.Left + padding.Right),
                borderBoxRect.Height - (float)(border.Top + border.Bottom + padding.Top + padding.Bottom));
        }

        return GetBackgroundPositioningAreaRect(borderBoxRect, fragment, "padding-box");
    }

    private static RectangleF GetLocalBackgroundPositioningAreaRect(RectangleF borderBoxRect, Fragment fragment, RectangleF originRect)
    {
        float maxRight = originRect.Right;
        float maxBottom = originRect.Bottom;

        if (fragment.Lines != null)
        {
            foreach (var line in fragment.Lines)
            {
                maxRight = Math.Max(maxRight, line.X + line.Width);
                maxBottom = Math.Max(maxBottom, line.Y + line.Height);
            }
        }

        if (fragment.InlineRects != null)
        {
            foreach (var inlineRect in fragment.InlineRects)
            {
                maxRight = Math.Max(maxRight, inlineRect.Right);
                maxBottom = Math.Max(maxBottom, inlineRect.Bottom);
            }
        }

        foreach (var child in fragment.Children)
        {
            maxRight = Math.Max(maxRight, child.Bounds.Right);
            maxBottom = Math.Max(maxBottom, child.Bounds.Bottom);
        }

        return new RectangleF(
            originRect.X,
            originRect.Y,
            Math.Max(originRect.Width, maxRight - originRect.X),
            Math.Max(originRect.Height, maxBottom - originRect.Y));
    }

    /// <summary>
    /// What a <c>clip-path</c> leaves of a box and all that is in it. It goes by the border box, and for a box on several lines by its
    /// part on the first. It is null if nothing is cut away.
    /// </summary>
    internal static ClipItem? ClipPathOf(Fragment fragment, RectangleF viewport) =>
        TryCreateClipPathItem(fragment, fragment.InlineRects is { Count: > 0 } parts ? parts[0] : BoundsOf(fragment), viewport, out var clip) ? clip : null;

    /// <summary>
    /// Builds the clip for a fragment's <c>clip-path</c>, or returns <c>false</c> when it is
    /// <c>none</c> or uses a basic shape the rasterizer does not model. <c>inset()</c> becomes a
    /// rectangular clip, with round corners if it has any, <c>polygon()</c> a polygon clip, and <c>circle()</c>/<c>ellipse()</c> an
    /// elliptical one. <c>url(#id)</c> resolves against the document's <c>&lt;clipPath&gt;</c>
    /// definitions. The rest (<c>path()</c>, <c>shape()</c>) are still unhandled, and leaving those
    /// unclipped is the safer failure — a wrong clip erases content the page meant to show.
    /// </summary>
    private static bool TryCreateClipPathItem(
        Fragment fragment, RectangleF bounds, RectangleF viewport, out ClipItem clipItem)
    {
        clipItem = null!;

        var clipPath = fragment.Style.ClipPath;
        if (string.IsNullOrWhiteSpace(clipPath)
            || clipPath.Equals("none", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        clipPath = clipPath.Trim();
        if (!clipPath.EndsWith(")", StringComparison.Ordinal))
            return false;

        if (clipPath.StartsWith("url(", StringComparison.OrdinalIgnoreCase))
        {
            return TryCreateSvgReferenceClipPathItem(
                SvgFilterTable.ExtractUrlReferenceId(clipPath), fragment, bounds, viewport, out clipItem);
        }

        if (clipPath.StartsWith("polygon(", StringComparison.OrdinalIgnoreCase))
            return TryCreatePolygonClipPathItem(clipPath[8..^1], fragment, bounds, out clipItem);

        if (clipPath.StartsWith("circle(", StringComparison.OrdinalIgnoreCase))
            return TryCreateEllipseClipPathItem(clipPath[7..^1], fragment, bounds, isCircle: true, out clipItem);

        if (clipPath.StartsWith("ellipse(", StringComparison.OrdinalIgnoreCase))
            return TryCreateEllipseClipPathItem(clipPath[8..^1], fragment, bounds, isCircle: false, out clipItem);

        if (!clipPath.StartsWith("inset(", StringComparison.OrdinalIgnoreCase))
            return false;

        var parts = SplitOnTopLevelSpaces(clipPath[6..^1]);
        int round = parts.FindIndex(static part => part.Equals("round", StringComparison.OrdinalIgnoreCase));
        string? radii = round >= 0 ? string.Join(' ', parts.Skip(round + 1)) : null;
        if (round >= 0)
            parts.RemoveRange(round, parts.Count - round);
        if (parts.Count is 0 or > 4 || !parts.TrueForAll(IsClipPathLength))
            return false;

        float emSize = GetPositionEmSize(fragment.Style);
        float top = ParseInsetClipPathValue(parts[0], bounds.Height, emSize);
        float right = ParseInsetClipPathValue(parts.Count > 1 ? parts[1] : parts[0], bounds.Width, emSize);
        float bottom = parts.Count > 2 ? ParseInsetClipPathValue(parts[2], bounds.Height, emSize) : top;
        float left = parts.Count > 3 ? ParseInsetClipPathValue(parts[3], bounds.Width, emSize) : right;

        var clipRect = new RectangleF(
            bounds.X + left,
            bounds.Y + top,
            Math.Max(0, bounds.Width - left - right),
            Math.Max(0, bounds.Height - top - bottom));
        // An empty rectangle is a clip that admits nothing, not the absence of one:
        // `inset(100% 0 0 0)`, and the `clip: rect(96px, 96px, 96px, 96px)` that projects onto
        // it, both say the element is not to be seen. Emitting it lets the backend clip to it;
        // dropping it painted the element in full.

        if ((radii is null ? new RoundBox(clipRect) : RoundedBy(radii, clipRect, bounds.Size, emSize)) is not { } shape)
            return false;

        clipItem = shape.ToClip(bounds);
        return true;
    }

    /// <summary>
    /// A box with the round corners of a <c>border-radius</c>: up to four radii across, clockwise from the top left, and
    /// after a slash those down. Percentages go by <paramref name="basis"/>. There is none for a value that is not valid.
    /// </summary>
    private static RoundBox? RoundedBy(string radii, RectangleF box, SizeF basis, float emSize)
    {
        var axes = CssSyntax.SplitTopLevel(radii, '/').Select(SplitOnTopLevelSpaces).ToList();
        if (axes.Count > 2 || !axes.TrueForAll(values => values.Count is > 0 and <= 4 && values.TrueForAll(IsClipPathLength)))
            return null;

        var across = Corners(axes[0], basis.Width);
        var down = Corners(axes[^1], basis.Height);
        return across.Concat(down).Any(static radius => radius < 0f)
            ? null
            : new RoundBox(box, Corner(0), Corner(1), Corner(2), Corner(3)).Fit();

        float[] Corners(List<string> values, float side)
        {
            var sizes = values.ConvertAll(value => ParseInsetClipPathValue(value, side, emSize));
            return [sizes[0], sizes[sizes.Count > 1 ? 1 : 0], sizes[sizes.Count > 2 ? 2 : 0], sizes[sizes.Count > 3 ? 3 : sizes.Count > 1 ? 1 : 0]];
        }

        SizeF Corner(int index) => new(across[index], down[index]);
    }

    /// <summary>
    /// Parses the argument list of <c>clip-path: polygon(...)</c> — an optional <c>&lt;fill-rule&gt;</c>
    /// followed by a comma-separated list of <c>&lt;x&gt; &lt;y&gt;</c> vertex pairs, each resolved
    /// against the reference box (percentages against its width and height). The fill rule is parsed
    /// and dropped: the rasterizer's crossing test is even-odd, which agrees with <c>nonzero</c> for
    /// the non-self-intersecting polygons that clip paths overwhelmingly use.
    /// </summary>
    private static bool TryCreatePolygonClipPathItem(
        string polygonArgs, Fragment fragment, RectangleF bounds, out ClipItem clipItem)
    {
        clipItem = null!;

        var vertexArgs = SplitOnTopLevelCommas(polygonArgs);
        if (vertexArgs.Count == 0)
            return false;

        var first = vertexArgs[0].Trim();
        if (first.Equals("nonzero", StringComparison.OrdinalIgnoreCase)
            || first.Equals("evenodd", StringComparison.OrdinalIgnoreCase))
        {
            vertexArgs.RemoveAt(0);
        }

        // Fewer than three vertices is not a valid polygon(), and an invalid clip-path is dropped
        // at parse time (computed value `none`) rather than clipping everything away.
        if (vertexArgs.Count < 3)
            return false;

        float emSize = GetPositionEmSize(fragment.Style);
        var points = new PointF[vertexArgs.Count];
        for (int i = 0; i < vertexArgs.Count; i++)
        {
            // Split on top-level spaces so a calc() coordinate stays in one piece.
            var coordinates = SplitOnTopLevelSpaces(vertexArgs[i]);
            if (coordinates.Count != 2)
                return false;

            points[i] = new PointF(
                bounds.X + ParseInsetClipPathValue(coordinates[0], bounds.Width, emSize),
                bounds.Y + ParseInsetClipPathValue(coordinates[1], bounds.Height, emSize));
        }

        float minX = points[0].X, minY = points[0].Y;
        float maxX = points[0].X, maxY = points[0].Y;
        foreach (var point in points)
        {
            minX = Math.Min(minX, point.X);
            minY = Math.Min(minY, point.Y);
            maxX = Math.Max(maxX, point.X);
            maxY = Math.Max(maxY, point.Y);
        }

        clipItem = new ClipItem
        {
            Bounds = bounds,
            ClipRect = new RectangleF(minX, minY, maxX - minX, maxY - minY),
            Polygon = points,
        };
        return true;
    }

    /// <summary>
    /// Resolves <c>clip-path: url(#id)</c> against the document's <c>&lt;clipPath&gt;</c> definitions
    /// (collected into <see cref="SvgClipPathTable"/> while the fragment tree is built, so the
    /// definition may live in any <c>&lt;svg&gt;</c> subtree). A reference that resolves to nothing —
    /// a missing id, or a definition whose shape the rasterizer does not model — leaves the element
    /// unclipped.
    /// <para>
    /// The two <c>clipPathUnits</c> establish different coordinate systems. <c>objectBoundingBox</c>
    /// makes every coordinate a fraction of the referencing element's own box. The default,
    /// <c>userSpaceOnUse</c>, puts them in the referencing element's user space — lengths in CSS
    /// pixels from the reference box's origin, but percentages against the <em>viewport</em>, which is
    /// exactly what WPT <c>clip-path-element-userSpaceOnUse-004</c> pins: a
    /// <c>&lt;rect y="50%" height="50%"&gt;</c> covering the bottom half of the page rather than of
    /// the SVG that declares it.
    /// </para>
    /// </summary>
    private static bool TryCreateSvgReferenceClipPathItem(
        string? referenceId, Fragment fragment, RectangleF bounds, RectangleF viewport, out ClipItem clipItem)
    {
        clipItem = null!;
        if (!SvgClipPathTable.TryGet(referenceId, out var shape))
            return false;

        float emSize = GetPositionEmSize(fragment.Style);

        // The basis a percentage resolves against, and the scale a plain number carries. For
        // objectBoundingBox both are the element's box and a plain number is already a fraction of
        // it; for userSpaceOnUse a plain number is a CSS pixel length, so its scale is 1.
        float percentBasisX = shape.ObjectBoundingBox ? bounds.Width : viewport.Width;
        float percentBasisY = shape.ObjectBoundingBox ? bounds.Height : viewport.Height;
        float unitScaleX = shape.ObjectBoundingBox ? bounds.Width : 1f;
        float unitScaleY = shape.ObjectBoundingBox ? bounds.Height : 1f;

        float X(string name, float fallback = 0) =>
            bounds.X + ResolveSvgClipLength(shape, name, percentBasisX, unitScaleX, emSize, fallback);
        float Y(string name, float fallback = 0) =>
            bounds.Y + ResolveSvgClipLength(shape, name, percentBasisY, unitScaleY, emSize, fallback);
        float LengthX(string name, float fallback = 0) =>
            ResolveSvgClipLength(shape, name, percentBasisX, unitScaleX, emSize, fallback);
        float LengthY(string name, float fallback = 0) =>
            ResolveSvgClipLength(shape, name, percentBasisY, unitScaleY, emSize, fallback);

        switch (shape.Kind)
        {
            case SvgClipPathTable.ClipShapeKind.Rect:
            {
                float width = LengthX("width");
                float height = LengthY("height");
                if (width <= 0 || height <= 0)
                {
                    // A zero or negative width/height disables rendering of the shape (SVG 1.1
                    // §9.2), and a clip with no shape in it clips everything away.
                    clipItem = new ClipItem { Bounds = bounds, ClipRect = RectangleF.Empty };
                    return true;
                }

                clipItem = new ClipItem
                {
                    Bounds = bounds,
                    ClipRect = new RectangleF(X("x"), Y("y"), width, height),
                };
                return true;
            }

            case SvgClipPathTable.ClipShapeKind.Circle:
            {
                // A circle's single radius resolves against the normalised diagonal, the same
                // reference length CSS circle() uses.
                float diagonal = (float)(Math.Sqrt(
                    (percentBasisX * percentBasisX) + (percentBasisY * percentBasisY)) / Math.Sqrt(2));
                float radius = ResolveSvgClipLength(
                    shape, "r", diagonal, shape.ObjectBoundingBox ? diagonal : 1f, emSize, 0);
                return TryCreateSvgEllipseClip(bounds, X("cx"), Y("cy"), radius, radius, out clipItem);
            }

            case SvgClipPathTable.ClipShapeKind.Ellipse:
                return TryCreateSvgEllipseClip(
                    bounds, X("cx"), Y("cy"), LengthX("rx"), LengthY("ry"), out clipItem);

            case SvgClipPathTable.ClipShapeKind.Polygon:
            {
                if (!shape.Attributes.TryGetValue("points", out var pointList))
                    return false;

                var numbers = SvgPointNumbers(pointList);
                if (numbers.Count < 6 || numbers.Count % 2 != 0)
                    return false;

                var points = new PointF[numbers.Count / 2];
                for (int i = 0; i < points.Length; i++)
                {
                    points[i] = new PointF(
                        bounds.X + (numbers[i * 2] * unitScaleX),
                        bounds.Y + (numbers[(i * 2) + 1] * unitScaleY));
                }

                float minX = points[0].X, minY = points[0].Y, maxX = points[0].X, maxY = points[0].Y;
                foreach (var point in points)
                {
                    minX = Math.Min(minX, point.X);
                    minY = Math.Min(minY, point.Y);
                    maxX = Math.Max(maxX, point.X);
                    maxY = Math.Max(maxY, point.Y);
                }

                clipItem = new ClipItem
                {
                    Bounds = bounds,
                    ClipRect = new RectangleF(minX, minY, maxX - minX, maxY - minY),
                    Polygon = points,
                };
                return true;
            }

            default:
                return false;
        }
    }

    /// <summary>Builds the elliptical clip for a <c>&lt;circle&gt;</c>/<c>&lt;ellipse&gt;</c> clip-path
    /// child, using the same degenerate-rounded-rect encoding as CSS <c>ellipse()</c>.</summary>
    private static bool TryCreateSvgEllipseClip(
        RectangleF bounds, float centerX, float centerY, float radiusX, float radiusY, out ClipItem clipItem)
    {
        clipItem = null!;
        if (radiusX < 0 || radiusY < 0)
            return false;

        if (radiusX == 0 || radiusY == 0)
        {
            clipItem = new ClipItem { Bounds = bounds, ClipRect = RectangleF.Empty };
            return true;
        }

        clipItem = new ClipItem
        {
            Bounds = bounds,
            ClipRect = new RectangleF(centerX - radiusX, centerY - radiusY, radiusX * 2, radiusY * 2),
            CornerNw = radiusX,
            CornerNwY = radiusY,
            CornerNe = radiusX,
            CornerNeY = radiusY,
            CornerSe = radiusX,
            CornerSeY = radiusY,
            CornerSw = radiusX,
            CornerSwY = radiusY,
        };
        return true;
    }

    /// <summary>
    /// Resolves one SVG geometry attribute: a percentage against <paramref name="percentBasis"/>, or
    /// a plain number scaled by <paramref name="unitScale"/> (1 for user-space CSS pixels, the box
    /// extent for <c>objectBoundingBox</c> fractions).
    /// </summary>
    private static float ResolveSvgClipLength(
        SvgClipPathTable.ClipShape shape, string name, float percentBasis, float unitScale, float emSize, float fallback)
    {
        if (!shape.Attributes.TryGetValue(name, out var raw) || string.IsNullOrWhiteSpace(raw))
            return fallback;

        raw = raw.Trim();
        if (raw.EndsWith('%'))
        {
            return float.TryParse(
                raw.AsSpan(0, raw.Length - 1), NumberStyles.Float, CultureInfo.InvariantCulture, out float percent)
                ? percent / 100f * percentBasis
                : fallback;
        }

        // A bare number is a user unit, which is what SVG geometry attributes normally carry.
        if (float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
            return value * unitScale;

        // A unit suffix is not valid SVG2 geometry syntax, but SVG 1.1 allowed it and the tests use
        // it (`width="150px"` in clip-path-element-userSpaceOnUse-001), so resolve it as a CSS
        // length. Being an absolute length, it is not scaled by the object bounding box.
        return CssLengthParser.IsValidLength(raw)
            ? (float)CssLengthParser.ParseLength(raw, percentBasis, emSize, defaultUnit: null)
            : fallback;
    }

    /// <summary>Pulls the numbers out of an SVG <c>points</c> list, whose separators may be any mix
    /// of commas and whitespace.</summary>
    private static List<float> SvgPointNumbers(string pointList)
    {
        var numbers = new List<float>();
        foreach (var token in pointList.Split([' ', ',', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (float.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
                numbers.Add(value);
            else
                return [];
        }

        return numbers;
    }

    /// <summary>
    /// Parses <c>clip-path: circle(...)</c> / <c>ellipse(...)</c> — an optional radius (one value
    /// for a circle, two for an ellipse) and an optional <c>at &lt;position&gt;</c>, defaulting to
    /// <c>closest-side</c> at the centre of the reference box (CSS Shapes §3).
    ///
    /// Both become a rounded-rectangle clip whose box is the ellipse's bounding box and whose four
    /// corner radii are the ellipse's own radii. That degenerate rounded rect <em>is</em> the
    /// ellipse — every corner arc is the same ellipse centred on the box — so this needs no new
    /// display-list item or backend entry point, and a backend that can only clip rectangles
    /// degrades to the bounding box exactly as it already does for rounded corners.
    /// </summary>
    private static bool TryCreateEllipseClipPathItem(
        string shapeArgs, Fragment fragment, RectangleF bounds, bool isCircle, out ClipItem clipItem)
    {
        clipItem = null!;
        if (bounds.Width <= 0 || bounds.Height <= 0)
            return false;

        var tokens = SplitOnTopLevelSpaces(shapeArgs);
        int atIndex = tokens.FindIndex(t => t.Equals("at", StringComparison.OrdinalIgnoreCase));

        var radiusTokens = atIndex >= 0 ? tokens.GetRange(0, atIndex) : tokens;
        var positionTokens = atIndex >= 0
            ? tokens.GetRange(atIndex + 1, tokens.Count - atIndex - 1)
            : [];

        // circle() takes one radius, ellipse() takes two, and either may be omitted entirely.
        // Anything else is invalid, and an invalid clip-path is dropped rather than half-read.
        int radiusCount = isCircle ? 1 : 2;
        if (radiusTokens.Count != 0 && radiusTokens.Count != radiusCount)
            return false;

        float emSize = GetPositionEmSize(fragment.Style);
        if (!TryResolveShapePosition(positionTokens, bounds, emSize, out float centerX, out float centerY))
            return false;

        // Distances from the centre to each edge, which the <radial-size> keywords select between.
        float toLeft = centerX - bounds.X, toRight = bounds.Right - centerX;
        float toTop = centerY - bounds.Y, toBottom = bounds.Bottom - centerY;

        float radiusX, radiusY;
        if (isCircle)
        {
            // A circle percentage resolves against sqrt(w² + h²) / sqrt(2) — the "diagonal"
            // reference length that keeps 50% on a square equal to half its side (CSS Shapes §3.1).
            float diagonal = (float)(Math.Sqrt(
                (bounds.Width * bounds.Width) + (bounds.Height * bounds.Height)) / Math.Sqrt(2));
            if (!TryResolveShapeRadius(
                    radiusTokens.Count > 0 ? radiusTokens[0] : "closest-side",
                    diagonal, emSize,
                    Math.Min(Math.Min(toLeft, toRight), Math.Min(toTop, toBottom)),
                    Math.Max(Math.Max(toLeft, toRight), Math.Max(toTop, toBottom)),
                    out radiusX))
            {
                return false;
            }

            radiusY = radiusX;
        }
        else
        {
            if (!TryResolveShapeRadius(
                    radiusTokens.Count > 0 ? radiusTokens[0] : "closest-side",
                    bounds.Width, emSize,
                    Math.Min(toLeft, toRight), Math.Max(toLeft, toRight), out radiusX)
                || !TryResolveShapeRadius(
                    radiusTokens.Count > 1 ? radiusTokens[1] : "closest-side",
                    bounds.Height, emSize,
                    Math.Min(toTop, toBottom), Math.Max(toTop, toBottom), out radiusY))
            {
                return false;
            }
        }

        // A negative radius is invalid and drops the declaration (leaving the element unclipped);
        // a zero radius is a valid, empty shape, and an empty shape clips everything away.
        if (radiusX < 0 || radiusY < 0)
            return false;

        if (radiusX == 0 || radiusY == 0)
        {
            clipItem = new ClipItem { Bounds = bounds, ClipRect = RectangleF.Empty };
            return true;
        }

        clipItem = new ClipItem
        {
            Bounds = bounds,
            ClipRect = new RectangleF(centerX - radiusX, centerY - radiusY, radiusX * 2, radiusY * 2),
            CornerNw = radiusX,
            CornerNwY = radiusY,
            CornerNe = radiusX,
            CornerNeY = radiusY,
            CornerSe = radiusX,
            CornerSeY = radiusY,
            CornerSw = radiusX,
            CornerSwY = radiusY,
        };
        return true;
    }

    /// <summary>
    /// Resolves one <c>&lt;radial-size&gt;</c>: a length or percentage against
    /// <paramref name="referenceLength"/>, or the <c>closest-side</c>/<c>farthest-side</c> keywords
    /// against the pre-computed edge distances. <c>closest-corner</c>/<c>farthest-corner</c> are
    /// gradient-only and not valid here, so they fail the shape rather than being approximated.
    /// </summary>
    private static bool TryResolveShapeRadius(
        string token, float referenceLength, float emSize, float closestSide, float farthestSide, out float radius)
    {
        if (token.Equals("closest-side", StringComparison.OrdinalIgnoreCase))
        {
            radius = closestSide;
            return true;
        }

        if (token.Equals("farthest-side", StringComparison.OrdinalIgnoreCase))
        {
            radius = farthestSide;
            return true;
        }

        radius = 0;
        if (!token.EndsWith('%') && !CssLengthParser.IsValidLength(token))
            return false;

        radius = ParseInsetClipPathValue(token, referenceLength, emSize);
        return true;
    }

    /// <summary>
    /// Resolves the <c>at &lt;position&gt;</c> of a <c>circle()</c>/<c>ellipse()</c> to a point in
    /// <paramref name="bounds"/>. Supports the one- and two-value forms (a keyword, a percentage or
    /// a length per axis); an omitted position — and an omitted second value — is <c>center</c>.
    /// The four-value edge-offset form (<c>left 10px top 20px</c>) is not modelled and fails the
    /// shape, leaving the element unclipped rather than clipped in the wrong place.
    /// </summary>
    private static bool TryResolveShapePosition(
        List<string> tokens, RectangleF bounds, float emSize, out float centerX, out float centerY)
    {
        centerX = bounds.X + (bounds.Width / 2f);
        centerY = bounds.Y + (bounds.Height / 2f);

        if (tokens.Count == 0)
            return true;
        if (tokens.Count > 2)
            return false;

        // A single value sets one axis explicitly; the other stays centred. A lone `top`/`bottom`
        // names the vertical axis, everything else the horizontal one.
        if (tokens.Count == 1
            && (tokens[0].Equals("top", StringComparison.OrdinalIgnoreCase)
                || tokens[0].Equals("bottom", StringComparison.OrdinalIgnoreCase)))
        {
            return TryResolveShapePositionValue(
                tokens[0], bounds.Y, bounds.Height, emSize, isHorizontal: false, out centerY);
        }

        if (!TryResolveShapePositionValue(
                tokens[0], bounds.X, bounds.Width, emSize, isHorizontal: true, out centerX))
        {
            return false;
        }

        return tokens.Count == 1
            || TryResolveShapePositionValue(
                tokens[1], bounds.Y, bounds.Height, emSize, isHorizontal: false, out centerY);
    }

    private static bool TryResolveShapePositionValue(
        string token, float origin, float extent, float emSize, bool isHorizontal, out float coordinate)
    {
        coordinate = origin + (extent / 2f);

        if (token.Equals("center", StringComparison.OrdinalIgnoreCase))
            return true;

        var near = isHorizontal ? "left" : "top";
        var far = isHorizontal ? "right" : "bottom";
        if (token.Equals(near, StringComparison.OrdinalIgnoreCase))
        {
            coordinate = origin;
            return true;
        }

        if (token.Equals(far, StringComparison.OrdinalIgnoreCase))
        {
            coordinate = origin + extent;
            return true;
        }

        if (!token.EndsWith('%') && !CssLengthParser.IsValidLength(token))
            return false;

        coordinate = origin + ParseInsetClipPathValue(token, extent, emSize);
        return true;
    }

    /// <summary>Whether <see cref="ParseInsetClipPathValue"/> can read a value.</summary>
    private static bool IsClipPathLength(string value) =>
        CssLengthParser.IsValidLength(value) || float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _);

    private static float ParseInsetClipPathValue(string value, float referenceLength, float emSize)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Equals("0", StringComparison.OrdinalIgnoreCase))
            return 0;

        // '%' and all other units are resolved by CssLengthParser below
        // (referenceLength is the percentage basis), so no inline % handling needed.
        if (CssLengthParser.IsValidLength(value))
            return (float)CssLengthParser.ParseLength(value, referenceLength, emSize, defaultUnit: null);

        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float raw))
            return raw;

        return 0;
    }
}
