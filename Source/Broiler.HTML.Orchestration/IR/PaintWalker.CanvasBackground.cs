using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using Broiler.Graphics;
using Broiler.Graphics.Adapters;
using Broiler.Graphics.Color;
using Broiler.Layout.IR;
using static Broiler.Layout.IR.FragmentQuery;


namespace Broiler.HTML.Orchestration.IR;

// CSS2.1 §14.2 canvas background propagation: entry point (Paint) and the
// root/html/body cascade that decides which element paints the canvas.
internal static partial class PaintWalker
{
    /// <summary>
    /// Paints the page that <paramref name="plan"/> describes and returns a flat <see cref="DisplayList"/>.
    /// When <paramref name="viewport"/> is non-empty, CSS2.1&nbsp;§14.2 canvas background
    /// propagation is applied: the root element's background fills the entire viewport.
    /// </summary>
    public static DisplayList Paint(PaintPlan plan, RectangleF viewport, PageDrawings drawings)
    {
        drawings.Begin();
        var items = new List<DisplayItem>();

        // CSS2.1 §14.2: Propagate root/body background to the canvas.
        // The element whose background was propagated must NOT paint its own
        // background at its box position (the spec says "must not paint a
        // background for that child element").
        Fragment? propagatedFrom = null;
        if (viewport.Width > 0 && viewport.Height > 0)
            propagatedFrom = EmitCanvasBackground(plan.Root.Fragment, viewport, items);

        var page = new Page(plan, viewport, propagatedFrom, new ClipState(items, new PaintPlan.Scrolled(viewport)), drawings);
        PaintLayer(plan.Root, items, page);

        // CSS Position 4 §top-layer: modal dialogs, open popovers, and their ::backdrops paint
        // above every ordinary stacking context, after the whole tree. There are none unless a
        // fragment carries a top-layer order (bridge-marked).
        foreach (var layer in plan.TopLayer)
            PaintLayer(layer, items, page);

        return new DisplayList { Items = items };
    }

    /// <summary>
    /// CSS2.1 §14.2: The background of the root element becomes the background of the canvas.
    /// If the root element has a transparent background AND no background-image,
    /// the body element's background is used instead.  Color and image are propagated
    /// as a unit from the same cascade step.
    /// Returns the fragment whose background was propagated (so it can be suppressed during
    /// normal painting), or <c>null</c> if no propagation occurred.
    /// </summary>
    private static Fragment? EmitCanvasBackground(Fragment root, RectangleF viewport, List<DisplayItem> items)
    {
        // CSS Color Adjust §2.3: when the document root's used color scheme is
        // dark, the canvas is painted the UA dark backdrop colour instead of
        // white. Emit it as the bottom layer so a propagated root/body
        // background (found below) paints over it; a fully-transparent root and
        // body leave the dark backdrop showing. It is also the backdrop a
        // *translucent* propagated background composites against, so carry it
        // down to EmitCanvasBackgroundOf rather than assuming white there.
        BColor canvasBackdrop = Broiler.Layout.Engine.CanvasBackdrop.Current ?? BColor.White;
        // §2.4: a nested browsing context's canvas is transparent unless its used colour
        // scheme differs from its embedding element's, so a dark frame inside a dark-scheme
        // <iframe> paints no backdrop at all and the embedder shows through it. Nothing pinned
        // means "not embedded", so a top-level document keeps painting its backdrop as before.
        if (RootUsesDarkColorScheme(root)
            && Broiler.Layout.Engine.EmbeddedCanvas.PaintsOpaqueBackdrop(RootColorScheme(root)))
        {
            canvasBackdrop = DarkCanvasColor;
            items.Add(new FillRectItem { Bounds = viewport, Color = DarkCanvasColor });
        }

        var source = FindCanvasBackgroundSource(root);
        var rootElement = FindRootElementFragment(root) ?? root;

        // Determine root opacity for canvas compositing.
        // CSS Compositing §2.11: the root element's opacity applies to
        // the canvas background (both color and image).
        float rootOpacity = 1f;
        if (float.TryParse(rootElement.Style.Opacity,
                NumberStyles.Float,
                CultureInfo.InvariantCulture, out var op))
        {
            rootOpacity = Math.Clamp(op, 0f, 1f);
        }

        // CSS Masking §clip-path / Compositing §rootgroup: a `clip-path` on the document element
        // clips the root group, and the canvas background is part of it — so the background the
        // root propagated to the canvas (CSS2.1 §14.2) is clipped along with the root's own
        // painting, leaving the UA canvas backdrop showing outside the shape. Pushed outside the
        // filter layer below because clip-path applies after filter in the CSS painting order.
        // (WPT css-masking/clip-path/clip-path-document-element{,-will-change}.)
        bool canvasClipped = TryCreateCanvasClipPathItem(root, viewport, out var canvasClip);
        if (canvasClipped)
            items.Add(canvasClip);

        // CSS Filter Effects §: a `filter` on the document root (html) element applies to
        // the entire canvas background — colour and image alike — even when that background
        // was propagated up from <body> (CSS2.1 §14.2). Wrap the canvas emission in a filter
        // layer rather than only tinting the fill colour, so e.g. `filter: invert(100%)` on
        // <html> with a white <body> background renders black (WPT hidpi-invert-filter-background).
        // Prefer the root element's filter; fall back to the propagating element's own filter
        // (e.g. a filter set directly on <body>).
        string? canvasFilter = ResolveCanvasFilter(root, source ?? FindFirstBlockChild(root) ?? FindFirstVisibleChild(root));
        if (canvasFilter != null)
            items.Add(new FilterItem { Bounds = viewport, Filter = canvasFilter });

        if (source != null)
            EmitCanvasBackgroundOf(source, rootElement, viewport, items, rootOpacity, canvasBackdrop);

        if (canvasFilter != null)
            items.Add(new RestoreFilterItem { Bounds = viewport });

        if (canvasClipped)
            items.Add(new RestoreItem { Bounds = canvasClip.Bounds });

        return source;
    }

