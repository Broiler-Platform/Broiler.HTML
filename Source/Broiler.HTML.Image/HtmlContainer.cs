using System;
using System.Collections.Generic;
using System.Drawing;
using Broiler.HTML.Adapters;
using Broiler.HTML.Image.Adapters;
using Broiler.HTML.Orchestration;
using Broiler.HTML.Core.Entities;
using Broiler.Layout.IR;
using Broiler.HTML.Core;
using Broiler.Graphics.Color;
using Broiler.Graphics.Adapters;
using Broiler.Graphics.Rendering;
using Broiler.Net.Http;
using Broiler.Dom.Html;
using Broiler.Dom;
using Broiler.Layout;

namespace Broiler.HTML.Image;

public sealed class HtmlContainer : IDisposable
{
    public HtmlContainer()
    {
        HtmlContainerInt = new HtmlContainerInt(CompatProvider.ImageAdapter, HandlerFactory.Instance);
        HtmlContainerInt.SetMargins(0);
        HtmlContainerInt.PageSize = new SizeF(99999, 99999);
    }

    public event EventHandler LoadComplete
    {
        add { HtmlContainerInt.LoadComplete += value; }
        remove { HtmlContainerInt.LoadComplete -= value; }
    }

    public event EventHandler<HtmlLinkClickedEventArgs> LinkClicked
    {
        add { HtmlContainerInt.LinkClicked += value; }
        remove { HtmlContainerInt.LinkClicked -= value; }
    }

    public event EventHandler<HtmlRefreshEventArgs> Refresh
    {
        add { HtmlContainerInt.Refresh += value; }
        remove { HtmlContainerInt.Refresh -= value; }
    }

    public event EventHandler<HtmlScrollEventArgs> ScrollChange
    {
        add { HtmlContainerInt.ScrollChange += value; }
        remove { HtmlContainerInt.ScrollChange -= value; }
    }

    public event EventHandler<HtmlRenderErrorEventArgs> RenderError
    {
        add { HtmlContainerInt.RenderError += value; }
        remove { HtmlContainerInt.RenderError -= value; }
    }

    public event EventHandler<HtmlStylesheetLoadEventArgs> StylesheetLoad
    {
        add { HtmlContainerInt.StylesheetLoad += value; }
        remove { HtmlContainerInt.StylesheetLoad -= value; }
    }

    public event EventHandler<HtmlImageLoadEventArgs> ImageLoad
    {
        add { HtmlContainerInt.ImageLoad += value; }
        remove { HtmlContainerInt.ImageLoad -= value; }
    }

    internal HtmlContainerInt HtmlContainerInt { get; }

    /// <summary>
    /// The most recent <see cref="Fragment"/> tree built after layout.
    /// Available after <see cref="PerformLayout(RectangleF)"/> has been called.
    /// </summary>
    public Fragment? LatestFragmentTree => HtmlContainerInt.LatestFragmentTree;

    public bool AvoidAsyncImagesLoading
    {
        get => HtmlContainerInt.AvoidAsyncImagesLoading;
        set => HtmlContainerInt.AvoidAsyncImagesLoading = value;
    }

    public bool AvoidImagesLateLoading
    {
        get => HtmlContainerInt.AvoidImagesLateLoading;
        set => HtmlContainerInt.AvoidImagesLateLoading = value;
    }

    /// <summary>
    /// Whether the images this container loads are read for their size alone, from their headers, and
    /// none is decoded: for a container a host lays out for its geometry (<see cref="GetLayoutGeometry"/>)
    /// and never paints, since there are no pixels to paint. Set it before the document.
    /// See <see cref="HtmlContainerInt.ImageSizesOnly"/>.
    /// </summary>
    public bool ImageSizesOnly
    {
        get => HtmlContainerInt.ImageSizesOnly;
        set => HtmlContainerInt.ImageSizesOnly = value;
    }

    public PointF ScrollOffset
    {
        get => HtmlContainerInt.ScrollOffset;
        set => HtmlContainerInt.ScrollOffset = value;
    }

