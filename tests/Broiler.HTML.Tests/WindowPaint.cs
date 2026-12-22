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