    /// <summary>
    /// Emits the background of <paramref name="source"/> as that of the canvas (CSS2.1 §14.2): it covers all of it,
    /// and its images lie where they would if <paramref name="rootElement"/> had them, whichever element they come from.
    /// Kept separate from <see cref="EmitCanvasBackground"/> so the caller can wrap the whole
    /// emission in a single root-filter layer.
    /// </summary>
    private static void EmitCanvasBackgroundOf(
        Fragment source, Fragment rootElement, RectangleF viewport, List<DisplayItem> items, float rootOpacity, BColor canvasBackdrop)
    {
        BColor color = source.Style.ActualBackgroundColor;
        var layers = BackgroundLayersOf(source);

        // The colour and the images fade as one, and images blend with nothing but the two.
        bool fades = layers.Count > 0 && rootOpacity < 1f;
        bool blends = layers.Exists(static layer => layer.Blends);
        if (fades)
            items.Add(new OpacityItem { Bounds = viewport, Opacity = rootOpacity });
        if (blends)
            items.Add(new BlendModeItem { Bounds = viewport, Mode = "normal" });

        if (color.A > 0)
        {
            if (!fades && !blends)
                color = CompositOverCanvasBackdrop(color, rootOpacity, canvasBackdrop);
            items.Add(new FillRectItem { Bounds = viewport, Color = color });
        }

        // Layout may leave a floated <body> out of the root element's height, so that no area would be left for its
        // images. They stay in its own box.
        bool isLeftOut = source.Style.Float is "left" or "right" && source.Bounds.Bottom > rootElement.Bounds.Bottom;
        var box = isLeftOut ? source : rootElement;

        float emSize = GetPositionEmSize(source.Style);
        foreach (var layer in layers)
        {
            var area = GetBackgroundPositioningAreaRect(box.Bounds, box, layer.Origin);
            EmitBackgroundLayer(layer, new RoundBox(viewport), FixedToViewport(layer, area, viewport), emSize, items);
        }

        if (blends)
            items.Add(new RestoreBlendModeItem { Bounds = viewport });
        if (fades)
            items.Add(new RestoreOpacityItem { Bounds = viewport });
    }