    /// <summary>
    /// Uniform document-root viewport zoom (pinch-zoom / <c>html { zoom }</c>) applied at paint;
    /// default 1. See <see cref="HtmlContainerInt.ViewportZoom"/>.
    /// </summary>
    public float ViewportZoom
    {
        get => HtmlContainerInt.ViewportZoom;
        set => HtmlContainerInt.ViewportZoom = value;
    }

    public SizeF MaxSize
    {
        get => HtmlContainerInt.MaxSize;
        set => HtmlContainerInt.MaxSize = value;
    }

    /// <summary>
    /// The page a paged layout fills, in CSS pixels: a page height under 90000 makes the layout
    /// paginate - forced breaks, boxes that must not be split, and lines that would straddle a page
    /// boundary move to the next page, the page origin being <see cref="Location"/>. The default,
    /// 99999 by 99999, is continuous media. A print path sets it to the page area for
    /// <see cref="PerformLayout(RectangleF)"/> and back to the default before it asks for the
    /// display list, which would otherwise be clipped to the first page.
    /// </summary>
    public SizeF PageSize
    {
        get => HtmlContainerInt.PageSize;
        set => HtmlContainerInt.PageSize = value;
    }

    /// <summary>
    /// True when the document was parsed in quirks mode. <see cref="GetHtml"/> writes no doctype,
    /// so a host laying the serialized document out again - to print it - reads this to keep the
    /// copy in the same mode rather than let it fall into quirks.
    /// </summary>
    public bool IsQuirksMode => HtmlContainerInt.IsQuirksMode;

    public SizeF ActualSize
    {
        get => HtmlContainerInt.ActualSize;
        internal set => HtmlContainerInt.ActualSize = value;
    }

    public PointF Location
    {
        get => HtmlContainerInt.Location;
        set => HtmlContainerInt.Location = value;
    }

    /// <summary>
    /// Optional base URL used to resolve relative <c>href</c> values in links.
    /// When set, relative paths (e.g. <c>./page.html</c>, <c>../section/index.html</c>)
    /// are resolved against this URL before navigation.
    /// </summary>
    public string? BaseUrl
    {
        get => HtmlContainerInt.BaseUrl;
        set => HtmlContainerInt.BaseUrl = value;
    }

    /// <summary>
    /// The host's network session (the profile's <see cref="IBrowserRequestTransport"/>) for this
    /// container's images, <c>&lt;link&gt;</c> stylesheets and <c>@font-face</c> fonts. They are sent
    /// as subresource requests of <see cref="DocumentContext"/>, so they carry and store the profile's
    /// cookies under Fetch's credentials and CORS rules. <see langword="null"/> (the default) loads
    /// them through process-wide clients that send and store no cookies.
    /// See <see cref="HtmlContainerInt.RequestTransport"/>.
    /// </summary>
    public IBrowserRequestTransport? RequestTransport
    {
        get => HtmlContainerInt.RequestTransport;
        set => HtmlContainerInt.RequestTransport = value;
    }

    /// <summary>
    /// The identity of the document this container renders: the client of every request sent through
    /// <see cref="RequestTransport"/>. Never derived from <see cref="BaseUrl"/>; a transport without it
    /// loads no network subresources. See <see cref="HtmlContainerInt.DocumentContext"/>.
    /// </summary>
    public DocumentRequestContext? DocumentContext
    {
        get => HtmlContainerInt.DocumentContext;
        set => HtmlContainerInt.DocumentContext = value;
    }

    /// <summary>
    /// Makes this container answer its transport loads from <paramref name="source"/>'s in-memory
    /// subresource cache, and add to it, when both render the same document: the same
    /// <see cref="RequestTransport"/> and the same <see cref="DocumentContext"/> object. A host that
    /// builds several containers for one document (one per painted frame of a page that is still
    /// loading, then one for the finished page) then fetches each image, stylesheet and font once.
    /// Call it after setting both properties and before setting the document.
    /// See <see cref="HtmlContainerInt.ShareSubresourceCacheWith"/>.
    /// </summary>
    /// <returns>True when the cache is shared; false, changing nothing, for another transport or document.</returns>
    public bool ShareSubresourceCacheWith(HtmlContainer source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return HtmlContainerInt.ShareSubresourceCacheWith(source.HtmlContainerInt);
    }

