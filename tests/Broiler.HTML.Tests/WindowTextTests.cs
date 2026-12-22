using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Rendering;
using Broiler.Graphics.Windows;
using Broiler.HTML.Graphics;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// The window shows a background through the letters it is clipped to as a rendered image does
/// (<see cref="GradientTextTests"/>). Its render list fills text with one colour, so such letters are an image.
/// </summary>
/// <remarks>Their own colour is transparent as a rule, and transparent text was all the window drew: nothing.</remarks>
public sealed class WindowTextTests
{
    private const int Width = WindowPaint.Width, Height = WindowPaint.Height;
    private const string Clip = "background-clip:text;color:transparent";
    private const string Rainbow = "background:linear-gradient(90deg,red,lime,blue)";
    private const string Letters = "font:bold 40px/44px sans-serif;";

    [Theory]
    [InlineData("<div style=\"{0}\">Hello</div>")]
    [InlineData("<div style=\"{0}\">He<em>ll</em>o</div>")]
    [InlineData("<div style=\"{0};width:130px\">one two</div>")]
    [InlineData("<div style=\"{0};text-decoration:underline\">Hello</div>")]
    [InlineData("<div style=\"{0};margin-left:-30px\">Hello, out of sight</div>")]
    [InlineData("<div style=\"{0};font-style:italic;padding-left:20px\">f j f</div>")]
    [InlineData("<div style=\"{0};overflow:hidden;width:50px;height:30px\">Hello</div>")]
    [InlineData("<div style=\"{0};transform:translate(-30px,20px)\">Hello</div>")]
    [InlineData("<div style=\"{0};opacity:.5\">Hello</div>")]
    [InlineData("<div style=\"{0};height:9000px;margin-top:-4500px;padding-top:4510px\">Hello</div>")]
    [InlineData("<div style=\"{0};border:6px solid #ccc\">Hello</div>")]
    [InlineData("<div style=\"{0};border:6px solid #ccc;padding:5px;background-origin:content-box\">Hello</div>")]
    [InlineData("<div style=\"{0};border:6px solid #ccc;background-repeat:no-repeat\">Hello</div>")]
    [InlineData("<div><span style=\"{0};padding:0 10px\">one</span></div>")]
    [InlineData("<div style=\"width:100px\"><span style=\"{0}\">one two</span></div>")]
    public void Filled_Letters_Look_As_In_An_Image(string page) => WindowPaint.AssertLikeAnImage(
        $"<div style=\"{Letters}\">{string.Format(page, $"{Rainbow};{Clip}")}</div>", tolerance: 2);

    [Theory]
    [InlineData("background:radial-gradient(circle at 60px 20px,gold,#246 70px)")]
    [InlineData("background:conic-gradient(from 45deg at 60px 25px,red,lime,blue,red)")]
    [InlineData("background:linear-gradient(90deg in oklch,red,blue)")]
    [InlineData("background:linear-gradient(90deg,#c00 50%,#06c 50%) 0 0 / 10px 10px")]
    [InlineData("background:linear-gradient(red,red) 0 0 / 60px 25px no-repeat")]
    [InlineData("background:linear-gradient(60deg,rgba(255,0,0,.5),rgba(0,0,255,.5)) 20px 10px / 60px 25px no-repeat")]
    [InlineData("background:linear-gradient(60deg,rgba(255,0,0,.5),rgba(0,0,255,.5)) 20px 10px / 60px 25px")]
    [InlineData("background:linear-gradient(90deg,rgba(255,0,0,.5),rgba(0,0,255,.5)),linear-gradient(lime,#ff0)")]
    public void So_They_Do_With_Other_Backgrounds(string background) => WindowPaint.AssertLikeAnImage(
        $"<div style=\"{Letters}{background};{Clip}\">Hello</div>", tolerance: 2);

