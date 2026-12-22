using System;
using System.Collections.Generic;
using System.Drawing;
using Broiler.Graphics;
using Broiler.Graphics.Color;
using Broiler.Layout.IR;
using Bevel = Broiler.Layout.Engine.BorderBevel;


namespace Broiler.HTML.Orchestration.IR;

// Borders, outline, selection highlights, replaced/SVG content, and inline-box
// decorations. Split out of PaintWalker.cs for size.
internal static partial class PaintWalker
{
    /// <summary>
    /// CSS2.1 Appendix E: the background and borders of a non-replaced inline
    /// box (<c>display:inline</c>) paint <em>behind</em> the line's text. The
    /// text of every inline box on a line is emitted in one pass from the
    /// containing block's line boxes (<see cref="EmitText"/>); each
    /// <c>display:inline</c> child fragment carries only its own
    /// background/border (its glyphs live in the block's lines). Painted in the
    /// normal child phase (Step 7) those backgrounds land <em>on top of</em> the
    /// already-emitted text, hiding it — visible on any coloured inline span over
    /// a background. This pass emits them first, just before the block's text;
    /// the Step-7 inline paint then suppresses re-emission via
    /// <c>asInlineContent</c>. Inline boxes that are painted by themselves
    /// (<see cref="PaintPlan"/>) are left out.
    /// </summary>
    private static void EmitInlineLevelBoxDecorations(Fragment fragment, List<DisplayItem> items, Page page)
    {
        if (fragment.Children.Count == 0)
            return;

        foreach (var child in fragment.Children)
        {
            if (!string.Equals(child.Style.Display, "inline", StringComparison.Ordinal))
                continue;
            if (page.Plan.IsLayer(child))
                continue;

            if (IsVisible(child.Style))
                EmitOwnBox(child, items, page);

            // Recurse into nested inline boxes (their text is also in the
            // owning block's line boxes), even through a non-visible box whose
            // descendants may be visible.
            EmitInlineLevelBoxDecorations(child, items, page);
        }
    }

