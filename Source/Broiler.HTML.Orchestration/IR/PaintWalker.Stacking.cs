using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using Broiler.Graphics;
using Broiler.Graphics.Color;
using Broiler.Layout.IR;


namespace Broiler.HTML.Orchestration.IR;

// CSS2.1 Appendix E stacking/painting order: fragment traversal and the
// background/foreground phase split. Split out of PaintWalker.cs for size.
internal static partial class PaintWalker
{
    /// <summary>
    /// Whether the box clips its overflowing content to its overflow clip edge.
    /// True for the scroll/clip <c>overflow</c> values, and — CSS Containment
    /// §3.1 — for paint containment (<c>contain: paint</c>, and the composite
    /// keywords <c>strict</c> and <c>content</c> which both include paint
    /// containment), which clips descendants to the box just like
    /// <c>overflow: clip</c>. The rows and columns of a table clip nothing, and neither do inline
    /// boxes of text: it does not apply to them.
    /// </summary>
    internal static bool ClipsOverflow(Fragment fragment)
    {
        if (TableTrack.IsOne(fragment) || IsInlineText(fragment))
            return false;

        var style = fragment.Style;
        if (style.Overflow is "hidden" or "clip" or "auto" or "scroll")
            return true;

        var contain = style.Contain;
        if (!string.IsNullOrEmpty(contain) && contain != "none"
            && (contain.Contains("paint", StringComparison.OrdinalIgnoreCase)
                || contain.Equals("strict", StringComparison.OrdinalIgnoreCase)
                || contain.Equals("content", StringComparison.OrdinalIgnoreCase)))
            return true;

        return false;
    }

    /// <summary>
    /// The overflow clip edge for a box that <see cref="ClipsOverflow"/> — the
    /// padding box (border-box inset by the border widths). CSS Overflow §4:
    /// <c>overflow-clip-margin</c> expands the edge outward for boxes that clip
    /// without scrolling (<c>overflow: clip</c> or paint containment); it has no
    /// effect on scroll containers (<c>overflow: hidden/scroll/auto</c>), whose
    /// margin stays 0.
    /// </summary>
    private static RectangleF OverflowClipRect(Fragment fragment, ComputedStyle style)
    {
        var bounds = fragment.Bounds;
        var border = fragment.Border;
        float left = bounds.X + (float)border.Left;
        float top = bounds.Y + (float)border.Top;
        float width = bounds.Width - (float)(border.Left + border.Right);
        float height = bounds.Height - (float)(border.Top + border.Bottom);

        if (style.OverflowClipMargin > 0
            && style.Overflow is not ("hidden" or "auto" or "scroll"))
        {
            float m = (float)style.OverflowClipMargin;
            left -= m;
            top -= m;
            width += 2 * m;
            height += 2 * m;
        }

        return new RectangleF(left, top, width, height);
    }

    /// <summary>
    /// Whether a box paints itself: its background, border, shadow, outline and picture, and the words that
    /// are its own.
    /// </summary>
    /// <remarks>
    /// CSS2.1 §11.2: <c>visibility: hidden</c> suppresses no more than that. The box is still generated, and
    /// still clips, transforms and composites what it holds, of which a <c>visibility: visible</c>
    /// descendant paints. A hidden box therefore goes the way every box goes, with these left out. Clips
    /// matter most: without its own, a hidden scroller's oversized content escaped across the whole page
    /// (WPT css/css-overflow/overflow-scroll-resize-visibility-hidden, where two hidden 100x100 scrollers
    /// each hold 1000x1000 of green).
    /// </remarks>
    private static bool IsVisible(ComputedStyle style) => style.Visibility == "visible";

    /// <summary>What is the same for all boxes of a page.</summary>
    /// <param name="Plan">Which of them are painted by themselves, and in which order.</param>
    /// <param name="Viewport">The part of the page to paint. It is empty where that is not known.</param>
    /// <param name="PropagatedFrom">The element whose background went to the canvas. Its box does not paint it again.</param>
    /// <param name="Clips">What clips the boxes that are painted by themselves.</param>
    private sealed record Page(PaintPlan Plan, RectangleF Viewport, Fragment? PropagatedFrom, ClipState Clips);

