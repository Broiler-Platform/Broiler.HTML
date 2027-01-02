using System.Drawing;
using System.Net;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Rendering;
using Broiler.Graphics.RenderList;
using Broiler.Graphics.Resources;
using Broiler.HTML.Graphics;
using Broiler.HTML.Image;
using Broiler.Layout.IR;
using GraphicsBitmap = Broiler.Graphics.Imaging.BBitmap;

namespace Broiler.HTML.Tests;

/// <summary>
/// What a script draws on a canvas. The document names it by a number, the host has the picture, and the canvas shows it as an image
/// would. The picture can change while the document stays as it is.
/// </summary>
public sealed class CanvasSurfaceTests
{
    private const int Width = 120, Height = 80;
    private const string Place = "position:absolute;left:10px;top:8px";

    /// <summary>A picture of 20 by 10 pixels, each in a colour of its own, and some of them see-through.</summary>
    private static GraphicsBitmap Picture(int variant = 0)
    {
        var bitmap = new GraphicsBitmap(20, 10);
        for (int pixel = 0; pixel < 200; pixel++)
            bitmap.SetPixel(pixel % 20, pixel / 20, new BColor((byte)(pixel % 20 * 12), (byte)(pixel / 20 * 25), (byte)(200 - variant), (byte)(pixel % 7 == 0 ? 90 : 255)));
        return bitmap;
    }

    private static string DataUrlOf(GraphicsBitmap bitmap)
    {
        using var copy = new BBitmap(bitmap.Width, bitmap.Height);
        for (int pixel = 0; pixel < bitmap.Width * bitmap.Height; pixel++)
            copy.SetPixel(pixel % bitmap.Width, pixel / bitmap.Width, bitmap.GetPixel(pixel % bitmap.Width, pixel / bitmap.Width));
        return "data:image/png;base64," + Convert.ToBase64String(copy.Encode(Broiler.Media.Image.ImageEncodeFormat.Png));
    }

    private static BBitmapSurface Showing(GraphicsBitmap? picture, BSurfaceAlpha alpha = BSurfaceAlpha.Straight)
    {
        var surface = new BBitmapSurface(alpha);
        surface.Show(picture);
        return surface;
    }

    private static string Canvas(ILiveSurface surface, string style, int width = 20, int height = 10) =>
        $"<canvas width=\"{width}\" height=\"{height}\" data-broiler-surface=\"{surface.Id}\" style=\"{Place};{style}\">none</canvas>";

    private static HtmlContainer Lay(string html, params ILiveSurface[] surfaces)
    {
        var container = TestContent.Container();
        container.MaxSize = new SizeF(Width, Height);
        container.CanvasSurfaces = surfaces.ToDictionary(static surface => surface.Id);
        Assert.Empty(TestContent.Render(container, html, "https://example.test/"));
        return container;
    }

    /// <summary>The page as the CPU paints it.</summary>
    private static BBitmap Paint(HtmlContainer container)
    {
        var image = new BBitmap(Width, Height);
        image.Erase(BColor.White);
        container.PerformPaint(image, new RectangleF(0, 0, Width, Height));
        return image;
    }

    private static HtmlGraphicsRenderList ListOf(HtmlContainer container, IBroilerRenderer renderer) =>
        HtmlGraphicsRenderListBuilder.Build(renderer, container.CreateDisplayList(), new RectangleF(0, 0, Width, Height));

    /// <summary>The page as a window paints it.</summary>
    private static GraphicsBitmap Draw(BImageRenderer renderer, HtmlGraphicsRenderList list) =>
        renderer.RenderToImage(list.RenderList, BSurfaceDescriptor.Default(new BSize(Width, Height)), new BFrameContext(BColor.White));

    private static List<BColor> PixelsOf(Func<int, int, BColor> pixel) =>
        [.. Enumerable.Range(0, Width * Height).Select(index => pixel(index % Width, index / Width))];