    /// <summary>
    /// Emits the outset layers of a fragment's CSS <c>box-shadow</c> (CSS Backgrounds §7) as solid
    /// fills behind the element's border box — one per painted rect, so an inline box shadows each
    /// of its line fragments. Must be emitted <em>before</em> the element's background so the shadow
    /// sits behind it; a solid background then covers the part of an outset shadow that overlaps the
    /// box, leaving only the visible offset/spread halo.
    /// <para>
    /// A zero-blur layer is a single sharp fill; a blurred layer is approximated by
    /// <see cref="EmitBlurredShadow"/> (concentric solid fills matching the Gaussian coverage).
    /// <c>inset</c> layers paint inside the box, over the background, and are emitted by a call of
    /// their own (<paramref name="inset"/>). This is why a <c>box-shadow: -20px -20px yellow</c> on an inline
    /// <c>&lt;span&gt;</c> — previously not painted at all — now shows its yellow offset rectangle
    /// (WPT css/css-view-transitions/inline-child-with-overflow-shadow).
    /// </para>
    /// </summary>
    /// <param name="mayLieUnder">Whether an outset layer may also be painted under a box that hides it there.</param>
    private static void EmitBoxShadow(Fragment fragment, List<DisplayItem> items, bool inset, bool mayLieUnder = false)
    {
        var style = fragment.Style;
        var layers = ParseBoxShadow(style.BoxShadow, style.ActualColor);
        if (!layers.Exists(layer => layer.Inset == inset && layer.Color.A > 0))
            return;

        bool isHidden = mayLieUnder && HidesWhatIsUnderIt(fragment);
        foreach (var part in PartsOf(fragment))
        {
            var box = ShapeOf(fragment, part);
            if (inset)
                box = box.Inset(part.Of(GetUsedBorder(fragment)));

            // Paint later-listed layers first so the first-listed shadow ends up on top.
            for (int i = layers.Count - 1; i >= 0; i--)
            {
                var s = layers[i];
                if (s.Inset != inset || s.Color.A == 0)
                    continue;

                // One that does not reach past the edge does not show. A page may have it to let it grow.
                if (s is { Blur: <= 0.5f, OffsetX: 0f, OffsetY: 0f, Spread: <= 0f })
                    continue;

                // Outset: the un-blurred shape is the border box, offset, then grown by the spread.
                var shadow = inset ? box : box.Offset(s.OffsetX, s.OffsetY).Outset(s.Spread);
                if (shadow.Rect.Width <= 0 || shadow.Rect.Height <= 0)
                    continue;

                // A box that is broken casts no shadow over the break.
                bool isBroken = !inset && !(part.HasLeft && part.HasRight);

                // Without blur and offset it is a frame as even as a border, and with round corners painted like one.
                if (shadow.IsRound && !isHidden && !isBroken && s is { Blur: <= 0.5f, OffsetX: 0f, OffsetY: 0f })
                {
                    EmitFrame(items, shadow, s.Spread, s.Color);
                    continue;
                }

                if (inset)
                {
                    EmitInsetShadow(items, box, s);
                    continue;
                }

                // One that has to end at a round corner gets a clip as well: a window makes one image of what is in it.
                bool isClipped = isBroken || (shadow.IsRound && !isHidden);
                if (isClipped)
                {
                    var reach = InflateRect(shadow.Rect, 2 * s.Blur);
                    items.Add(new RoundBox(RectangleF.FromLTRB(
                        part.HasLeft ? reach.Left : part.Rect.Left, reach.Top, part.HasRight ? reach.Right : part.Rect.Right, reach.Bottom)).ToClip());
                }

                if (s.Blur > 0.5f)
                    EmitBlurredShadow(items, box, s, shadow, isHidden);
                else
                    EmitShadowFill(items, box, shadow, s.Color, isHidden);

                if (isClipped)
                    items.Add(new RestoreItem { Bounds = shadow.Rect });
            }
        }
    }

    /// <summary>
    /// Whether the background of a box hides everything under it, up to the outer edge of its border. The shadow is then
    /// painted under it, too, where it would have to end exactly with the round corner of the box.
    /// </summary>
    private static bool HidesWhatIsUnderIt(Fragment fragment) =>
        BackgroundColorOf(fragment.Style).A == 255
        && !TableTrack.IsOne(fragment)
        && (BackgroundColorClipOf(fragment.Style).Equals("border-box", StringComparison.OrdinalIgnoreCase)
            || (BackgroundColorClipOf(fragment.Style).Equals("padding-box", StringComparison.OrdinalIgnoreCase) && HidesWhatIsUnderBorder(fragment)));