    /// <summary>
    /// A word costs no more than its own part of the gradient, however large the box. Next to a border that is a part
    /// of several tiles.
    /// </summary>
    [Theory]
    [InlineData(300, 800, 1)]
    [InlineData(0, 800, 2)]
    [InlineData(300, 2985, 2)]
    [InlineData(950, 0, 4)]
    public void A_Word_Takes_Its_Own_Part(float x, float y, int count)
    {
        var word = new RectangleF(x, y, 60, 30);
        var gradient = new DrawTiledGradientItem
        {
            FillRect = new RectangleF(0, 0, 1000, 3000),
            TileOrigin = new PointF(4, 4),
            TileWidth = 992,
            TileHeight = 2992,
            Repeat = "repeat",
            Angle = 30,
            Stops = [new GradientStop { Color = new BColor(255, 0, 0), Position = 0 }, new GradientStop { Color = new BColor(0, 0, 255), Position = 1 }],
        };

        var parts = GradientImage.CutTo(word, gradient).ToList();

        Assert.Equal(count, parts.Count);
        Assert.All(parts, static part => Assert.Equal(new SizeF(60, 30), new SizeF(part.TileWidth, part.TileHeight)));
        var shown = RectangleF.Intersect(word, gradient.FillRect);
        Assert.Equal(shown, parts.Select(static part => part.FillRect).Aggregate(RectangleF.Union));
        Assert.Equal(shown.Width * shown.Height, parts.Sum(static part => part.FillRect.Width * part.FillRect.Height));
    }

    /// <summary>
    /// The text's own colour lies on top, and is drawn as text, like that of any other. So is its shadow, whether
    /// the text itself can be seen or not.
    /// </summary>
    [Theory]
    [InlineData("background-clip:text;color:transparent", 1, 0)]
    [InlineData("background-clip:text;color:rgba(0,0,0,.4)", 1, 1)]
    [InlineData("background-clip:text;color:black", 0, 1)]
    [InlineData("background-clip:text;color:transparent;text-shadow:3px 3px #999", 1, 1)]
    [InlineData("color:transparent;text-shadow:3px 3px #999", 1, 1)]
    [InlineData("color:transparent", 1, 0)]
    public void Its_Own_Colour_And_Shadow_Are_Text(string style, int images, int texts)
    {
        using var window = new WindowPaint($"<div style=\"{Letters}{Rainbow};{style}\">Hello</div>");

        Assert.Equal(images, window.Images.Count());
        Assert.Equal(texts, window.Texts.Count());
    }

    /// <summary>A background of one colour needs no image: it is the colour of the text.</summary>
    [Theory]
    [InlineData("<div style=\"background:#06c;background-clip:text;color:transparent\">Hello</div>")]
    [InlineData("<div><span style=\"background:#06c;background-clip:text;color:transparent\">Hello</span></div>")]
    public void One_Colour_Is_The_Colour_Of_The_Text(string page)
    {
        using var window = new WindowPaint(page);

        Assert.Empty(window.Images);
        Assert.Equal(new BColor(0, 102, 204), Assert.Single(window.Texts).Text.Color);
    }

    /// <summary>
    /// A word costs what its own box does, however large the one its gradient spans: here 40,000 pixels high, which
    /// is 32 MB of them.
    /// </summary>
    [Theory]
    [InlineData("linear-gradient(red,blue)")]
    [InlineData("linear-gradient(45deg,red,blue)")]
    [InlineData("radial-gradient(red,blue)")]
    [InlineData("conic-gradient(red,blue)")]
    public void A_Word_In_A_Long_Box_Costs_No_More(string gradient)
    {
        using var container = TiledPaint.Lay($"<div style=\"height:40000px;background:{gradient};{Clip}\">one two three</div>", Width, Height);
        var page = container.CreateDisplayList();
        using var renderer = new BImageRenderer();

        long before = GC.GetAllocatedBytesForCurrentThread();
        using var list = HtmlGraphicsRenderListBuilder.Build(renderer, page, new RectangleF(0, 0, Width, Height));
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.InRange(bytes, 1, 4_000_000);
    }

    [Fact]
    public void Its_Image_Is_Released_With_The_List()
    {
        using var window = new WindowPaint($"<div style=\"{Rainbow};{Clip}\">Hello</div>");
        window.Paint().Dispose();

        window.List.Dispose();

        Assert.Throws<ArgumentException>(() => window.Paint());
    }