    /// <summary>
    /// The element whose background, its colour and its images as a unit, becomes that of the canvas
    /// (CSS2.1 §14.2): the root element if it has any, or else body. An image that cannot be loaded counts as well.
    /// <c>null</c> if neither has one to give.
    /// </summary>
    /// <remarks>
    /// Two different things stop a background from reaching the canvas, and they
    /// apply to different steps. An element that generates no
    /// principal box has no background to give (CSS Backgrounds §2.11.2), which
    /// applies at every step; containment (CSS Contain 2 §2) disables propagation
    /// <em>from body</em> only — see <see cref="HasActiveContainment"/>. The root element's own
    /// background <em>is</em> that of the canvas rather than something propagated to it (verified against
    /// Chromium: <c>html { contain: paint; background: green }</c> paints the whole canvas green).
    /// </remarks>
    private static Fragment? FindCanvasBackgroundSource(Fragment root)
    {
        if (HasBackground(root))
            return GeneratesNoBox(root, isRootElement: true) ? null : root;

        // The html element: prefer TagName-based lookup, then
        // fall back to structural heuristics for trees without tag info.
        // A display:none root generates no box, so neither it nor body has a
        // background to give the canvas. The html element is the document root,
        // so CSS Display §2.5 blockifies a display:contents value here — it does
        // not remove the root's box, and its background still propagates.
        var html = FindFragmentByTag(root, "html") ?? FindFirstBlockChild(root) ?? FindFirstVisibleChild(root);
        if (html == null || GeneratesNoBox(html, isRootElement: true))
            return null;

        if (HasBackground(html))
            return html;

        // When body has display:inline, anonymous block wrappers may
        // intervene between the html fragment and the body fragment.
        // Use a recursive tag-based search (depth-limited) to locate
        // the body regardless of box-tree restructuring.
        var body = FindFragmentByTag(html, "body") ?? FindFirstBlockChild(html) ?? FindFirstVisibleChild(html);

        // CSS Backgrounds §2.11.2: a body with no principal box has no
        // background to propagate. CSS Contain 2 §2: containment on *either*
        // html or body disables propagation from body.
        return body == null || GeneratesNoBox(body) || HasActiveContainment(html) || HasActiveContainment(body) || !HasBackground(body)
            ? null
            : body;
    }

    internal static bool HasBackground(Fragment fragment) =>
        fragment.Style.ActualBackgroundColor.A > 0 || HasBackgroundImage(fragment.Style);

    // CSS Color Adjust §2.3: the UA-defined dark canvas backdrop colour that
    // Chromium paints for a dark used color scheme (rgb(18, 18, 18)).
    private static readonly BColor DarkCanvasColor = BColor.FromArgb(255, 18, 18, 18);

    /// <summary>
    /// The document root element's computed <c>color-scheme</c> — the value the canvas is
    /// governed by. <c>root</c> may be the <c>html</c> fragment itself or a synthetic parent,
    /// so the lookup is the one <see cref="RootUsesDarkColorScheme"/> performs, named once so
    /// that the darkness test and the opacity decision cannot read different elements.
    /// </summary>
    private static string? RootColorScheme(Fragment root) =>
        (FindFragmentByTag(root, "html") ?? FindFirstBlockChild(root) ?? root).Style.ColorScheme;

    /// <summary>
    /// CSS Color Adjust §2.2–2.3: whether the document root element's used
    /// color scheme is <c>dark</c>, which makes the canvas backdrop dark.
    /// <para>
    /// The reference environment prefers a <em>light</em> color scheme
    /// (Playwright's default). The used scheme is the preferred one when the
    /// element's <c>color-scheme</c> list includes it; otherwise the first
    /// supported scheme in the list is used. So the canvas is dark exactly when
    /// the list offers <c>dark</c> but not <c>light</c>. The <c>only</c> keyword
    /// does not change this here (it forbids a UA override we do not perform).
    /// </para>
    /// </summary>
    private static bool RootUsesDarkColorScheme(Fragment root)
    {
        // color-scheme governing the canvas is the document root element's
        // (html). `root` may be the html fragment itself or a synthetic parent.
        var html = FindFragmentByTag(root, "html") ?? FindFirstBlockChild(root) ?? root;
        return UsesDarkColorScheme(html.Style.ColorScheme);
    }

