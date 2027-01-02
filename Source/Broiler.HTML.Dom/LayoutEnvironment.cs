using System;
using System.Collections.Generic;
using System.Drawing;
using Broiler.Dom;
using Broiler.Graphics.Adapters;
using Broiler.Graphics.Color;
using Broiler.Graphics.Text;
using Broiler.HTML.Core;
using Broiler.HTML.Core.Entities;
using Broiler.HTML.Core.Utils;
using Broiler.Layout;

namespace Broiler.HTML.Dom;

/// <summary>
/// Renderer-side <see cref="ILayoutEnvironment"/> adapter for the extracted
/// layout component. It
/// forwards layout's metric, font, colour, refresh and initial-containing-block
/// requests to the owning <see cref="IHtmlContainerInt"/> and the active
/// <see cref="BGraphics"/> surface, so the layout code depends only on the
/// backend-neutral environment interface.
/// </summary>
/// <remarks>
/// The instance is owned by the container and created when the root box is bound
/// (so it is available before the first layout pass, e.g. for pre-layout font/colour
/// resolution). The graphics surface changes per layout pass and is supplied via
/// <see cref="SetGraphics"/>; only the text-measurement members require it.
/// Pictures have an environment of their own (<see cref="PictureLayoutEnvironment"/>).
/// </remarks>
internal class HtmlLayoutEnvironment(IHtmlContainerInt container) : ILayoutEnvironment
{
    private BGraphics? _graphics;

    // CSS default object size for a replaced element with no intrinsic size
    // (CSS Images §5.3 / CSS2 §10.3.2).
    private const double DefaultObjectWidth = 300;
    private const double DefaultObjectHeight = 150;

    /// <summary>For layout, a page this high does not end.</summary>
    private const float ContinuousPageHeight = 90000, Endless = 99999;

    /// <summary>The height of a picture with a shape and no size as long as nobody knows how much room it has. With none at all it would lose its shape.</summary>
    private const double WithoutRoom = 0.001;

    /// <summary>How wide pictures that have a shape and no size can be where they are, as soon as that is known.</summary>
    public virtual Dictionary<object, double> RoomFor { get; } = new(ReferenceEqualityComparer.Instance);

    /// <summary>Sets the graphics surface for the current layout pass (used by text measurement).</summary>
    public void SetGraphics(BGraphics graphics) => _graphics = graphics;

    /// <summary>The graphics surface of the current layout pass.</summary>
    internal virtual BGraphics Graphics => _graphics ?? throw new InvalidOperationException("No graphics surface has been set for the current layout pass.");

    public ILayoutFont GetFont(string family, double size, LayoutFontStyle style, string? fontFeatures = null)
        => container.GetFont(family, size, (FontStyle)(int)style, fontFeatures);

    public SizeF MeasureText(ILayoutFont font, string text) => Graphics.MeasureString(text, (BFont)font);

    public void MeasureText(ILayoutFont font, string text, double maxWidth, out int charFit, out double charFitWidth)
        => Graphics.MeasureString(text, (BFont)font, maxWidth, out charFit, out charFitWidth);

    public RectangleF MeasureInk(ILayoutFont font, string text) =>
        Graphics is ITextInkMeasurer measurer ? measurer.MeasureInk(text, (BFont)font) : RectangleF.Empty;

    public double GetWhitespaceWidth(ILayoutFont font) => ((BFont)font).GetWhitespaceWidth(Graphics);

    public ImageIntrinsics GetImageIntrinsics(object imageHandle)
    {
        var image = (BImage)imageHandle;
        double ratio = image.IntrinsicAspectRatio;

        // Pictures made of pixels have both sides. An SVG file may give one or none of them, and its shape as well or not
        // (SVG 2 §8.2). A side that it leaves open follows from the other one if it has a shape (CSS 2.1 §10.3.2 and §10.6.2).
        bool hasWidth = image.HasIntrinsicWidth, hasHeight = image.HasIntrinsicHeight, hasShape = image.HasIntrinsicRatio && ratio > 0;
        double width = hasWidth ? image.IntrinsicWidth
            : !hasShape ? DefaultObjectWidth
            : hasHeight ? image.IntrinsicHeight * ratio
            : RoomFor.GetValueOrDefault(image, ratio * WithoutRoom);
        double height = hasHeight ? image.IntrinsicHeight : hasShape ? width / ratio : DefaultObjectHeight;

        return new ImageIntrinsics(width, height, image.HasIntrinsicRatio, ratio, HasIntrinsicSize: hasShape ? hasWidth || hasHeight : hasWidth && hasHeight);
    }