    public void SetHtmlWithStyleSet(string htmlSource, HtmlStyleSet? baseStyleSet = null, string? baseUrl = null) =>
        HtmlContainerInt.SetHtmlWithStyleSet(htmlSource, baseStyleSet, baseUrl);

    /// <summary>
    /// Binds a parsed document. Its doctype says whether it is in quirks mode, so the caller need not publish the mode on its thread.
    /// See <see cref="HtmlContainerInt.SetDocumentWithStyleSet"/>.
    /// </summary>
    public void SetDocumentWithStyleSet(DomDocument document, HtmlStyleSet? baseStyleSet = null, string? baseUrl = null) =>
        HtmlContainerInt.SetDocumentWithStyleSet(document, baseStyleSet, baseUrl);

    /// <summary>
    /// HtmlBridge Phase 4 (P4.4b): host callback mapping a nested-browsing-context container
    /// element to its referenced content <see cref="DomDocument"/>, forwarded to the
    /// DOM→box builder so a severed sub-document (no in-tree <c>#subdoc-root</c> child) is still
    /// projected into the box tree. Null on the renderer's own parse paths.
    /// </summary>
    public Func<DomElement, DomDocument?>? ContentDocumentResolver
    {
        get => HtmlContainerInt.ContentDocumentResolver;
        set => HtmlContainerInt.ContentDocumentResolver = value;
    }

    /// <summary>
    /// The form controls' user-edited state: the dirty value <see cref="SetEditableInputValueAtDocumentPoint"/>
    /// records, which the rendering shows in place of a field's default value and which survives
    /// <see cref="RestyleDocument"/>. A host that keeps the document's form state itself can hand its own
    /// instance here, so the rendering shows the values it holds.
    /// </summary>
    public HtmlFormState FormState
    {
        get => HtmlContainerInt.FormState;
        set => HtmlContainerInt.FormState = value;
    }

    /// <summary>
    /// What is drawn on the canvases of the document, by the numbers under which it names them. A scripting host has them: with
    /// Broiler.HtmlBridge, they are the <c>CanvasSurfaces</c> of the session that the document comes from. To be set before the
    /// document. The pictures can change afterwards: whoever paints the page gets the newest ones, and nothing is laid out again.
    /// </summary>
    public IReadOnlyDictionary<ulong, ILiveSurface>? CanvasSurfaces
    {
        get => HtmlContainerInt.CanvasSurfaces;
        set => HtmlContainerInt.CanvasSurfaces = value;
    }

    /// <summary>
    /// Whether the user has visited a page, asked of each link's resolved URL so that <c>:visited</c>
    /// styles it, in colour only. Null means no link is visited. Read when the document is styled, on
    /// several threads at once.
    /// </summary>
    public Func<Uri, bool>? VisitedLinkPredicate
    {
        get => HtmlContainerInt.VisitedLinkPredicate;
        set => HtmlContainerInt.VisitedLinkPredicate = value;
    }

    /// <summary>
    /// The fragment of the URL the document was navigated to, whose element is <c>:target</c>; null for
    /// none. A target a scripting host stamped wins. Read when the document is styled.
    /// </summary>
    public string? TargetFragment
    {
        get => HtmlContainerInt.TargetFragment;
        set => HtmlContainerInt.TargetFragment = value;
    }

    /// <summary>
    /// Whether layout places anchor-positioned boxes itself -- <c>position-area</c>, <c>anchor()</c>,
    /// <c>position-try</c> and the rest -- as a scripting host that leaves them to the renderer needs. Off by
    /// default, when a box with an anchor is laid out as though it had none.
    /// </summary>
    public bool PlacesAnchoredBoxes
    {
        get => HtmlContainerInt.PlacesAnchoredBoxes;
        set => HtmlContainerInt.PlacesAnchoredBoxes = value;
    }

    /// <summary>
    /// Whether a <c>&lt;canvas&gt;</c> shows what stands between its tags, as HTML §4.12.5 has it where no scripts run. Off by default, when
    /// it is a transparent picture of the size its attributes give, for a scripting host to draw. Read when the document is styled.
    /// </summary>
    public bool ShowsCanvasFallback
    {
        get => HtmlContainerInt.ShowsCanvasFallback;
        set => HtmlContainerInt.ShowsCanvasFallback = value;
    }

