using Broiler.Graphics;
using Broiler.HTML.Core;
using Broiler.HTML.Core.Entities;
using Broiler.Layout;
using Broiler.Layout.IR;
using Broiler.CSS;
using Broiler.HTML.Dom;
using Broiler.HTML.Dom.Parse;
using CommonUtils = Broiler.HTML.Core.Utils.CommonUtils;
using Broiler.HTML.Dom.Utils;
using Broiler.HTML.Orchestration.Handlers;
using Broiler.HTML.Orchestration.Parse;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.IO;
using System.Net.Http;
using System.Numerics;
using Broiler.HTML.Orchestration.IR;
using Broiler.Layout.Engine;
using Broiler.Layout.Diagnostics;
using Broiler.Graphics.Color;
using Broiler.Graphics.Adapters;
using Broiler.HTML.Core.Handlers;
using Broiler.HTML.Core.Utils;
using Broiler.Net.Http;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Broiler.HTML.Orchestration;

public sealed class HtmlContainerInt : IHtmlContainerInt, IDisposable
{
    private HTML.Core.Core.ISelectionHandler? _selectionHandler;
    private bool _isMouseDown;
    private ImageDownloader? _imageDownloader;
    private HtmlStyleSet _styleSet;
    private bool _loadComplete;
    private int _marginTop;
    private int _marginBottom;
    private int _marginLeft;
    private int _marginRight;
    private readonly IHandlerFactory _handlerFactory;
    private Broiler.Dom.DomDocument? _boundDocument;
    private ulong _boundDocumentVersion;

    /// <summary>
    /// This document's quirks-mode flag, as its parse or its binding found it, or null before either.
    /// </summary>
    /// <remarks>
    /// The layout and the cascade read the mode from thread-static state
    /// (<c>DocumentModeContext</c>, <c>CssDocumentMode</c>), and the tree caches it on its root the
    /// first time layout asks. A host that parses on one thread and lays out on another — the
    /// browser window, which parses a page off its UI thread and lays it out on it — therefore laid
    /// every page out in the mode of whatever that thread published last: the window's start page,
    /// which has no doctype, so every standards-mode page got the quirks-mode layout, and Acid1's
    /// body filled the viewport. The container keeps its own document's flag and publishes it on the
    /// thread that lays out or paints.
    /// </remarks>
    private bool? _documentQuirksMode;
    private HtmlStyleSet? _boundBaseStyleSet;

    // The base style set the last SetHtmlWithStyleSet was given, so RestyleDocument can style the same
    // document again from it: _styleSet is that set with the document's own sheets already added.
    private HtmlStyleSet? _htmlBaseStyleSet;
    private Broiler.Dom.Html.HtmlFormState _formState = new();
    private IBrowserRequestTransport? _requestTransport;
    private DocumentRequestContext? _documentContext;
    private SubresourceCache _subresourceCache = new();
    private SubresourceScope? _subresourceScope;

    // Multithreading roadmap item #14. The version counter above says "something changed";
    // this says whether any of it reached the render tree. See
    // Broiler.Layout.Engine.RenderTreeInvalidation for what it can and cannot answer, and for
    // why the type is in the main repository rather than here.
    private Broiler.Layout.Engine.RenderTreeInvalidation? _boundDocumentInvalidation;

    /// <summary>
    /// HtmlBridge Phase 4 (P4.4b): host callback mapping a nested-browsing-context container
    /// element (<c>&lt;iframe&gt;</c>/<c>&lt;object&gt;</c>/<c>&lt;frame&gt;</c>) to its
    /// referenced content <see cref="Broiler.Dom.DomDocument"/>. When set, the DOM→box builder
    /// projects the referenced document as a sub-viewport under the frame box, so a severed
    /// sub-document (no in-tree <c>#subdoc-root</c> child) still lays out and composes geometry.
    /// Null on the renderer's own parse paths.
    /// </summary>
    public Func<Broiler.Dom.DomElement, Broiler.Dom.DomDocument?>? ContentDocumentResolver { get; set; }

    /// <summary>
    /// Whether the user has visited a page, asked of each link's resolved URL so that <c>:visited</c>
    /// styles it -- in colour only, as browsers paint it. Null, as for a still render, means no link is
    /// visited. Read when the document is styled, on several threads at once: set it before <c>SetHtml</c>,
    /// or set the HTML again.
    /// </summary>
    public Func<Uri, bool>? VisitedLinkPredicate { get; set; }

    /// <summary>
    /// The fragment of the URL the document was navigated to (<c>section</c>, without the <c>#</c>), whose
    /// element is <c>:target</c>; null for none. For a document a scripting host serialized, the target it
    /// stamped (<c>data-broiler-state</c>) wins. Read when the document is styled, as
    /// <see cref="VisitedLinkPredicate"/> is.
    /// </summary>
    public string? TargetFragment { get; set; }

    /// <summary>
    /// Whether layout places anchor-positioned boxes itself -- <c>position-area</c>, <c>anchor()</c>,
    /// <c>anchor-size()</c>, <c>position-try</c>, <c>anchor-center</c>, <c>position-visibility</c> -- with the
    /// layout engine's own pass, given the document's <c>@position-try</c> rules. Off, a box with an anchor is
    /// laid out as though it had none.
    /// </summary>
    /// <remarks>
    /// A scripting host that leaves those boxes to the renderer turns it on for every layout of the page:
    /// the window does, for what it draws, its frames, and the geometry its scripts read. The host's bridge
    /// bakes only the boxes the engine's pass does not take. The switch is the engine's
    /// <c>NativeAnchorPlacement</c>, which a host cannot reach itself: it is internal to Broiler.Layout.
    /// </remarks>
    public bool PlacesAnchoredBoxes { get; set; }

    /// <summary>
    /// Whether a <c>&lt;canvas&gt;</c> shows what stands between its tags, as HTML §4.12.5 has it where no scripts run. Off by default, when
    /// it is a transparent picture of the size its attributes give, for a scripting host to draw. Read when the document is styled.
    /// </summary>
    public bool ShowsCanvasFallback { get; set; }

    private bool _selectionPaintDirty;

    /// <summary>
    /// The most recent fragment tree snapshot, built after layout or refreshed for selection paint.
    /// </summary>
    internal Fragment? LatestFragmentTree { get; private set; }

    /// <summary>The order in which <see cref="LatestFragmentTree"/> is painted.</summary>
    private PaintPlan? _paintPlan;

    private PageDrawings? _drawings;

    internal void InvalidateSelectionPaint() => _selectionPaintDirty = true;

    /// <summary>
    /// The most recent display list produced by the paint path.
    /// Populated after each <see cref="PerformPaint"/> call.
    /// </summary>
    internal DisplayList? LatestDisplayList { get; private set; }

    /// <summary>
    /// The host's network session for this container's subresources: images, <c>&lt;link&gt;</c>
    /// stylesheets and <c>@font-face</c> fonts are sent through it as requests of
    /// <see cref="DocumentContext"/>, so they carry and store the profile's cookies under Fetch's
    /// credentials and CORS rules (an element's <c>crossorigin</c> attribute applies; fonts are CORS
    /// requests with same-origin credentials).
    /// </summary>
    /// <remarks>
    /// <para>
    /// The <see cref="StylesheetLoad"/> and <see cref="ImageLoad"/> events, <c>data:</c> URLs, local
    /// files and the host's offline-subresource policy still come first; only what would go to the
    /// network goes through the transport. Loads through it bypass the shared image cache in
    /// <c>%TEMP%\HtmlRenderer</c> and use an in-memory cache of this container instead, kept across
    /// reparses and dropped when this property or <see cref="DocumentContext"/> changes. Non-2xx
    /// responses and <see cref="TransportException"/>s are load failures.
    /// </para>
    /// <para>
    /// <see langword="null"/> (the default) keeps the process-wide clients, which send no cookies and
    /// store none. With a transport but no <see cref="DocumentContext"/>, network subresources fail to
    /// load: the container never derives a document identity from <see cref="BaseUrl"/>.
    /// </para>
    /// <para>
    /// Both values are read when a render tree is built (<see cref="SetHtmlWithStyleSet"/>,
    /// <see cref="SetDocumentWithStyleSet"/> or a rebuild of the bound document); a tree keeps
    /// using the values it was built with. Its loads are cancelled when it is replaced, cleared or
    /// the container is disposed. The transport is called synchronously, from the thread that builds
    /// or lays out the tree and, unless <see cref="AvoidAsyncImagesLoading"/> is set, from thread-pool
    /// workers, so it must be thread-safe and must not depend on a synchronization context.
    /// </para>
    /// </remarks>
    public IBrowserRequestTransport? RequestTransport
    {
        get => _requestTransport;
        set
        {
            if (ReferenceEquals(_requestTransport, value))
                return;

            _requestTransport = value;
            DropSubresourceCache();
        }
    }

    /// <summary>
    /// The identity of the document this container renders, for cookie and request decisions: the
    /// client of every subresource request sent through <see cref="RequestTransport"/>. Its
    /// <see cref="DocumentRequestContext.DocumentUrl"/> is the URL whose cookies the document uses,
    /// which for about:blank and srcdoc documents is their creator's, never the base URL; the
    /// container therefore never derives it from <see cref="BaseUrl"/> or a <c>&lt;base href&gt;</c>.
    /// </summary>
    /// <remarks>
    /// Set it with <see cref="RequestTransport"/> before the document is set. A new value drops the
    /// container's subresource cache and applies from the next render tree on.
    /// </remarks>
    public DocumentRequestContext? DocumentContext
    {
        get => _documentContext;
        set
        {
            if (ReferenceEquals(_documentContext, value))
                return;

            _documentContext = value;
            DropSubresourceCache();
        }
    }

    /// <summary>
    /// The network settings, cache and cancellation of the current render tree, or
    /// <see langword="null"/> before the first tree is built. Created before the tree's stylesheets
    /// load and cancelled when the tree is torn down.
    /// </summary>
    internal SubresourceScope? SubresourceScope => _subresourceScope;

    /// <summary>The number of subresources this container keeps in memory; for tests.</summary>
    internal int CachedSubresourceCount => _subresourceCache.Count;

    // A cache is valid for one transport and one document. A tree still loading keeps the old one,
    // so what it stores after the change never reaches a later tree.
    private void DropSubresourceCache() => _subresourceCache = new SubresourceCache();

    /// <summary>
    /// Makes this container load its subresources through <paramref name="source"/>'s in-memory cache
    /// (and add to it), for a host that renders one document in several containers — the Broiler
    /// browser builds one per painted frame of a page's load window and another for the finished page.
    /// </summary>
    /// <param name="source">Another container rendering the same document.</param>
    /// <returns>
    /// True when the cache is now shared: both containers hold the same <see cref="RequestTransport"/>
    /// and the same <see cref="DocumentContext"/> object. Otherwise nothing changes, because a cache
    /// is keyed without the document and is only valid for one transport and one document.
    /// </returns>
    /// <remarks>
    /// Set <see cref="RequestTransport"/> and <see cref="DocumentContext"/> first and share before the
    /// document is set: the tree built next uses the shared cache. Changing either property later
    /// gives this container a cache of its own again. The cache lives as long as a container that
    /// uses it; disposing <paramref name="source"/> afterwards does not affect this container.
    /// </remarks>
    public bool ShareSubresourceCacheWith(HtmlContainerInt source)
    {
        ArgumentNullException.ThrowIfNull(source);

        if (_requestTransport == null || _documentContext == null ||
            !ReferenceEquals(_requestTransport, source._requestTransport) ||
            !ReferenceEquals(_documentContext, source._documentContext))
        {
            return false;
        }

        _subresourceCache = source._subresourceCache;
        return true;
    }

    internal HtmlContainerInt(IAdapter adapter, IHandlerFactory handlerFactory)
    {
        ArgumentNullException.ThrowIfNull(adapter);
        ArgumentNullException.ThrowIfNull(handlerFactory);

        Adapter = adapter;
        _handlerFactory = handlerFactory;
        _styleSet = adapter.DefaultStyleSet;
    }

    internal IAdapter Adapter { get; }

    public event EventHandler? LoadComplete;
    /// <summary>
    /// Raised when a link or submit control is clicked. Setting
    /// <see cref="HtmlLinkClickedEventArgs.Handled"/> stops the container scrolling to a
    /// same-document fragment itself; opening any other target is always the host's job.
    /// </summary>
    public event EventHandler<HtmlLinkClickedEventArgs>? LinkClicked;
    public event EventHandler<HtmlRefreshEventArgs>? Refresh;
    public event EventHandler<HtmlScrollEventArgs>? ScrollChange;
    public event EventHandler<HtmlRenderErrorEventArgs>? RenderError;
    public event EventHandler<HtmlStylesheetLoadEventArgs>? StylesheetLoad;
    public event EventHandler<HtmlImageLoadEventArgs>? ImageLoad;

    public bool AvoidGeometryAntialias { get; set; }

    public bool AvoidAsyncImagesLoading { get; set; }

    public bool AvoidImagesLateLoading { get; set; }

