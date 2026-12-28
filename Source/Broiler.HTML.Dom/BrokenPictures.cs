using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using Broiler.Graphics.Adapters;
using Broiler.HTML.Core;
using Broiler.Layout;
using Broiler.Layout.Engine;

namespace Broiler.HTML.Dom;

/// <summary>The pictures of a page whose load has ended without one, until the page shows something else in their place.</summary>
/// <remarks>A load can end on another thread.</remarks>
internal sealed class BrokenPictures
{
    private readonly Lock _lock = new();
    private List<CssBoxImage> _pictures = [];

    /// <summary>
    /// Whether a load is that of a picture itself, and not of a background. One that says where there is a picture is broken if it is not there, and one that
    /// does not is no more than its <c>alt</c>. A button with a picture always has a text for its place.
    /// </summary>
    public static bool IsLoadOf(CssBoxImage picture, string? source) =>
        picture is { SourceElement.LocalName: "img" or "input", Content: null or "" or "normal" }
        && source == (ResponsiveImageSourceSet.Select(picture)?.Url ?? picture.GetAttribute("src"))
        && (!string.IsNullOrEmpty(source) || !string.IsNullOrEmpty(picture.GetAttribute("alt")) || picture.SourceElement.LocalName == "input");

    public void Add(CssBoxImage picture)
    {
        lock (_lock)
            _pictures.Add(picture);
    }

    /// <summary>Those that have been added since the last time.</summary>
    public List<CssBoxImage> Take()
    {
        lock (_lock)
        {
            var pictures = _pictures;
            _pictures = [];
            return pictures;
        }
    }

    /// <summary>Loads the little picture that stands for a broken one. The host is not asked for it, as it is not the page's.</summary>
    internal sealed class IconLoader(IHtmlContainerInt container, Action<object?, RectangleF, bool> onComplete) : ILayoutImageLoader
    {
        /// <summary>A PNG of 16 by 16 pixels: a sheet with a landscape, torn from one corner to the other. It was drawn for this repository.</summary>
        private static readonly byte[] Icon = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAABAAAAAQCAYAAAAf8/9hAAAAq0lEQVR42mNgoBAwMjAwMHT1T/tPiqaywixGFIGu/mn/iQXIehgYGBhYkA26/vQHXpu1ZDgZGRgYGP7///+/e8J0BgYGBgYmYp0N03ztyXcU7zKRovnTDiuMsGIiRfMTnb0Y8izEOvsJDjVMpPi5cqcfcQbANPvPdcXQjG4Iihcqd/oxbEzejaIZm604XYCumRgAN4CRkZFkzXAvwNI2clIlyQBY2oYlT7oCACAhbQPDVvZyAAAAAElFTkSuQmCC");

        private BImage? _image;

        public object? Image => _image;

        public RectangleF Rectangle => RectangleF.Empty;

        public void LoadImage(string src, IReadOnlyDictionary<string, string>? attributes, Uri baseUrl)
        {
            var file = new MemoryStream(Icon, writable: false);
            _image = container.ImageSizesOnly ? container.ImageSizeFromStream(file) : container.ImageFromStream(file);
            onComplete(_image, RectangleF.Empty, false);
        }

        public void Dispose()
        {
            _image?.Dispose();
            _image = null;
        }
    }
}