    /// <summary>
    /// Styles the document again as it is now, without parsing it again -- after a change of what
    /// <see cref="TargetFragment"/> or <see cref="VisitedLinkPredicate"/> answers. Values the user typed
    /// into its fields stay.
    /// </summary>
    public void RestyleDocument() => HtmlContainerInt.RestyleDocument();

    /// <summary>
    /// The page as HTML, for a host that prints it or lays controls of its own over the fields: all of its elements with all of their text, hidden or
    /// not, and with what the user typed into its fields. The elements are in the order of their boxes.
    /// </summary>
    /// <remarks>
    /// What only the renderer adds is not in it, such as placeholders, and what a style sheet has before and after an element. The marker inside of a
    /// list item still is, since it is a box like any other. It has no doctype (<see cref="IsQuirksMode"/>).
    /// </remarks>
    public string GetHtml(HtmlGenerationStyle styleGen = HtmlGenerationStyle.Inline) => HtmlContainerInt.GetHtml(styleGen);

    public string? GetAttributeAt(PointF location, string attribute) => HtmlContainerInt.GetAttributeAt(location, attribute);

    public FormInputElementData<RectangleF>? GetEditableInputAt(PointF location) =>
        HtmlContainerInt.GetEditableInputAt(location);

    public FormInputElementData<RectangleF>? GetEditableInputAtDocumentPoint(PointF documentLocation) =>
        HtmlContainerInt.GetEditableInputAtDocumentPoint(documentLocation);

    public bool SetEditableInputValueAtDocumentPoint(PointF documentLocation, string value) =>
        HtmlContainerInt.SetEditableInputValueAtDocumentPoint(documentLocation, value);

    public string? GetLinkAt(PointF location) => HtmlContainerInt.GetLinkAt(location);

    public HtmlLinkClickedEventArgs? GetLinkTargetAt(PointF location) => HtmlContainerInt.GetLinkTargetAt(location);

    public void PerformLayout() => PerformLayout(new RectangleF(0, 0, 99999, 99999));

    public void PerformLayout(BBitmap bitmap, RectangleF clip)
    {
        ArgumentNullException.ThrowIfNull(bitmap);

        using var g = bitmap.OpenGraphics(clip);
        HtmlContainerInt.PerformLayout(g);
    }

    /// <summary>
    /// Performs layout using an internal temporary surface so callers that only
    /// need layout side effects (for example <see cref="LatestFragmentTree"/> or
    /// <see cref="GetElementRectangle(string)"/>) do not need to construct backend objects.
    /// </summary>
    /// <remarks>
    /// The surface is one pixel whatever the size of <paramref name="clip"/>: layout measures text through
    /// it and draws nothing on it.
    /// </remarks>
    public void PerformLayout(RectangleF clip)
    {
        using var bitmap = new BBitmap(1, 1);
        PerformLayout(bitmap, clip);
    }

    public void PerformPaint(BBitmap bitmap, RectangleF clip)
    {
        ArgumentNullException.ThrowIfNull(bitmap);

        using var g = bitmap.OpenGraphics(clip);
        HtmlContainerInt.PerformPaint(g);
    }

    public void PerformPaint(BBitmap bitmap, RectangleF clip, PointF translation)
    {
        ArgumentNullException.ThrowIfNull(bitmap);

        using var g = bitmap.OpenGraphics(clip, translation);
        HtmlContainerInt.PerformPaint(g);
    }

    public DisplayList CreateDisplayList() => HtmlContainerInt.CreateDisplayList();

    /// <summary>
    /// Returns the bounding rectangle of the element with the specified <paramref name="elementId"/>,
    /// or <c>null</c> if no such element exists.  Useful for scrolling to an anchor target
    /// (e.g.&nbsp;<c>#top</c>).
    /// Requires <see cref="SetHtmlWithStyleSet"/> and <see cref="PerformLayout(RectangleF)"/> to have been called first.
    /// </summary>
    public RectangleF? GetElementRectangle(string elementId) => HtmlContainerInt.GetElementRectangle(elementId);