    /// <summary>
    /// Emits an <c>inset</c> box-shadow layer (CSS Backgrounds §7). Unlike an outset shadow this
    /// paints <em>inside</em> the padding box, over the background: the shadow fills the frame between
    /// the padding box and an inner "clear" rectangle (the padding box inset by the spread, then
    /// offset), so it reads as a recess. The whole layer is clipped to the padding box. A zero-blur
    /// layer is that frame as up to four solid strips; a blurred layer softens the inner edge with the
    /// same Gaussian-coverage shells as the outset path, each shell being the frame around a
    /// progressively inflated inner rectangle. The strips of one shell never overlap, so alpha does
    /// not double up at the corners. With round corners the frame is a border (<see cref="EmitAround"/>).
    /// </summary>
    private static void EmitInsetShadow(List<DisplayItem> items, RoundBox box, in BoxShadowLayer s)
    {
        // Confine the shadow to the (optionally rounded) padding box.
        items.Add(box.ToClip());

        // The clear inner shape: the padding box shrunk by the spread, then translated by the offset.
        var paddingRect = box.Rect;
        var clear = box.Outset(-s.Spread).Offset(s.OffsetX, s.OffsetY);

        if (s.Blur > 0.5f)
        {
            float sigma = Math.Max(0.01f, s.Blur * 0.5f);
            float extent = 3f * sigma;
            int shells = Math.Clamp((int)MathF.Ceiling(extent), 4, 24);
            float peak = s.Color.A;
            float prevT = 0f;
            for (int k = 0; k < shells; k++)
            {
                // Boundary `e` px outside the clear rect (from -extent inside to +extent toward border).
                float e = -extent + ((k + 1) / (float)(shells + 1)) * (2f * extent);
                float targetT = peak * NormalCdf(e / sigma);
                float denom = 255f - prevT;
                float aShell = denom > 0.001f ? (targetT - prevT) / denom : 0f;
                prevT = targetT;
                int alpha = (int)Math.Round(Math.Clamp(aShell, 0f, 1f) * 255f);
                if (alpha <= 0)
                    continue;
                EmitShell(clear.Grow(e), BColor.FromArgb(alpha, s.Color.R, s.Color.G, s.Color.B));
            }
        }
        else
        {
            EmitShell(clear, s.Color);
        }

        items.Add(new RestoreItem { Bounds = paddingRect });

        void EmitShell(RoundBox inner, BColor color)
        {
            if (box.IsRound)
                EmitAround(items, inner, paddingRect, color);
            else
                EmitFrameStrips(items, paddingRect, inner.Rect, color);
        }
    }

    /// <summary>
    /// Fills <paramref name="outer"/> minus its intersection with <paramref name="inner"/> as up to
    /// four non-overlapping rectangles (top and bottom bands span the full width; the left and right
    /// bands fill only the height between them). Used to paint an inset shadow's frame without the
    /// corner over-draw that overlapping edge strips would cause.
    /// </summary>
    private static void EmitFrameStrips(List<DisplayItem> items, RectangleF outer, RectangleF inner, BColor color)
    {
        float il = Math.Max(outer.Left, inner.Left);
        float ir = Math.Min(outer.Right, inner.Right);
        float it = Math.Max(outer.Top, inner.Top);
        float ib = Math.Min(outer.Bottom, inner.Bottom);

        // The clear rectangle does not overlap the border box: the whole box is shadowed.
        if (ir <= il || ib <= it)
        {
            items.Add(new FillRectItem { Bounds = outer, Color = color });
            return;
        }

        if (it > outer.Top)
            items.Add(new FillRectItem { Bounds = new RectangleF(outer.Left, outer.Top, outer.Width, it - outer.Top), Color = color });
        if (ib < outer.Bottom)
            items.Add(new FillRectItem { Bounds = new RectangleF(outer.Left, ib, outer.Width, outer.Bottom - ib), Color = color });
        if (il > outer.Left)
            items.Add(new FillRectItem { Bounds = new RectangleF(outer.Left, it, il - outer.Left, ib - it), Color = color });
        if (ir < outer.Right)
            items.Add(new FillRectItem { Bounds = new RectangleF(ir, it, outer.Right - ir, ib - it), Color = color });
    }

