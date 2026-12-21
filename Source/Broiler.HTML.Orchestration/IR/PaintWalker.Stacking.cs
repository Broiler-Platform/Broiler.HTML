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
    /// <c>overflow: clip</c>.
    /// </summary>
    private static bool ClipsOverflow(ComputedStyle style)
    {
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

    private static void PaintFragment(Fragment fragment, List<DisplayItem> items, Fragment? propagatedFrom = null, RectangleF viewport = default, bool isRoot = false, BColor? bgClipTextColor = null, bool asInlineContent = false, bool paintingTopLayer = false)
    {
        var style = fragment.Style;

        // CSS Position 4 §top-layer: a top-layer box (open modal <dialog>, open popover, or a
        // synthesized ::backdrop — marked by the bridge, projected to Fragment.TopLayerOrder)
        // does NOT paint in normal in-tree stacking order. It is skipped here and re-painted by
        // PaintTopLayer in a final root-level pass, above every ordinary stacking context. The
        // final pass calls back in with paintingTopLayer:true so the target itself paints; a
        // nested top-layer descendant reached during that subtree walk (paintingTopLayer:false
        // again) is skipped and painted from its own collection entry — so no box double-paints.
        if (fragment.TopLayerOrder != null && !paintingTopLayer)
            return;

        // Skip invisible fragments
        if (style.Display == "none")
            return;
        if (style.Visibility != "visible")
        {
            // CSS2.1 §11.2: visibility:hidden suppresses only this box's *own* rendering. The box
            // is still generated and still clips, so a `visibility: visible` descendant paints —
            // and it paints inside this box's overflow clip. Walking the children without pushing
            // that clip let a hidden scroller's oversized content escape across the whole page
            // (WPT css/css-overflow/overflow-scroll-resize-visibility-hidden, where two hidden
            // 100x100 scrollers each hold 1000x1000 of green).
            bool hiddenClipsOverflow = ClipsOverflow(style);
            if (hiddenClipsOverflow)
            {
                items.Add(new ClipItem
                {
                    Bounds = fragment.Bounds,
                    ClipRect = OverflowClipRect(fragment, style),
                });
            }

            // Even if not visible, children may be visible (CSS spec)
            PaintChildren(fragment, items, propagatedFrom, viewport, bgClipTextColor: bgClipTextColor);

            if (hiddenClipsOverflow)
                items.Add(new RestoreItem { Bounds = fragment.Bounds });
            return;
        }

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

        var bounds = fragment.Bounds;

        // Filter Effects: a CSS `filter: url(#id)` that references an SVG filter whose sole modelled
        // primitive is an `feFlood` replaces the element's entire rendering with a solid fill of the
        // flood colour over the filter region (the element’s border box). feFlood ignores its source,
        // so the element's own background/content and descendants are suppressed. The fill is emitted
        // here — before the transform/opacity/filter layers — because the flood is produced in the
        // element’s own user space, not its transformed box (WPT
        // css/filter-effects/svg-filter-primitive-units-user-space: a translated, filtered <div>
        // matches an untranslated green box). A non-flood url() filter is left to render unfiltered.
        if (!isRoot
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
        bool hasTransform = !isRoot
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

        // CSS Backgrounds Level 4: background-clip: text — detect and compute
        // the composite text color from the background colour for descendants.
        BColor? currentBgClipTextColor = bgClipTextColor;
        if (string.Equals(style.BackgroundClip, "text", StringComparison.OrdinalIgnoreCase))
        {
            var bgColor = style.ActualBackgroundColor;
            if (bgColor.A > 0)
                currentBgClipTextColor = bgColor;
        }

        bool clipPathClipped = TryCreateClipPathItem(fragment, bounds, viewport, out var clipPathItem);
        if (clipPathClipped)
            items.Add(clipPathItem);

        // CSS2.1 §14.2: Background and borders are part of the element's
        // own rendering and are NOT clipped by the element's overflow.
        // They must be emitted before the overflow clip.
        // CSS Backgrounds Level 3 §3.3: When border-radius is set, the
        // entire border-box (background + borders) is clipped to the
        // rounded shape.
        // When this fragment is a display:inline box painted as inline content
        // (Step 5), its background and borders were already emitted by the
        // containing block's EmitInlineLevelBoxDecorations pass — BEFORE the
        // block's text — so they sit behind the line's glyphs (CSS2.1 App. E).
        // Re-emitting them here would paint over the text. See the helper.
        bool bgClippedRounded = false;
        if (!asInlineContent && !ReferenceEquals(fragment, propagatedFrom))
        {
            // Outset box-shadow paints behind the element's background and outside its rounded
            // background clip, so emit it before either is pushed.
            EmitBoxShadow(fragment, items, inset: false);

            bool hasCornerRadius = style.ActualCornerNw > 0 || style.ActualCornerNe > 0
                || style.ActualCornerSe > 0 || style.ActualCornerSw > 0;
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

            EmitBackground(fragment, items);
            EmitBackgroundImage(fragment, items, viewport);
            // Inset box-shadow paints over the background, inside the box, beneath the borders.
            EmitBoxShadow(fragment, items, inset: true);
        }

        // Borders (clipped to the rounded border-box when border-radius is set)
        if (!asInlineContent)
            EmitBorders(fragment, items);

        // Restore the rounded clip after borders are drawn
        if (bgClippedRounded)
            items.Add(new RestoreItem { Bounds = bounds });

        // Overflow clipping — CSS2.1 §11.1.1: clip at the padding edge of the box.
        // For static rendering, overflow:auto and overflow:scroll clip content
        // identically to overflow:hidden (no scrollbar UI).
        // Applied after background/borders so they remain visible.
        bool clipped = false;
        if (ClipsOverflow(style))
        {
            var clipRect = OverflowClipRect(fragment, style);
            items.Add(new ClipItem { Bounds = bounds, ClipRect = clipRect });
            clipped = true;
        }

        // Replaced image (e.g. <img> elements)
        EmitReplacedImage(fragment, items);

        // CSS2.1 Appendix E: backgrounds/borders of in-flow display:inline
        // descendants paint behind this block's line text. Emit them before the
        // text; the Step-5 inline paint suppresses re-emission (asInlineContent).
        if (!asInlineContent)
            EmitInlineLevelBoxDecorations(fragment, items, viewport);

        // Selection highlights (before text so highlight is behind text)
        EmitSelection(fragment, items);

        // Text (inline fragments from line boxes)
        EmitText(fragment, items, currentBgClipTextColor);

        // Text decoration
        EmitTextDecoration(fragment, items, currentBgClipTextColor);

        // Child fragments (stacking-context sorted)
        PaintChildren(fragment, items, propagatedFrom, viewport, bgClipTextColor: currentBgClipTextColor);

        // Restore clip
        if (clipped)
            items.Add(new RestoreItem { Bounds = bounds });
        if (clipPathClipped)
            items.Add(new RestoreItem { Bounds = bounds });

        // CSS UI §2: the outline is painted just outside the border edge, over the
        // element's own content and in-flow descendants, and is not clipped by the
        // element's own overflow — so emit it after children and the clip restore.
        if (!asInlineContent)
            EmitOutline(fragment, items);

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

    private static void PaintChildren(Fragment fragment, List<DisplayItem> items, Fragment? propagatedFrom = null, RectangleF viewport = default, BColor? bgClipTextColor = null, bool skipBlockBackgrounds = false)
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
            PaintTableChildren(fragment, items, propagatedFrom, viewport, bgClipTextColor);
            return;
        }

        // CSS2.1 Appendix E: Within a stacking context, non-positioned
        // children are painted in three phases:
        //   Step 3: In-flow, non-inline-level, non-positioned descendants (blocks)
        //   Step 4: Non-positioned floats
        //   Step 5: In-flow, inline-level, non-positioned descendants
        // Positioned children (stacking contexts + position:relative) are painted
        // in steps 6–7, sorted by StackLevel.
        //
        // position:fixed with z-index:auto are painted BEFORE step-3 blocks
        // so that in-flow content covers them (CSS2.1 §9.9, §9.6.1).
        List<Fragment>? positioned = null;
        List<Fragment>? negativeZ = null;
        List<Fragment>? fixedNoZIndex = null;
        List<Fragment>? blocks = null;
        List<Fragment>? floats = null;
        List<Fragment>? inlineLevel = null;

        // Categorize children
        foreach (var child in fragment.Children)
        {
            // position:fixed with z-index:auto: paint before step-3 blocks
            // so that in-flow face content covers them.
            if (child.Style.Position == "fixed" && child.StackLevel == 0)
            {
                fixedNoZIndex ??= [];
                fixedNoZIndex.Add(child);
            }
            else if (child.CreatesStackingContext || child.Style.Position is "relative" or "absolute")
            {
                // CSS2.1 Appendix E: a positioned descendant with a NEGATIVE
                // stack level paints in Step 2 (beneath the in-flow content);
                // z-index ≥ 0 (and auto) paint in Steps 6–7 above it. Splitting
                // them here is what lets a `z-index:-1` overlay sit BEHIND the
                // page's in-flow content — a ubiquitous WPT reftest pattern
                // ("…passes if green, no red", where red is a z-index:-1 box the
                // correctly-placed content must cover) — instead of on top of it.
                if (child.StackLevel < 0)
                {
                    negativeZ ??= [];
                    negativeZ.Add(child);
                }
                else
                {
                    positioned ??= [];
                    positioned.Add(child);
                }
            }
            else if (child.Style.Float is "left" or "right")
            {
                floats ??= [];
                floats.Add(child);
            }
            else if (child.Style.Display is "inline" or "inline-block" or "inline-table")
            {
                inlineLevel ??= [];
                inlineLevel.Add(child);
            }
            else
            {
                blocks ??= [];
                blocks.Add(child);
            }
        }

        // Paint position:fixed (z-index:auto) first, beneath all other content
        if (fixedNoZIndex != null)
        {
            foreach (var child in fixedNoZIndex)
            {
                if (viewport.Width > 0 && viewport.Height > 0)
                {
                    int startIdx = items.Count;
                    PaintFragment(child, items, propagatedFrom, viewport, bgClipTextColor: bgClipTextColor);
                    OffsetDisplayItems(items, startIdx, viewport.X, viewport.Y);
                }
                else
                {
                    PaintFragment(child, items, propagatedFrom, viewport, bgClipTextColor: bgClipTextColor);
                }
            }
        }

        // Paints a positioned child, applying the fixed-position viewport
        // offset (CSS2.1 §9.6.1) when rendering a scrolled region. Shared by
        // Step 2 (negative z-index) and Steps 6–7 (z-index ≥ 0).
        void PaintPositionedChild(Fragment child)
        {
            if (child.Style.Position == "fixed" && viewport.Width > 0 && viewport.Height > 0)
            {
                int startIdx = items.Count;
                PaintFragment(child, items, propagatedFrom, viewport, bgClipTextColor: bgClipTextColor);
                OffsetDisplayItems(items, startIdx, viewport.X, viewport.Y);
            }
            else
            {
                PaintFragment(child, items, propagatedFrom, viewport, bgClipTextColor: bgClipTextColor);
            }
        }

        // Step 2: Positioned descendants with a negative z-index paint beneath
        // the in-flow content (CSS2.1 Appendix E), most-negative first.
        //
        // Only when this is the STANDALONE painter (skipBlockBackgrounds == false,
        // i.e. step-3 block backgrounds are painted below). In the two-phase path
        // (skipBlockBackgrounds == true) the negative-z elements were already
        // painted by the matching PaintChildrenBackgroundPhase call, beneath the
        // block descendant backgrounds — painting them again here would put them
        // back on top.
        if (negativeZ != null && !skipBlockBackgrounds)
        {
            SortByStackLevel(negativeZ);
            foreach (var child in negativeZ)
                PaintPositionedChild(child);
        }

        // CSS2.1 Appendix E three-phase painting:
        // Blocks are split across Steps 3 and 5 so that their inline content
        // (Step 5) paints above non-positioned floats (Step 4).

        // Step 3: Block backgrounds, background images, borders, and replaced
        //         content only — inline content (text, children) is deferred.
        // When called from PaintFragmentForegroundPhase, block backgrounds were
        // already painted by the parent's PaintChildrenBackgroundPhase — skip
        // them to avoid double-drawing semi-transparent backgrounds/borders.
        if (blocks != null && !skipBlockBackgrounds)
        {
            foreach (var child in blocks)
                PaintFragmentBackgroundPhase(child, items, propagatedFrom, viewport);
        }

        // Step 4: Paint non-positioned floats
        if (floats != null)
        {
            foreach (var child in floats)
                PaintFragment(child, items, propagatedFrom, viewport, bgClipTextColor: bgClipTextColor);
        }

        // Step 5: Inline content from blocks (text, inline children) plus
        //         direct inline-level children.
        if (blocks != null)
        {
            foreach (var child in blocks)
                PaintFragmentForegroundPhase(child, items, propagatedFrom, viewport, bgClipTextColor);
        }
        if (inlineLevel != null)
        {
            foreach (var child in inlineLevel)
                // display:inline boxes had their background/border emitted before
                // the block's text (EmitInlineLevelBoxDecorations); suppress
                // re-emission here so they stay behind the glyphs. Atomic
                // inline-level boxes (inline-block/inline-table) own their own
                // text and paint their background normally.
                PaintFragment(child, items, propagatedFrom, viewport, bgClipTextColor: bgClipTextColor,
                    asInlineContent: string.Equals(child.Style.Display, "inline", StringComparison.Ordinal));
        }

        // Steps 6–7: Positioned children (z-index ≥ 0) sorted by StackLevel,
        // painted above the in-flow content.
        if (positioned != null)
        {
            SortByStackLevel(positioned);
            foreach (var child in positioned)
                PaintPositionedChild(child);
        }
    }

    /// <summary>
    /// CSS Position 4 §top-layer painting: after the whole document tree has painted, re-paint
    /// every top-layer fragment (<see cref="Fragment.TopLayerOrder"/> non-null — an open modal
    /// <c>&lt;dialog&gt;</c>, an open popover, or a synthesized <c>::backdrop</c>) above all
    /// ordinary stacking contexts, ordered by top-layer order (a later-added element paints over
    /// an earlier one). During the normal traversal these fragments were skipped by
    /// <see cref="PaintFragment"/>; this is where they actually paint. A no-op when nothing is in
    /// the top layer, so ordinary documents are unaffected. Replaces the bridge's approximate
    /// very-large-z-index top-layer emulation with a real, isolated top-layer pass.
    /// </summary>
    private static void PaintTopLayer(Fragment root, List<DisplayItem> items, Fragment? propagatedFrom, RectangleF viewport)
    {
        List<Fragment>? topLayer = null;
        CollectTopLayer(root, ref topLayer);
        if (topLayer == null)
            return;

        // Stable order by top-layer order (document order breaks ties — the collection walk is in
        // document order and List.Sort is not stable, so decorate with the collected index).
        var ordered = new List<(int Order, int Index, Fragment Fragment)>(topLayer.Count);
        for (int i = 0; i < topLayer.Count; i++)
            ordered.Add((topLayer[i].TopLayerOrder!.Value, i, topLayer[i]));
        ordered.Sort((a, b) => a.Order != b.Order ? a.Order.CompareTo(b.Order) : a.Index.CompareTo(b.Index));

        foreach (var (_, _, fragment) in ordered)
        {
            // Top-layer boxes are UA position:fixed, so apply the fixed-position viewport offset
            // (CSS2.1 §9.6.1) over the emitted subtree exactly as PaintChildren does for a fixed
            // child. paintingTopLayer:true lets this fragment through the PaintFragment skip; any
            // nested top-layer descendant is skipped there and painted from its own entry.
            if (viewport.Width > 0 && viewport.Height > 0)
            {
                int startIdx = items.Count;
                PaintFragment(fragment, items, propagatedFrom, viewport, paintingTopLayer: true);
                OffsetDisplayItems(items, startIdx, viewport.X, viewport.Y);
            }
            else
            {
                PaintFragment(fragment, items, propagatedFrom, viewport, paintingTopLayer: true);
            }
        }
    }

    /// <summary>
    /// Collects every top-layer fragment in the subtree (document order). Recurses through
    /// top-layer fragments too, so a nested top-layer box is collected as its own entry rather
    /// than only painted inside its ancestor's subtree.
    /// </summary>
    private static void CollectTopLayer(Fragment fragment, ref List<Fragment>? acc)
    {
        foreach (var child in fragment.Children)
        {
            if (child.TopLayerOrder != null)
                (acc ??= []).Add(child);
            CollectTopLayer(child, ref acc);
        }
    }

    /// <summary>
    /// CSS2.1 Appendix E Step 3 — Background phase: paints only the
    /// background colour, background image, borders, and replaced-image of
    /// a block-level fragment. Text, selection, text-decoration, and child
    /// processing are deferred to <see cref="PaintFragmentForegroundPhase"/>.
    /// Block children are visited recursively so their backgrounds also
    /// appear before floats (Step 4).
    /// </summary>
    /// <param name="descend">
    /// Whether to recurse into block children for their backgrounds. False for a table: its own
    /// decorations belong to Step 3 like any other block, but its internals are painted by the
    /// six-layer <see cref="PaintTableChildren"/> pass in the foreground, so descending here would
    /// paint every row-group/row/cell background twice.
    /// </param>
    private static void PaintFragmentBackgroundPhase(Fragment fragment, List<DisplayItem> items, Fragment? propagatedFrom, RectangleF viewport, bool descend = true)
    {
        var style = fragment.Style;

        if (style.Display == "none")
            return;
        if (style.Visibility != "visible")
        {
            // The hidden box still clips its descendants — same rule as in PaintFragment above.
            bool hiddenClipsOverflow = descend && ClipsOverflow(style);
            if (hiddenClipsOverflow)
            {
                items.Add(new ClipItem
                {
                    Bounds = fragment.Bounds,
                    ClipRect = OverflowClipRect(fragment, style),
                });
            }

            // Walk block children even when not visible (their visibility is independent)
            if (descend)
                PaintChildrenBackgroundPhase(fragment, items, propagatedFrom, viewport);

            if (hiddenClipsOverflow)
                items.Add(new RestoreItem { Bounds = fragment.Bounds });
            return;
        }

        var bounds = fragment.Bounds;

        // empty-cells check (table-cell)
        if (style.Display == "table-cell" && style.EmptyCells == "hide")
        {
            bool hasContent = fragment.Lines != null && fragment.Lines.Count > 0;
            if (!hasContent && fragment.Children.Count == 0)
                return;
        }

        bool clipPathClipped = TryCreateClipPathItem(fragment, bounds, viewport, out var clipPathItem);
        if (clipPathClipped)
            items.Add(clipPathItem);

        // Outset box-shadow paints behind the element's background and outside its rounded
        // background clip (but is clipped by any clip-path, emitted above), so emit it here.
        if (!ReferenceEquals(fragment, propagatedFrom))
            EmitBoxShadow(fragment, items, inset: false);

        // CSS2.1 §14.2/§11.1.1: Background, background image, and borders
        // are part of the element's own rendering and are NOT clipped by
        // the element's overflow.  Emit them before the overflow clip.
        // CSS Backgrounds Level 3 §3.3: rounded border-radius clips backgrounds and borders.
        bool hasCornerRadius = style.ActualCornerNw > 0 || style.ActualCornerNe > 0
            || style.ActualCornerSe > 0 || style.ActualCornerSw > 0;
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
            EmitBackground(fragment, items);
            EmitBackgroundImage(fragment, items, viewport);
        }
        // Inset box-shadow paints over the background, inside the box, beneath the borders.
        if (!ReferenceEquals(fragment, propagatedFrom))
            EmitBoxShadow(fragment, items, inset: true);
        EmitBorders(fragment, items);

        if (hasCornerRadius)
            items.Add(new RestoreItem { Bounds = bounds });

        // Overflow clipping — paired with RestoreItem at the end.
        // Applied after background/borders so they remain visible.
        bool clipped = false;
        if (ClipsOverflow(style))
        {
            var clipRect = OverflowClipRect(fragment, style);
            items.Add(new ClipItem { Bounds = bounds, ClipRect = clipRect });
            clipped = true;
        }

        EmitReplacedImage(fragment, items);

        // Recursively visit block children for their backgrounds
        if (descend)
            PaintChildrenBackgroundPhase(fragment, items, propagatedFrom, viewport);

        if (clipped)
            items.Add(new RestoreItem { Bounds = bounds });
        if (clipPathClipped)
            items.Add(new RestoreItem { Bounds = bounds });
    }

    /// <summary>
    /// Walks only the block-level, non-float, non-positioned children of
    /// <paramref name="fragment"/> and paints their backgrounds via
    /// <see cref="PaintFragmentBackgroundPhase"/>.  Float, inline-level,
    /// positioned, and table children are skipped (handled in later steps).
    /// </summary>
    private static void PaintChildrenBackgroundPhase(Fragment fragment, List<DisplayItem> items, Fragment? propagatedFrom, RectangleF viewport)
    {
        // CSS2.1 Appendix E Step 2: positioned descendants with a NEGATIVE
        // z-index paint here in the background phase — after this stacking
        // context's own background (already emitted by the caller) but BEFORE
        // any in-flow block descendant backgrounds below — so a `z-index:-1`
        // overlay sits behind the page content. They are painted as full
        // stacking contexts (most-negative first); the matching foreground
        // PaintChildren(skipBlockBackgrounds:true) call skips them.
        List<Fragment>? negativeZ = null;
        foreach (var child in fragment.Children)
        {
            if (child.StackLevel < 0
                && (child.CreatesStackingContext || child.Style.Position is "relative" or "absolute" or "fixed"))
            {
                negativeZ ??= [];
                negativeZ.Add(child);
            }
        }
        if (negativeZ != null)
        {
            SortByStackLevel(negativeZ);
            foreach (var child in negativeZ)
            {
                if (child.Style.Position == "fixed" && viewport.Width > 0 && viewport.Height > 0)
                {
                    int startIdx = items.Count;
                    PaintFragment(child, items, propagatedFrom, viewport);
                    OffsetDisplayItems(items, startIdx, viewport.X, viewport.Y);
                }
                else
                {
                    PaintFragment(child, items, propagatedFrom, viewport);
                }
            }
        }

        foreach (var child in fragment.Children)
        {
            // Skip fixed / positioned / stacking-context — handled in Steps 0, 6–7
            if (child.Style.Position is "fixed" or "absolute" || child.CreatesStackingContext || child.Style.Position == "relative")
                continue;
            // Skip floats — handled in Step 4
            if (child.Style.Float is "left" or "right")
                continue;
            // Skip inline-level — handled in Step 5
            if (child.Style.Display is "inline" or "inline-block" or "inline-table")
                continue;

            // A table's own background, background-image, box-shadow and borders are Step-3
            // decorations like any other block's — it is the table's INTERNALS (col-groups → cols →
            // row-groups → rows → cells) that use the six-layer model, and PaintTableChildren paints
            // those in the foreground pass. Skipping the table outright here meant nobody ever
            // emitted layer 1: PaintTableChildren starts at layer 2, and the foreground pass runs
            // with block backgrounds suppressed, so `<table style="background: yellow">` painted
            // nothing at all while its cells and text painted normally (WPT issue #1497 problem 8,
            // css-page/monolithic-overflow-011-print). Descend:false keeps the internals to the
            // six-layer pass so they do not paint twice.
            if (child.Style.Display == "table")
            {
                PaintFragmentBackgroundPhase(child, items, propagatedFrom, viewport, descend: false);
                continue;
            }

            PaintFragmentBackgroundPhase(child, items, propagatedFrom, viewport);
        }
    }

    /// <summary>
    /// CSS2.1 Appendix E Step 5 — Foreground phase: paints the text,
    /// selection, and text-decoration of a block-level fragment, then
    /// processes its children via <see cref="PaintChildren"/> which applies
    /// the three-phase split recursively.
    /// </summary>
    private static void PaintFragmentForegroundPhase(Fragment fragment, List<DisplayItem> items, Fragment? propagatedFrom, RectangleF viewport, BColor? bgClipTextColor = null)
    {
        var style = fragment.Style;

        if (style.Display == "none")
            return;
        if (style.Visibility != "visible")
            return;

        // Detect background-clip: text on this fragment (propagate to children)
        BColor? currentBgClipTextColor = bgClipTextColor;
        if (string.Equals(style.BackgroundClip, "text", StringComparison.OrdinalIgnoreCase))
        {
            var bgColor = style.ActualBackgroundColor;
            if (bgColor.A > 0)
                currentBgClipTextColor = bgColor;
        }

        var bounds = fragment.Bounds;

        bool clipPathClipped = TryCreateClipPathItem(fragment, bounds, viewport, out var clipPathItem);
        if (clipPathClipped)
            items.Add(clipPathItem);

        // Overflow clipping — paired with RestoreItem at the end
        bool clipped = false;
        if (ClipsOverflow(style))
        {
            var clipRect = OverflowClipRect(fragment, style);
            items.Add(new ClipItem { Bounds = bounds, ClipRect = clipRect });
            clipped = true;
        }

        // Foreground content: selection, text, text-decoration.
        // CSS2.1 Appendix E: in-flow display:inline descendants' backgrounds/
        // borders paint behind this block's text — emit them first (Step-5 inline
        // paint suppresses re-emission via asInlineContent).
        EmitInlineLevelBoxDecorations(fragment, items, viewport);
        EmitSelection(fragment, items);
        EmitText(fragment, items, currentBgClipTextColor);
        EmitTextDecoration(fragment, items, currentBgClipTextColor);

        // Process children using the standard Appendix E ordering.
        // Skip Step 3 (block backgrounds) because those were already painted
        // by the corresponding PaintChildrenBackgroundPhase call.
        PaintChildren(fragment, items, propagatedFrom, viewport, bgClipTextColor: currentBgClipTextColor, skipBlockBackgrounds: true);

        if (clipped)
            items.Add(new RestoreItem { Bounds = bounds });
        if (clipPathClipped)
            items.Add(new RestoreItem { Bounds = bounds });

        // CSS UI §2: the outline paints just outside the border edge, over the
        // element's content and in-flow descendants, and is not clipped by the
        // element's own overflow — emitted after children and the clip restore.
        EmitOutline(fragment, items);
    }

    /// <summary>
    /// CSS2.1 §17.5.1: Paints table children in the six-layer order.
    /// Layer 1 (table background) is already painted by <see cref="PaintFragment"/>
    /// via <see cref="EmitBackground"/> before calling <see cref="PaintChildren"/>.
    /// Layers 2–3: column-group and column backgrounds.
    /// Layers 4–6: row-group, row, and cell backgrounds (tree order).
    /// </summary>
    private static void PaintTableChildren(Fragment table, List<DisplayItem> items, Fragment? propagatedFrom, RectangleF viewport = default, BColor? bgClipTextColor = null)
    {
        // Collect column/column-group fragments whose backgrounds will be
        // emitted early (layers 2–3) so PaintFragment can skip them later.
        HashSet<Fragment>? earlyBgFragments = null;

        // Layer 2–3: Paint column-group and column backgrounds first
        foreach (var child in table.Children)
        {
            if (child.Style.Display == "table-column-group")
            {
                EmitBackground(child, items);
                earlyBgFragments ??= new HashSet<Fragment>(ReferenceEqualityComparer.Instance);
                earlyBgFragments.Add(child);
                foreach (var col in child.Children)
                {
                    if (col.Style.Display == "table-column")
                    {
                        EmitBackground(col, items);
                        earlyBgFragments.Add(col);
                    }
                }
            }
            else if (child.Style.Display == "table-column")
            {
                EmitBackground(child, items);
                earlyBgFragments ??= new HashSet<Fragment>(ReferenceEqualityComparer.Instance);
                earlyBgFragments.Add(child);
            }
        }

        // Layers 4–6: Paint all children in tree order.  Column/column-group
        // fragments whose backgrounds were already emitted above are passed
        // through so PaintFragment skips their EmitBackground call.
        List<Fragment>? positioned = null;
        foreach (var child in table.Children)
        {
            if (child.CreatesStackingContext)
            {
                positioned ??= [];
                positioned.Add(child);
            }
            else
            {
                var skipBg = propagatedFrom ?? (earlyBgFragments != null && earlyBgFragments.Contains(child) ? child : null);
                PaintFragment(child, items, skipBg, viewport, bgClipTextColor: bgClipTextColor);
            }
        }

        if (positioned != null)
        {
            SortByStackLevel(positioned);
            foreach (var child in positioned)
            {
                var skipBg = propagatedFrom ?? (earlyBgFragments != null && earlyBgFragments.Contains(child) ? child : null);
                PaintFragment(child, items, skipBg, viewport, bgClipTextColor: bgClipTextColor);
            }
        }
    }

    /// <summary>
    /// Orders one stacking context's children by stack level. CSS 2.1 Appendix E paints children
    /// of equal stack level in tree order, which is the order these lists are collected in.
    /// <c>List.Sort</c> is not stable and reordered them - three elements are enough, two
    /// <c>z-index: 1</c> siblings after a <c>z-index: 0</c> one - while <c>OrderBy</c> is.
    /// </summary>
    private static void SortByStackLevel(List<Fragment> fragments)
    {
        if (fragments.Count < 2)
            return;

        var ordered = fragments.OrderBy(fragment => fragment.StackLevel).ToArray();
        for (int i = 0; i < ordered.Length; i++)
            fragments[i] = ordered[i];
    }
}