    /// <summary>It has the size, the place, the fit, the clip and the opacity that an image would have, however the page is painted.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("width:80px")]
    [InlineData("width:80px;height:30px")]
    [InlineData("max-width:15px")]
    [InlineData("width:60px;height:60px;object-fit:contain")]
    [InlineData("width:60px;height:60px;object-fit:cover")]
    [InlineData("width:50px;height:30px;object-fit:none;object-position:3px 2px")]
    [InlineData("width:50px;height:30px;object-fit:scale-down;object-position:right bottom")]
    [InlineData("border:3px solid #26a;padding:2px;background:#fd6;width:60px")]
    [InlineData("width:60px;height:30px;opacity:.5")]
    [InlineData("width:60px;height:40px;border-radius:12px")]
    [InlineData("width:60px;height:40px;border-radius:50%;padding:4px")]
    [InlineData("width:60px;height:30px;transform:translate(7px,4px)")]
    [InlineData("width:60px;height:30px;clip-path:inset(4px 9px)")]
    [InlineData("width:60px;height:30px;left:-9px;top:-5px")]
    [InlineData("width:60px;height:30px;visibility:hidden")]
    [InlineData("width:0")]
    public void A_Canvas_Looks_Like_An_Image(string style)
    {
        using var picture = Picture();
        var surface = Showing(picture);
        using var image = Lay($"<img src=\"{DataUrlOf(picture)}\" style=\"{Place};{style}\">");
        using var canvas = Lay(Canvas(surface, style), surface);
        Assert.Equal(PixelsOf(Paint(image).GetPixel), PixelsOf(Paint(canvas).GetPixel));

        // A window draws it as smoothly. Of an image, its software renderer takes the nearest pixels.
        using var renderer = new BImageRenderer();
        using var list = ListOf(canvas, renderer);
        List<BColor> painted = PixelsOf(Paint(canvas).GetPixel), drawn = PixelsOf(Draw(renderer, list).GetPixel);
        int apart = painted.Zip(drawn, static (one, other) => Math.Max(Math.Abs(one.R - other.R), Math.Max(Math.Abs(one.G - other.G), Math.Abs(one.B - other.B)))).Max();
        Assert.True(apart <= 2, $"Some pixels are {apart} apart.");
    }

    /// <summary>
    /// A new picture needs nothing but the same list drawn again: nothing is laid out, and no list is made. That holds for round
    /// corners, too, which are pictures themselves.
    /// </summary>
    [Theory]
    [InlineData("width:60px;height:40px")]
    [InlineData("width:60px;height:40px;border-radius:12px;opacity:.7")]
    [InlineData("width:60px;height:40px;border-radius:50%")]
    public void A_New_Picture_Shows_In_The_Same_List(string style)
    {
        using GraphicsBitmap first = Picture(), second = Picture(variant: 150);
        var surface = Showing(first);
        using var page = Lay(Canvas(surface, style), surface);
        using var renderer = new BImageRenderer();
        using var list = ListOf(page, renderer);
        var (tree, before, version) = (page.LatestFragmentTree, Draw(renderer, list), list.CanvasVersion);
        Assert.Equal(version, list.CanvasVersion);

        surface.Show(second);

        Assert.NotEqual(version, list.CanvasVersion);
        Assert.False(list.NeedsNewList);
        var after = Draw(renderer, list);
        Assert.NotEqual(PixelsOf(before.GetPixel), PixelsOf(after.GetPixel));

        var other = Showing(second);
        using var fresh = Lay(Canvas(other, style), other);
        using var freshList = ListOf(fresh, renderer);
        Assert.Equal(PixelsOf(Draw(renderer, freshList).GetPixel), PixelsOf(after.GetPixel));
        Assert.Equal(PixelsOf(Paint(fresh).GetPixel), PixelsOf(Paint(page).GetPixel));
        Assert.Same(tree, page.LatestFragmentTree);
    }