    /// <summary>
    /// Emits a blurred outset shadow layer as a stack of concentric solid fills whose cumulative
    /// SrcOver coverage approximates a Gaussian blur of the shadow shape. Per CSS Backgrounds §7 the
    /// blur applies a Gaussian with standard deviation <c>blur/2</c>; the coverage across the shape
    /// edge is that Gaussian's cumulative distribution. Shells run from the outer edge of the blur
    /// band (<c>~3σ</c> outside the shape, coverage ≈ 0) inward to its interior (coverage ≈ the
    /// shadow colour's own alpha), each painted at the incremental alpha needed to reach the target
    /// cumulative coverage. Still an approximation — a true separable Gaussian would soften the
    /// corners further — but far closer than a sharp rectangle.
    /// </summary>
    private static void EmitBlurredShadow(
        List<DisplayItem> items, RoundBox box, in BoxShadowLayer s, RoundBox core, bool isHidden)
    {
        float sigma = Math.Max(0.01f, s.Blur * 0.5f);
        float extent = 3f * sigma;                              // band half-width (±3σ ≈ full falloff)
        int shells = Math.Clamp((int)MathF.Ceiling(extent), 4, 24);
        float peak = s.Color.A;                                 // cumulative coverage reached inside

        // Outer → inner: SrcOver accumulates toward `peak` at the interior. Shell k's boundary sits
        // `d` px into the shape from the core edge (d from -extent outside to +extent inside).
        float prevT = 0f;
        for (int k = 0; k < shells; k++)
        {
            float d = -extent + ((k + 1) / (float)(shells + 1)) * (2f * extent);
            float targetT = peak * NormalCdf(d / sigma);        // desired cumulative coverage here
            float denom = 255f - prevT;
            float aShell = denom > 0.001f ? (targetT - prevT) / denom : 0f;
            prevT = targetT;

            int alpha = (int)Math.Round(Math.Clamp(aShell, 0f, 1f) * 255f);
            if (alpha <= 0)
                continue;

            float inflate = -d;                                 // boundary d inside ⇒ shrink core by d
            var shellColor = BColor.FromArgb(alpha, s.Color.R, s.Color.G, s.Color.B);
            EmitShadowFill(items, box, core.IsRound ? core.Grow(inflate) : new RoundBox(InflateRect(core.Rect, inflate)), shellColor, isHidden);
        }
    }

    /// <summary>Standard-normal CDF Φ(z), via a monotonic logistic approximation (max error ≈ 1%),
    /// used to shape the blurred-shadow coverage falloff.</summary>
    private static float NormalCdf(float z) => 1f / (1f + MathF.Exp(-1.702f * z));

    private static RectangleF InflateRect(RectangleF r, float by) =>
        new(r.X - by, r.Y - by, r.Width + (2f * by), r.Height + (2f * by));

    /// <summary>
    /// Emits one <paramref name="shadow"/> of <paramref name="color"/>, clipped to its rounded
    /// corners when the element has a border radius, and always clipped <em>out</em> of the border
    /// box itself, unless that hides it.
    /// </summary>
    /// <remarks>
    /// CSS Backgrounds §7.1: an outer shadow is cast "as if the border box were opaque", and is
    /// painted only outside the border edge. The fill used to be the whole offset rectangle, which
    /// is invisible on a box with an opaque background — the background paints over it — and is
    /// the entire box on one without. So the flat card shadows on <c>www.mediawiki.org</c>
    /// (<c>box-shadow: 0 2px 2px rgba(0,0,0,.2)</c> over no background) filled each card solid
    /// grey, and the page toolbar's one-pixel underline (<c>box-shadow: 0 1px &lt;colour&gt;</c>)
    /// filled the whole tab strip with its own border colour.
    /// </remarks>
    private static void EmitShadowFill(List<DisplayItem> items, RoundBox box, RoundBox shadow, BColor color, bool isHidden)
    {
        if (shadow.Rect.Width <= 0 || shadow.Rect.Height <= 0)
            return;

        if (!shadow.IsRound && !box.IsRound)
        {
            EmitOutsideBorderBox(items, box.Rect, shadow.Rect, color);
            return;
        }

        items.Add(shadow.ToClip());
        if (isHidden)
            items.Add(new FillRectItem { Bounds = shadow.Rect, Color = color });
        else
            EmitAround(items, box, shadow.Rect, color);
        items.Add(new RestoreItem { Bounds = shadow.Rect });
    }

    /// <summary>
    /// Fills what the clip lets show around a round box: with a border whose inner edge is that of the box, and which is
    /// so wide that even its round corners lie outside the <paramref name="area"/>.
    /// </summary>
    private static void EmitAround(List<DisplayItem> items, RoundBox box, RectangleF area, BColor color)
    {
        float across = Math.Max(0f, Math.Max(box.Rect.Left - area.Left, area.Right - box.Rect.Right));
        float down = Math.Max(0f, Math.Max(box.Rect.Top - area.Top, area.Bottom - box.Rect.Bottom));
        float width = across + down + box.LargestRadius + 1f;
        EmitFrame(items, box.Grow(width), width, color);
    }