    /// <summary>Whether a <c>color-scheme</c> comes to a dark one (<see cref="RootUsesDarkColorScheme"/>).</summary>
    private static bool UsesDarkColorScheme(string? scheme)
    {
        if (string.IsNullOrWhiteSpace(scheme))
            return false;

        bool hasDark = false, hasLight = false;
        foreach (var token in scheme.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            if (token.Equals("dark", StringComparison.OrdinalIgnoreCase))
                hasDark = true;
            else if (token.Equals("light", StringComparison.OrdinalIgnoreCase))
                hasLight = true;
        }

        return hasDark && !hasLight;
    }

    /// <summary>
    /// Returns <see langword="true"/> when the fragment generates no principal
    /// box, so it has no background for the canvas to take (CSS Backgrounds
    /// §2.11.2): <c>display: none</c>, or <c>display: contents</c>.
    /// <para>
    /// When <paramref name="isRootElement"/> is set, <c>display: contents</c>
    /// does <em>not</em> suppress: CSS Display §2.5 blockifies the document
    /// root element, so its box (and background) is generated as if
    /// <c>display: block</c> had been specified.
    /// </para>
    /// </summary>
    private static bool GeneratesNoBox(Fragment fragment, bool isRootElement = false)
    {
        var display = fragment.Style.Display;
        return display == "none" || (display == "contents" && !isRootElement);
    }