    /// <summary>
    /// Lays out the bound document headlessly at <paramref name="viewport"/> (using an
    /// internal temporary surface for text measurement — no paint backend required) and
    /// returns per-element box geometry from the real layout tree, keyed by the canonical
    /// <see cref="DomElement"/>. Intended for consumers (for example the script
    /// bridge) that need accurate element geometry without constructing a graphics backend.
    /// Requires the document to have been bound via <see cref="SetDocumentWithStyleSet"/>.
    /// </summary>
    public IReadOnlyDictionary<DomElement, BoxGeometry> GetLayoutGeometry(SizeF viewport)
    {
        MaxSize = viewport;
        PerformLayout(new RectangleF(0, 0, viewport.Width, viewport.Height));
        return HtmlContainerInt.CollectLayoutGeometry();
    }

    /// <summary>
    /// Returns all links found in the parsed HTML document.
    /// Requires <see cref="SetHtmlWithStyleSet"/> to have been called first.
    /// Each link includes its <c>id</c>, <c>href</c>, and bounding rectangle.
    /// </summary>
    public List<LinkElementData<RectangleF>> GetLinks() => HtmlContainerInt.GetLinks();

    /// <summary>Raised when selection input changes the painted document.</summary>
    public event Action? SelectionInvalidated;

    public bool IsSelecting => HtmlContainerInt.IsSelecting;

    public string? GetSelectedText() => HtmlContainerInt.GetSelectedText();

    /// <summary>Whether the viewport point is over text the document selection can reach.</summary>
    public bool HasSelectableTextAt(PointF location) => HtmlContainerInt.HasSelectableTextAt(location);

    public void ClearSelectionOutside(PointF location) =>
        HtmlContainerInt.ClearSelectionOutside(CreateControl(location, false, false), location);

    public void HandleMouseDown(PointF location, bool leftButton = true, bool rightButton = false)
    {
        var control = CreateControl(location, leftButton, rightButton);
        HtmlContainerInt.HandleMouseDown(control, location);
    }

    public void HandleMouseUp(PointF location, bool leftButton = true, bool rightButton = false) =>
        HandleMouseUp(location, leftButton, rightButton, activateLink: true);

    public void HandleMouseUp(PointF location, bool leftButton, bool rightButton, bool activateLink)
    {
        var control = CreateControl(location, leftButton, rightButton);
        HtmlContainerInt.HandleMouseUp(control, location, new BMouseEvent(leftButton), activateLink);
    }

    public void HandleMouseMove(PointF mousePos, bool leftButton = false, bool rightButton = false)
    {
        var control = CreateControl(mousePos, leftButton, rightButton);
        HtmlContainerInt.HandleMouseMove(control, mousePos);
    }

    public void HandleMouseLeave()
    {
        var control = CreateControl(PointF.Empty, false, false);
        HtmlContainerInt.HandleMouseLeave(control);
    }

    public void HandleKeyDown(bool controlKey, bool aKeyCode, bool cKeyCode)
    {
        var control = CreateControl(PointF.Empty, false, false);
        HtmlContainerInt.HandleKeyDown(control, new BKeyEvent(controlKey, aKeyCode, cKeyCode));
    }

    /// <summary>
    /// Returns the computed background color of the root CSS box, or
    /// <see cref="BColor.Empty"/> when the root has no explicit (non-transparent)
    /// background.  Requires <see cref="SetHtmlWithStyleSet"/> to have been called first.
    /// Per the CSS 2.1 canvas background model (§14.2), the canvas background
    /// is taken from the root element; if that is transparent, the body
    /// element's background is used instead.
    /// </summary>
    public BColor GetRootBackgroundColor() => HtmlContainerInt.GetRootBackgroundColor();

    /// <summary>
    /// The computed <c>color-scheme</c> of the document's root element. A frame's canvas is
    /// transparent unless this differs from the embedding element's (CSS Color Adjust §2.4).
    /// </summary>
    public string? GetRootColorScheme() => HtmlContainerInt.GetRootColorScheme();

    public void Dispose() => HtmlContainerInt.Dispose();

    private ControlAdapter CreateControl(PointF mouseLocation, bool leftButton, bool rightButton) =>
        new(mouseLocation, leftButton, rightButton, SelectionInvalidated);
}