    /// <summary>
    /// A picture of another size is stretched to the canvas, whose size is in the document. In a window it needs a new list, made of
    /// the same page, and until then the last picture stays. So does the first picture of a canvas that had none.
    /// </summary>
    [Fact]
    public void A_Picture_Of_Another_Size_Needs_A_New_List()
    {
        using GraphicsBitmap small = new(1, 1), large = new(40, 20);
        small.Clear(BColor.Red);
        large.Clear(BColor.Blue);
        var (surface, late) = (Showing(small), Showing(null));
        using var page = Lay(Canvas(surface, "") + Canvas(late, "left:60px"), surface, late);
        using var renderer = new BImageRenderer();
        using var list = ListOf(page, renderer);
        Assert.Equal((BColor.Red, BColor.White), (Draw(renderer, list).GetPixel(29, 17), Draw(renderer, list).GetPixel(61, 9)));

        surface.Show(large);
        Assert.True(list.NeedsNewList);
        Assert.Equal(BColor.Red, Draw(renderer, list).GetPixel(29, 17));
        using (var next = ListOf(page, renderer))
        {
            Assert.False(next.NeedsNewList);
            Assert.Equal((BColor.Blue, BColor.White), (Draw(renderer, next).GetPixel(29, 17), Draw(renderer, next).GetPixel(30, 17)));
            Assert.Equal((BColor.Blue, BColor.White), (Paint(page).GetPixel(29, 17), Paint(page).GetPixel(30, 17)));

            late.Show(small);
            Assert.True(next.NeedsNewList);
        }

        using var last = ListOf(page, renderer);
        Assert.Equal((BColor.Blue, BColor.Red), (Draw(renderer, last).GetPixel(29, 17), Draw(renderer, last).GetPixel(61, 9)));

        // While a script draws the next picture, nothing has changed yet.
        surface.BeginEdit();
        surface.Show(small);
        Assert.False(last.NeedsNewList);
        surface.EndEdit();
        Assert.True(last.NeedsNewList);
    }

    /// <summary>A canvas whose surface has nothing to show any more is empty, and does not keep what it had.</summary>
    [Fact]
    public void A_Picture_That_Is_Taken_Away_Is_Gone()
    {
        using var picture = new GraphicsBitmap(20, 10);
        picture.Clear(BColor.Red);
        var surface = Showing(picture);
        using var page = Lay(Canvas(surface, ""), surface);
        using var renderer = new BImageRenderer();
        using var list = ListOf(page, renderer);
        Assert.Equal((BColor.Red, BColor.Red), (Paint(page).GetPixel(29, 17), Draw(renderer, list).GetPixel(29, 17)));

        surface.Show(null);
        Assert.Equal((BColor.White, BColor.White), (Paint(page).GetPixel(29, 17), Draw(renderer, list).GetPixel(29, 17)));
    }

    /// <summary>What the alpha of a surface means. WebGL has colours that are multiplied with it, and some that are brighter than it.</summary>
    [Theory]
    [InlineData(BSurfaceAlpha.Straight, "178,128,128")]
    [InlineData(BSurfaceAlpha.Premultiplied, "228,128,128")]
    [InlineData(BSurfaceAlpha.Opaque, "100,0,0")]
    public void The_Surface_Says_What_Its_Alpha_Means(BSurfaceAlpha alpha, string look)
    {
        using var picture = new GraphicsBitmap(20, 10);
        picture.Clear(new BColor(100, 0, 0, 127));
        var surface = Showing(picture, alpha);
        using var page = Lay(Canvas(surface, ""), surface);
        using var renderer = new BImageRenderer();
        using var list = ListOf(page, renderer);

        static string Look(BColor color) => $"{color.R},{color.G},{color.B}";
        Assert.Equal((look, look), (Look(Paint(page).GetPixel(15, 12)), Look(Draw(renderer, list).GetPixel(15, 12))));
    }