    /// <summary>Paints a border that is the same on all sides, inside the edge of <paramref name="outer"/>.</summary>
    private static void EmitFrame(List<DisplayItem> items, RoundBox outer, double width, BColor color, string style = "solid")
    {
        if (outer.IsRound)
            items.Add(outer.ToClip());

        items.Add(new DrawBorderItem
        {
            Bounds = outer.Rect,
            Widths = new BoxEdges(width, width, width, width),
            TopColor = color,
            RightColor = color,
            BottomColor = color,
            LeftColor = color,
            Style = style,
            TopStyle = style,
            RightStyle = style,
            BottomStyle = style,
            LeftStyle = style,
            CornerNw = outer.TopLeft.Width,
            CornerNe = outer.TopRight.Width,
            CornerSe = outer.BottomRight.Width,
            CornerSw = outer.BottomLeft.Width,
        });

        if (outer.IsRound)
            items.Add(new RestoreItem { Bounds = outer.Rect });
    }

    /// <summary>
    /// Fills the part of <paramref name="fillRect"/> that lies outside <paramref name="borderRect"/>,
    /// as up to four strips: the bands above and below the border box across the full width, and
    /// the columns to its left and right over the height they share.
    /// </summary>
    /// <remarks>
    /// The strips are disjoint by construction, so a translucent shadow colour does not double up
    /// where they meet — which it would if the frame were drawn as four overlapping rectangles.
    /// A rounded box goes through <see cref="EmitAround"/> instead.
    /// </remarks>
    private static void EmitOutsideBorderBox(
        List<DisplayItem> items, RectangleF borderRect, RectangleF fillRect, BColor color)
    {
        // Nothing to take out: the shadow lies entirely beside the box, so it is one rectangle.
        if (borderRect.Width <= 0 || borderRect.Height <= 0 || !fillRect.IntersectsWith(borderRect))
        {
            items.Add(new FillRectItem { Bounds = fillRect, Color = color });
            return;
        }

        float left = fillRect.Left, right = fillRect.Right;
        float top = fillRect.Top, bottom = fillRect.Bottom;
        float holeLeft = Math.Max(left, borderRect.Left), holeRight = Math.Min(right, borderRect.Right);
        float holeTop = Math.Max(top, borderRect.Top), holeBottom = Math.Min(bottom, borderRect.Bottom);

        AddStrip(left, top, right, holeTop);              // above the box
        AddStrip(left, holeBottom, right, bottom);        // below it
        AddStrip(left, holeTop, holeLeft, holeBottom);    // to its left
        AddStrip(holeRight, holeTop, right, holeBottom);  // to its right

        void AddStrip(float x0, float y0, float x1, float y1)
        {
            if (x1 - x0 <= 0.01f || y1 - y0 <= 0.01f)
                return;

            items.Add(new FillRectItem
            {
                Bounds = new RectangleF(x0, y0, x1 - x0, y1 - y0),
                Color = color,
            });
        }
    }