    public BColor ParseColor(string value) => container.ParseColor(value);

    public void RequestRefresh(bool relayout) => container.RequestRefresh(relayout);

    public virtual SizeF ViewportSize => container.ViewportSize;

    public PointF RootLocation => container.RootLocation;

    public virtual SizeF ActualSize
    {
        get => container.ActualSize;
        set => container.ActualSize = value;
    }

    public bool AvoidGeometryAntialias => container.AvoidGeometryAntialias;

    public SizeF PageSize => IsWithoutPages ? new(Endless, Endless) : container.PageSize;

    /// <summary>
    /// Whether something is laid out whose place on the page is not known yet, so that nobody can say where a printed page ends in it.
    /// </summary>
    public virtual bool IsWithoutPages { get; set; }

    /// <summary>Whether the document is laid out on pages that end.</summary>
    public bool HasPages => PageSize.Height is > 0 and < ContinuousPageHeight;

    public int MarginTop => container.MarginTop;

    public void ReportLayoutError(string message, Exception? exception = null)
        => container.ReportError(HtmlRenderErrorType.Layout, message, exception);

    public bool AvoidAsyncImagesLoading => container.AvoidAsyncImagesLoading;

    public bool AvoidImagesLateLoading => container.AvoidImagesLateLoading;

    /// <summary>The pictures that could not be loaded.</summary>
    public virtual BrokenPictures BrokenPictures { get; } = new();

    public virtual ILayoutImageLoader CreateImageLoader(Action<object?, RectangleF, bool> onComplete)
        => new LayoutImageLoader(container, onComplete);

    private protected ILayoutImageLoader CreateBrokenIconLoader(Action<object?, RectangleF, bool> onComplete) => new BrokenPictures.IconLoader(container, onComplete);

    public string FormatListMarker(int number, string style) => CounterText.Of(number, style);

    /// <summary>The counter styles of the page and of the pages in its frames, for those that define any.</summary>
    public virtual Dictionary<DomDocument, CounterStyles> CounterStyles { get; } = new(ReferenceEqualityComparer.Instance);

    public string FormatListMarkerText(int number, string style, DomDocument? document) =>
        (document is not null && CounterStyles.TryGetValue(document, out var styles) ? styles : Core.Utils.CounterStyles.Predefined).MarkerOf(number, style);

    /// <summary>
    /// Wraps the renderer's <see cref="IImageLoadHandler"/> as a backend-neutral
    /// <see cref="ILayoutImageLoader"/> for the layout code (Phase 4 prep).
    /// </summary>
    private sealed class LayoutImageLoader(IHtmlContainerInt container, Action<object?, RectangleF, bool> onComplete) : ILayoutImageLoader
    {
        private readonly IImageLoadHandler _handler = container.CreateImageLoadHandler((image, rect, async) => onComplete(image, rect, async));
        private BImage? _canvas;

        public object? Image => _canvas ?? _handler.Image;

        public RectangleF Rectangle => _handler.Rectangle;

        public void LoadImage(string src, IReadOnlyDictionary<string, string>? attributes, Uri baseUrl) =>
            _handler.LoadImage(src, attributes as Dictionary<string, string> ?? 
                (attributes is null ? [] : new Dictionary<string, string>(attributes)), baseUrl);

        public void LoadSurface(ulong id, SizeF size)
        {
            _canvas = container.ImageOfCanvas(id, size);
            onComplete(_canvas, RectangleF.Empty, false);
        }

        public void Dispose() => _handler.Dispose();
    }
}