    /// <summary>Paints a box that is painted by itself, in its turn within its stacking context.</summary>
    private static void PaintLayer(PaintPlan.Layer layer, List<DisplayItem> items, Page page)
    {
        page.Clips.MoveTo(layer.CommonClip);

        TextBackground? textBackground = null;
        foreach (var box in layer.TextFilledBy)
        {
            if (!ReferenceEquals(box, page.PropagatedFrom))
                textBackground = TextBackgroundOf(box, textBackground, page.Viewport);
        }

        // CSS2.1 §9.6.1: a fixed box stays in its place in a scrolled viewport.
        int first = items.Count;
        PaintFragment(layer.Fragment, items, page, layer, textBackground);
        if (layer.IsFixed && page.Viewport is { Width: > 0, Height: > 0 } viewport)
            OffsetDisplayItems(items, first, viewport.X, viewport.Y);
    }

    /// <summary>
    /// Clips boxes that are painted one after another. Each has clips of its own, as it may be contained by a box that is
    /// further out than its parent. A clip that two share is not left in between.
    /// </summary>
    private sealed class ClipState(List<DisplayItem> items)
    {
        private PaintPlan.Clip? _current;

        public void MoveTo(PaintPlan.Clip? clip)
        {
            var common = PaintPlan.Clip.Common(_current, clip);
            for (; _current != common; _current = _current!.Outer)
                items.Add(new RestoreItem { Bounds = _current!.Box.Bounds });

            Enter(clip);
        }

        private void Enter(PaintPlan.Clip? clip)
        {
            if (clip == _current)
                return;

            Enter(clip!.Outer);
            items.Add(new ClipItem { Bounds = clip.Box.Bounds, ClipRect = OverflowClipRect(clip.Box, clip.Box.Style) });
            _current = clip;
        }
    }