    /// <param name="clip">Where the box shows what is in it, if it clips that (<see cref="PaintPlan.ClipOf"/>).</param>
    private static void EmitReplacedImage(Fragment fragment, List<DisplayItem> items, RoundBox? clip)
    {
        // SVG content for <object data="...svg"> elements — render via SvgRenderer.
        if (!string.IsNullOrEmpty(fragment.SvgContent))
        {
            EmitSvgContent(fragment, items, clip);
            return;
        }

        if (fragment.ImageHandle == null)
            return;

        // Use GetPaintRects to handle inline replaced elements (e.g. <img>,
        // <object data="data:image/…">) whose fragment.Bounds may have zero
        // height because CssBox.Size is not set for inline boxes during layout.
        // The correct dimensions are in InlineRects (from CssBox.Rectangles),
        // populated during line-box layout.
        foreach (var content in ContentEdgesOf(fragment, clip))
        {
            // Image dest rect: inside border + padding (matching CssBoxImage.PaintImp)
            var r = content.Rect;
            if (r.Width > 0 && r.Height > 0)
            {
                // CSS Images 3 §5.5/§5.6: object-fit sizes the content against its intrinsic size
                // and object-position places it, so the drawn rectangle is only the content box
                // when object-fit is `fill` — which is the initial value, and returned as-is.
                var placement = ObjectFitPlacement.Resolve(
                    r, fragment.ImageIntrinsicSize, fragment.ImageIntrinsicRatio,
                    fragment.Style.ObjectFit, fragment.Style.ObjectPosition,
                    GetPositionEmSize(fragment.Style));

                if (placement.IsEmpty)
                    continue;

                // The concrete object size can leave the content box — `cover` always does on one
                // axis — and CSS Images 3 clips the overflow to it rather than scaling it away. Round corners
                // cut away more of it (CSS Backgrounds 3 §5.3).
                bool clips = placement.NeedsClip || content.IsRound;
                if (clips)
                    items.Add(content.ToClip());

                items.Add(new DrawImageItem
                {
                    Bounds = placement.Dest,
                    ImageHandle = fragment.ImageHandle,
                    SourceRect = fragment.ImageSourceRect,
                    DestRect = placement.Dest,
                });

                if (clips)
                    items.Add(new RestoreItem { Bounds = r });
            }
        }
    }

    /// <summary>
    /// The content box of a picture, with round corners that run along those of its border: one for each part of it. Its
    /// place is in whole pixels.
    /// </summary>
    /// <remarks>
    /// Without padding, a box that clips has cut the same corners already. Cut twice, less of a pixel at their edge would
    /// show.
    /// </remarks>
    private static IEnumerable<RoundBox> ContentEdgesOf(Fragment fragment, RoundBox? clip)
    {
        bool isCut = clip is { IsRound: true } && fragment.Padding is { Top: 0, Right: 0, Bottom: 0, Left: 0 };
        foreach (var part in PartsOf(fragment))
        {
            var edge = ShapeOf(fragment, part).Inset(fragment.Border).Inset(fragment.Padding);
            var place = edge.Rect with { X = MathF.Floor(edge.Rect.X), Y = MathF.Floor(edge.Rect.Y) };
            yield return isCut ? new RoundBox(place) : edge with { Rect = place };
        }
    }

    /// <summary>
    /// Renders SVG content stored on the fragment using <see cref="SvgRenderer"/>.
    /// </summary>
    private static void EmitSvgContent(Fragment fragment, List<DisplayItem> items, RoundBox? clip)
    {
        if (string.IsNullOrEmpty(fragment.SvgContent))
            return;

        foreach (var content in ContentEdgesOf(fragment, clip))
        {
            var r = content.Rect;
            if (r is not { Width: > 0, Height: > 0 })
                continue;

            if (content.IsRound)
                items.Add(content.ToClip());

            // Pass the box's effective CSS zoom so a view-box-less SVG's raw user-unit geometry scales
            // with the box (a view-boxed SVG is unaffected — its scale derives from the zoomed bounds).
            // 1.0 while the native-zoom engine is off, so this is inert by default.
            items.AddRange(SvgRenderer.RenderSvgContent(fragment.SvgContent, r, fragment.Style.EffectiveZoom));

            if (content.IsRound)
                items.Add(new RestoreItem { Bounds = r });
        }
    }