    /// <summary>
    /// Returns <see langword="true"/> when containment is active on the fragment.
    /// CSS Contain 2 §2: "when any containments are active on either the html or
    /// body elements, propagation of properties from the body element to the
    /// initial containing block, the viewport, or the canvas background, is
    /// disabled" — so this governs the body → canvas step only, and *any*
    /// containment does it, not just <c>paint</c>.
    /// <para>
    /// Containment is also what <c>content-visibility: hidden</c> and
    /// <c>auto</c> apply (CSS Contain 2 §4), and Chromium suppresses propagation
    /// for those too.
    /// </para>
    /// <para>
    /// Deliberately not modelled: containment does not apply to a non-atomic
    /// inline, so Chromium keeps propagating for a <c>display: inline</c> body
    /// with <c>contain: layout</c>. The box tree reports <c>&lt;body&gt;</c> as
    /// <c>block</c> whatever <c>display</c> says, so that case cannot be told
    /// apart here and a guard for it would be unreachable.
    /// </para>
    /// </summary>
    private static bool HasActiveContainment(Fragment fragment)
    {
        var style = fragment.Style;

        var contentVisibility = style.ContentVisibility;
        if (contentVisibility != null
            && (contentVisibility.Equals("hidden", StringComparison.OrdinalIgnoreCase)
                || contentVisibility.Equals("auto", StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        return ContainKeywordsActive(style.Contain);
    }

    /// <summary>
    /// Whether a computed <c>contain</c> value names at least one containment.
    /// Tokenised rather than substring-matched so <c>none</c> — and any future
    /// value that merely spells a keyword — cannot read as containment.
    /// </summary>
    private static bool ContainKeywordsActive(string? contain)
    {
        if (string.IsNullOrEmpty(contain))
            return false;

        foreach (var token in contain.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            // `strict` is size + layout + style + paint; `content` is all but size.
            if (token.Equals("size", StringComparison.OrdinalIgnoreCase)
                || token.Equals("inline-size", StringComparison.OrdinalIgnoreCase)
                || token.Equals("block-size", StringComparison.OrdinalIgnoreCase)
                || token.Equals("layout", StringComparison.OrdinalIgnoreCase)
                || token.Equals("style", StringComparison.OrdinalIgnoreCase)
                || token.Equals("paint", StringComparison.OrdinalIgnoreCase)
                || token.Equals("strict", StringComparison.OrdinalIgnoreCase)
                || token.Equals("content", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Composites a foreground color over the canvas backdrop, applying an
    /// additional opacity factor.  Uses the "source over" Porter-Duff model.
    /// <para>
    /// The backdrop is white for a light used color scheme and the UA dark canvas colour for a
    /// dark one (CSS Color Adjust §2.3) — the same fill <see cref="EmitCanvasBackground"/> lays
    /// down beneath this layer. Compositing against a fixed white regardless made a translucent
    /// root background wash out on a dark canvas: WPT
    /// css/css-color-adjust/rendering/dark-color-scheme/color-scheme-iframe-background-mismatch-alpha
    /// has <c>:root { color-scheme: dark; background-color: rgba(0, 128, 0, 0.5) }</c>, which must
    /// render dark green over rgb(18, 18, 18) but came out light green over white.
    /// </para>
    /// </summary>
    private static BColor CompositOverCanvasBackdrop(BColor fg, float opacity, BColor backdrop)
    {
        float a = (fg.A / 255f) * opacity;
        if (a >= 1f) return fg;
        if (a <= 0f) return backdrop;

        int r = (int)Math.Round(fg.R * a + backdrop.R * (1 - a));
        int g = (int)Math.Round(fg.G * a + backdrop.G * (1 - a));
        int b = (int)Math.Round(fg.B * a + backdrop.B * (1 - a));

        return BColor.FromArgb(255,
            Math.Clamp(r, 0, 255),
            Math.Clamp(g, 0, 255),
            Math.Clamp(b, 0, 255));
    }

    /// <summary>
    /// The CSS <c>filter</c> that applies to the canvas background, or <c>null</c> when none
    /// applies. The document root (html) element's filter governs the canvas — including a
    /// background propagated up from <body> — so it is preferred; a filter set directly on the
    /// propagating element (e.g. <body>) is the fallback. Only colour-matrix functions the
    /// rasterizer models are returned (see <see cref="HasSupportedFilterFunction"/>).
    /// </summary>
    private static string? ResolveCanvasFilter(Fragment root, Fragment? bgSource)
    {
        var rootElement = FindRootElementFragment(root);

        return SupportedFilterOrNull(rootElement) ?? SupportedFilterOrNull(bgSource);
    }

    /// <summary>
    /// The clip the document root element's <c>clip-path</c> imposes on the canvas background, or
    /// <c>false</c> when the root has none (or one the rasterizer does not model). Resolved against
    /// the root element's own box, which is the reference box for its <c>clip-path</c> — not the
    /// viewport, even though the background it propagates covers the whole canvas.
    /// Unlike <see cref="ResolveCanvasFilter"/> there is no fall back to the propagating element:
    /// a <c>clip-path</c> on &lt;body&gt; clips body's own rendering, and the background it hands
    /// to the canvas is no longer body's to clip.
    /// </summary>
    private static bool TryCreateCanvasClipPathItem(Fragment root, RectangleF viewport, out ClipItem clipItem)
    {
        clipItem = null!;
        var rootElement = FindRootElementFragment(root);
        return rootElement != null
            && TryCreateClipPathItem(rootElement, rootElement.Bounds, viewport, out clipItem);
    }

    /// <summary>The fragment of the document root (html) element, falling back to the outermost
    /// block when the tree is not rooted at a recognisable html element.</summary>
    private static Fragment? FindRootElementFragment(Fragment root) =>
        string.Equals(root.Style.TagName, "html", StringComparison.OrdinalIgnoreCase)
            ? root
            : FindFragmentByTag(root, "html") ?? FindFirstBlockChild(root) ?? root;

    /// <summary>Returns the fragment's <c>filter</c> value when it is non-<c>none</c> and contains
    /// at least one colour-matrix function the rasterizer applies; otherwise <c>null</c>.</summary>
    private static string? SupportedFilterOrNull(Fragment? fragment)
    {
        var filter = fragment?.Style.Filter;
        if (string.IsNullOrEmpty(filter)
            || filter.Equals("none", StringComparison.OrdinalIgnoreCase)
            || !HasSupportedFilterFunction(filter))
            return null;
        return filter;
    }
}
