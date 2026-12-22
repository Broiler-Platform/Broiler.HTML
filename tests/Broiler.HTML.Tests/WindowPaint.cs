using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.RenderList;
using Broiler.Graphics.Rendering;
using Broiler.HTML.Graphics;
using Broiler.HTML.Image;

namespace Broiler.HTML.Tests;

/// <summary>
/// A page as a window draws it, for the suites that compare that with a rendered image of the page. It goes through
/// the software renderer unless told otherwise.
/// </summary>
internal sealed class WindowPaint : IDisposable
{
    public const int Width = 200, Height = 100;

    private readonly HtmlContainer _container = TestContent.Container();
    private readonly IBroilerRenderer _renderer;

    public WindowPaint(string page, IBroilerRenderer? renderer = null)
    {
        _renderer = renderer ?? new BImageRenderer();
        _container.MaxSize = new SizeF(Width, Height);
        string body = page.StartsWith("<body", StringComparison.Ordinal) ? page : $"<body style=\"margin:0\">{page}";
        Assert.Empty(TestContent.Render(_container, "<!DOCTYPE html>" + body, "https://example.test/"));
        List = HtmlGraphicsRenderListBuilder.Build(_renderer, _container.CreateDisplayList(), new RectangleF(0, 0, Width, Height));
    }

    public HtmlGraphicsRenderList List { get; }

    public IEnumerable<BRenderCommand.DrawImage> Images => List.RenderList.Commands.OfType<BRenderCommand.DrawImage>();

    public IEnumerable<BRenderCommand.DrawText> Texts => List.RenderList.Commands.OfType<BRenderCommand.DrawText>();

    public static void AssertLikeAnImage(string page, int tolerance = 1)
    {
        using var window = new WindowPaint(page);
        using var actual = window.Paint();
        using var expected = window.PaintAsImage();

        var colours = new HashSet<BColor>();
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                BColor one = expected.GetPixel(x, y), other = actual.GetPixel(x, y);
                colours.Add(one);
                if (Difference(one, other) > tolerance)
                    Assert.Fail($"({x}, {y}) is {other} in the window and {one} in an image.");
            }
        }

        Assert.True(colours.Count > 1, "The page is one colour, so nothing was compared.");
    }

    /// <summary>
    /// For shapes whose edges the renderer smooths in a way of its own, or not at all: each pixel has a colour between those
    /// that the image has within two pixels, and each pixel of the image one between those of the window.
    /// </summary>
    public void AssertNearAnImage(double displayScale = 1, int tolerance = 24)
    {
        using var actual = Paint(displayScale);
        using var expected = PaintAsImage();
        var (window, image) = (new Extremes(), new Extremes());
        for (int y = 0; y < actual.Height; y++)
        {
            for (int x = 0; x < actual.Width; x++)
                window.Add((int)((x + 0.5) / displayScale), (int)((y + 0.5) / displayScale), actual.GetPixel(x, y));
        }

        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
                image.Add(x, y, expected.GetPixel(x, y));
        }

        for (int y = 0; y < actual.Height; y++)
        {
            for (int x = 0; x < actual.Width; x++)
                image.AssertAround((int)((x + 0.5) / displayScale), (int)((y + 0.5) / displayScale), actual.GetPixel(x, y), tolerance, "the window");
        }

        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
                window.AssertAround(x, y, expected.GetPixel(x, y), tolerance, "the image");
        }
    }

    /// <summary>The least and the most of each colour in each pixel of the page.</summary>
    private sealed class Extremes
    {
        private readonly (BColor Least, BColor Most)[] _pixels = [.. Enumerable.Repeat((new BColor(255, 255, 255), new BColor(0, 0, 0)), Width * Height)];

        public void Add(int x, int y, BColor color)
        {
            if (x < Width && y < Height)
                _pixels[(y * Width) + x] = Both(_pixels[(y * Width) + x], (color, color));
        }

        public void AssertAround(int x, int y, BColor color, int tolerance, string where)
        {
            var around = (Least: new BColor(255, 255, 255), Most: new BColor(0, 0, 0));
            for (int row = Math.Max(0, y - 2); row <= Math.Min(Height - 1, y + 2); row++)
            {
                for (int column = Math.Max(0, x - 2); column <= Math.Min(Width - 1, x + 2); column++)
                    around = Both(around, _pixels[(row * Width) + column]);
            }

            var (least, most) = around;
            if (color.R < least.R - tolerance || color.G < least.G - tolerance || color.B < least.B - tolerance
                || color.R > most.R + tolerance || color.G > most.G + tolerance || color.B > most.B + tolerance)
            {
                Assert.Fail($"({x}, {y}) is {color} in {where}, and between {least} and {most} around there in the other.");
            }
        }

        private static (BColor Least, BColor Most) Both((BColor Least, BColor Most) one, (BColor Least, BColor Most) other) => (
            new BColor(Math.Min(one.Least.R, other.Least.R), Math.Min(one.Least.G, other.Least.G), Math.Min(one.Least.B, other.Least.B)),
            new BColor(Math.Max(one.Most.R, other.Most.R), Math.Max(one.Most.G, other.Most.G), Math.Max(one.Most.B, other.Most.B)));
    }

    public static int Difference(BColor one, BColor other) =>
        Math.Max(Math.Abs(one.R - other.R), Math.Max(Math.Abs(one.G - other.G), Math.Abs(one.B - other.B)));

    public Broiler.Graphics.Imaging.BBitmap Paint(double displayScale = 1) => _renderer.RenderToImage(
        List.RenderList, new BSurfaceDescriptor(new BSize(Width, Height), displayScale), new BFrameContext(BColor.White));

    public Broiler.HTML.Image.BBitmap PaintAsImage()
    {
        var bitmap = new Broiler.HTML.Image.BBitmap(Width, Height);
        bitmap.Clear(BColor.White);
        _container.PerformPaint(bitmap, new RectangleF(0, 0, Width, Height));
        return bitmap;
    }

    public void Dispose()
    {
        List.Dispose();
        _container.Dispose();
        _renderer.Dispose();
    }
}

/// <summary>Stands in for the renderer of a real window, which smooths images. It only takes them.</summary>
internal sealed class SmoothingRenderer : IBroilerRenderer
{
    private readonly BImageRenderer _renderer = new();

    public List<BSize> Images { get; } = [];

    public Broiler.Graphics.Resources.BImageHandle CreateImage(Broiler.Graphics.Imaging.BPixelBuffer pixels)
    {
        Images.Add(new BSize(pixels.Width, pixels.Height));
        return _renderer.CreateImage(pixels);
    }

    public void ReleaseImage(Broiler.Graphics.Resources.BImageHandle image) => _renderer.ReleaseImage(image);

    public void Dispose() => _renderer.Dispose();

    public Broiler.Graphics.Resources.BImageHandle CreateImage(ReadOnlySpan<byte> encodedImage) => throw new NotSupportedException();

    public IBroilerSurface CreateSurface(BSurfaceDescriptor descriptor) => throw new NotSupportedException();

    public void Render(IBroilerSurface surface, BRenderList renderList, BFrameContext frameContext) => throw new NotSupportedException();

    public Broiler.Graphics.Imaging.BBitmap RenderToImage(BRenderList renderList, BSurfaceDescriptor descriptor, BFrameContext frameContext) =>
        throw new NotSupportedException();
}