    private static void EmitSelection(Fragment fragment, List<DisplayItem> items, Page page)
    {
        foreach (var line in page.Plan.LinesOf(fragment))
        {
            foreach (var inline in line.Inlines)
            {
                if (!inline.Selected || !IsVisible(inline.Style))
                    continue;

                // Selection highlight rectangle
                var left = inline.SelectedStartOffset > FullSelectionOffset ? (float)inline.SelectedStartOffset : 0f;
                var width = inline.SelectedEndOffset > FullSelectionOffset ? (float)inline.SelectedEndOffset - left : inline.Width - left;

                if (width <= 0)
                    continue;

                items.Add(new FillRectItem
                {
                    Bounds = new RectangleF(inline.X + left, inline.Y, width, line.Height),
                    Color = SelectionHighlightColor,
                });
            }
        }
    }

    private static void EmitBorders(Fragment fragment, List<DisplayItem> items)
    {
        // The border of a row or column shows only in a table with collapsed borders, and there layout would have to
        // settle it with those of the cells (CSS 2.1 §17.6).
        if (TableTrack.IsOne(fragment))
            return;

        var style = fragment.Style;
        var legendGap = GetFieldsetLegendGap(fragment);
        foreach (var part in PartsOf(fragment))
        {
            var border = part.Of(GetUsedBorder(fragment));
            if (border is { Top: 0, Right: 0, Bottom: 0, Left: 0 })
                continue;

            var shape = ShapeOf(fragment, part);
            if (shape.IsRound)
                items.Add(shape.ToClip());

            var rect = part.Rect;
            if (legendGap is { } gap && gap.Right > gap.Left)
            {
                // HTML §15.3.13: the rendered legend interrupts the block-start border. The border
                // is drawn whole three times, clipped to what lies left of the legend, right of it
                // and below the border's band under it, which leaves nothing behind the legend.
                ReadOnlySpan<RectangleF> clips =
                [
                    RectangleF.FromLTRB(rect.Left, rect.Top, gap.Left, rect.Bottom),
                    RectangleF.FromLTRB(gap.Right, rect.Top, rect.Right, rect.Bottom),
                    RectangleF.FromLTRB(gap.Left, rect.Top + (float)border.Top, gap.Right, rect.Bottom),
                ];
                foreach (var clip in clips)
                {
                    if (clip.Width <= 0 || clip.Height <= 0)
                        continue;

                    items.Add(new ClipItem { Bounds = clip, ClipRect = clip });
                    EmitRings(shape, border);
                    items.Add(new RestoreItem { Bounds = clip });
                }
            }
            else
            {
                EmitRings(shape, border);
            }

            if (shape.IsRound)
                items.Add(new RestoreItem { Bounds = rect });
        }

        void EmitRings(RoundBox shape, BoxEdges border)
        {
            // CSS 2.1 §8.5.3: a bevelled border is not four flat sides.  `inset`/`outset` shade
            // two sides down and light the other two; `groove`/`ridge` carry the same two shades
            // but split each side lengthwise, so they paint as two nested rings.  Every other
            // style has an outer "half" that is the whole side and an empty inner one, which
            // leaves it emitting exactly the one item it always did.  The rule, and which half
            // gets which shade, is Broiler.Layout.Engine.BorderBevel.
            var outerWidths = new BoxEdges(
                Bevel.HalfWidth(style.BorderTopStyle, border.Top, outerHalf: true),
                Bevel.HalfWidth(style.BorderRightStyle, border.Right, outerHalf: true),
                Bevel.HalfWidth(style.BorderBottomStyle, border.Bottom, outerHalf: true),
                Bevel.HalfWidth(style.BorderLeftStyle, border.Left, outerHalf: true));

            for (int half = 0; half < 2; half++)
            {
                bool outerHalf = half == 0;
                var widths = outerHalf
                    ? outerWidths
                    : new BoxEdges(
                        Bevel.HalfWidth(style.BorderTopStyle, border.Top, outerHalf: false),
                        Bevel.HalfWidth(style.BorderRightStyle, border.Right, outerHalf: false),
                        Bevel.HalfWidth(style.BorderBottomStyle, border.Bottom, outerHalf: false),
                        Bevel.HalfWidth(style.BorderLeftStyle, border.Left, outerHalf: false));

                if (widths.Top <= 0 && widths.Right <= 0 && widths.Bottom <= 0 && widths.Left <= 0)
                    continue;

                // The inner ring sits inside the outer one, so its box is the border box pulled in
                // by the outer half and its corner radii shrink by the same amount.
                var ring = outerHalf ? shape : shape.Inset(outerWidths);
                if (ring.Rect.Width <= 0 || ring.Rect.Height <= 0)
                    continue;

                items.Add(new DrawBorderItem
                {
                    Bounds = ring.Rect,
                    Widths = widths,
                    TopColor = border.Top > 0
                        ? Bevel.HalfColor(style.BorderTopStyle, isTopOrLeft: true,
                            style.ActualBorderTopColor, border.Top, outerHalf)
                        : BColor.Empty,
                    RightColor = border.Right > 0
                        ? Bevel.HalfColor(style.BorderRightStyle, isTopOrLeft: false,
                            style.ActualBorderRightColor, border.Right, outerHalf)
                        : BColor.Empty,
                    BottomColor = border.Bottom > 0
                        ? Bevel.HalfColor(style.BorderBottomStyle, isTopOrLeft: false,
                            style.ActualBorderBottomColor, border.Bottom, outerHalf)
                        : BColor.Empty,
                    LeftColor = border.Left > 0
                        ? Bevel.HalfColor(style.BorderLeftStyle, isTopOrLeft: true,
                            style.ActualBorderLeftColor, border.Left, outerHalf)
                        : BColor.Empty,
                    // Style kept for Phase 1 backward compat; per-side styles are authoritative
                    Style = style.BorderTopStyle ?? "solid",
                    TopStyle = style.BorderTopStyle ?? "none",
                    RightStyle = border.Right > 0 ? (style.BorderRightStyle ?? "none") : "none",
                    BottomStyle = style.BorderBottomStyle ?? "none",
                    LeftStyle = border.Left > 0 ? (style.BorderLeftStyle ?? "none") : "none",
                    CornerNw = ring.TopLeft.Width,
                    CornerNe = ring.TopRight.Width,
                    CornerSe = ring.BottomRight.Width,
                    CornerSw = ring.BottomLeft.Width,
                });
            }
        }
    }

