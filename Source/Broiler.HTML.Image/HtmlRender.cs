using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using Broiler.HTML.Image.Adapters;
using Broiler.HTML.Orchestration;
using Broiler.HTML.Core.Entities;
using Broiler.HTML.Core;
using Broiler.Media.Image;
using Broiler.Graphics.Color;
using Broiler.Graphics.Imaging;
using Broiler.Graphics.Rendering;
using Broiler.CSS;
using Broiler.CSS.Dom;
using Broiler.Layout.IR;

namespace Broiler.HTML.Image;

public static class HtmlRender
{
    /// <summary>Parses CSS into the supported origin-aware renderer style set.</summary>
    public static HtmlStyleSet ParseStyleSet(string stylesheet, bool combineWithDefault = true) =>
        HtmlStyleSet.Parse(stylesheet, combineWithDefault);

    /// <summary>
    /// Parses CSS into the canonical shared model without exposing the legacy
    /// renderer block indexes.
    /// </summary>
    public static CssStyleSheet ParseStyleSheetModel(string stylesheet, bool combineWithDefault = true) =>
        ParseStyleSet(stylesheet, combineWithDefault).StyleSheet;

    public static BBitmap RenderToImageWithStyleSet(
        string html,
        int width,
        int height,
        HtmlStyleSet? styleSet = null,
        BColor backgroundColor = default,
        EventHandler<HtmlStylesheetLoadEventArgs>? stylesheetLoad = null,
        EventHandler<HtmlImageLoadEventArgs>? imageLoad = null,
        string? baseUrl = null,
        float viewportZoom = 1f,
        bool showCanvasFallback = false,
        IReadOnlyDictionary<ulong, ILiveSurface>? canvasSurfaces = null) =>
        RenderToImageCore(html, width, height, backgroundColor == default ? null : backgroundColor,
            styleSet, stylesheetLoad, imageLoad, baseUrl, viewportZoom: viewportZoom, showCanvasFallback: showCanvasFallback, canvasSurfaces: canvasSurfaces);

    public static BBitmap RenderToImageAutoSizedWithStyleSet(
        string html,
        HtmlStyleSet? styleSet = null,
        int maxWidth = 0,
        int maxHeight = 0,
        BColor backgroundColor = default,
        EventHandler<HtmlStylesheetLoadEventArgs>? stylesheetLoad = null,
        EventHandler<HtmlImageLoadEventArgs>? imageLoad = null,
        string? baseUrl = null,
        bool showCanvasFallback = false,
        IReadOnlyDictionary<ulong, ILiveSurface>? canvasSurfaces = null) =>
        RenderToImageAutoSizedCore(html, maxWidth, maxHeight,
            backgroundColor == default ? null : backgroundColor, styleSet, stylesheetLoad, imageLoad, baseUrl, showCanvasFallback, canvasSurfaces);

    public static BBitmap? RenderToImageAtAnchorWithStyleSet(
        string html,
        string elementId,
        int width,
        int height,
        HtmlStyleSet? styleSet = null,
        BColor backgroundColor = default,
        EventHandler<HtmlStylesheetLoadEventArgs>? stylesheetLoad = null,
        EventHandler<HtmlImageLoadEventArgs>? imageLoad = null,
        string? baseUrl = null,
        bool showCanvasFallback = false,
        IReadOnlyDictionary<ulong, ILiveSurface>? canvasSurfaces = null) =>
        RenderToImageAtAnchorCore(html, elementId, width, height,
            backgroundColor == default ? null : backgroundColor, styleSet, stylesheetLoad, imageLoad, baseUrl, showCanvasFallback, canvasSurfaces);

    public static byte[] RenderToPngWithStyleSet(
        string html,
        int width,
        int height,
        BColor backgroundColor,
        HtmlStyleSet? styleSet = null,
        EventHandler<HtmlStylesheetLoadEventArgs>? stylesheetLoad = null,
        EventHandler<HtmlImageLoadEventArgs>? imageLoad = null,
        bool showCanvasFallback = false,
        IReadOnlyDictionary<ulong, ILiveSurface>? canvasSurfaces = null) =>
        RenderToPngCore(html, width, height, backgroundColor, styleSet, stylesheetLoad, imageLoad, showCanvasFallback, canvasSurfaces);