    /// <summary>
    /// Paints a box with everything in it but the boxes that are painted by themselves. If it creates a stacking context,
    /// it paints those that belong to it as well.
    /// </summary>
    /// <param name="layer">The box as one that is painted by itself, if it is.</param>
    private static void PaintFragment(
        Fragment fragment, List<DisplayItem> items, Page page, PaintPlan.Layer? layer = null, TextBackground? textBackground = null, bool asInlineContent = false)
    {
        var style = fragment.Style;
        var viewport = page.Viewport;
        bool isRoot = layer == page.Plan.Root;

        if (style.Display == "none")
            return;

        bool isVisible = IsVisible(style);

        // CSS3: opacity: 0 means fully transparent — skip the entire
        // stacking context (element and all descendants).
        float fragmentOpacity = 1f;
        if (style.Opacity != null
            && float.TryParse(style.Opacity, NumberStyles.Float,
                CultureInfo.InvariantCulture, out var parsedOpacity))
        {
            if (parsedOpacity <= 0.0f)
                return;
            fragmentOpacity = Math.Clamp(parsedOpacity, 0f, 1f);
        }

        var bounds = BoundsOf(fragment);

        // Filter Effects: a CSS `filter: url(#id)` that references an SVG filter whose sole modelled
        // primitive is an `feFlood` replaces the element's entire rendering with a solid fill of the
        // flood colour over the filter region (the element’s border box). feFlood ignores its source,
        // so the element's own background/content and descendants are suppressed. The fill is emitted
        // here — before the transform/opacity/filter layers — because the flood is produced in the
        // element’s own user space, not its transformed box (WPT
        // css/filter-effects/svg-filter-primitive-units-user-space: a translated, filtered <div>
        // matches an untranslated green box). A non-flood url() filter is left to render unfiltered.
        if (!isRoot
            && isVisible
            && !string.IsNullOrEmpty(style.Filter)
            && Layout.IR.SvgFilterTable.ExtractUrlReferenceId(style.Filter) is { } floodId
            && Layout.IR.SvgFilterTable.TryGetFlood(floodId, out var flood)
            && flood.Color.A > 0)
        {
            items.Add(new FillRectItem { Bounds = bounds, Color = flood.Color });
            return;
        }

        // Skip empty-cells table cells
        if (style.Display == "table-cell" && style.EmptyCells == "hide")
        {
            bool hasContent = fragment.Lines != null && fragment.Lines.Count > 0;
            if (!hasContent && fragment.Children.Count == 0)
                return;
        }

        // CSS Transforms Level 1: apply 2D transform around the element's
        // transform-origin (default: center center).  The transform is
        // applied before opacity/blend-mode layers so that the compositing
        // group is in the transformed coordinate space.
        bool hasTransform = !isRoot && !IsInlineText(fragment)
            && !string.IsNullOrEmpty(style.Transform)
            && !style.Transform.Equals("none", StringComparison.OrdinalIgnoreCase);
        if (hasTransform)
        {
            var matrix = ParseCssTransformMatrix(style.Transform, bounds);
            if (matrix != null)
            {
                // CSS Transforms 1 §8: the transform is applied about `transform-origin`, whose
                // initial value is the box centre. The centre was used unconditionally here, so
                // every declared origin was ignored and the painted position disagreed with the
                // one the box's own script measured: `transform-origin: 0 0; transform: scale(0.5)`
                // on a 100x100 box reports a rect at (0, 0) from getBoundingClientRect and painted
                // it at (25, 25). The grammar lives in Broiler.Layout so the bridge's transform
                // chain, the SVG renderer and this all read it the same way.
                var origin = Layout.IR.CssTransformOrigin.Resolve(
                    style.TransformOrigin, bounds, initialIsBoxCorner: false);
                float originX = origin.X;
                float originY = origin.Y;
                items.Add(new TransformItem
                {
                    Bounds = bounds,
                    Matrix = matrix,
                    OriginX = originX,
                    OriginY = originY,
                });
            }
            else
            {
                hasTransform = false;
            }
        }

        // CSS Compositing §3: mix-blend-mode creates a compositing layer
        // that blends with the backdrop using the specified blend mode.
        // CSS Compositing §3.1: The root element's mix-blend-mode must not
        // be applied when compositing with the canvas (root uses normal).
        // Blending is the last step (Compositing 1 §3: filter, clip, mask, opacity, then blend),
        // so this layer wraps the filter and opacity layers. Nested inside them it composited
        // into their still-empty surface instead of the backdrop, and blended with nothing:
        // multiply and screen painted as normal. It stays inside the transform, from when no layer
        // could hold one: a rotated or skewed element, whose content is a layer already, therefore
        // still blends with nothing.
        bool hasBlendMode = !isRoot
            && !string.IsNullOrEmpty(style.MixBlendMode)
            && !style.MixBlendMode.Equals("normal", StringComparison.OrdinalIgnoreCase);
        if (hasBlendMode)
        {
            items.Add(new BlendModeItem { Bounds = bounds, Mode = style.MixBlendMode });
        }

        // Filter Effects §1: a non-none `filter` renders the element into a compositing group
        // that the filter is applied to. Only the colour-matrix functions are modelled here
        // (invert/grayscale/brightness/contrast/sepia/saturate/opacity/hue-rotate); a filter with
        // none of those (e.g. blur only) is left to render unfiltered rather than emitting an
        // effect-free layer. Wraps opacity so it filters the element's composited result.
        bool hasFilter = !isRoot
            && !string.IsNullOrEmpty(style.Filter)
            && !style.Filter.Equals("none", StringComparison.OrdinalIgnoreCase)
            && HasSupportedFilterFunction(style.Filter);
        if (hasFilter)
        {
            items.Add(new FilterItem { Bounds = bounds, Filter = style.Filter });
        }

        // CSS3: 0 < opacity < 1 creates a compositing group — all
        // descendant content is rendered into a separate layer, then
        // composited back at the specified opacity.
        // Note: fragmentOpacity is already clamped to [0,1] above.
        bool hasOpacity = fragmentOpacity < 1f;
        if (hasOpacity)
        {
            items.Add(new OpacityItem { Bounds = bounds, Opacity = fragmentOpacity });
        }

        // CSS Compositing §2.2: isolation: isolate creates an isolation group.
        // This prevents children's blend modes from bleeding through to the
        // element's backdrop.  A layer with SrcOver (normal) blending achieves
        // this.  Only needed when no explicit opacity or blend mode layer is
        // already being created (those layers implicitly create isolation).
        bool hasIsolation = !hasOpacity && !hasBlendMode
            && !string.IsNullOrEmpty(style.Isolation)
            && style.Isolation.Equals("isolate", StringComparison.OrdinalIgnoreCase);
        if (hasIsolation)
        {
            items.Add(new BlendModeItem { Bounds = bounds, Mode = "normal" });
        }

        // CSS Backgrounds Level 4: background-clip: text — the background shows through the text in the box.
        // One that went to the canvas has been painted there.
        if (!ReferenceEquals(fragment, page.PropagatedFrom))
            textBackground = TextBackgroundOf(fragment, textBackground, viewport);

        // A clip-path goes by the border box, and for a box on several lines by its part on the first.
        bool clipPathClipped = TryCreateClipPathItem(
            fragment, fragment.InlineRects is { Count: > 0 } parts ? parts[0] : bounds, viewport, out var clipPathItem);
        if (clipPathClipped)
            items.Add(clipPathItem);

        // What clips all of a stacking context lies around it. The rest does not hold for each box in it.
        if (layer is not null)
            page.Clips.MoveTo(layer.Clip);

        // CSS2.1 §14.2: Background and borders are part of the element's
        // own rendering and are NOT clipped by the element's overflow.
        // They must be emitted before the overflow clip.
        // CSS Backgrounds Level 3 §3.3: When border-radius is set, the
        // entire border-box (background + borders) is clipped to the
        // rounded shape.
        // When this fragment is a display:inline box painted as inline content
        // (Step 7), its background and borders were already emitted by the
        // containing block's EmitInlineLevelBoxDecorations pass — BEFORE the
        // block's text — so they sit behind the line's glyphs (CSS2.1 App. E).
        // Re-emitting them here would paint over the text. See the helper.
        bool paintsOwnBox = isVisible && !asInlineContent;
        bool bgClippedRounded = false;
        if (paintsOwnBox && !ReferenceEquals(fragment, page.PropagatedFrom))
        {
            // Outset box-shadow paints behind the element's background and outside its rounded
            // background clip, so emit it before either is pushed.
            EmitBoxShadow(fragment, items, inset: false);

            bool hasCornerRadius = HasCornerRadius(fragment);
            if (hasCornerRadius)
            {
                items.Add(new ClipItem
                {
                    Bounds = bounds,
                    ClipRect = bounds,
                    CornerNw = style.ActualCornerNw,
                    CornerNwY = GetEffectiveCornerRadiusY(style.CornerNwRadiusRaw, style.ActualCornerNw, bounds),
                    CornerNe = style.ActualCornerNe,
                    CornerNeY = GetEffectiveCornerRadiusY(style.CornerNeRadiusRaw, style.ActualCornerNe, bounds),
                    CornerSe = style.ActualCornerSe,
                    CornerSeY = GetEffectiveCornerRadiusY(style.CornerSeRadiusRaw, style.ActualCornerSe, bounds),
                    CornerSw = style.ActualCornerSw,
                    CornerSwY = GetEffectiveCornerRadiusY(style.CornerSwRadiusRaw, style.ActualCornerSw, bounds),
                });
                bgClippedRounded = true;
            }

            EmitBackground(fragment, items, viewport);
            // Inset box-shadow paints over the background, inside the box, beneath the borders.
            EmitBoxShadow(fragment, items, inset: true);
        }

        // Borders (clipped to the rounded border-box when border-radius is set)
        if (paintsOwnBox)
            EmitBorders(fragment, items);

        // Restore the rounded clip after borders are drawn
        if (bgClippedRounded)
            items.Add(new RestoreItem { Bounds = bounds });

        // CSS2.1 Appendix E, step 3: what lies below, with a negative z-index, over the background of the box.
        int next = 0;
        for (; next < layer?.Layers.Count && layer.Layers[next].Level < 0; next++)
            PaintLayer(layer.Layers[next], items, page);

        // Overflow clipping — CSS2.1 §11.1.1: clip at the padding edge of the box.
        // For static rendering, overflow:auto and overflow:scroll clip content
        // identically to overflow:hidden (no scrollbar UI).
        // Applied after background/borders so they remain visible.
        if (layer is not null)
            page.Clips.MoveTo(layer.ContentClip);
        bool clipped = layer is null && ClipsOverflow(fragment);
        if (clipped)
            items.Add(new ClipItem { Bounds = bounds, ClipRect = OverflowClipRect(fragment, style) });

        // Replaced image (e.g. <img> elements)
        if (isVisible)
            EmitReplacedImage(fragment, items);

        // CSS2.1 Appendix E: backgrounds/borders of in-flow display:inline
        // descendants paint behind this block's line text. Emit them before the
        // text; the Step-7 inline paint suppresses re-emission (asInlineContent).
        if (!asInlineContent)
            EmitInlineLevelBoxDecorations(fragment, items, page);

        // Selection highlights (before text so highlight is behind text)
        EmitSelection(fragment, items, page);

        // Text (inline fragments from line boxes)
        EmitText(fragment, items, textBackground, page);

        // Text decoration
        EmitTextDecoration(fragment, items, textBackground, page);

        // Child fragments
        PaintChildren(fragment, items, page, textBackground);

        // Restore clip
        if (clipped)
            items.Add(new RestoreItem { Bounds = bounds });

        // CSS UI §2: the outline is painted just outside the border edge, over the
        // element's own content and in-flow descendants, and is not clipped by the
        // element's own overflow — so emit it after children and the clip restore.
        // A menu that hangs from the box lies over it, as in browsers.
        if (paintsOwnBox && HasOutline(style))
        {
            if (layer is not null)
                page.Clips.MoveTo(layer.Clip);
            EmitOutline(fragment, items);
        }

        // Steps 8 and 9: the other boxes that are painted by themselves, by z-index and then in tree order.
        for (; next < layer?.Layers.Count; next++)
            PaintLayer(layer.Layers[next], items, page);

        if (layer is { IsStackingContext: true })
            page.Clips.MoveTo(layer.CommonClip);
        if (clipPathClipped)
            items.Add(new RestoreItem { Bounds = bounds });

        // Restore isolation layer
        if (hasIsolation)
            items.Add(new RestoreBlendModeItem { Bounds = bounds });

        // Restore opacity layer (must come after clip and blend mode restore)
        if (hasOpacity)
            items.Add(new RestoreOpacityItem { Bounds = bounds });


        // Restore filter layer (wraps opacity, applied to the composited element)
        if (hasFilter)
            items.Add(new RestoreFilterItem { Bounds = bounds });

        // Restore blend mode layer (wraps filter and opacity: blending comes last)
        if (hasBlendMode)
            items.Add(new RestoreBlendModeItem { Bounds = bounds });
        // Restore transform layer (outermost layer)
        if (hasTransform)
            items.Add(new RestoreTransformItem { Bounds = bounds });
    }