    /// <summary>A canvas whose number the host does not know shows nothing, and keeps its place.</summary>
    [Fact]
    public void A_Canvas_Without_A_Surface_Is_Empty()
    {
        using var picture = Picture();
        using var page = Lay(Canvas(Showing(picture), "background:#fd6"));
        using var plain = Lay($"<canvas width=\"20\" height=\"10\" style=\"{Place};background:#fd6\">none</canvas>");

        Assert.Equal(PixelsOf(Paint(plain).GetPixel), PixelsOf(Paint(page).GetPixel));
        Assert.Equal(new BColor(0xff, 0xdd, 0x66), Paint(page).GetPixel(29, 17));
    }

    /// <summary>A still render takes the surfaces as well, and hands them to the documents in its frames.</summary>
    [Fact]
    public void A_Still_Render_Takes_Them()
    {
        using var picture = new GraphicsBitmap(1, 1);
        picture.Clear(BColor.Red);
        var surface = Showing(picture);
        var surfaces = new Dictionary<ulong, ILiveSurface> { [surface.Id] = surface };
        string inner = WebUtility.HtmlEncode($"<body style=\"margin:0\">{Canvas(surface, "")}</body>");
        string html = $"<body style=\"margin:0\">{Canvas(surface, "")}<iframe style=\"{Place};left:60px;border:0;width:50px;height:40px\" data-broiler-frame-document=\"{inner}\"></iframe></body>";

        using var with = HtmlRender.RenderToImageWithStyleSet(html, Width, Height, canvasSurfaces: surfaces);
        using var without = HtmlRender.RenderToImageWithStyleSet(html, Width, Height);
        Assert.Equal((BColor.Red, BColor.Red, BColor.White), (with.GetPixel(12, 10), with.GetPixel(72, 18), with.GetPixel(62, 18)));
        Assert.Equal((BColor.White, BColor.White), (without.GetPixel(12, 10), without.GetPixel(72, 18)));

        using var sized = HtmlRender.RenderToImageAutoSizedWithStyleSet(html, maxWidth: Width, canvasSurfaces: surfaces);
        Assert.Equal(BColor.Red, sized.GetPixel(12, 10));
        using var anchored = HtmlRender.RenderToImageAtAnchorWithStyleSet($"<div id=\"a\">{Canvas(surface, "")}</div>", "a", Width, Height, canvasSurfaces: surfaces);
        Assert.Contains(BColor.Red, PixelsOf(anchored!.GetPixel));
    }

    /// <summary>A renderer that knows nothing of surfaces, as the one for a printer, gets the picture of now.</summary>
    [Fact]
    public void Any_Other_Renderer_Gets_A_Still_Picture()
    {
        using var picture = Picture();
        var surface = Showing(picture);
        using var page = Lay(Canvas(surface, "border-radius:4px"), surface);
        using var renderer = new StillRenderer();
        using var list = ListOf(page, renderer);
        var before = Draw(renderer.Inner, list);

        surface.Show(null);
        Assert.Equal(PixelsOf(before.GetPixel), PixelsOf(Draw(renderer.Inner, list).GetPixel));
    }

    private sealed class StillRenderer : IBroilerRenderer
    {
        public BImageRenderer Inner { get; } = new();
        public BImageHandle CreateImage(ReadOnlySpan<byte> encodedImage) => Inner.CreateImage(encodedImage);
        public BImageHandle CreateImage(Broiler.Graphics.Imaging.BPixelBuffer pixels) => Inner.CreateImage(pixels);
        public void ReleaseImage(BImageHandle image) => Inner.ReleaseImage(image);
        public IBroilerSurface CreateSurface(BSurfaceDescriptor descriptor) => throw new NotSupportedException();
        public void Render(IBroilerSurface surface, BRenderList renderList, BFrameContext frameContext) => throw new NotSupportedException();
        public GraphicsBitmap RenderToImage(BRenderList renderList, BSurfaceDescriptor descriptor, BFrameContext frameContext) => Inner.RenderToImage(renderList, descriptor, frameContext);
        public void Dispose() => Inner.Dispose();
    }
}