    private static bool HasOutline(ComputedStyle style) => style.OutlineWidth > 0
        && !string.IsNullOrEmpty(style.OutlineStyle)
        && !style.OutlineStyle.Equals("none", StringComparison.OrdinalIgnoreCase)
        && !style.OutlineStyle.Equals("hidden", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// CSS UI §2: paints the element's outline just outside the border edge,
    /// separated by <c>outline-offset</c>. The outline takes no layout space, so it
    /// is drawn as a uniform border on the border-box inflated by
    /// <c>outline-offset + outline-width</c> (the band between that rect's edge and
    /// the offset gap is exactly the outline).
    /// </summary>
    private static void EmitOutline(Fragment fragment, List<DisplayItem> items)
    {
        var style = fragment.Style;

        // 'auto' (focus ring) has no defined appearance here; render it solid.
        string drawStyle = style.OutlineStyle.Equals("auto", StringComparison.OrdinalIgnoreCase) ? "solid" : style.OutlineStyle;
        foreach (var part in PartsOf(fragment))
        {
            var inner = ShapeOf(fragment, part).Outset((float)style.OutlineOffset);
            EmitFrame(items, inner.Grow((float)style.OutlineWidth, keepsSquare: true), style.OutlineWidth, style.ActualOutlineColor, drawStyle);
        }
    }

    private static bool HasBorder(string? borderStyle, double width)
    {
        if (width <= 0)
            return false;
        if (string.IsNullOrEmpty(borderStyle))
            return false;
        if (borderStyle == "none" || borderStyle == "hidden")
            return false;
        return true;
    }
}