    /// <summary>
    /// For a renderer that smooths images, as that of a real window does, the image has twice the pixels of the page,
    /// so that a scaled display shows sharp letters. It is no larger than its word.
    /// </summary>
    [Fact]
    public void The_Image_Has_Pixels_To_Spare()
    {
        using var container = TiledPaint.Lay($"<div style=\"{Letters}{Rainbow};{Clip}\">Hello</div>", Width, Height);
        using var renderer = new SmoothingRenderer();
        using var list = HtmlGraphicsRenderListBuilder.Build(renderer, container.CreateDisplayList(), new RectangleF(0, 0, Width, Height));

        var size = Assert.Single(renderer.Images);
        var image = Assert.Single(list.RenderList.Commands.OfType<Broiler.Graphics.RenderList.BRenderCommand.DrawImage>());
        Assert.Equal(image.Destination.Width * 2, image.Source.Width, 3);
        Assert.Equal(image.Destination.Height * 2, image.Source.Height, 3);
        Assert.InRange(size.Width, 200, 300);
        Assert.InRange(size.Height, 88, 160);
    }

    /// <summary>One so long that a graphics device would refuse it does with the pixels of the page.</summary>
    [Fact]
    public void No_Image_Is_Too_Large_For_The_Hardware()
    {
        using var container = TiledPaint.Lay($"<div style=\"{Letters}{Rainbow};{Clip}\">Hello</div>", Width, Height);
        var text = container.CreateDisplayList().Items.OfType<DrawTextItem>().Single();

        var image = HtmlRender.CreatePixelBuffer(text, new RectangleF(0, 0, 5000, 10), 2, out var source);

        Assert.Equal((5000, 10), (image.Width, image.Height));
        Assert.Equal(new RectangleF(0, 0, 5000, 10), source);
    }

    /// <summary>
    /// Through Direct2D, which draws the window on Windows: inside the strokes of the letters are the colours that lie
    /// behind them, and away from the letters there is nothing. How their edges are smoothed is its own affair.
    /// </summary>
    [Theory]
    [InlineData("", 1)]
    [InlineData("", 1.5)]
    [InlineData("", 2)]
    [InlineData("transform:rotate(10deg)", 1.5)]
    public void Direct2D_Draws_It_Too(string style, double displayScale)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Direct2D is a part of Windows.");

        string Page(string filling) => $"<div style=\"{Letters}margin:20px;{style};{filling}\">HELLO</div>";
        using var window = new WindowPaint(Page($"{Rainbow};{Clip}"), new Direct2DRenderer());
        using var actual = window.Paint(displayScale);
        using var letters = new WindowPaint(Page("color:black"));
        using var black = letters.PaintAsImage();
        using var box = new WindowPaint(Page($"{Rainbow};color:transparent"));
        using var behind = box.PaintAsImage();

        int inside = 0;
        for (int y = 0; y < actual.Height; y++)
        {
            for (int x = 0; x < actual.Width; x++)
            {
                int px = (int)((x + 0.5) / displayScale), py = (int)((y + 0.5) / displayScale);
                if (px < 2 || py < 2 || px >= Width - 2 || py >= Height - 2)
                    continue;

                var around = from dy in Enumerable.Range(-2, 5) from dx in Enumerable.Range(-2, 5) select (int)black.GetPixel(px + dx, py + dy).R;
                BColor pixel = actual.GetPixel(x, y);
                if (around.Max() == 0)
                {
                    inside++;
                    Assert.True(WindowPaint.Difference(behind.GetPixel(px, py), pixel) <= 16, $"({x}, {y}) is {pixel} instead of {behind.GetPixel(px, py)}.");
                }
                else if (around.Min() == 255)
                {
                    Assert.Equal(new BColor(255, 255, 255), pixel);
                }
            }
        }

        Assert.True(inside > 50 * displayScale, "There are hardly any letters.");
    }

    /// <summary>Not the software renderer, to the builder. It only takes images.</summary>
    private sealed class SmoothingRenderer : IBroilerRenderer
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

        public void Render(IBroilerSurface surface, Broiler.Graphics.RenderList.BRenderList renderList, BFrameContext frameContext) => throw new NotSupportedException();

        public Broiler.Graphics.Imaging.BBitmap RenderToImage(
            Broiler.Graphics.RenderList.BRenderList renderList, BSurfaceDescriptor descriptor, BFrameContext frameContext) => throw new NotSupportedException();
    }
}