    private static bool IsInlineLevel(Fragment fragment) =>
        fragment.Style.Display is "inline" or "inline-block" or "inline-table" or "inline-flex" or "inline-grid";

    /// <summary>
    /// Whether this is an inline box of text, and not a picture or frame that stands on a line. Neither <c>overflow</c>
    /// nor <c>transform</c> applies to it (CSS 2.1 §11.1.1, CSS Transforms 1 §2).
    /// </summary>
    private static bool IsInlineText(Fragment fragment) =>
        fragment is { Style.Display: "inline", InlineRects.Count: > 0, ImageHandle: null, EmbeddedDocumentHtml: null }
        && !string.Equals(fragment.Style.TagName, "img", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Whether the children of a box are painted one after another, each with all that is in it, as inline blocks are:
    /// flex and grid items (CSS Flexbox 1 §5.4, CSS Grid 1 §6.3).
    /// </summary>
    private static bool PaintsItems(Fragment fragment) => fragment.Style.Display is "flex" or "inline-flex" or "grid" or "inline-grid";

    /// <summary>Whether a CSS <c>filter</c> value contains at least one colour-matrix function
    /// this renderer applies (invert/grayscale/brightness/contrast/sepia/saturate/opacity/
    /// hue-rotate). Blur and drop-shadow are not modelled.</summary>
    private static bool HasSupportedFilterFunction(string filter)
    {
        foreach (var name in new[] { "invert", "grayscale", "brightness", "contrast", "sepia", "saturate", "opacity", "hue-rotate" })
            if (filter.Contains(name + "(", StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

    /// <summary>
    /// Paints the children of a box that are not painted by themselves, in the three phases of CSS2.1 Appendix E: blocks
    /// in the flow, floats, and inline-level boxes. Blocks are split across the first and the last, so that their inline
    /// content lies above floats.
    /// </summary>
    private static void PaintChildren(Fragment fragment, List<DisplayItem> items, Page page, TextBackground? textBackground, bool skipBlockBackgrounds = false)
    {
        if (fragment.Children.Count == 0)
            return;

        // CSS2.1 §17.5.1: Table elements use a six-layer painting model.
        // Backgrounds are painted in order: table → col-groups → cols →
        // row-groups → rows → cells.  Column/column-group backgrounds must
        // be painted before row-group/row/cell backgrounds so they show
        // through transparent areas.
        if (fragment.Style.Display is "table" or "inline-table")
        {
            PaintTableChildren(fragment, items, page, textBackground);
            return;
        }

        List<Fragment>? blocks = null;
        List<Fragment>? floats = null;
        List<Fragment>? inlineLevel = null;
        bool paintsItems = PaintsItems(fragment);
        foreach (var child in fragment.Children)
        {
            if (page.Plan.IsLayer(child))
                continue;

            if (paintsItems)
                (inlineLevel ??= []).Add(child);
            else if (child.Style.Float is "left" or "right")
                (floats ??= []).Add(child);
            else if (IsInlineLevel(child))
                (inlineLevel ??= []).Add(child);
            else
                (blocks ??= []).Add(child);
        }

        // Step 4: Block backgrounds, background images, borders, and replaced
        //         content only — inline content (text, children) is deferred.
        // When called from PaintFragmentForegroundPhase, block backgrounds were
        // already painted by the parent's PaintChildrenBackgroundPhase — skip
        // them to avoid double-drawing semi-transparent backgrounds/borders.
        if (blocks != null && !skipBlockBackgrounds)
        {
            foreach (var child in blocks)
                PaintFragmentBackgroundPhase(child, items, page);
        }

        // Step 5: Paint non-positioned floats
        if (floats != null)
        {
            foreach (var child in floats)
                PaintFragment(child, items, page, textBackground: textBackground);
        }

        // Step 7: Inline content from blocks (text, inline children) plus
        //         direct inline-level children.
        if (blocks != null)
        {
            foreach (var child in blocks)
                PaintFragmentForegroundPhase(child, items, page, textBackground);
        }
        if (inlineLevel != null)
        {
            foreach (var child in inlineLevel)
                // display:inline boxes had their background/border emitted before
                // the block's text (EmitInlineLevelBoxDecorations); suppress
                // re-emission here so they stay behind the glyphs. Atomic
                // inline-level boxes (inline-block/inline-table) own their own
                // text and paint their background normally.
                PaintFragment(child, items, page, textBackground: textBackground,
                    asInlineContent: string.Equals(child.Style.Display, "inline", StringComparison.Ordinal));
        }
    }

    /// <summary>
    /// CSS2.1 Appendix E Step 4 — Background phase: paints only the
    /// background colour, background image, borders, and replaced-image of
    /// a block-level fragment. Text, selection, text-decoration, and child
    /// processing are deferred to <see cref="PaintFragmentForegroundPhase"/>.
    /// Block children are visited recursively so their backgrounds also
    /// appear before floats (Step 5).
    /// </summary>
    /// <remarks>
    /// The backgrounds of a table's rows and cells are left to the six-layer
    /// <see cref="PaintTableChildren"/> pass in the foreground. Painting them here as well would
    /// show wherever they are translucent.
    /// </remarks>
    private static void PaintFragmentBackgroundPhase(Fragment fragment, List<DisplayItem> items, Page page)
    {
        var style = fragment.Style;

        if (style.Display == "none")
            return;

        bool isVisible = IsVisible(style);
        var bounds = BoundsOf(fragment);

        // empty-cells check (table-cell)
        if (style.Display == "table-cell" && style.EmptyCells == "hide")
        {
            bool hasContent = fragment.Lines != null && fragment.Lines.Count > 0;
            if (!hasContent && fragment.Children.Count == 0)
                return;
        }

        if (isVisible)
            EmitBlockBoxDecorations(fragment, items, page);

        // Overflow clipping — paired with RestoreItem at the end.
        // Applied after background/borders so they remain visible.
        bool clipped = false;
        if (ClipsOverflow(fragment))
        {
            var clipRect = OverflowClipRect(fragment, style);
            items.Add(new ClipItem { Bounds = bounds, ClipRect = clipRect });
            clipped = true;
        }

        if (isVisible)
            EmitReplacedImage(fragment, items);

        // Recursively visit block children for their backgrounds
        if (style.Display is not ("table" or "inline-table"))
            PaintChildrenBackgroundPhase(fragment, items, page);

        if (clipped)
            items.Add(new RestoreItem { Bounds = bounds });
    }

    /// <summary>
    /// A block-level box's own shadow, background, background image and borders, for its background phase.
    /// </summary>
    private static void EmitBlockBoxDecorations(Fragment fragment, List<DisplayItem> items, Page page)
    {
        var (_, viewport, propagatedFrom, _) = page;
        var style = fragment.Style;
        var bounds = fragment.Bounds;

        // Outset box-shadow paints behind the element's background and outside its rounded
        // background clip (but is clipped by any clip-path, emitted above), so emit it here.
        if (!ReferenceEquals(fragment, propagatedFrom))
            EmitBoxShadow(fragment, items, inset: false);

        // CSS2.1 §14.2/§11.1.1: Background, background image, and borders
        // are part of the element's own rendering and are NOT clipped by
        // the element's overflow.  Emit them before the overflow clip.
        // CSS Backgrounds Level 3 §3.3: rounded border-radius clips backgrounds and borders.
        bool hasCornerRadius = HasCornerRadius(fragment);
        if (hasCornerRadius)
        {
            items.Add(new ClipItem
            {
                Bounds = bounds,
                ClipRect = bounds,
                CornerNw = style.ActualCornerNw,
                CornerNwY = GetEffectiveCornerRadiusY(style.CornerNwRadiusRaw, style.ActualCornerNw, bounds),
                CornerNe = style.ActualCornerNe,
                CornerNeY = GetEffectiveCornerRadiusY(style.CornerNeRadiusRaw, style.ActualCornerNe, bounds),
                CornerSe = style.ActualCornerSe,
                CornerSeY = GetEffectiveCornerRadiusY(style.CornerSeRadiusRaw, style.ActualCornerSe, bounds),
                CornerSw = style.ActualCornerSw,
                CornerSwY = GetEffectiveCornerRadiusY(style.CornerSwRadiusRaw, style.ActualCornerSw, bounds),
            });
        }

        if (!ReferenceEquals(fragment, propagatedFrom))
        {
            EmitBackground(fragment, items, viewport);
        }
        // Inset box-shadow paints over the background, inside the box, beneath the borders.
        if (!ReferenceEquals(fragment, propagatedFrom))
            EmitBoxShadow(fragment, items, inset: true);
        EmitBorders(fragment, items);

        if (hasCornerRadius)
            items.Add(new RestoreItem { Bounds = bounds });
    }

    /// <summary>
    /// Walks only the block-level, non-float children of <paramref name="fragment"/>
    /// that are not painted by themselves, and paints their backgrounds via
    /// <see cref="PaintFragmentBackgroundPhase"/>.  Floats and inline-level
    /// children are skipped (handled in later steps).
    /// </summary>
    private static void PaintChildrenBackgroundPhase(Fragment fragment, List<DisplayItem> items, Page page)
    {
        if (PaintsItems(fragment))
            return;

        foreach (var child in fragment.Children)
        {
            if (page.Plan.IsLayer(child))
                continue;
            // Skip floats — handled in Step 5
            if (child.Style.Float is "left" or "right")
                continue;
            // Skip inline-level — handled in Step 7
            if (IsInlineLevel(child))
                continue;

            // This includes tables: their own background, borders and shadow are Step-4 decorations
            // like any other block's, and PaintTableChildren starts above them, at layer 2.
            PaintFragmentBackgroundPhase(child, items, page);
        }
    }

    /// <summary>
    /// CSS2.1 Appendix E Step 7 — Foreground phase: paints the text,
    /// selection, and text-decoration of a block-level fragment, then
    /// processes its children via <see cref="PaintChildren"/> which applies
    /// the three-phase split recursively.
    /// </summary>
    private static void PaintFragmentForegroundPhase(Fragment fragment, List<DisplayItem> items, Page page, TextBackground? textBackground)
    {
        var style = fragment.Style;

        if (style.Display == "none")
            return;

        bool isVisible = IsVisible(style);

        if (!ReferenceEquals(fragment, page.PropagatedFrom))
            textBackground = TextBackgroundOf(fragment, textBackground, page.Viewport);

        var bounds = BoundsOf(fragment);

        // Overflow clipping — paired with RestoreItem at the end
        bool clipped = false;
        if (ClipsOverflow(fragment))
        {
            var clipRect = OverflowClipRect(fragment, style);
            items.Add(new ClipItem { Bounds = bounds, ClipRect = clipRect });
            clipped = true;
        }

        // Foreground content: selection, text, text-decoration.
        // CSS2.1 Appendix E: in-flow display:inline descendants' backgrounds/
        // borders paint behind this block's text — emit them first (Step-7 inline
        // paint suppresses re-emission via asInlineContent).
        EmitInlineLevelBoxDecorations(fragment, items, page);
        EmitSelection(fragment, items, page);
        EmitText(fragment, items, textBackground, page);
        EmitTextDecoration(fragment, items, textBackground, page);

        // Process children using the standard Appendix E ordering.
        // Skip Step 4 (block backgrounds) because those were already painted
        // by the corresponding PaintChildrenBackgroundPhase call.
        PaintChildren(fragment, items, page, textBackground, skipBlockBackgrounds: true);

        if (clipped)
            items.Add(new RestoreItem { Bounds = bounds });

        // CSS UI §2: the outline paints just outside the border edge, over the
        // element's content and in-flow descendants, and is not clipped by the
        // element's own overflow — emitted after children and the clip restore.
        if (isVisible && HasOutline(style))
            EmitOutline(fragment, items);
    }

    /// <summary>
    /// CSS2.1 §17.5.1: Paints table children in the six-layer order.
    /// Layer 1 (table background) is already painted by <see cref="PaintFragment"/>
    /// via <see cref="EmitBackground"/> before calling <see cref="PaintChildren"/>.
    /// Layers 2–3: column-group and column backgrounds.
    /// Layers 4–6: row-group, row, and cell backgrounds (tree order).
    /// </summary>
    private static void PaintTableChildren(Fragment table, List<DisplayItem> items, Page page, TextBackground? textBackground)
    {
        // Layers 2–3: column groups and columns, which have nothing else to paint.
        foreach (var child in table.Children)
        {
            if (!IsColumnOrGroup(child))
                continue;

            EmitBackground(child, items, page.Viewport);
            foreach (var column in child.Children)
            {
                if (IsColumnOrGroup(column))
                    EmitBackground(column, items, page.Viewport);
            }
        }

        // Layers 4–6: Paint all other children in tree order.
        foreach (var child in table.Children)
        {
            if (!IsColumnOrGroup(child) && !page.Plan.IsLayer(child))
                PaintFragment(child, items, page, textBackground: textBackground);
        }

        static bool IsColumnOrGroup(Fragment child) => child.Style.Display is "table-column" or "table-column-group";
    }
}