    /// <summary>
    /// Whether the images this container loads are read for their size alone, from their headers, and
    /// none is decoded: for a container that is laid out and never painted.
    /// </summary>
    /// <remarks>
    /// A host that asks one container for geometry and paints with another (the Broiler browser's
    /// script bridge does, for every layout question a page's scripts ask) decoded every image in both,
    /// though layout reads only an image's size. reCAPTCHA's image challenge shows one picture in all of
    /// its tiles, so the bridge's container decoded it once a tile, on the window's thread, every time
    /// a click changed the page: 0.7 to 1.5 seconds of each click on a tile. An image whose codec
    /// cannot read its size from the header, and an SVG, are still loaded whole.
    /// </remarks>
    public bool ImageSizesOnly { get; set; }

    public bool IsSelectionEnabled { get; set; } = true;

    public bool IsSelecting => _selectionHandler?.IsSelecting == true;

    public string? GetSelectedText() => _selectionHandler?.GetSelectedText();

    public bool HasSelectableTextAt(PointF location) =>
        IsSelectionEnabled && IsMouseInContainer(location) &&
        GetWordAt(OffsetByScroll(location)) is { Word: { IsImage: false, Text.Length: > 0 } };

    /// <summary>The word that shows at a point of the page.</summary>
    internal TextPoint? GetWordAt(PointF onPage) => _paintPlan?.WordAt(onPage, window: OnPage(GetPaintViewport()));

    /// <summary>The text that a point of the page stands for: the word that shows there, or the closest one that shows.</summary>
    internal TextPoint? GetTextAt(PointF onPage) => _paintPlan?.TextAt(onPage, window: OnPage(GetPaintViewport()));

    /// <summary>Whether a box is in one that is closed, so that nobody can see it.</summary>
    internal bool IsClosedAway(CssBox box) => _paintPlan?.IsClosedAway(box) == true;

    public void ClearSelectionOutside(object parent, PointF location) =>
        _selectionHandler?.ClearSelectionOutside(parent, OffsetByScroll(location));

    public bool IsContextMenuEnabled { get; set; } = true;

    public PointF ScrollOffset { get; set; }

    /// <summary>
    /// Uniform document-root viewport zoom (pinch-zoom / <c>html { zoom }</c>) applied at paint. When
    /// not 1, the paint scales page content by this factor about the surface origin, so a pinch-zoomed
    /// page renders magnified natively — instead of the bridge baking scaled CSS lengths into the DOM
    /// (Phase 5 LayoutSnapshot endgame, blocker (b) render half). Default 1 (no scale).
    /// </summary>
    public float ViewportZoom { get; set; } = 1f;

    public PointF Location { get; set; }

    /// <summary>
    /// The size of the window. If the width or the height is 0, nobody knows it, and the page gets as wide or as tall as its content.
    /// </summary>
    public SizeF MaxSize { get; set; }

    /// <summary>
    /// Optional base URL used to resolve relative <c>href</c> values in links.
    /// When set, relative paths (e.g. <c>./page.html</c>, <c>../section/index.html</c>)
    /// are resolved against this URL before navigation.
    /// </summary>
    public string? BaseUrl { get; set; }

    /// <summary>
    /// The base URL the document currently in this container resolves its relative URLs
    /// against: <see cref="BaseUrl"/> unless the document carries a <c>&lt;base href&gt;</c>
    /// (HTML §4.2.3), which replaces it. Published by the parse, which is the first point at
    /// which the <c>&lt;base&gt;</c> is known, and read by the loaders that resolve a
    /// sub-resource against something other than a box's own base URL.
    /// </summary>
    internal Uri? DocumentBaseUrl { get; set; }

    public SizeF ActualSize { get; set; }

    public SizeF PageSize { get; set; }

    /// <summary>
    /// The window as media queries see it: one whose height nobody knows has no end, so that nothing is left out or pressed
    /// together for a low one. No box gets as tall as that, though: see <see cref="EndlessWindow"/>.
    /// </summary>
    public SizeF ViewportSize
    {
        get
        {
            float w = MaxSize.Width > 0 ? Math.Min(MaxSize.Width, PageSize.Width) : PageSize.Width;
            float h = MaxSize.Height > 0 ? Math.Min(MaxSize.Height, PageSize.Height) : _heightWithoutOne ?? PageSize.Height;
            return new SizeF(w, h);
        }
    }

    /// <summary>How high a window counts as that nobody has given a height, while a page is laid out in it.</summary>
    private float? _heightWithoutOne;

    /// <summary>How wide the page has been laid out. The root box may be less wide after that.</summary>
    private float _laidOutWidth;

    /// <summary>The window of the last layout, if nobody had given it a height.</summary>
    private EndlessWindow? _endlessWindow;

    /// <summary>A page this high does not end (<see cref="PageSize"/>). Layout draws the line there as well.</summary>
    private const float ContinuousPageHeight = 90000;

    public int MarginTop
    {
        get { return _marginTop; }
        set
        {
            if (value > -1)
                _marginTop = value;
        }
    }

    public int MarginLeft
    {
        get { return _marginLeft; }
        set
        {
            if (value > -1)
                _marginLeft = value;
        }
    }

    public void SetMargins(int value)
    {
        if (value > -1)
            _marginBottom = _marginLeft = _marginTop = _marginRight = value;
    }

    internal CssBox? Root { get; private set; }

    /// <summary>
    /// Returns the canvas background propagated from the root or body box.
    /// Keeping this traversal beside the owned box tree prevents facade
    /// assemblies from depending on layout internals.
    /// </summary>
    public BColor GetRootBackgroundColor()
    {
        if (Root == null)
            return BColor.Empty;

        // Root is an anonymous wrapper; inspect it before the html/body boxes.
        var background = Root.ActualBackgroundColor;
        if (!background.IsEmpty && background.A > 0)
            return background;

        CssBox? htmlBox = null;
        foreach (var child in Root.Boxes)
        {
            if (!string.Equals(child.HtmlTag?.Name, "html", StringComparison.OrdinalIgnoreCase))
                continue;

            htmlBox = child;
            if (GeneratesNoBox(child, isRootElement: true))
                return BColor.Empty;

            // A clip-path on the document element clips the background it propagates to the
            // canvas, so there is no single flat colour to hand back: callers erase the whole
            // surface with what this returns, which would flood the clipped-away area. Report
            // "none propagated" and let PaintWalker.EmitCanvasBackground paint the background
            // inside the clip instead.
            if (ClipsCanvasBackground(child))
                return BColor.Empty;

            background = child.ActualBackgroundColor;
            if (!background.IsEmpty && background.A > 0)
                return background;
            break;
        }

        if (htmlBox == null)
            return BColor.Empty;

        foreach (var child in htmlBox.Boxes)
        {
            if (!string.Equals(child.HtmlTag?.Name, "body", StringComparison.OrdinalIgnoreCase))
                continue;

            if (SuppressesCanvasBackgroundPropagation(child, htmlBox))
                return BColor.Empty;

            background = child.ActualBackgroundColor;
            if (!background.IsEmpty && background.A > 0)
                return background;
            break;
        }

        // An inline body may be nested under anonymous block wrappers.
        if (background.IsEmpty || background.A == 0)
        {
            var bodyBox = FindBodyBox(htmlBox);
            if (bodyBox != null)
            {
                if (SuppressesCanvasBackgroundPropagation(bodyBox, htmlBox))
                    return BColor.Empty;

                background = bodyBox.ActualBackgroundColor;
                if (!background.IsEmpty && background.A > 0)
                    return background;
            }
        }

        // CSS Color Adjust §2.3: when the root's used color scheme is dark and no
        // background propagated, the default canvas backdrop is the UA dark colour
        // (rgb(18,18,18)) instead of white. Mirrors PaintWalker.EmitCanvasBackground.
        if (htmlBox != null && UsesDarkColorScheme(htmlBox.ColorScheme))
            return CanvasDarkBackdrop;

        return BColor.Empty;
    }

    /// <summary>
    /// The computed <c>color-scheme</c> of the document's root element, or <c>null</c> when there
    /// is no root box. A frame's canvas opacity is decided by comparing this with the embedding
    /// element's (CSS Color Adjust §2.4, Broiler.Layout.Engine.EmbeddedCanvas), and the caller
    /// rasterising the frame has no other way to reach it.
    /// </summary>
    public string? GetRootColorScheme()
    {
        if (Root == null)
            return null;

        foreach (var child in Root.Boxes)
        {
            if (string.Equals(child.HtmlTag?.Name, "html", StringComparison.OrdinalIgnoreCase))
                return child.ColorScheme;
        }

        return null;
    }

    // CSS Color Adjust §2.3: the UA dark canvas backdrop colour Chromium paints
    // for a dark used color scheme.
    private static readonly BColor CanvasDarkBackdrop = BColor.FromArgb(255, 18, 18, 18);

    /// <summary>
    /// CSS Color Adjust §2.2–2.3: whether a <c>color-scheme</c> value resolves to
    /// a dark used scheme against the reference environment's light preference —
    /// i.e. the list offers <c>dark</c> but not <c>light</c> (a matching preferred
    /// scheme, when present, wins). The <c>only</c> keyword does not change this.
    /// </summary>
    private static bool UsesDarkColorScheme(string? colorScheme)
    {
        if (string.IsNullOrWhiteSpace(colorScheme))
            return false;

        bool hasDark = false, hasLight = false;
        foreach (var token in colorScheme.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            if (token.Equals("dark", StringComparison.OrdinalIgnoreCase))
                hasDark = true;
            else if (token.Equals("light", StringComparison.OrdinalIgnoreCase))
                hasLight = true;
        }

        return hasDark && !hasLight;
    }

    private static CssBox? FindBodyBox(CssBox parent, int depth = 0)
    {
        if (depth > 3)
            return null;

        foreach (var child in parent.Boxes)
        {
            if (string.Equals(child.HtmlTag?.Name, "body", StringComparison.OrdinalIgnoreCase))
                return child;

            if (child.HtmlTag == null && FindBodyBox(child, depth + 1) is { } nestedBody)
                return nestedBody;
        }

        return null;
    }