    public static void RenderToFileWithStyleSet(
        string html,
        int width,
        int height,
        string filePath,
        ImageEncodeFormat format,
        int quality = 90,
        HtmlStyleSet? styleSet = null,
        BColor backgroundColor = default,
        EventHandler<HtmlStylesheetLoadEventArgs>? stylesheetLoad = null,
        EventHandler<HtmlImageLoadEventArgs>? imageLoad = null,
        string? baseUrl = null,
        bool showCanvasFallback = false,
        IReadOnlyDictionary<ulong, ILiveSurface>? canvasSurfaces = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);
        using var bitmap = RenderToImageWithStyleSet(
            html, width, height, styleSet, backgroundColor, stylesheetLoad, imageLoad, baseUrl, showCanvasFallback: showCanvasFallback, canvasSurfaces: canvasSurfaces);
        bitmap.Save(filePath, format, quality);
    }

    public static void RenderToFileAutoSizedWithStyleSet(
        string html,
        string filePath,
        HtmlStyleSet? styleSet = null,
        int maxWidth = 0,
        int maxHeight = 0,
        ImageEncodeFormat format = ImageEncodeFormat.Png,
        int quality = 90,
        BColor backgroundColor = default,
        EventHandler<HtmlStylesheetLoadEventArgs>? stylesheetLoad = null,
        EventHandler<HtmlImageLoadEventArgs>? imageLoad = null,
        string? baseUrl = null,
        bool showCanvasFallback = false,
        IReadOnlyDictionary<ulong, ILiveSurface>? canvasSurfaces = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);
        using var bitmap = RenderToImageAutoSizedWithStyleSet(
            html, styleSet, maxWidth, maxHeight, backgroundColor, stylesheetLoad, imageLoad, baseUrl, showCanvasFallback, canvasSurfaces);
        bitmap.Save(filePath, format, quality);
    }

    /// <summary>
    /// Loads a TrueType/OpenType font from a file and registers it with
    /// the rendering adapter so that CSS <c>font-family</c> references
    /// using <paramref name="cssName"/> resolve to it.
    /// </summary>
    /// <param name="path">Absolute path to a .ttf or .otf font file.</param>
    /// <param name="cssName">
    /// Optional CSS family name alias.  When provided, the font will be
    /// accessible under this name in addition to its own family name
    /// (e.g. pass <c>"Ahem"</c> for the WPT Ahem test font).
    /// </param>
    /// <returns>
    /// The font's own family name, or <c>null</c> if loading failed.
    /// </returns>
    public static string? LoadFontFromFile(string path, string? cssName = null)
        => CompatProvider.ImageAdapter.LoadFontFromFile(path, cssName);

    public static bool TryCreatePixelBuffer(object imageHandle, [MaybeNullWhen(false)] out BPixelBuffer pixelBuffer)
    {
        if (imageHandle is ImageAdapter imageAdapter)
        {
            pixelBuffer = imageAdapter.Bitmap.ToPixelBuffer();
            return true;
        }

        pixelBuffer = null;
        return false;
    }

    /// <summary>
    /// The parts of a gradient background to paint as images of their own, for which
    /// <see cref="CreatePixelBuffer(DrawTiledGradientItem, RectangleF, out RectangleF)"/> takes the least time. Where
    /// there are several, they meet edge to edge, and are to be drawn without smoothing so that no seam shows.
    /// </summary>
    /// <param name="shown">The part of the gradient that shows, in the coordinates of the display list.</param>
    public static IReadOnlyList<RectangleF> GetImageParts(DrawTiledGradientItem gradient, RectangleF shown)
    {
        ArgumentNullException.ThrowIfNull(gradient);

        return GradientImage.PartsOf(gradient, shown);
    }

    /// <summary>
    /// Paints a gradient background as an image, for a renderer that draws images but knows no gradients.
    /// </summary>
    /// <param name="shown">The part of the gradient that shows, in the coordinates of the display list.</param>
    /// <param name="source">The part of the image to draw there.</param>
    public static BPixelBuffer CreatePixelBuffer(DrawTiledGradientItem gradient, RectangleF shown, out RectangleF source)
    {
        ArgumentNullException.ThrowIfNull(gradient);

        using var bitmap = GradientImage.Paint(gradient, shown, out source);
        return bitmap.ToPixelBuffer();
    }

    /// <summary>
    /// Paints the letters of a text, filled with the background that shows through them (<c>background-clip: text</c>),
    /// as an image, for a renderer that fills text with one colour only. A text has one if its
    /// <see cref="DrawTextItem.GradientStops"/> are set. Its own colour and shadow are left to the renderer.
    /// </summary>
    /// <param name="shown">The part of the page that is needed, in the coordinates of the display list.</param>
    /// <param name="scale">How many pixels of the image, across and down, make one of the page.</param>
    /// <param name="source">The part of the image to draw there.</param>
    public static BPixelBuffer CreatePixelBuffer(DrawTextItem text, RectangleF shown, int scale, out RectangleF source)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(scale);

        using var bitmap = ItemsImage.Paint(text, shown, scale, out source);
        return bitmap.ToPixelBuffer();
    }

    /// <summary>
    /// Paints display items as an image, for a renderer that cannot draw what they show together: layers that blend, or
    /// that have round corners. What they leave free is transparent, and nothing below them has a part in the result.
    /// </summary>
    /// <param name="shown">The part of the page that is needed, in the coordinates of the display list.</param>
    /// <param name="scale">How many pixels of the image, across and down, make one of the page.</param>
    /// <param name="source">The part of the image to draw there.</param>
    public static BPixelBuffer CreatePixelBuffer(DisplayList items, RectangleF shown, int scale, out RectangleF source)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(scale);

        using var bitmap = ItemsImage.Paint(items.Items, shown, scale, out source);
        return bitmap.ToPixelBuffer();
    }

    /// <summary>
    /// Paints several parts of a page as one image. The outer pixels of each go on around it, as far as one pixel of the page is:
    /// a renderer that magnifies the image mixes in what is beside a part, and a part may be drawn larger than it is.
    /// </summary>
    /// <param name="parts">The parts of the page that are needed, in the coordinates of the display list.</param>
    /// <param name="sources">The part of the image to draw for each of them.</param>
    /// <inheritdoc cref="CreatePixelBuffer(DisplayList, RectangleF, int, out RectangleF)"/>
    public static BPixelBuffer CreatePixelBuffer(DisplayList items, IReadOnlyList<RectangleF> parts, int scale, out RectangleF[] sources)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentOutOfRangeException.ThrowIfZero(parts.Count);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(scale);

        using var bitmap = ItemsImage.Paint(items.Items, parts, room: 1, scale, out sources);
        return bitmap.ToPixelBuffer();
    }

    private static BBitmap RenderToImageCore(string html, int width, int height,
        BColor? backgroundColor,
        HtmlStyleSet? styleSet,
        EventHandler<HtmlStylesheetLoadEventArgs>? stylesheetLoad,
        EventHandler<HtmlImageLoadEventArgs>? imageLoad,
        string? baseUrl,
        int embedDepth = 0,
        float viewportZoom = 1f,
        bool showCanvasFallback = false,
        IReadOnlyDictionary<ulong, ILiveSurface>? canvasSurfaces = null)
    {
        var bgColor = backgroundColor ?? BColor.White;
        var bitmap = new BBitmap(width, height);

        if (!string.IsNullOrEmpty(html))
        {
            using var container = new HtmlContainer();
            container.Location = new PointF(0, 0);
            container.MaxSize = new SizeF(width, height);
            container.AvoidAsyncImagesLoading = true;
            container.AvoidImagesLateLoading = true;
            container.ShowsCanvasFallback = showCanvasFallback;
            container.CanvasSurfaces = canvasSurfaces;
            container.ViewportZoom = viewportZoom;

            if (stylesheetLoad != null)
                container.StylesheetLoad += stylesheetLoad;
            if (imageLoad != null)
                container.ImageLoad += imageLoad;

            container.SetHtmlWithStyleSet(html, styleSet, baseUrl);

            if (backgroundColor is null)
                bgColor = ResolveCanvasBackground(container, bgColor);

            // CSS Color Adjust §2.4: a nested browsing context whose used colour scheme matches its
            // embedding element's has a *transparent* canvas — no UA backdrop — so the embedder
            // shows through wherever the document propagates no background of its own. Erasing to
            // transparent is what leaves it showing: the frame composites over the page rather than
            // replacing it (see BlitOnto). A background the document really does propagate is
            // painted by PaintWalker.EmitCanvasBackground either way, so only the UA's own backdrop
            // is dropped here. Nothing pinned means "not embedded", so a top-level document erases
            // to its resolved canvas colour exactly as before.
            bitmap.Erase(
                Broiler.Layout.Engine.EmbeddedCanvas.PaintsOpaqueBackdrop(container.GetRootColorScheme())
                    ? bgColor
                    : BColor.Transparent);

            var clip = new RectangleF(0, 0, width, height);
            container.PerformLayout(bitmap, clip);
            container.PerformPaint(bitmap, clip);

            // Nested browsing contexts (<object type="text/html">, <iframe>,
            // <frame>): rasterise each embedded document at its content-box size
            // and composite it over the box.  Depth-bounded to stop a document
            // that (transitively) embeds itself.
            if (embedDepth < MaxEmbeddedDocumentDepth && container.LatestFragmentTree is { } tree)
                CompositeEmbeddedDocuments(tree, bitmap, stylesheetLoad, imageLoad, embedDepth, showCanvasFallback, canvasSurfaces);
        }
        else
        {
            bitmap.Erase(bgColor);
        }

        return bitmap;
    }

    private const int MaxEmbeddedDocumentDepth = 4;

    /// <summary>
    /// Walks the laid-out fragment tree and composites every embedded document
    /// (<see cref="Layout.IR.Fragment.EmbeddedDocumentHtml"/>) over its box by
    /// recursively rendering it at the box's content-box size.
    /// </summary>
    private static void CompositeEmbeddedDocuments(
        Layout.IR.Fragment fragment,
        BBitmap target,
        EventHandler<HtmlStylesheetLoadEventArgs>? stylesheetLoad,
        EventHandler<HtmlImageLoadEventArgs>? imageLoad,
        int embedDepth,
        bool showCanvasFallback,
        IReadOnlyDictionary<ulong, ILiveSurface>? canvasSurfaces)
    {
        if (!string.IsNullOrEmpty(fragment.EmbeddedDocumentHtml))
        {
            var border = fragment.Border;
            var padding = fragment.Padding;

            // Content box = border box minus border and padding (mirrors the
            // replaced-image destination rect in PaintWalker.EmitReplacedImage).
            int dx = (int)Math.Round(fragment.Location.X + (float)(border.Left + padding.Left));
            int dy = (int)Math.Round(fragment.Location.Y + (float)(border.Top + padding.Top));
            int dw = (int)Math.Round(fragment.Size.Width
                - (float)(border.Left + border.Right + padding.Left + padding.Right));
            int dh = (int)Math.Round(fragment.Size.Height
                - (float)(border.Top + border.Bottom + padding.Top + padding.Bottom));

            // Guard against a pathologically large embedded box (e.g. a frameset
            // track that still resolves to billions of pixels): allocating its
            // RGBA buffer would overflow Int32 and throw, crashing the whole page
            // render.  Anything that large is off-screen anyway, so skip it.
            bool fitsAllocation = (long)dw * dh * 4 <= int.MaxValue;

            if (dw > 0 && dh > 0 && fitsAllocation)
            {
                // A frame in a printed page is printed too, and its media queries are about its own size. The scope of an
                // embedded document leaves the page, and with it the paper.
                bool isPrinted = CssPagedMedia.Active;

                // CSS Color Adjust §2.4: whether this frame's canvas is opaque is decided against
                // *this element's* used colour scheme, not the containing document's — an <iframe>
                // may carry its own `color-scheme`, and WPT
                // color-scheme-iframe-background(-mismatch-opaque-cross-origin-003) turn on exactly
                // that distinction. Scoped to this frame's render, so sibling and nested frames
                // each compare against their own embedding element.
                using var embedded = Broiler.Layout.Engine.EmbeddedCanvas.Pin(fragment.Style.ColorScheme);
                using var printed = isPrinted ? CssPagedMedia.Pin(dw, dh) : null;
                using var sub = RenderToImageCore(
                    fragment.EmbeddedDocumentHtml, dw, dh,
                    backgroundColor: null,          // resolve the embedded document's own canvas background
                    styleSet: null,                 // the embedded document parses its own styles
                    stylesheetLoad, imageLoad,
                    fragment.EmbeddedDocumentBaseUrl,
                    embedDepth + 1,
                    showCanvasFallback: showCanvasFallback, canvasSurfaces: canvasSurfaces);
                BlitOnto(target, sub, dx, dy);
            }
        }

        foreach (var child in fragment.Children)
            CompositeEmbeddedDocuments(child, target, stylesheetLoad, imageLoad, embedDepth, showCanvasFallback, canvasSurfaces);
    }

    /// <summary>Composites <paramref name="source"/> onto <paramref name="target"/> at
    /// (<paramref name="destX"/>, <paramref name="destY"/>), clipped to the target.
    /// <para>
    /// Source-over rather than a copy, because a frame's canvas may legitimately be transparent
    /// (CSS Color Adjust §2.4): copying would punch the embedder out instead of letting it show
    /// through. A fully opaque frame — every frame, before that rule was modelled — still takes the
    /// copy path, so this is byte-identical for one.
    /// </para></summary>
    private static void BlitOnto(BBitmap target, BBitmap source, int destX, int destY)
    {
        for (int y = 0; y < source.Height; y++)
        {
            int ty = destY + y;
            if ((uint)ty >= (uint)target.Height)
                continue;
            for (int x = 0; x < source.Width; x++)
            {
                int tx = destX + x;
                if ((uint)tx >= (uint)target.Width)
                    continue;
                target.SetPixel(tx, ty, BlendOver(source.GetPixel(x, y), target.GetPixel(tx, ty)));
            }
        }
    }

    /// <summary>
    /// Porter-Duff source-over of <paramref name="source"/> onto <paramref name="destination"/>,
    /// on straight (non-premultiplied) alpha.
    /// </summary>
    private static BColor BlendOver(BColor source, BColor destination)
    {
        if (source.A == 255 || destination.A == 0)
            return source;
        if (source.A == 0)
            return destination;

        float sa = source.A / 255f;
        float da = destination.A / 255f;
        float outA = sa + da * (1f - sa);
        if (outA <= 0f)
            return BColor.Transparent;

        byte Channel(byte s, byte d) =>
            (byte)Math.Clamp((int)Math.Round((s * sa + d * da * (1f - sa)) / outA), 0, 255);

        return BColor.FromArgb(
            (byte)Math.Clamp((int)Math.Round(outA * 255f), 0, 255),
            Channel(source.R, destination.R),
            Channel(source.G, destination.G),
            Channel(source.B, destination.B));
    }

    private static BBitmap RenderToImageAutoSizedCore(string html, int maxWidth, int maxHeight,
        BColor? backgroundColor,
        HtmlStyleSet? styleSet,
        EventHandler<HtmlStylesheetLoadEventArgs>? stylesheetLoad,
        EventHandler<HtmlImageLoadEventArgs>? imageLoad,
        string? baseUrl,
        bool showCanvasFallback,
        IReadOnlyDictionary<ulong, ILiveSurface>? canvasSurfaces)
    {
        if (string.IsNullOrEmpty(html))
            return new BBitmap(1, 1);

        var bgColor = backgroundColor ?? BColor.White;

        using var container = new HtmlContainer();
        container.AvoidAsyncImagesLoading = true;
        container.AvoidImagesLateLoading = true;
        container.ShowsCanvasFallback = showCanvasFallback;
        container.CanvasSurfaces = canvasSurfaces;

        if (stylesheetLoad != null)
            container.StylesheetLoad += stylesheetLoad;
        if (imageLoad != null)
            container.ImageLoad += imageLoad;

        // A text whose size is a part of one that goes by the window gets that while the page is styled, before the first layout.
        // It would have none in a window of no size.
        CssLengthParser.SetViewportSize(maxWidth > 0 ? maxWidth : 99999, EndlessWindow.UsualHeight);
        container.SetHtmlWithStyleSet(html, styleSet, baseUrl);

        if (backgroundColor is null)
            bgColor = ResolveCanvasBackground(container, bgColor);

        var minSize = new SizeF(0, 0);
        var maxSize = new SizeF(maxWidth, maxHeight);
        var finalSize = MeasureHtml(container, minSize, maxSize);

        int w = Math.Max(1, (int)Math.Ceiling(finalSize.Width));
        int h = Math.Max(1, (int)Math.Ceiling(finalSize.Height));

        if (maxWidth < 1 && w > 4096)
            w = 4096;

        if (maxHeight > 0 && h > maxHeight)
            h = maxHeight;

        container.MaxSize = new SizeF(w, h);

        var bitmap = new BBitmap(w, h);
        bitmap.Erase(bgColor);

        var clip = new RectangleF(0, 0, w, h);
        container.PerformPaint(bitmap, clip);

        return bitmap;
    }

    private static byte[] RenderToPngCore(string html, int width, int height,
        BColor? backgroundColor,
        HtmlStyleSet? styleSet,
        EventHandler<HtmlStylesheetLoadEventArgs>? stylesheetLoad,
        EventHandler<HtmlImageLoadEventArgs>? imageLoad,
        bool showCanvasFallback,
        IReadOnlyDictionary<ulong, ILiveSurface>? canvasSurfaces)
    {
        using var bitmap = RenderToImageCore(html, width, height, backgroundColor, styleSet, stylesheetLoad, imageLoad, null, showCanvasFallback: showCanvasFallback, canvasSurfaces: canvasSurfaces);
        return bitmap.Encode(ImageEncodeFormat.Png, 100);
    }

    private static BBitmap? RenderToImageAtAnchorCore(string html, string elementId, int width, int height,
        BColor? backgroundColor,
        HtmlStyleSet? styleSet,
        EventHandler<HtmlStylesheetLoadEventArgs>? stylesheetLoad,
        EventHandler<HtmlImageLoadEventArgs>? imageLoad,
        string? baseUrl,
        bool showCanvasFallback,
        IReadOnlyDictionary<ulong, ILiveSurface>? canvasSurfaces)
    {
        ArgumentException.ThrowIfNullOrEmpty(elementId);

        if (string.IsNullOrEmpty(html))
            return null;

        const int LayoutMaxHeight = 99999;

        var bgColor = backgroundColor ?? BColor.White;

        using var container = new HtmlContainer();
        container.AvoidAsyncImagesLoading = true;
        container.AvoidImagesLateLoading = true;
        container.ShowsCanvasFallback = showCanvasFallback;
        container.CanvasSurfaces = canvasSurfaces;
        container.MaxSize = new SizeF(width, LayoutMaxHeight);

        if (stylesheetLoad != null)
            container.StylesheetLoad += stylesheetLoad;
        if (imageLoad != null)
            container.ImageLoad += imageLoad;

        container.SetHtmlWithStyleSet(html, styleSet, baseUrl);

        if (backgroundColor is null)
            bgColor = ResolveCanvasBackground(container, bgColor);

        container.PerformLayout(new RectangleF(0, 0, width, LayoutMaxHeight));

        var anchorRect = container.GetElementRectangle(elementId);
        if (anchorRect is null)
            return null;

        float scrollY = anchorRect.Value.Y;
        container.Location = new PointF(0, scrollY);
        container.MaxSize = new SizeF(width, height);

        var bitmap = new BBitmap(width, height);
        bitmap.Erase(bgColor);
        container.PerformPaint(bitmap, new RectangleF(0, scrollY, width, height), new PointF(0, -scrollY));

        return bitmap;
    }

    private static SizeF MeasureHtml(HtmlContainer container, SizeF minSize, SizeF maxSize)
    {
        // Create a small temporary surface for measurement
        using var measureBitmap = new BBitmap(1, 1);
        var clip = new RectangleF(0, 0, 99999, 99999);

        using var g = measureBitmap.OpenGraphics(clip);
        return HtmlRendererUtils.MeasureHtmlByRestrictions(g, container.HtmlContainerInt, minSize, maxSize);
    }

    /// <summary>
    /// Reads the root element's computed background color from the container.
    /// Returns the supplied
    /// <paramref name="fallback"/> when the root has no explicit background.
    /// </summary>
    private static BColor ResolveCanvasBackground(HtmlContainer container, BColor fallback)
    {
        var rootBg = container.GetRootBackgroundColor();
        if (!rootBg.IsEmpty && rootBg.A > 0)
            return new BColor(rootBg.R, rootBg.G, rootBg.B, rootBg.A);

        return fallback;
    }
}
