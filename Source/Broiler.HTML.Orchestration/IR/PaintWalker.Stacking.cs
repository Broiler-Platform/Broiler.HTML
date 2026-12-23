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
    /// <param name="Drawings">The SVGs that stand in the page.</param>
    private sealed record Page(PaintPlan Plan, RectangleF Viewport, Fragment? PropagatedFrom, ClipState Clips, PageDrawings Drawings)
    {
        /// <summary>
        /// Whether what is painted at the moment lets something through (<c>opacity</c>). A window fades each item by itself,
        /// so that one shows what is under it.
        /// </summary>
        public bool IsFading { get; set; }
    }

    /// <summary>Paints a box that is painted by itself, in its turn within its stacking context.</summary>
    private static void PaintLayer(PaintPlan.Layer layer, List<DisplayItem> items, Page page)
    {
        page.Clips.MoveTo(layer.CommonClip);

        // Some boxes do not go with the page when that is scrolled, but stay in the window, stick to it or go with an anchor.
        // What is in them is painted where layout has it, and then moved.
        var around = page.Clips.Shift;
        var by = page.Clips.MoveWith(layer.Mover);
        if (!by.IsEmpty)
            page = page with { Viewport = OffsetRect(page.Viewport, -by.Width, -by.Height) };

        TextBackground? textBackground = null;
        foreach (var box in layer.TextFilledBy)
        {
            if (!ReferenceEquals(box, page.PropagatedFrom))
                textBackground = TextBackgroundOf(box, textBackground, page.Viewport);
        }

        int first = items.Count;
        PaintFragment(layer.Fragment, items, page, layer, textBackground);
        OffsetDisplayItems(items, first, by.Width, by.Height);
        page.Clips.Shift = around;
    }

    /// <summary>
    /// Clips boxes that are painted one after another. Each has clips of its own, as it may be contained by a box that is
    /// further out than its parent. A clip that two share is not left in between.
    /// </summary>
    /// <param name="scrolled">How far they are moved by what they are in.</param>
    private sealed class ClipState(List<DisplayItem> items, PaintPlan.Scrolled scrolled)
    {
        private PaintPlan.Clip? _current;

        /// <summary>How far what is painted at the moment will be moved.</summary>
        public SizeF Shift { get; set; }

        /// <summary>Goes on with boxes that are moved by <paramref name="mover"/>, and tells how much farther that is.</summary>
        public SizeF MoveWith(PaintPlan.Mover? mover)
        {
            var before = Shift;
            Shift = scrolled.ShiftOf(mover);
            return Shift - before;
        }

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

            // The clip stays with its own box, whatever is painted in it and will be moved with that.
            var by = scrolled.ShiftOf(clip.Mover) - Shift;
            items.Add(clip.Shape.Offset(by.Width, by.Height).ToClip(OffsetRect(clip.Box.Bounds, by.Width, by.Height)));
            _current = clip;
        }
    }

    /// <summary>
    /// Paints a box with everything in it but the boxes that are painted by themselves. If it creates a stacking context,
    /// it paints those that belong to it as well.
    /// </summary>
    /// <param name="layer">The box as one that is painted by itself, if it is.</param>
    /// <param name="isPartOfTable">Whether the outlines in it are left to the table.</param>
    private static void PaintFragment(
        Fragment fragment, List<DisplayItem> items, Page page, PaintPlan.Layer? layer = null, TextBackground? textBackground = null, bool asInlineContent = false, bool isPartOfTable = false)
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

        // CSS Transforms Level 1: the transform is applied before
        // opacity/blend-mode layers so that the compositing group is in the
        // transformed coordinate space.
        var transform = isRoot ? null : TransformOf(fragment);
        if (transform is not null)
            items.Add(transform);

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
        bool hasBlendMode = !isRoot && IsBlended(fragment);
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
        bool wasFading = page.IsFading;
        if (hasOpacity)
        {
            items.Add(new OpacityItem { Bounds = bounds, Opacity = fragmentOpacity });
            page.IsFading = true;
        }

        // CSS Compositing §2.1.2: what blends in a stacking context does so with
        // what is in it, and not with the element's backdrop.  A layer with
        // SrcOver (normal) blending achieves this.  Only needed when no other
        // layer is already being created.
        bool hasIsolation = !isRoot && !hasOpacity && !hasFilter && !hasBlendMode
            && layer?.Layers.Any(static inner => IsBlended(inner.Fragment)) == true;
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
        // When this fragment is a display:inline box painted as inline content
        // (Step 7), its background and borders were already emitted by the
        // containing block's EmitInlineLevelBoxDecorations pass — BEFORE the
        // block's text — so they sit behind the line's glyphs (CSS2.1 App. E).
        // Re-emitting them here would paint over the text. See the helper.
        bool paintsOwnBox = isVisible && !asInlineContent;
        if (paintsOwnBox)
            EmitOwnBox(fragment, items, page);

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
        var clip = layer is null ? page.Plan.ClipOf(fragment) : null;
        if (clip is { } shownIn)
            items.Add(shownIn.ToClip(bounds));

        // Replaced image (e.g. <img> elements)
        if (isVisible)
            EmitReplacedImage(fragment, items, page.Plan.ClipOf(fragment), page);

        PaintContent(fragment, items, page, textBackground, asInlineContent ? ContentPhase.Inline : ContentPhase.All);

        // Restore clip
        if (clip is not null)
            items.Add(new RestoreItem { Bounds = bounds });

        // A menu that hangs from the box lies over its outline, as in browsers.
        if (!isPartOfTable && !(asInlineContent && IsInlineBox(fragment)))
            EmitOutlines(fragment, items, page, layer);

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
        page.IsFading = wasFading;


        // Restore filter layer (wraps opacity, applied to the composited element)
        if (hasFilter)
            items.Add(new RestoreFilterItem { Bounds = bounds });

        // Restore blend mode layer (wraps filter and opacity: blending comes last)
        if (hasBlendMode)
            items.Add(new RestoreBlendModeItem { Bounds = bounds });
        // Restore transform layer (outermost layer)
        if (transform is not null)
            items.Add(new RestoreTransformItem { Bounds = bounds });
    }

    private static bool IsBlended(Fragment fragment) =>
        !string.IsNullOrEmpty(fragment.Style.MixBlendMode)
        && !fragment.Style.MixBlendMode.Equals("normal", StringComparison.OrdinalIgnoreCase);

    private static bool IsInlineLevel(Fragment fragment) =>
        fragment.Style.Display is "inline" or "inline-block" or "inline-table" or "inline-flex" or "inline-grid";

    /// <summary>
    /// Whether this is an inline box of text, and not a picture or frame that stands on a line. Neither <c>overflow</c>
    /// nor <c>transform</c> applies to it (CSS 2.1 §11.1.1, CSS Transforms 1 §2).
    /// </summary>
    internal static bool IsInlineText(Fragment fragment) => fragment.InlineRects is { Count: > 0 } && IsInlineBox(fragment);

    /// <summary>The same, also for one that has nothing on any line, as when all that is in it floats.</summary>
    internal static bool IsInlineBox(Fragment fragment) =>
        fragment is { Style.Display: "inline", ImageHandle: null, EmbeddedDocumentHtml: null }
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
    /// Whether a box is painted with everything in it before the next one (CSS2.1 Appendix E): floats, what stands on a line like
    /// a letter, and the items of a flex box or grid.
    /// </summary>
    private static bool IsPaintedAtOnce(Fragment child, Fragment parent) =>
        PaintsItems(parent) || child.Style.Float is "left" or "right" || (IsInlineLevel(child) && !IsInlineBox(child));

    /// <summary>What there is still to paint in a box.</summary>
    private enum ContentPhase
    {
        All,

        /// <summary>All but the backgrounds of the blocks in it, and the floats.</summary>
        Foreground,

        /// <summary>All but the backgrounds and borders of the inline boxes in it, and the floats of an inline box.</summary>
        Inline,
    }

    /// <summary>
    /// Paints the text of a box, and its children that are not painted by themselves, in the three phases of CSS2.1 Appendix E:
    /// blocks in the flow, floats, and what is on lines. Blocks are split across the first and the last, so that their inline
    /// content lies above floats.
    /// </summary>
    private static void PaintContent(Fragment fragment, List<DisplayItem> items, Page page, TextBackground? textBackground, ContentPhase phase)
    {
        // CSS2.1 §17.5.1: Table elements use a six-layer painting model.
        // Backgrounds are painted in order: table → col-groups → cols →
        // row-groups → rows → cells.  Column/column-group backgrounds must
        // be painted before row-group/row/cell backgrounds so they show
        // through transparent areas.
        if (fragment.Style.Display is "table" or "inline-table")
        {
            PaintLines();
            PaintTableChildren(fragment, items, page, textBackground);
            return;
        }

        List<Fragment>? blocks = null;
        List<Fragment>? inlineLevel = null;
        bool paintsItems = PaintsItems(fragment);
        foreach (var child in fragment.Children)
        {
            if (page.Plan.IsLayer(child))
                continue;

            if (paintsItems)
                (inlineLevel ??= []).Add(child);
            else if (child.Style.Float is "left" or "right")
                continue;
            else if (IsInlineLevel(child))
                (inlineLevel ??= []).Add(child);
            else
                (blocks ??= []).Add(child);
        }

        // Step 4: Block backgrounds, background images, borders, and replaced
        //         content only — inline content (text, children) is deferred.
        if (blocks != null && phase != ContentPhase.Foreground)
        {
            foreach (var child in blocks)
                PaintFragmentBackgroundPhase(child, items, page);
        }

        // Step 5: Paint non-positioned floats
        if (phase == ContentPhase.All || (phase == ContentPhase.Inline && !IsInlineBox(fragment)))
            PaintFloats(fragment, items, page, textBackground);

        // Step 7: Inline content from blocks (text, inline children) plus
        //         direct inline-level children.
        PaintLines();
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

        // The backgrounds and borders of the inline boxes in it lie behind the text of a block, which paints that of all of
        // them. They do not paint their own again.
        void PaintLines()
        {
            if (phase != ContentPhase.Inline)
                EmitInlineLevelBoxDecorations(fragment, items, page);
            EmitSelection(fragment, items, page);
            EmitText(fragment, items, textBackground, page);
            EmitTextDecoration(fragment, items, textBackground, page);
        }
    }

    /// <summary>Paints the floats of a box and of the blocks in it, which lie under the text of all of them.</summary>
    private static void PaintFloats(Fragment fragment, List<DisplayItem> items, Page page, TextBackground? textBackground)
    {
        if (!page.Plan.HasFloats || PaintsItems(fragment) || fragment.Style.Display is "none" or "table" or "inline-table")
            return;

        foreach (var child in fragment.Children)
        {
            if (page.Plan.IsLayer(child))
                continue;

            if (child.Style.Float is "left" or "right")
                PaintFragment(child, items, page, textBackground: textBackground);
            else if (!IsPaintedAtOnce(child, fragment))
                PaintInClip(child, items, page, () => PaintFloats(child, items, page, TextBackgroundOf(child, textBackground, page.Viewport)));
        }
    }

    /// <summary>Paints something that a box cuts off, if it does. Without anything to paint there is no clip either.</summary>
    private static void PaintInClip(Fragment? box, List<DisplayItem> items, Page page, Action paint)
    {
        var clip = box is null ? null : page.Plan.ClipOf(box);
        int first = items.Count;
        if (clip is { } shownIn)
            items.Add(shownIn.ToClip(BoundsOf(box!)));

        paint();
        if (clip is not null && items.Count == first + 1)
            items.RemoveAt(first);
        else if (clip is not null)
            items.Add(new RestoreItem { Bounds = BoundsOf(box!) });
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
            EmitOwnBox(fragment, items, page);

        // Overflow clipping — paired with RestoreItem at the end.
        // Applied after background/borders so they remain visible.
        var clip = page.Plan.ClipOf(fragment);
        if (clip is { } shownIn)
            items.Add(shownIn.ToClip(bounds));

        if (isVisible)
            EmitReplacedImage(fragment, items, page.Plan.ClipOf(fragment), page);

        // Recursively visit block children for their backgrounds
        if (style.Display is not ("table" or "inline-table"))
            PaintChildrenBackgroundPhase(fragment, items, page);

        if (clip is not null)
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
    /// processes its children via <see cref="PaintContent"/> which applies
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
        var clip = page.Plan.ClipOf(fragment);
        if (clip is { } shownIn)
            items.Add(shownIn.ToClip(bounds));

        PaintContent(fragment, items, page, textBackground, ContentPhase.Foreground);

        if (clip is not null)
            items.Add(new RestoreItem { Bounds = bounds });
    }

    /// <summary>
    /// CSS2.1 §17.5.1: Paints table children in the six-layer order.
    /// Layer 1 (table background) is already painted by <see cref="PaintFragment"/>
    /// via <see cref="EmitBackground"/> before calling <see cref="PaintContent"/>.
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
                PaintFragment(child, items, page, textBackground: textBackground, isPartOfTable: true);
        }

        static bool IsColumnOrGroup(Fragment child) => child.Style.Display is "table-column" or "table-column-group";
    }
}