    /// <summary>
    /// Whether the box's <c>clip-path</c> is one the paint walker actually clips to, which is
    /// what makes the canvas background non-uniform. Deliberately limited to the shapes
    /// <c>PaintWalker.TryCreateClipPathItem</c> models: a shape it ignores leaves the background
    /// covering the whole canvas, and reporting it as clipped here would blank it out instead.
    /// </summary>
    private static bool ClipsCanvasBackground(CssBox box)
    {
        var clipPath = box.ClipPath?.TrimStart();
        if (string.IsNullOrEmpty(clipPath))
            return false;

        foreach (var shape in ClipPathShapesThatClip)
        {
            if (clipPath.StartsWith(shape, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static readonly string[] ClipPathShapesThatClip =
        ["inset(", "polygon(", "circle(", "ellipse("];

    /// <summary>
    /// Whether the box generates no principal box, so it has no background for the canvas to
    /// take (CSS Backgrounds §2.11.2). CSS Display §2.5: the document root element is
    /// blockified, so a display:contents value there still generates a box whose background
    /// propagates to the canvas — only non-root elements are box-suppressed by it.
    /// </summary>
    private static bool GeneratesNoBox(CssBox box, bool isRootElement = false)
    {
        if (string.Equals(box.Display, "none", StringComparison.OrdinalIgnoreCase))
            return true;

        return !isRootElement &&
               string.Equals(box.Display, "contents", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Whether the body box's background is held back from the canvas. Mirrors
    /// <c>PaintWalker.FindCanvasBackgroundAndImage</c>: a body with no principal box has
    /// nothing to give, and CSS Contain 2 §2 disables propagation from body when any
    /// containment is active on <em>either</em> the body or the html element.
    /// </summary>
    private static bool SuppressesCanvasBackgroundPropagation(CssBox body, CssBox? htmlBox)
    {
        return GeneratesNoBox(body)
            || HasActiveContainment(body)
            || (htmlBox != null && HasActiveContainment(htmlBox));
    }

    /// <summary>
    /// Whether containment is active on the box — the <c>contain</c> property naming any
    /// containment, or the <c>content-visibility</c> values that apply it (CSS Contain 2 §4).
    /// Mirrors <c>PaintWalker.HasActiveContainment</c>, including what it leaves out: the
    /// non-atomic-inline exemption is unreachable because the box tree reports
    /// <c>&lt;body&gt;</c> as <c>block</c> whatever <c>display</c> says.
    /// </summary>
    private static bool HasActiveContainment(CssBox box)
    {
        var contentVisibility = box.ContentVisibility;
        if (string.Equals(contentVisibility, "hidden", StringComparison.OrdinalIgnoreCase)
            || string.Equals(contentVisibility, "auto", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var contain = box.Contain;
        if (string.IsNullOrEmpty(contain))
            return false;

        foreach (var token in contain.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            // `strict` is size + layout + style + paint; `content` is all but size.
            if (string.Equals(token, "size", StringComparison.OrdinalIgnoreCase)
                || string.Equals(token, "inline-size", StringComparison.OrdinalIgnoreCase)
                || string.Equals(token, "block-size", StringComparison.OrdinalIgnoreCase)
                || string.Equals(token, "layout", StringComparison.OrdinalIgnoreCase)
                || string.Equals(token, "style", StringComparison.OrdinalIgnoreCase)
                || string.Equals(token, "paint", StringComparison.OrdinalIgnoreCase)
                || string.Equals(token, "strict", StringComparison.OrdinalIgnoreCase)
                || string.Equals(token, "content", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
    internal BColor SelectionForeColor { get; set; }
    internal BColor SelectionBackColor { get; set; }

    internal BColor ParseCssColor(string value)
    {
        if (CssValueParser.TryParseColor(value, out var color))
            return BColor.FromArgb(color.Alpha, color.Red, color.Green, color.Blue);

        // An empty/whitespace value reaches here when a color property resolves to
        // nothing (e.g. a `var()` reference with no fallback that substitutes to the
        // empty string). RAdapter.GetColor rejects empty input with an
        // ArgumentException, which aborts rendering for the whole document
        // (RenderingError, signature RAdapter.GetColor). Treat it as an unresolved
        // color, mirroring the static PaintWalker.ParseCssColor guard.
        if (string.IsNullOrWhiteSpace(value))
            return BColor.Empty;

        return Adapter.GetColor(value);
    }

    public void SetHtmlWithStyleSet(string htmlSource, HtmlStyleSet? baseStyleSet = null, string? baseUrl = null)
    {
        Clear();
        _boundDocument = null;
        _documentQuirksMode = null;
        _htmlBaseStyleSet = baseStyleSet;

        if (baseUrl != null)
            BaseUrl = baseUrl;

        if (string.IsNullOrEmpty(htmlSource))
            return;

        // Publish this document's quirks mode, the way the HtmlBridge DOM path
        // already does at DomBridge.HtmlParsing.cs. Leaving it unwritten here was
        // harmless only for as long as one thread renders one document at a time:
        // the flag is [ThreadStatic], so a pooled thread that last rendered a
        // quirks document through the DOM path carries that `true` into this
        // standards-mode render — which is a wrong render, not a crash, and looks
        // like a layout bug rather than a threading one. That is the residual
        // recorded in docs/architecture/multithreading-static-state.md, and it has
        // to close before a render-path worker pool exists rather than after. The mode is
        // Broiler.Dom.Html's, read with the tokenizer and initial-insertion-mode rule its tree
        // builder applies, so it is the mode the DOM path's parse gives the same markup.
        _documentQuirksMode = Broiler.Dom.Html.HtmlDocumentQueries.IsQuirksMode(htmlSource);
        EstablishDocumentMode();

        var baseUri = new Uri(baseUrl ?? "/", UriKind.RelativeOrAbsolute);
        LayoutTreeBuilder builder = new(new StylesheetLoadHandler(this));
        InitialiseRoot(
            baseStyleSet,
            baseUrl,
            (ref styleSet) => builder.BuildLayoutTree(htmlSource, this, ref styleSet, baseUri));
    }

    /// <summary>
    /// Binds a parsed document. Its doctype says whether it is in quirks mode, as that of the markup does in
    /// <see cref="SetHtmlWithStyleSet"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// It used to take over the mode that the thread had published last. Every caller had to publish the mode of its document
    /// first, and where one did not, the document was laid out in the mode of another page.
    /// </para>
    /// <para>
    /// The document of an <c>iframe srcdoc</c> is never in quirks mode (HTML §13.2.6.4.1), which cannot be told from it here. If it
    /// has no doctype, the caller has to give it a <c>&lt;!DOCTYPE html&gt;</c>.
    /// </para>
    /// </remarks>
    public void SetDocumentWithStyleSet(Broiler.Dom.DomDocument document, HtmlStyleSet? baseStyleSet = null, string? baseUrl = null)
    {
        ArgumentNullException.ThrowIfNull(document);

        Clear();
        _boundDocument = document;
        _boundDocumentVersion = document.Version;
        _boundBaseStyleSet = baseStyleSet;
        _boundDocumentInvalidation = new Broiler.Layout.Engine.RenderTreeInvalidation(document);

        if (baseUrl != null)
            BaseUrl = baseUrl;

        // Kept, so a rebuild or a layout on another thread uses it too.
        _documentQuirksMode = SelectsQuirksMode(document);
        EstablishDocumentMode();

        BuildBoundDocument();
    }

    /// <summary>
    /// Styles the document again as it is now, without parsing it again -- after a change of what
    /// <see cref="TargetFragment"/> or <see cref="VisitedLinkPredicate"/> answers, which only a cascade
    /// reads. A value the user typed into a field stays, since <see cref="FormState"/> keeps it.
    /// </summary>
    /// <remarks>
    /// A document set as HTML is bound from then on (<see cref="SetDocumentWithStyleSet"/>), with the base
    /// style set it was given; its own style sheets are collected from it again.
    /// </remarks>
    public void RestyleDocument()
    {
        // Another document can have been laid out on this thread since, in a mode of its own.
        EstablishDocumentMode();

        if (_boundDocument is not null)
        {
            BuildBoundDocument();
            return;
        }

        if (Root is not null && Parse.SharedRendererCascade.FindCanonicalDocument(Root) is { } document)
            SetDocumentWithStyleSet(document, _htmlBaseStyleSet, BaseUrl);
    }

    /// <summary>
    /// Publishes this document's mode on the calling thread, to the layout
    /// (<c>DocumentModeContext</c>) and to the cascade (<c>CssDocumentMode</c>), which both read it
    /// from thread-static state. Called where the document is parsed, bound or styled again, and
    /// before every layout and paint, which may run on another thread.
    /// </summary>
    private void EstablishDocumentMode()
    {
        if (_documentQuirksMode is not { } quirksMode)
            return;

        Layout.DocumentModeContext.CurrentQuirksMode = quirksMode;
        PublishCssDocumentMode(quirksMode);
    }

    /// <summary>
    /// True when the document was parsed in quirks mode - no doctype, or a legacy one. A host that
    /// serializes the document to lay it out again elsewhere (<see cref="GetHtml"/> writes no
    /// doctype) reads this to keep the copy in the same mode.
    /// </summary>
    public bool IsQuirksMode => _documentQuirksMode ?? false;

    /// <summary>
    /// Whether a parsed document is in quirks mode: it has no doctype, or one that selects it. For the markup of the document,
    /// <c>HtmlDocumentQueries.IsQuirksMode</c> says the same.
    /// </summary>
    private static bool SelectsQuirksMode(Broiler.Dom.DomDocument document) =>
        document.DocumentType is not { } doctype
        || Broiler.Dom.Html.HtmlDocumentQueries.IsQuirksDoctype(doctype.Name, doctype.PublicId, doctype.SystemId);

    /// <summary>
    /// Mirrors this document's quirks-mode flag into <see cref="Broiler.CSS.CssDocumentMode"/>,
    /// which the cascade reads for the quirks-only value relaxations (the unitless-length
    /// quirk, https://quirks.spec.whatwg.org/#the-unitless-length-quirk).
    /// </summary>
    /// <param name="quirksMode">The flag.</param>
    /// <remarks>
    /// The flag's canonical home is <c>Broiler.Layout.DocumentModeContext</c>, but the cascade
    /// lives in Broiler.CSS.Dom, which cannot reference Broiler.Layout — the dependency runs the
    /// other way. Mirroring here rather than from <c>DocumentModeContext</c>'s own setter keeps
    /// the type Broiler.CSS owns out of the main repository, which has to build against the
    /// pinned submodule pointers.
    /// </remarks>
    private static void PublishCssDocumentMode(bool quirksMode) =>
        Broiler.CSS.CssDocumentMode.QuirksMode = quirksMode;

    private delegate CssBox CssTreeFactory(ref HtmlStyleSet styleSet);

    private void InitialiseRoot(
        HtmlStyleSet? baseStyleSet,
        string? baseUrl,
        CssTreeFactory createTree)
    {
        _loadComplete = false;
        _endlessWindow = null;

        // Before the tree, whose parse loads the link sheets: every load of this tree, fonts and
        // images included, uses the transport and document the container holds now.
        _subresourceScope?.Cancel();
        _subresourceScope = new SubresourceScope(_requestTransport, _documentContext, _subresourceCache);

        _styleSet = baseStyleSet ?? Adapter.DefaultStyleSet;
        Root = createTree(ref _styleSet);

        if (Root == null)
            return;

        // Load @font-face fonts before layout so custom families are available.
        LoadFontFacesFromStyleSet(baseUrl);

        // Resolve font-variant-alternates + @font-feature-values + @font-face
        // feature defaults into each box's effective font-feature-settings.
        ResolveFontFeatureValues(Root);

        _selectionHandler = _handlerFactory.CreateSelectionHandler(Root);
        _imageDownloader = new ImageDownloader(_subresourceScope);
    }

    private void BuildBoundDocument()
    {
        var document = _boundDocument;
        if (document == null)
            return;

        DisposeRenderTree();
        var baseUri = new Uri(BaseUrl ?? "/", UriKind.RelativeOrAbsolute);
        LayoutTreeBuilder builder = new(new StylesheetLoadHandler(this));
        InitialiseRoot(
            _boundBaseStyleSet,
            BaseUrl,
            (ref styleSet) => builder.BuildLayoutTree(document, this, ref styleSet, baseUri));
        _boundDocumentVersion = document.Version;
        _boundDocumentInvalidation?.MarkRebuilt(BuildCascadeDependencies());
    }

    // Item #14, second half. The tree just built cascaded these sheets, so this is what a
    // mutation arriving before the next build has to be judged against: an attribute no selector
    // filters on and no attr() reads cannot have changed what it shows. The set is rebuilt here
    // rather than cached because _styleSet is not final until BuildLayoutTree returns — <style>
    // elements and @import are appended to it during the parse — and because a scan of the sheets
    // is nothing against the rebuild it is attached to.
    private Broiler.CSS.Dom.CascadeInvalidationSet BuildCascadeDependencies() =>
        Broiler.CSS.Dom.CascadeInvalidationSet.Build(
            [_styleSet?.UserAgentStyleSheet, _styleSet?.AuthorStyleSheet]);

    private void EnsureBoundDocumentCurrent()
    {
        if (_boundDocument == null || _boundDocumentVersion == _boundDocument.Version)
            return;

        // Item #14: the rebuild below is 60-97% of what a relayout costs, so it is worth asking
        // whether the mutations that moved the version could have changed anything this tree
        // shows. A ledger that cannot account for every bump answers "rebuild", which is the
        // behaviour that was here before it existed. The check and the ledger's own bookkeeping
        // are one call so a mutation cannot arrive between them and be marked read unseen.
        if (_boundDocumentInvalidation != null && _boundDocumentInvalidation.TrySkipRebuild())
        {
            _boundDocumentVersion = _boundDocument.Version;
            return;
        }

        BuildBoundDocument();
    }

    /// <summary>
    /// Iterates shared-model <c>@font-face</c> rules and
    /// loads each font (TrueType/OpenType or WOFF) via the platform adapter.
    /// <c>src</c> URLs are resolved against <paramref name="baseUrl"/> and may be
    /// local files, <c>data:</c> URLs or HTTP(S) resources (e.g. the WPT server serves
    /// fonts over http); remote sources are fetched with a short timeout.
    /// </summary>
    /// <remarks>A source that cannot be loaded, whatever is wrong with it, leaves its family to fall back.</remarks>
    private void LoadFontFacesFromStyleSet(string? baseUrl)
    {
        var fontFaces = RendererStyleQueries.GetFontFaces(_styleSet.StyleSheet);
        if (fontFaces.Count == 0)
            return;

        var scope = _subresourceScope;
        var pendingRemote = new List<(Uri Uri, string Family)>();
        var pendingLegacyRemote = new List<(Uri Uri, string Family)>();

        foreach (var face in fontFaces)
        {
            if (string.IsNullOrEmpty(face.Source) || string.IsNullOrEmpty(face.Family))
                continue;

            var src = face.Source.Trim('\'', '"');

            // Carries the font itself, so there is nothing to resolve or fetch: neither a path nor a request.
            if (IsDataUrl(src, out string? dataUrl))
            {
                if (DecodeFontDataUrl(dataUrl) is { } embedded)
                    RegisterRemoteFont(embedded, face.Family);
                continue;
            }

            // Not even probed for a web page: on Windows a protocol-relative src (//host/share/f.woff2)
            // is a rooted path, and asking whether it exists opens an SMB session to that host.
            if (scope is not { AllowsLocalFiles: false } && TryLoadLocalFont(src, baseUrl, face.Family))
                continue;

            // Remote source: resolve to an absolute HTTP(S) URL and queue it.
            if (scope is { UsesTransport: true })
            {
                if (TryResolveDocumentFontUrl(src, scope, out Uri? documentFontUri))
                    pendingRemote.Add((documentFontUri, face.Family));
            }
            else if (TryResolveHttpFontUrl(src, baseUrl, out Uri? fontUri))
            {
                pendingLegacyRemote.Add((fontUri, face.Family));
            }
        }

        if (pendingRemote.Count != 0 && scope is not null)
        {
            if (pendingRemote.Count == 1)
            {
                TryLoadRemoteFont(scope, pendingRemote[0].Uri, pendingRemote[0].Family);
            }
            else
            {
                var tasks = pendingRemote.Select(item => LoadRemoteFontBytesAsync(scope, item.Uri)).ToArray();
                try { Task.WaitAll(tasks); } catch { /* individual failures handled in LoadRemoteFontBytesAsync */ }
                for (var i = 0; i < tasks.Length; i++)
                {
                    if (tasks[i].IsCompletedSuccessfully && tasks[i].Result is { } bytes)
                        RegisterRemoteFont(bytes, pendingRemote[i].Family);
                }
            }
        }

        if (pendingLegacyRemote.Count != 0)
        {
            var token = scope?.Token ?? CancellationToken.None;
            if (pendingLegacyRemote.Count == 1)
            {
                TryLoadRemoteFont(pendingLegacyRemote[0].Uri, pendingLegacyRemote[0].Family, token);
            }
            else
            {
                var tasks = pendingLegacyRemote.Select(item => SharedFontHttpClient.GetByteArrayAsync(item.Uri, token)).ToArray();
                try { Task.WaitAll(tasks); } catch { }
                for (var i = 0; i < tasks.Length; i++)
                {
                    if (tasks[i].IsCompletedSuccessfully && tasks[i].Result is { } bytes)
                        RegisterRemoteFont(bytes, pendingLegacyRemote[i].Family);
                }
            }
        }
    }

    /// <summary>
    /// Whether an <c>@font-face</c> source is a <c>data:</c> URL, and that URL. The source is the text of the
    /// sheet, so a URL whose punctuation is escaped (<c>url(data:font/woff2\;base64\,…)</c>) is unescaped first.
    /// </summary>
    private static bool IsDataUrl(string src, [NotNullWhen(true)] out string? dataUrl)
    {
        dataUrl = src.Contains('\\') ? RendererStyleQueries.UnescapeIdentifier(src) : src;

        // The URL parser drops leading C0 controls and spaces, as DataUrl does.
        int start = 0;
        while (start < dataUrl.Length && dataUrl[start] <= ' ')
            start++;

        if (dataUrl.AsSpan(start).StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            return true;

        dataUrl = null;
        return false;
    }

    /// <summary>
    /// The font a <c>data:</c> URL carries, or <see langword="null"/> when the URL does not decode as a
    /// browser decodes it (<see cref="DataUrl"/>) or carries more than a font may have. The declared type
    /// is not looked at: browsers do not either, and fonts are embedded under many.
    /// </summary>
    private static byte[]? DecodeFontDataUrl(string url) =>
        DataUrl.TryParse(url, out var dataUrl) && dataUrl.Body.Length <= MaxFontBytes ? dataUrl.Body.ToArray() : null;

    /// <summary>
    /// Loads an <c>@font-face</c> source from the file it names, if there is one: <see langword="false"/>
    /// when there is not, and the source may still be a URL.
    /// </summary>
    private bool TryLoadLocalFont(string src, string? baseUrl, string family)
    {
        string? path;
        try
        {
            path = ResolveLocalFontPath(src, baseUrl);
        }
        catch
        {
            // Not a path at all: too long for one (Windows), or with characters none has.
            return false;
        }

        if (string.IsNullOrEmpty(path))
            return false;

        try
        {
            Adapter.LoadFontFromFile(path, family);
        }
        catch
        {
            // Unreadable, or not a font → leave the family unresolved (falls back).
        }

        return true;
    }

    /// <summary>
    /// Resolves a remote font <paramref name="src"/> for a load through the host's transport against
    /// the document's base URL: its <c>&lt;base href&gt;</c> when it has one (HTML §4.2.3), otherwise
    /// the URL the embedder gave the document (<see cref="BaseUrl"/>), otherwise the URL of
    /// <see cref="DocumentContext"/>. Sources in external sheets are already absolute: the sheet's
    /// <c>url()</c> references were rebased on its final URL when it loaded.
    /// </summary>
    private bool TryResolveDocumentFontUrl(string src, SubresourceScope scope, [NotNullWhen(true)] out Uri? fontUri)
    {
        fontUri = null;

        // Only a src with a real scheme is absolute: on Unix "/font.woff" parses as file:///font.woff.
        if (Uri.TryCreate(src, UriKind.Absolute, out var absolute) && absolute.Scheme != Uri.UriSchemeFile)
        {
            if (!IsHttp(absolute))
                return false;

            fontUri = absolute;
            return true;
        }

        Uri? documentBase = DocumentBaseUrl is { IsAbsoluteUri: true } baseElementUrl
            ? baseElementUrl
            : !string.IsNullOrEmpty(BaseUrl) && Uri.TryCreate(BaseUrl, UriKind.Absolute, out var embedderUrl)
                ? embedderUrl
                : scope.Document?.DocumentUrl;

        if (documentBase != null && Uri.TryCreate(documentBase, src, out var combined) && IsHttp(combined))
        {
            fontUri = combined;
            return true;
        }

        return false;
    }

    private static bool TryResolveHttpFontUrl(string src, string? baseUrl, [NotNullWhen(true)] out Uri? fontUri)
    {
        fontUri = null;
        if (Uri.TryCreate(src, UriKind.Absolute, out var abs) && IsHttp(abs))
        {
            fontUri = abs;
            return true;
        }

        if (!string.IsNullOrEmpty(baseUrl)
            && Uri.TryCreate(baseUrl, UriKind.Absolute, out var baseUri) && IsHttp(baseUri)
            && Uri.TryCreate(baseUri, src, out var combined) && IsHttp(combined))
        {
            fontUri = combined;
            return true;
        }

        return false;
    }

    private static bool IsHttp(Uri uri) =>
        uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps;

    // One pool for the process, not one per @font-face.  An HttpClient *is* a connection pool,
    // and the `using` this used to sit behind disposed it the moment the font bytes arrived —
    // closing the keep-alive connection the font had just come in on while the pool still had a
    // zero-byte read-ahead armed on it.  That read then fails with
    // SocketError.OperationAborted, surfacing as `IOException: Unable to read data from the
    // transport connection` on a thread-pool thread with none of our frames in it.  A page
    // declaring several remote faces built and tore down one pool each, so it also reconnected
    // to a host the previous face had finished talking to a moment earlier.  Same rule, and the
    // same reason, as BrowserApp.PageHttpClient, ImageDownloader and StylesheetLoadHandler.
    //
    // Never disposed: it is owned by the process and outlives every container.
    //
    // Identified: a host that refuses an unidentified request refuses the font file too.
    //
    // Used only when the host supplies no transport, and without cookies (see LegacySubresourceClient).
    private static readonly HttpClient SharedFontHttpClient = LegacySubresourceClient.Create(TimeSpan.FromSeconds(10));

    // The same ten seconds for a font loaded through the host's transport.
    private static readonly TimeSpan FontTransportBudget = SharedFontHttpClient.Timeout;

    // A bound on a font body held in memory; large CJK faces stay well below it.
    private const long MaxFontBytes = 64L * 1024 * 1024;

    private void TryLoadRemoteFont(Uri fontUri, string family, CancellationToken cancellationToken)
    {
        byte[] bytes;
        try
        {
            bytes = SharedFontHttpClient.GetByteArrayAsync(fontUri, cancellationToken).GetAwaiter().GetResult();
        }
        catch
        {
            // Network failure → leave the family unresolved (falls back).
            return;
        }

        RegisterRemoteFont(bytes, family);
    }

    /// <summary>
    /// Loads an <c>@font-face</c> source through the host's transport. CSS Fonts fetches fonts as CORS
    /// requests with same-origin credentials, so a cross-origin font needs
    /// <c>Access-Control-Allow-Origin</c> and never carries or stores cookies.
    /// </summary>
    private void TryLoadRemoteFont(SubresourceScope scope, Uri fontUri, string family)
    {
        byte[] bytes;
        try
        {
            bytes = scope.Fetch(fontUri, RequestDestination.Font, CorsSetting.None, FontTransportBudget, MaxFontBytes).Body;
        }
        catch
        {
            // Network, CORS or status failure, or a torn-down tree → leave the family unresolved (falls back).
            return;
        }

        RegisterRemoteFont(bytes, family);
    }

    private static async Task<byte[]?> LoadRemoteFontBytesAsync(SubresourceScope scope, Uri fontUri)
    {
        try
        {
            var response = await scope.FetchAsync(fontUri, RequestDestination.Font, CorsSetting.None, FontTransportBudget, MaxFontBytes).ConfigureAwait(false);
            return response.Body;
        }
        catch
        {
            return null;
        }
    }

    private void RegisterRemoteFont(byte[] bytes, string family)
    {
        if (bytes == null || bytes.Length == 0)
            return;

        string? tempPath = null;
        try
        {
            // The adapter parses fonts from a file path; stage the downloaded
            // or embedded bytes in a temp file (TrueTypeFont/WOFF decoding handles the rest).
            tempPath = Path.Combine(Path.GetTempPath(), "broiler-font-" + Guid.NewGuid().ToString("N") + ".bin");
            File.WriteAllBytes(tempPath, bytes);
            Adapter.LoadFontFromFile(tempPath, family);
        }
        catch
        {
            // Parse failure → leave the family unresolved (falls back).
        }
        finally
        {
            try { if (tempPath != null) File.Delete(tempPath); }
            catch { /* best-effort cleanup */ }
        }
    }

    /// <summary>
    /// Resolves a font <paramref name="src"/> path against the document
    /// <paramref name="baseUrl"/>.  Returns an absolute file system path,
    /// or <c>null</c> if there is no such file.  Throws for a source that is no
    /// path, such as one longer than Windows allows.
    /// </summary>
    private static string? ResolveLocalFontPath(string src, string? baseUrl)
    {
        // Already absolute file path
        if (Path.IsPathRooted(src) && File.Exists(src))
            return src;

        // Resolve against base URL (file-based)
        if (!string.IsNullOrEmpty(baseUrl))
        {
            // Try as file URI
            if (Uri.TryCreate(baseUrl, UriKind.Absolute, out var baseUri) && baseUri.IsFile)
            {
                string? dir = Path.GetDirectoryName(baseUri.LocalPath);
                if (!string.IsNullOrEmpty(dir))
                {
                    string combined = Path.GetFullPath(Path.Combine(dir, src));
                    if (File.Exists(combined))
                        return combined;
                }
            }

            // Try as plain file system path
            string? baseDir = Path.GetDirectoryName(baseUrl);
            if (!string.IsNullOrEmpty(baseDir))
            {
                string combined = Path.GetFullPath(Path.Combine(baseDir, src));
                if (File.Exists(combined))
                    return combined;
            }
        }

        return null;
    }

    /// <summary>
    /// Walks the box tree resolving CSS <c>font-variant-alternates</c> and
    /// <c>@font-face</c> feature defaults into each box's effective
    /// <c>font-feature-settings</c> (normalised to the enabled feature tags),
    /// using <c>@font-feature-values</c> for named feature values.
    /// </summary>
    private void ResolveFontFeatureValues(CssBox box)
    {
        if (box == null)
            return;

        ResolveBoxFontFeatures(box);
        foreach (var child in box.Boxes)
            ResolveFontFeatureValues(child);
    }

    private void ResolveBoxFontFeatures(CssBox box)
    {
        string? fva = box.FontVariantAlternates;
        bool hasAlternates = !string.IsNullOrWhiteSpace(fva) && fva.Trim() != "normal";

        // The first (specified) family the element uses, unescaped for matching.
        string family = box.FontFamily ?? string.Empty;
        int comma = family.IndexOf(',');
        if (comma >= 0)
            family = family[..comma];
        family = RendererStyleQueries.UnescapeIdentifier(family.Trim().Trim('"', '\''));

        // @font-face feature defaults declared for this family.
        string? faceFeatures = null;
        foreach (var face in RendererStyleQueries.GetFontFaces(_styleSet.StyleSheet))
                if (!string.IsNullOrEmpty(face.FeatureSettings)
                    && string.Equals(face.Family, family, StringComparison.OrdinalIgnoreCase))
                    faceFeatures = face.FeatureSettings;

        if (faceFeatures == null && !hasAlternates)
            return; // nothing to merge — keep the element's own font-feature-settings

        var enabled = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        ApplyFeatureSettings(enabled, faceFeatures);
        ApplyFeatureSettings(enabled, box.FontFeatureSettings);
        if (hasAlternates)
            ApplyFontVariantAlternates(enabled, fva!, family);

        var sb = new System.Text.StringBuilder();
        foreach (var kv in enabled)
        {
            if (!kv.Value)
                continue;
            if (sb.Length > 0)
                sb.Append(", ");
            sb.Append('"').Append(kv.Key).Append('"');
        }
        box.FontFeatureSettings = sb.Length > 0 ? sb.ToString() : null;
    }

    private static void ApplyFeatureSettings(Dictionary<string, bool> enabled, string? settings)
    {
        if (string.IsNullOrWhiteSpace(settings) || settings.Trim() == "normal")
            return;

        foreach (var part in settings.Split(','))
        {
            var item = part.Trim();
            if (item.Length == 0)
                continue;

            string tag, flag;
            int q = item.IndexOf('"');
            int qa = item.IndexOf('\'');
            char quote = q >= 0 ? '"' : (qa >= 0 ? '\'' : '\0');
            if (quote != '\0')
            {
                int st = item.IndexOf(quote);
                int en = item.IndexOf(quote, st + 1);
                if (en <= st)
                    continue;
                tag = item.Substring(st + 1, en - st - 1).Trim();
                flag = item.Substring(en + 1).Trim();
            }
            else
            {
                var sp = item.Split([' ', '\t'], 2, StringSplitOptions.RemoveEmptyEntries);
                tag = sp[0];
                flag = sp.Length > 1 ? sp[1].Trim() : string.Empty;
            }

            if (tag.Length != 4)
                continue;
            bool on = flag.Length == 0
                || flag.Equals("on", StringComparison.OrdinalIgnoreCase)
                || flag == "1"
                || (int.TryParse(flag, out int v) && v != 0);
            enabled[tag] = on; // later declarations win (incl. turning off)
        }
    }

    private void ApplyFontVariantAlternates(Dictionary<string, bool> enabled, string value, string family)
    {
        var featureValues = RendererStyleQueries.GetFontFeatureValues(_styleSet.StyleSheet);
        if (!featureValues.TryGetValue(family, out var typeMap))
            return;

        int i = 0;
        while (i < value.Length)
        {
            int open = value.IndexOf('(', i);
            if (open < 0)
                break;
            int close = value.IndexOf(')', open);
            if (close < 0)
                break;

            int s = open - 1;
            while (s >= 0 && (char.IsLetterOrDigit(value[s]) || value[s] == '-'))
                s--;
            string func = value.Substring(s + 1, open - s - 1).Trim().ToLowerInvariant();
            string args = value.Substring(open + 1, close - open - 1);
            i = close + 1;

            // Map the functional notation to its @font-feature-values type and
            // the OpenType feature-tag prefix (ssNN for styleset, cvNN for
            // character-variant).  Other notations are not yet applied.
            string typeKey;
            string prefix;
            switch (func)
            {
                case "styleset": typeKey = "styleset"; prefix = "ss"; break;
                case "character-variant": typeKey = "character-variant"; prefix = "cv"; break;
                default: continue;
            }

            if (!typeMap.TryGetValue(typeKey, out var nameMap))
                continue;

            foreach (var rawName in args.Split(','))
            {
                string name = RendererStyleQueries.UnescapeIdentifier(rawName.Trim());
                if (name.Length == 0)
                    continue;
                // Value names are case-sensitive (nameMap uses ordinal comparison).
                if (nameMap.TryGetValue(name, out var values))
                    foreach (int v in values)
                        enabled[prefix + v.ToString("00")] = true;
            }
        }
    }

    public void Clear()
    {
        DocumentBaseUrl = null;
        _boundDocument = null;
        _boundBaseStyleSet = null;
        _boundDocumentInvalidation?.Dispose();
        _boundDocumentInvalidation = null;
        DisposeRenderTree();
    }

    private void DisposeRenderTree()
    {
        // Whether or not the tree got built: a parse that failed may have left loads in flight.
        CancelSubresourceLoads();
        _selectionPaintDirty = false;

        if (Root == null)
            return;

        Root.Dispose();
        Root = null;
        _paintPlan?.ReleaseBoxes();

        _selectionHandler?.Dispose();
        _selectionHandler = null;

        _imageDownloader?.Dispose();
        _imageDownloader = null;

    }

    /// <summary>
    /// Stops every load the current render tree started; the next tree gets a scope of its own.
    /// </summary>
    private void CancelSubresourceLoads()
    {
        _subresourceScope?.Cancel();
        _subresourceScope = null;
    }

    public string GetHtml(HtmlGenerationStyle styleGen = HtmlGenerationStyle.Inline)
    {
        EnsureBoundDocumentCurrent();
        return DomUtils.GenerateHtml(Root, styleGen);
    }

    public string? GetAttributeAt(PointF location, string attribute)
    {
        ArgumentNullException.ThrowIfNull(attribute);

        var cssBox = DomUtils.GetCssBox(Root, InLayout(location));
        return cssBox != null ? DomUtils.GetAttribute(cssBox, attribute) : null;
    }

    /// <summary>
    /// The text field that a click at a point of the window goes to, and where on the page that is, scrolled as it is: one in a header
    /// that sticks to the window is further down than layout has it, and one in a dialog can be anywhere, as a transform has moved
    /// that. A host puts its editor there. There is none for a field that is disabled, or can only be read.
    /// </summary>
    /// <remarks>
    /// For a click on a label, it is the field that this is for. That is elsewhere, and can even be outside of the window.
    /// </remarks>
    public FormInputElementData<RectangleF>? GetEditableInputAt(PointF location)
    {
        EnsureBoundDocumentCurrent();

        if (GetClickedInputBoxAt(OffsetByScroll(location)) is not { } input || !TakesText(input))
            return null;

        var field = CreateFormInputElementData(input, PlaceOnPage(input));
        var element = input.SourceElement is { } source ? new WeakReference<Broiler.Dom.DomElement>(source) : null;

        _shownFields.RemoveAll(shown => shown.Field.Rectangle == field.Rectangle && IsSameField(shown.Field, field));
        _shownFields.Insert(0, new ShownField(field, PlacementOf(input), element));
        if (_shownFields.Count > MostShownFields)
            _shownFields.RemoveAt(MostShownFields);
        return field;
    }

    // The fields that were asked for, the latest first, and how each was placed on the page. The host writes the text back by a
    // point in one of them. By then it may have scrolled the page, and asked for the next field.
    private const int MostShownFields = 64;
    private readonly List<ShownField> _shownFields = [];

    private sealed record ShownField(FormInputElementData<RectangleF> Field, Matrix3x2 Placement, WeakReference<Broiler.Dom.DomElement>? Element);

    private static bool IsSameField(FormInputElementData<RectangleF> one, FormInputElementData<RectangleF> other) =>
        (one.Id, one.Name, one.Type) == (other.Id, other.Name, other.Type);

    /// <summary>
    /// The field that a host was told to be at a point of the page (<see cref="GetEditableInputAt"/>), wherever it is by now. If it was told
    /// of none, it is the one that a click there goes to, or that layout has there.
    /// </summary>
    private CssBox? GetFieldToWriteAt(PointF documentLocation)
    {
        // Two can have been at the same place, one after the other. What a host has is the middle of the one that it means.
        var shown = _shownFields.Find(shown => IsMiddleOf(shown.Field.Rectangle))
            ?? _shownFields.Find(shown => shown.Field.Rectangle.Contains(documentLocation));
        if (shown is null)
            return (GetClickedInputBoxAt(documentLocation) ?? GetEditableInputBoxAt(documentLocation)) is { } there && TakesText(there) ? there : null;

        // Two dialogs at the same place, of which one is closed, can have the same fields.
        if (shown.Element?.TryGetTarget(out var element) == true && DomUtils.GetBoxBySourceElement(Root, element) is { } input)
            return input;

        // The page may have been parsed again since. What was typed does not go to another field, if this one is gone.
        if (Matrix3x2.Invert(shown.Placement, out var back))
            documentLocation = (PointF)Vector2.Transform(documentLocation.ToVector2(), back);

        return GetEditableInputBoxAt(Root, documentLocation, box => IsSameField(CreateFormInputElementData(box, default), shown.Field));

        bool IsMiddleOf(RectangleF place) =>
            Math.Abs(place.X + place.Width / 2 - documentLocation.X) < 0.01f && Math.Abs(place.Y + place.Height / 2 - documentLocation.Y) < 0.01f;
    }

    /// <summary>The text field that a click at a point of the page goes to, scrolled as that is, and where it is, if someone can type into it.</summary>
    public FormInputElementData<RectangleF>? GetEditableInputAtDocumentPoint(PointF documentLocation)
    {
        EnsureBoundDocumentCurrent();

        return GetClickedInputBoxAt(documentLocation) is { } input && TakesText(input) ? CreateFormInputElementData(input, PlaceOnPage(input)) : null;
    }

    public bool SetEditableInputValueAtDocumentPoint(PointF documentLocation, string value)
    {
        EnsureBoundDocumentCurrent();

        var input = GetFieldToWriteAt(documentLocation);
        if (input == null)
            return false;

        SetEditableInputValue(input, value);
        RequestRefresh(true);
        return true;
    }

    public List<LinkElementData<RectangleF>> GetLinks()
    {
        var linkBoxes = new List<CssBox>();
        DomUtils.GetAllLinkBoxes(Root, linkBoxes);
        linkBoxes.RemoveAll(IsDisabled);

        var linkElements = new List<LinkElementData<RectangleF>>();

        foreach (var box in linkBoxes)
            linkElements.Add(new LinkElementData<RectangleF>(box.GetAttribute("id"), box.GetAttribute("href"), CommonUtils.GetFirstValueOrDefault(box.Rectangles, box.Bounds)));

        return linkElements;
    }

    public HtmlLinkClickedEventArgs? GetLinkTargetAt(PointF location)
    {
        var link = GetLinkBoxAt(OffsetByScroll(location));
        if (link?.HtmlTag?.Attributes is not { } attributes || !attributes.TryGetValue("href", out string? href))
            return null;

        try
        {
            return new HtmlLinkClickedEventArgs(ResolveHref(href), new Dictionary<string, string>(attributes));
        }
        catch (UriFormatException)
        {
            return null;
        }
    }

    /// <summary>
    /// The link or button that a click at a point of the page goes to. Nobody can click one that is disabled, nor what is behind it.
    /// </summary>
    internal CssBox? GetLinkBoxAt(PointF onPage) => GetLinkOrButtonAt(onPage) is { } link && !IsDisabled(link) ? link : null;

    /// <summary>
    /// The same, also if it is disabled. Of several around each other, the innermost one gets the click that does something with it, as in
    /// browsers.
    /// </summary>
    internal CssBox? GetLinkOrButtonAt(PointF onPage)
    {
        var clicked = GetClickedBoxAt(onPage, out bool isCovered);
        if (clicked is null)
        {
            // A link is found behind a box with a background as well.
            return isCovered ? _paintPlan?.LinkAt(onPage, window: OnPage(GetPaintViewport())) : null;
        }

        // A button can be pressed by its label even if it does not show itself.
        if (FieldLabel.ControlOf(clicked) is { } control)
            return DomUtils.GetBoxBySourceElement(Root, control) is { } labelled && IsButton(labelled) ? labelled : null;

        CssBox? button = null;
        for (CssBox? box = clicked; box is not null; box = box.ParentBox)
        {
            if (!FieldLabel.TakesClicks(box))
                continue;

            if (IsDisabled(box) || IsLink(box) || UsesForm(box))
                return box;
            if (box is ToggleBox)
                return null;

            button ??= IsButton(box) ? box : null;
        }

        return button;
    }

    /// <summary>What a click at a point of the page is on: the innermost link, control or label there.</summary>
    /// <param name="isCovered">Whether there can be one behind a box with a background.</param>
    private CssBox? GetClickedBoxAt(PointF onPage, out bool isCovered)
    {
        isCovered = false;
        return _paintPlan?.ClickedBoxAt(onPage, window: OnPage(GetPaintViewport()), FieldLabel.TakesClicks, out isCovered);
    }

    /// <summary>
    /// Whether a field or a button is disabled, by itself or with the group that it is in (HTML §4.10.18.5). Then it looks so, and takes
    /// neither a text nor a click.
    /// </summary>
    internal static bool IsDisabled(CssBox box) =>
        box.SourceElement is { } element && FieldToggle.Matcher.Matches(element, ":disabled");

    /// <summary>Whether someone can type into a text field. It can be disabled, or only be there to be read.</summary>
    private static bool TakesText(CssBox field) => !IsDisabled(field) && field.HtmlTag?.HasAttribute("readonly") != true;

    public string? GetLinkAt(PointF location)
    {
        var link = GetLinkBoxAt(OffsetByScroll(location));
        return link?.HrefLink;
    }

    /// <summary>
    /// The form controls' user-edited state (HTML §4.10.17): the dirty value
    /// <see cref="SetEditableInputValueAtDocumentPoint"/> records, which the box tree shows in place of
    /// a field's default value and which survives restyling. A host that keeps the document's form
    /// state itself (a script bridge, a native control host) can hand its own instance here.
    /// </summary>
    public Broiler.Dom.Html.HtmlFormState FormState
    {
        get => _formState;
        set => _formState = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>
    /// Where an element is on the page, scrolled as that is (<see cref="ScrollOffset"/>): one that sticks to the window, is
    /// fixed in it, goes with an anchor, or is moved by a transform, is where it shows. A host puts its controls there.
    /// </summary>
    public RectangleF? GetElementRectangle(string elementId)
    {
        ArgumentException.ThrowIfNullOrEmpty(elementId);
        EnsureBoundDocumentCurrent();

        // The document's own element first, as getElementById finds it: the first in tree order
        // whose id is exactly this one. An id the document does not hold may still be in one of
        // its nested sub-documents, whose boxes the renderer lays out in the same tree, so the
        // box walk is kept for those. Both match case-sensitively; this lowercased the id and
        // compared it case-insensitively, so "box" found an element with id="Box".
        var element = Root is null ? null : SharedRendererCascade.FindCanonicalDocument(Root)?.GetElementById(elementId);
        var box = (element is null ? null : DomUtils.GetBoxBySourceElement(Root, element))
            ?? DomUtils.GetBoxById(Root, elementId);
        if (box == null)
            return null;

        return PlaceOnPage(box);
    }

    /// <summary>Where a box shows on the page, scrolled as that is. For one on several lines, it is its part on the first.</summary>
    private RectangleF PlaceOnPage(CssBox box) =>
        BoxTransform.PlaceOf(CommonUtils.GetFirstValueOrDefault(box.Rectangles, box.Bounds), PlacementOf(box));

    private Matrix3x2 PlacementOf(CssBox box) => _paintPlan?.PlacementOf(box, window: OnPage(GetPaintViewport())) ?? Matrix3x2.Identity;

    /// <summary>
    /// Returns box geometry for every laid-out box that originated from a canonical
    /// <see cref="Broiler.Dom.DomElement"/> (the <c>SetDocument</c> path), keyed by
    /// that element. Call after <see cref="PerformLayout(BGraphics)"/>. Anonymous
    /// boxes and boxes from the legacy HTML-string parse path (no
    /// <c>SourceElement</c>) are skipped; when an element maps to several boxes the
    /// first encountered in document order wins.
    /// </summary>
    public IReadOnlyDictionary<Broiler.Dom.DomElement, BoxGeometry> CollectLayoutGeometry()
    {
        var result = new Dictionary<Broiler.Dom.DomElement, BoxGeometry>();
        if (Root != null)
            CollectLayoutGeometry(Root, result);

        // Phase 5 LayoutSnapshot endgame (blocker (b) — visual-viewport): a document-root
        // visual-viewport / root-`zoom` is a uniform scale of the whole document. Rather than
        // baking scaled lengths into the DOM (the retiring bridge zoom bake), the box tree is laid
        // out at unit scale and the factor is applied here, where geometry leaves the tree — all
        // three box-model rects of every element scale about the document origin, which is exact
        // for a uniform zoom. Inert unless a caller sets the channel (0/1 → no scale).
        var visualViewportScale = NativeAnchorPlacement.VisualViewportScale;
        if (visualViewportScale > 0.0001 && Math.Abs(visualViewportScale - 1.0) > 0.0001)
            ScaleCollectedGeometry(result, (float)visualViewportScale);

        return result;
    }

    private static void ScaleCollectedGeometry(
        Dictionary<Broiler.Dom.DomElement, BoxGeometry> map, float factor)
    {
        static RectangleF Scale(RectangleF r, float f) =>
            new(r.X * f, r.Y * f, r.Width * f, r.Height * f);

        foreach (var element in new List<Broiler.Dom.DomElement>(map.Keys))
        {
            var g = map[element];
            map[element] = new BoxGeometry(
                Scale(g.BorderBox, factor), Scale(g.PaddingBox, factor), Scale(g.ContentBox, factor));
        }
    }

    private static void CollectLayoutGeometry(
        CssBox box, Dictionary<Broiler.Dom.DomElement, BoxGeometry> result)
    {
        if (box.SourceElement is { } element && !result.ContainsKey(element))
        {
            var borderBox = box.Bounds;

            // Inline boxes (display:inline) lay out as one rectangle per line box
            // rather than a single border box, so box.Location/Size — and hence
            // box.Bounds — are unset (empty). Its border box is the one around its boxes
            // on the lines. These are as tall as its font, whatever it holds, and not
            // its rectangles there, which are around that and what its background is painted in.
            if (borderBox is { Width: 0, Height: 0 } && box.Rectangles.Count > 0)
            {
                borderBox = box.BoxAroundItsLines;
                // A non-replaced inline contributes no box-model padding/border to line geometry
                // in this engine, so its three levels coincide — but a *replaced* one's do not:
                // the line rectangle already includes its border and padding, so they have to be
                // deflated back out. BoxGeometry.ForInlineBox owns that split.
                result[element] = BoxGeometry.ForInlineBox(borderBox, box) with { Sticky = box.StickyPosition, Anchored = box.Anchored };
            }
            else
            {
                var paddingBox = RectangleF.FromLTRB(
                    (float)(box.Location.X + box.ActualBorderLeftWidth),
                    (float)(box.Location.Y + box.ActualBorderTopWidth),
                    (float)(box.ActualRight - box.ActualBorderRightWidth),
                    (float)(box.ActualBottom - box.ActualBorderBottomWidth));
                result[element] = new BoxGeometry(borderBox, paddingBox, box.ClientRectangle) { Sticky = box.StickyPosition, Anchored = box.Anchored };
            }
        }
        else if (box.SplitFrom?.SourceElement is { } broken && !result.ContainsKey(broken))
        {
            // A positioned inline element that a block in it has broken: its box is the one around all its parts.
            result[broken] = BoxGeometry.ForInlineBox(box.BorderBox, box) with { Sticky = box.StickyPosition };
        }

        foreach (var child in box.Boxes)
            CollectLayoutGeometry(child, result);
    }

    /// <summary>
    /// The used <c>writing-mode</c> of the root (<c>html</c>) element, which is
    /// what CSS Values 4 §6.1.4 resolves the logical viewport units
    /// (<c>vi</c>/<c>vb</c>) against. <see cref="Root"/> may be a synthetic box
    /// above the document element, so the <c>html</c> box is looked up when one
    /// is present; otherwise the root box's own value stands.
    /// </summary>
    private string? GetRootWritingMode()
    {
        var box = Root;
        if (box == null)
            return null;

        if (!IsHtmlElementBox(box))
        {
            foreach (var child in box.Boxes)
            {
                if (IsHtmlElementBox(child))
                {
                    box = child;
                    break;
                }
            }
        }

        return box.WritingMode;

        static bool IsHtmlElementBox(CssBox candidate) =>
            candidate?.HtmlTag != null &&
            candidate.HtmlTag.Name.Equals("html", StringComparison.OrdinalIgnoreCase);
    }

    public void PerformLayout(BGraphics g)
    {
        ArgumentNullException.ThrowIfNull(g);
        LayoutPassCounter.RecordCall();

        // First, because the rebuild check may cascade again: the cascade and the layout both read
        // the document's mode from this thread, which need not be the one that parsed it.
        EstablishDocumentMode();
        EnsureBoundDocumentCurrent();

        ActualSize = SizeF.Empty;
        if (Root == null)
            return;

        // The boxes get back what the last layout took from them, for this one may be in a window with a height.
        _endlessWindow?.Close();
        _endlessWindow = null;

        // Set viewport dimensions for CSS viewport-relative units (vh, vw, vmin,
        // vmax, and the logical vi/vb).
        // MaxSize represents the actual rendering viewport when set; PageSize is the
        // fallback, which is that of a page in print. Without either the window has no height.
        bool isHeightKnown = MaxSize.Height > 0 || PageSize.Height is > 0 and < ContinuousPageHeight;
        var viewport = ViewportSize;
        string? writingMode = GetRootWritingMode();
        // Phase 3.2 dual-run: layout now resolves lengths via the Broiler.CSS port,
        // which keeps its own viewport ThreadStatic — sync it from the same source.
        // CSS Values 4 §6.1.4: vi/vb name the ROOT element's inline/block axes, so
        // the root's writing mode goes with the dimensions.
        CssLengthParser.SetViewportSize(viewport.Width, isHeightKnown ? viewport.Height : EndlessWindow.UsualHeight, writingMode);

        Root.Location = Location;
        // Reuse the container-owned environment bound when the root was created
        // (so font/colour resolve through it even before this pass); just refresh
        // the per-pass graphics surface used by text measurement.
        var layoutEnvironment = Root.LayoutEnvironment as HtmlLayoutEnvironment ?? new HtmlLayoutEnvironment(this);
        layoutEnvironment.SetGraphics(g);
        Root.LayoutEnvironment = layoutEnvironment;

        // The engine's anchor placement for this layout only: the switch is thread-static, and another
        // container may be laid out on this thread with it off.
        var anchorPlacementBefore = NativeAnchorPlacement.Enabled;
        var positionTryRulesBefore = NativeAnchorPlacement.PositionTryRules;
        if (PlacesAnchoredBoxes)
        {
            NativeAnchorPlacement.Enabled = true;
            NativeAnchorPlacement.PositionTryRules = CollectPositionTryRules(Root, ViewportSize);
        }

        try
        {
            // Pictures that a load on another thread has not found since the last layout.
            AlternativeText.ShowIn(Root, layoutEnvironment, this);
            LayOutInWindow();

            // The layout has loaded the pictures. Those that are not there are none in the next one, so that it finds no others.
            if (AlternativeText.ShowIn(Root, layoutEnvironment, this))
            {
                _endlessWindow?.Close();
                ActualSize = SizeF.Empty;
                Root.Location = Location;
                LayOutInWindow();
            }
        }
        finally
        {
            _heightWithoutOne = null;
            NativeAnchorPlacement.Enabled = anchorPlacementBefore;
            NativeAnchorPlacement.PositionTryRules = positionTryRulesBefore;
        }

        if (!_loadComplete)
        {
            _loadComplete = true;
            LoadComplete?.Invoke(this, EventArgs.Empty);
        }

        // Build fragment tree after layout — consumed by PaintWalker during paint.
        LookAtPage();
        _selectionPaintDirty = false;
        if (_endlessWindow?.End is { } end)
            ActualSize = new SizeF(ActualSize.Width, Math.Max(ActualSize.Height, end - Location.Y));

        void LayOutInWindow()
        {
            if (isHeightKnown)
            {
                LayOutPage(height: null);
            }
            else
            {
                _endlessWindow = new EndlessWindow(this, Root, writingMode);
                _endlessWindow.LayOut();
            }
        }
    }

    /// <summary>Lays the page out, and nothing else.</summary>
    /// <param name="height">How high the window counts as if nobody has given it a height. If this is null, it has no end.</param>
    /// <param name="isAgain">Whether the page has been laid out before, and is as wide as it was then.</param>
    internal void LayOutPage(float? height, bool isAgain = false)
    {
        _heightWithoutOne = height;
        if (isAgain)
        {
            LayOut(_laidOutWidth, 0);
            return;
        }

        // if width is not restricted we set it to large value to get the actual later
        // CSS2.1 §10.5: Percentage heights on the root element resolve against
        // the initial containing block, whose height is the viewport height.
        // Set the root box's height to the viewport height so that
        // html { height: 100% } resolves correctly.
        LayOut(MaxSize.Width > 0 ? MaxSize.Width : 99999, MaxSize.Height > 0 ? ViewportSize.Height : 0);

        // in case the width is not restricted we need to double layout, first will find the width so second can layout by it (center alignment)
        if (MaxSize.Width <= 0.1)
        {
            float width = ActualSize.Width;
            if (PaintPlan.HidesSideways(Root!))
            {
                // What is hidden in a box that scrolls does not make the page wider.
                var plan = PaintPlan.Of(Root!, FragmentTreeBuilder.Build(Root!), hasWidth: false);
                width = Math.Min(width, plan.SizeOfPage(ActualSize, Location, windowWidth: 0).Width);
            }

            LayOut((int)Math.Ceiling(width), 0);
        }

        void LayOut(float width, float rootHeight)
        {
            _laidOutWidth = width;
            var environment = (HtmlLayoutEnvironment)Root!.LayoutEnvironment;
            environment.RoomFor.Clear();
            LayOutOnce();
            if (ShapedPictures.FindRoom(Root, environment))
                LayOutOnce();

            void LayOutOnce()
            {
                Root.Size = new SizeF(width, rootHeight);
                ActualSize = SizeF.Empty;
                LayoutPassCounter.Record();
                var spacing = NativeAnchorPlacement.Enabled ? new AnchoredSpacing(Root) : null;
                Grids.Grids.LayOut(Root, environment);
                PlacedPictures.LayOut(Root, environment, moves: PlacesAnchoredBoxes);

                // That moves anchors, and takes the size and the place from the boxes that have these from one.
                if (PlacedAgain.LayOutInlineFrames(Root, environment) && spacing is not null)
                {
                    spacing.Restore();
                    CssBox.RunNativeAnchorPlacement(Root);
                }
            }
        }
    }

    /// <summary>Takes over what has been laid out. The page is as large as what shows on it.</summary>
    internal PaintPlan LookAtPage()
    {
        BuildFragmentTree(Root!);
        ActualSize = _paintPlan!.SizeOfPage(ActualSize, Location, MaxSize.Width);
        return _paintPlan;
    }

    /// <summary>Takes over what has been laid out for painting.</summary>
    private void BuildFragmentTree(CssBox root)
    {
        TableCaptions.RaiseIn(root);
        LatestFragmentTree = FragmentTreeBuilder.Build(root);
        _paintPlan = PaintPlan.Of(root, LatestFragmentTree, windowEnd: MaxSize.Height > 0 ? Location.Y + MaxSize.Height : null);
    }

    /// <summary>
    /// The document's <c>@position-try</c> rules, by name, from its <c>&lt;style&gt;</c> elements that apply in document
    /// order (a later rule of a name wins), as the engine's anchor placement takes them; null for none.
    /// </summary>
    private static Dictionary<string, IReadOnlyDictionary<string, string>>? CollectPositionTryRules(CssBox root, SizeF viewport)
    {
        Dictionary<string, IReadOnlyDictionary<string, string>>? rules = null;
        Collect(root, new ApplicableSheets(root, viewport));
        return rules;

        void Collect(CssBox box, ApplicableSheets sheets)
        {
            if (box.IsNestedBrowsingContextRoot)
                sheets = new ApplicableSheets(box, viewport);

            if (box.HtmlTag is { } tag && tag.Name.Equals("style", StringComparison.OrdinalIgnoreCase) &&
                tag.TryGetAttribute("disabled") == null && sheets.Contains(tag))
            {
                foreach (var child in box.Boxes)
                {
                    var text = child.Text.ToString();
                    if (!text.Contains("@position-try", StringComparison.OrdinalIgnoreCase))
                        continue;

                    foreach (var rule in PositionTryRule.Parse(text))
                        (rules ??= new(StringComparer.Ordinal))[rule.Key] = rule.Value;
                }
            }

            foreach (var child in box.Boxes)
                Collect(child, sheets);
        }
    }

    public void PerformPaint(BGraphics g)
    {
        ArgumentNullException.ThrowIfNull(g);
        EstablishDocumentMode();

        RectangleF viewport = GetPaintViewport();

        g.PushClip(viewport);

        // Document-root viewport zoom (blocker (b) render half): scale page content AFTER the
        // device-space viewport clip, so the content magnifies while the clip stays in device pixels.
        bool zoomed = MathF.Abs(ViewportZoom - 1f) > 0.0001f && ViewportZoom > 0f;
        if (zoomed)
            g.PushViewportScale(ViewportZoom);

        var displayList = CreateDisplayList(viewport);
        if (displayList.Items.Count > 0)
            RGraphicsRasterBackend.Instance.Render(displayList, g);

        if (zoomed)
            g.PopViewportScale();

        g.PopClip();
    }

    public DisplayList CreateDisplayList() => CreateDisplayList(GetPaintViewport());

    private DisplayList CreateDisplayList(RectangleF viewport)
    {
        if (_paintPlan == null)
        {
            LatestDisplayList = new DisplayList();
            return LatestDisplayList;
        }

        // The layout snapshot also contains the selection offsets. Refresh it from the already
        // laid-out boxes once per selection change, including when painting a series of tiles.
        if (_selectionPaintDirty && Root is not null)
        {
            EstablishDocumentMode();
            BuildFragmentTree(Root);
            _selectionPaintDirty = false;
        }

        // When scrolling, compute the viewport in layout-space coordinates so that
        // PaintWalker generates a canvas background that covers the visible area
        // after the scroll offset is applied.
        var paintViewport = OnPage(viewport);
        bool hasScroll = ScrollOffset.X != 0 || ScrollOffset.Y != 0;

        // Paint path: Fragment tree → DisplayList. Raster backends can replay this
        // into RGraphics, or other frontends can translate it into their own command list.
        var displayList = PaintWalker.Paint(_paintPlan, paintViewport, _drawings ??= new PageDrawings(Adapter));

        // Apply scroll offset: shift all display items so that content scrolls
        // within the fixed viewport clip.
        if (hasScroll)
        {
            var offsetItems = new List<DisplayItem>(displayList.Items);
            PaintWalker.OffsetDisplayItems(offsetItems, 0, ScrollOffset.X, ScrollOffset.Y);
            displayList = new DisplayList { Items = offsetItems };
        }

        LatestDisplayList = displayList;
        return displayList;
    }

    private RectangleF GetPaintViewport()
    {
        if (MaxSize.Height > 0)
            return new RectangleF(Location.X, Location.Y, Math.Min(MaxSize.Width, PageSize.Width), Math.Min(MaxSize.Height, PageSize.Height));

        return new RectangleF(MarginLeft, MarginTop, PageSize.Width, PageSize.Height);
    }

    public void HandleMouseDown(object parent, PointF location)
    {
        ArgumentNullException.ThrowIfNull(parent);

        try
        {
            _isMouseDown = IsMouseInContainer(location);
            _selectionHandler?.HandleMouseDown(parent, OffsetByScroll(location), _isMouseDown);
        }
        catch (Exception ex)
        {
            ReportError(HtmlRenderErrorType.KeyboardMouse, "Failed to handle mouse down", ex);
        }
    }

    public void HandleMouseUp(object parent, PointF location, BMouseEvent e) =>
        HandleMouseUp(parent, location, e, activateLink: true);

    public void HandleMouseUp(object parent, PointF location, BMouseEvent e, bool activateLink)
    {
        ArgumentNullException.ThrowIfNull(parent);

        try
        {
            _isMouseDown = false;
            if (_selectionHandler == null)
                return;

            var ignore = _selectionHandler.HandleMouseUp(parent, e.LeftButton);
            if (activateLink && !ignore && e.LeftButton && IsMouseInContainer(location))
            {
                var loc = OffsetByScroll(location);
                var link = GetLinkBoxAt(loc);
                if (link != null)
                    HandleLinkClicked(parent, location, link);
            }
        }
        catch (HtmlLinkClickedException)
        {
            throw;
        }
        catch (Exception ex)
        {
            ReportError(HtmlRenderErrorType.KeyboardMouse, "Failed to handle mouse up", ex);
        }
    }

    public void HandleMouseMove(object parent, PointF location)
    {
        ArgumentNullException.ThrowIfNull(parent);

        try
        {
            // Whoever drags the mouse over the text may leave the page with it, and go on to its end.
            if (_selectionHandler != null && (_isMouseDown || IsMouseInContainer(location)))
                _selectionHandler.HandleMouseMove(parent, OffsetByScroll(location));
        }
        catch (Exception ex)
        {
            ReportError(HtmlRenderErrorType.KeyboardMouse, "Failed to handle mouse move", ex);
        }
    }

    public void HandleMouseLeave(object parent)
    {
        ArgumentNullException.ThrowIfNull(parent);

        try
        {
            _selectionHandler?.HandleMouseLeave(parent);
        }
        catch (Exception ex)
        {
            ReportError(HtmlRenderErrorType.KeyboardMouse, "Failed to handle mouse leave", ex);
        }
    }

    public void HandleKeyDown(object parent, BKeyEvent e)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(e);

        try
        {
            if (!e.Control || _selectionHandler == null)
                return;

            // select all
            if (e.AKeyCode)
                _selectionHandler.SelectAll(parent);

            // copy currently selected text
            if (e.CKeyCode)
                _selectionHandler.CopySelectedHtml();
        }
        catch (Exception ex)
        {
            ReportError(HtmlRenderErrorType.KeyboardMouse, "Failed to handle key down", ex);
        }
    }

    internal void RaiseHtmlStylesheetLoadEvent(HtmlStylesheetLoadEventArgs args)
    {
        try
        {
            StylesheetLoad?.Invoke(this, args);
        }
        catch (Exception ex)
        {
            ReportError(HtmlRenderErrorType.CssParsing, "A StylesheetLoad handler threw for " + args.Src, ex);
        }
    }

    internal void RaiseHtmlImageLoadEvent(HtmlImageLoadEventArgs args)
    {
        try
        {
            ImageLoad?.Invoke(this, args);
        }
        catch (Exception ex)
        {
            ReportError(HtmlRenderErrorType.Image, "An ImageLoad handler threw for " + args.Src, ex);
        }
    }

    /// <summary>
    /// Bounds the layout → host → layout loop. Layout calls this from inside a layout pass — a
    /// late image load does it from <c>CssBoxImage.OnLoadImageComplete</c> — and a host that lays
    /// the document out again in its <see cref="Refresh"/> handler re-enters the request, which
    /// nothing on the path used to stop. <see cref="RefreshCoalescer"/> services the re-entrant
    /// request as a bounded follow-up pass instead of recursing into it; it is coalesced rather
    /// than dropped so that a paint-only refresh which uncovers a relayout still runs one.
    /// </summary>
    private readonly RefreshCoalescer _refreshCoalescer = new();

    public void RequestRefresh(bool layout) => _refreshCoalescer.Request(layout, RaiseRefresh);

    private void RaiseRefresh(bool layout)
    {
        try
        {
            Refresh?.Invoke(this, new HtmlRefreshEventArgs(layout));
        }
        catch (Exception ex)
        {
            ReportError(HtmlRenderErrorType.General, "A Refresh handler threw", ex);
        }
    }

    /// <summary>
    /// Raises <see cref="RenderError"/> with what failed and why. A handler that throws is not allowed
    /// to turn a recovered failure into an unrecovered one.
    /// </summary>
    internal void ReportError(HtmlRenderErrorType type, string? message = null, Exception? exception = null)
    {
        try
        {
            RenderError?.Invoke(this, new HtmlRenderErrorEventArgs(type, message, exception));
        }
        catch
        { }
    }

    internal void HandleLinkClicked(object parent, PointF location, CssBox link)
    {
        // Resolve the target URL: for <a> links use href, for form submit
        // buttons walk up to the enclosing <form> and use its action attribute.
        string? targetUrl = link.HrefLink;
        if (string.IsNullOrEmpty(targetUrl) && IsSubmitButton(link))
        {
            targetUrl = FindFormAction(link);
        }

        EventHandler<HtmlLinkClickedEventArgs>? clickHandler = LinkClicked;
        if (clickHandler != null)
        {
            if (link.HtmlTag == null)
                throw new InvalidOperationException("Link box has no HTML tag.");

            var args = new HtmlLinkClickedEventArgs(ResolveHref(targetUrl ?? string.Empty), (Dictionary<string, string>)link.HtmlTag.Attributes);
            try
            {
                clickHandler(this, args);
            }
            catch (Exception ex)
            {
                throw new HtmlLinkClickedException("Error in link clicked intercept", ex);
            }
            if (args.Handled)
                return;
        }

        if (string.IsNullOrEmpty(targetUrl))
            return;

        // Only same-document fragments are acted on here. Everything else used to go to
        // Process.Start with UseShellExecute, which ran whatever a document linked to - a file: URL,
        // a custom protocol handler - on any click no handler had marked handled.
        if (targetUrl == "#")
        {
            EventHandler<HtmlScrollEventArgs>? scrollHandler = ScrollChange;
            if (scrollHandler != null)
            {
                scrollHandler(this, new HtmlScrollEventArgs(PointF.Empty));
                HandleMouseMove(parent, location);
            }
        }
        else if (targetUrl.StartsWith('#') && targetUrl.Length > 1)
        {
            EventHandler<HtmlScrollEventArgs>? scrollHandler = ScrollChange;
            if (scrollHandler != null)
            {
                var rect = GetElementRectangle(targetUrl[1..]);
                if (rect.HasValue)
                {
                    scrollHandler(this, new HtmlScrollEventArgs(rect.Value.Location));
                    HandleMouseMove(parent, location);
                }
            }
        }
    }

    /// <summary>
    /// The text field that a click at a point of the page goes to: the one that shows there, or the one that the label there is for.
    /// </summary>
    private CssBox? GetClickedInputBoxAt(PointF onPage)
    {
        var clicked = GetClickedBoxAt(onPage, out _);
        if (clicked is not null && FieldLabel.ControlOf(clicked) is { } control)
            clicked = DomUtils.GetBoxBySourceElement(Root, control) is { } box && IsShown(box) ? box : null;

        return clicked is not null && IsEditableInputControl(clicked) ? clicked : null;

        // It can be cut off, or outside of the window.
        static bool IsShown(CssBox box)
        {
            bool isVisible = box.Visibility == CssConstants.Visible;
            for (CssBox? around = box; isVisible && around is not null; around = around.ParentBox)
                isVisible = around.Display != CssConstants.None;

            return isVisible;
        }
    }

    private CssBox? GetEditableInputBoxAt(PointF documentLocation)
    {
        return GetEditableInputBoxAt(Root, documentLocation, static _ => true);
    }

    private static CssBox? GetEditableInputBoxAt(CssBox? box, PointF documentLocation, Func<CssBox, bool> isMeant)
    {
        if (box == null)
            return null;

        for (int i = box.Boxes.Count - 1; i >= 0; i--)
        {
            var found = GetEditableInputBoxAt(box.Boxes[i], documentLocation, isMeant);
            if (found != null)
                return found;
        }

        return box.Visibility == CssConstants.Visible && IsEditableInputControl(box) && IsPointInBox(box, documentLocation) && isMeant(box)
            ? box
            : null;
    }

    private static bool IsPointInBox(CssBox box, PointF documentLocation)
    {
        var rect = CommonUtils.GetFirstValueOrDefault(box.Rectangles, box.Bounds);
        return rect.Contains(documentLocation) || DomUtils.IsInBox(box, documentLocation);
    }

    private static bool IsEditableInputControl(CssBox box)
    {
        if (box.HtmlTag == null)
            return false;

        // A <textarea> is always a text-entry control; an <input> only for the
        // types that are typed into (a checkbox or a submit button is not).
        if (IsTextArea(box))
            return true;

        if (!box.HtmlTag.Name.Equals("input", StringComparison.OrdinalIgnoreCase))
            return false;

        var inputType = box.HtmlTag.TryGetAttribute("type")?.ToLowerInvariant() ?? "text";
        return inputType is "text" or "search" or "email" or "url" or "tel" or "number" or "password";
    }

    private static bool IsTextArea(CssBox box) =>
        box.HtmlTag != null && box.HtmlTag.Name.Equals("textarea", StringComparison.OrdinalIgnoreCase);

    private FormInputElementData<RectangleF> CreateFormInputElementData(CssBox box, RectangleF rect)
    {
        if (box.HtmlTag == null)
            throw new InvalidOperationException("Form input box has no HTML tag.");

        bool isTextArea = IsTextArea(box);
        var type = isTextArea
            ? "textarea"
            : box.HtmlTag.TryGetAttribute("type")?.ToLowerInvariant() ?? "text";

        // The control's value (HTML §4.10.5.4, §4.10.11): its dirty value once the user has typed,
        // otherwise its default value, which is a textarea's text and an input's value attribute.
        var value = box.SourceElement is { } element
            ? FormState.GetEffectiveValue(element)
            : isTextArea
                ? CollectTextContent(box)
                : box.HtmlTag.TryGetAttribute("value") ?? string.Empty;

        return new FormInputElementData<RectangleF>(
            box.HtmlTag.TryGetAttribute("id") ?? string.Empty,
            box.HtmlTag.TryGetAttribute("name") ?? string.Empty,
            type,
            value,
            rect);
    }

    private static string CollectTextContent(CssBox box)
    {
        var buffer = new System.Text.StringBuilder();
        AppendTextContent(box, buffer);
        return buffer.ToString();
    }

    private static void AppendTextContent(CssBox box, System.Text.StringBuilder buffer)
    {
        if (box.Text.Length > 0)
            buffer.Append(box.Text);

        foreach (var child in box.Boxes)
            AppendTextContent(child, buffer);
    }

    private void SetEditableInputValue(CssBox box, string value)
    {
        value ??= string.Empty;
        if (!IsTextArea(box))
            (box.HtmlTag ?? throw new InvalidOperationException("Form input box has no HTML tag.")).SetAttribute("value", value);

        // Typing sets the control's dirty value (HTML §4.10.5.4, §4.10.11), which FormState holds and
        // the projection shows, so styling the document again (RestyleDocument) keeps it. It used to be
        // written into the element's value attribute, or a textarea's text: its default value, which
        // the document's own selectors, a form reset and a script's getAttribute all read.
        if (box.SourceElement is { } element)
            FormState.SetDirtyValue(element, value);

        // With the first character a placeholder goes, and after the last one it comes back.
        string type = IsTextArea(box) ? "textarea" : box.HtmlTag?.TryGetAttribute("type")?.ToLowerInvariant() ?? "text";
        if (!FieldContent.TrySetText(box, FieldText.Of(type, value)))
            RestyleDocument();
    }

    /// <summary>
    /// Whether <paramref name="box"/> is a submit button (HTML §4.10.6, §4.10.5.1.19-20): a
    /// <c>&lt;button&gt;</c> in the Submit Button state, which a missing or invalid <c>type</c>
    /// also selects, or an <c>&lt;input&gt;</c> of type <c>submit</c> or <c>image</c>.
    /// </summary>
    /// <remarks>
    /// A <c>type="button"</c> or <c>type="reset"</c> button, and an <c>&lt;input&gt;</c> of either
    /// type, submit nothing; they were all taken for submit buttons here, so clicking one sent the
    /// host the form's <c>action</c>.
    /// </remarks>
    private static bool IsSubmitButton(CssBox box)
    {
        if (box.SourceElement is not { } element)
            return false;

        element.TryGetAttributeByQualifiedName("type", out var type);
        if (element.LocalName.Equals("button", StringComparison.OrdinalIgnoreCase))
        {
            return type is null
                || !(type.Equals("button", StringComparison.OrdinalIgnoreCase)
                     || type.Equals("reset", StringComparison.OrdinalIgnoreCase));
        }

        return element.LocalName.Equals("input", StringComparison.OrdinalIgnoreCase)
            && type is not null
            && (type.Equals("submit", StringComparison.OrdinalIgnoreCase) || type.Equals("image", StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsLink(CssBox box) => box.IsClickable && box.HtmlTag?.Name == "a";

    private static bool IsButton(CssBox box) => (box.IsClickable && !IsLink(box)) || IsSubmitButton(box);

    /// <summary>Whether <paramref name="box"/> is a button that sends or resets a form. Any other button does nothing by itself.</summary>
    private static bool UsesForm(CssBox box) =>
        box.SourceElement is { } element
        && (IsSubmitButton(box) || (IsButton(box) && element.GetAttribute("type")?.Equals("reset", StringComparison.OrdinalIgnoreCase) == true))
        && Broiler.Dom.Html.HtmlFormQueries.GetFormOwner(element) is not null;

    /// <summary>
    /// The URL a submit button submits its form to (HTML §4.10.21.3): the button's
    /// <c>formaction</c> when it has one, otherwise its form owner's <c>action</c>, and the
    /// document's URL when that is empty or missing. <see langword="null"/> when the button has
    /// no form owner, which submits nothing.
    /// </summary>
    /// <remarks>
    /// The form owner is <c>HtmlFormQueries.GetFormOwner</c>'s: the form a <c>form="id"</c>
    /// attribute names, else the nearest ancestor form. Walking up the box tree found only the
    /// ancestor, so a button associated by <c>form</c> from outside its form submitted to
    /// whatever form happened to enclose it, or to none.
    /// </remarks>
    private string? FindFormAction(CssBox submitter)
    {
        if (submitter.SourceElement is not { } element
            || Broiler.Dom.Html.HtmlFormQueries.GetFormOwner(element) is not { } form)
        {
            return null;
        }

        if (!element.TryGetAttributeByQualifiedName("formaction", out var action))
            form.TryGetAttributeByQualifiedName("action", out action);

        return string.IsNullOrEmpty(action) ? BaseUrl : action;
    }

    /// <summary>
    /// Resolves an href value against the document base URL when the href is a relative path:
    /// the document's own <c>&lt;base href&gt;</c> if it declared one (HTML §4.2.3), otherwise
    /// <see cref="BaseUrl"/>. If neither is available or the href is already absolute, the
    /// original href is returned unchanged.
    /// </summary>
    internal string ResolveHref(string href)
    {
        if (Uri.TryCreate(href, UriKind.Absolute, out var absolute)
            && (absolute.Scheme != Uri.UriSchemeFile || href.TrimStart().StartsWith("file:", StringComparison.OrdinalIgnoreCase)))
            return href;

        if (DocumentBaseUrl is { IsAbsoluteUri: true } documentBaseUrl)
            return new Uri(documentBaseUrl, href).AbsoluteUri;

        if (!string.IsNullOrEmpty(BaseUrl) && Uri.TryCreate(BaseUrl, UriKind.Absolute, out var baseUri))
            return new Uri(baseUri, href).AbsoluteUri;

        return href;
    }

    #region IHtmlContainerInt

    void IHtmlContainerInt.ReportError(HtmlRenderErrorType type, string message, Exception? exception)
        => ReportError(type, message, exception);

    BColor IHtmlContainerInt.SelectionForeColor => SelectionForeColor;

    BColor IHtmlContainerInt.SelectionBackColor => SelectionBackColor;

    void IHtmlContainerInt.RaiseHtmlImageLoadEvent(HtmlImageLoadEventArgs args)
        => RaiseHtmlImageLoadEvent(args);

    PointF IHtmlContainerInt.RootLocation => Root?.Location ?? PointF.Empty;

    BFont IHtmlContainerInt.GetFont(string family, double size, Graphics.Text.FontStyle style, string? fontFeatures) => Adapter.GetFont(family, size, style, fontFeatures);

    BColor IHtmlContainerInt.ParseColor(string colorStr) => ParseCssColor(colorStr);

    BImage IHtmlContainerInt.ConvertImage(object image) => Adapter.ConvertImage(image);

    BImage? IHtmlContainerInt.ImageFromStream(Stream stream) => Adapter.ImageFromStream(stream);

    BImage? IHtmlContainerInt.ImageSizeFromStream(Stream stream) => Adapter.ImageSizeFromStream(stream);

    BImage? IHtmlContainerInt.ImageFromBody(byte[] body) => Adapter.ImageFromBody(body);

    InlineImageBodies? IHtmlContainerInt.InlineImages => _subresourceScope?.InlineImages;

    void IHtmlContainerInt.DownloadImage(Uri uri, string filePath, bool async, Action<Uri, string, Exception?, bool> callback)
        => _imageDownloader?.DownloadImage(uri, filePath, async, (imageUri, fp, error, canceled) => callback(imageUri, fp, error, canceled));

    bool IHtmlContainerInt.UsesRequestTransport => _subresourceScope?.UsesTransport == true;

    bool IHtmlContainerInt.AllowsLocalFiles =>
        _subresourceScope?.AllowsLocalFiles ?? Broiler.HTML.Core.Handlers.SubresourceScope.LocalFilesAllowed(_requestTransport, _documentContext);

    void IHtmlContainerInt.DownloadImage(Uri uri, CorsSetting crossOrigin, bool async, Action<Uri, byte[]?, Exception?, bool> callback)
        => _imageDownloader?.DownloadImage(uri, crossOrigin, async, (imageUri, body, error, canceled) => callback(imageUri, body, error, canceled));

    IImageLoadHandler IHtmlContainerInt.CreateImageLoadHandler(ActionInt<BImage?, RectangleF, bool> loadCompleteCallback)
        => new ImageLoadHandler(this, loadCompleteCallback);

    HtmlStyleSet IHtmlContainerInt.StyleSet => _styleSet;

    HtmlStyleSet IHtmlContainerInt.DefaultStyleSet => Adapter.DefaultStyleSet;

    #endregion

    public void Dispose() => Dispose(true);


    private PointF OffsetByScroll(PointF location) => new(location.X - ScrollOffset.X, location.Y - ScrollOffset.Y);

    /// <summary>
    /// Where layout has what shows at a point of the window: as much further down as the page is scrolled, unless it is
    /// something that does not go with that.
    /// </summary>
    private PointF InLayout(PointF location)
    {
        var onPage = OffsetByScroll(location);
        var window = OnPage(GetPaintViewport());
        return onPage - new PaintPlan.Scrolled(window).ShiftOf(_paintPlan?.WhatMovesAt(onPage, window));
    }

    /// <summary>The part of the page that shows in <paramref name="window"/>.</summary>
    private RectangleF OnPage(RectangleF window) => new(OffsetByScroll(window.Location), window.Size);

    /// <summary>Whether the mouse is on the page, or on a link or button below its end: a fixed menu may be longer than the page.</summary>
    private bool IsMouseInContainer(PointF location)
    {
        return (location.X >= Location.X
                && location.X <= Location.X + ActualSize.Width
                && location.Y >= Location.Y + ScrollOffset.Y
                && location.Y <= Location.Y + ScrollOffset.Y + ActualSize.Height)
            || GetLinkOrButtonAt(OffsetByScroll(location)) is not null;
    }

    private void Dispose(bool all)
    {
        try
        {
            // First: a disposed container must not go on exchanging cookies for a document it
            // no longer renders. The image downloader was not disposed here at all.
            CancelSubresourceLoads();

            if (all)
            {
                LoadComplete = null;
                LinkClicked = null;
                Refresh = null;
                ScrollChange = null;
                RenderError = null;
                StylesheetLoad = null;
                ImageLoad = null;
            }

            _styleSet = Adapter.DefaultStyleSet;

            Root?.Dispose();
            Root = null;

            _selectionHandler?.Dispose();
            _selectionHandler = null;

            _imageDownloader?.Dispose();
            _imageDownloader = null;

            // Nothing may reach the profile's session or the document through a disposed container.
            _requestTransport = null;
            _documentContext = null;
            DropSubresourceCache();

            // The ledger holds a DomDocument.Mutated subscription; a container that is disposed
            // without Clear() would otherwise keep the document alive through it.
            _boundDocumentInvalidation?.Dispose();
            _boundDocumentInvalidation = null;
        }
        catch
        { }
    }
}
