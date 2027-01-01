using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Imaging;
using Broiler.Graphics.RenderList;
using Broiler.Graphics.Rendering;
using Broiler.Graphics.Windows;
using Broiler.HTML.Graphics;
using Broiler.HTML.Image;
using Broiler.HTML.Orchestration.IR;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// The window draws a gradient background as a rendered image shows it. Its render list has no command for one,
/// so all but the simplest are painted into an image of the part that shows.
/// </summary>
/// <remarks>
/// It drew every radial and conic gradient as a flat area in the colour of its first stop, and a linear one too
/// as soon as it was tiled: a page background was one colour whenever the page was shorter than the window.
/// </remarks>
public sealed class WindowGradientTests
{
    private const int Width = WindowPaint.Width, Height = WindowPaint.Height;

    [Theory]
    [InlineData("radial-gradient(gold, #246)")]
    [InlineData("radial-gradient(circle 40px at 60px 50px, gold, transparent)")]
    [InlineData("radial-gradient(circle closest-side, red, blue 100%, lime 180%)")]
    [InlineData("radial-gradient(circle at 5px 5px, #246 3px, transparent 4px)", "background-size:20px 20px")]
    [InlineData("conic-gradient(from 45deg at 30% 60%, red, yellow, lime, blue, red)")]
    [InlineData("conic-gradient(#ccc 0 25%, #fff 0 50%, #ccc 0 75%, #fff 0)", "background-size:20px 20px")]
    [InlineData("linear-gradient(90deg, #c00 50%, #fff 50%)", "background-size:20px 20px")]
    [InlineData("linear-gradient(red, blue)", "background-size:50% 50%;background-repeat:no-repeat")]
    [InlineData("linear-gradient(red, blue)", "background-size:30px 40px;background-repeat:repeat-x")]
    [InlineData("linear-gradient(red, blue)", "background-size:30px 40px;background-repeat:repeat-y;background-position:right")]
    [InlineData("linear-gradient(90deg, red, blue)", "background-position:50px 0")]
    [InlineData("linear-gradient(90deg in oklch, red, blue)")]
    [InlineData("repeating-linear-gradient(45deg, #c00 0 10px, #fff 10px 20px)")]
    [InlineData("repeating-linear-gradient(#36c, #fff 7px)")]
    [InlineData("repeating-radial-gradient(circle at 30% 40%, #246, gold 15px)")]
    [InlineData("repeating-conic-gradient(from 10deg at 70% 50%, #246, gold 30deg)")]
    [InlineData("linear-gradient(transparent, rgba(0, 0, 0, .6))", "background-color:#fc0")]
    [InlineData("linear-gradient(30deg, white, transparent)", "background-color:#06c")]
    [InlineData("radial-gradient(circle at 25px 25px, #c00 10px, transparent 11px), linear-gradient(#fff, #8cf)", "background-size:50px 50px, 100% 100%")]
    public void A_Gradient_Looks_As_In_An_Image(string gradient, string style = "") =>
        WindowPaint.AssertLikeAnImage($"<div style=\"width:{Width}px;height:{Height}px;background-image:{gradient};{style}\"></div>");

    /// <summary>
    /// What a page, a clip, a transform or a group's opacity does to a gradient it does to the image. The page
    /// background repeats below a short page.
    /// </summary>
    [Theory]
    [InlineData("<body style=\"margin:0;background:linear-gradient(red,blue)\"><div style=\"height:40px\"></div>")]
    [InlineData("<body style=\"margin:0;background:radial-gradient(gold,#246)\"><div style=\"height:900px\"></div>")]
    [InlineData("<body style=\"margin:0\"><div style=\"overflow:hidden;width:90px;height:60px\"><div style=\"width:200px;height:100px;background:conic-gradient(red,lime,blue,red)\"></div></div>")]
    [InlineData("<body style=\"margin:0\"><div style=\"width:200px;height:100px;background:radial-gradient(gold,#246);transform:translate(-60px,20px)\"></div>")]
    [InlineData("<body style=\"margin:0\"><div style=\"overflow:hidden;width:90px;height:30px\"><div style=\"height:99px;background:conic-gradient(red,lime)\"></div></div><div style=\"height:70px;background:radial-gradient(gold,#246)\"></div>")]
    [InlineData("<body style=\"margin:0\"><div style=\"height:40px;background:radial-gradient(gold,#246);transform:translate(-120px,20px)\"></div><div style=\"position:relative;height:60px;background:radial-gradient(gold,#246)\"></div>")]
    [InlineData("<body style=\"margin:0\"><div style=\"opacity:.5;height:100px;background:radial-gradient(gold,#246)\"></div>")]
    [InlineData("<body style=\"margin:0\"><div style=\"opacity:.5;height:100px;background:linear-gradient(red,blue)\"></div>")]
    public void It_Follows_Its_Surroundings(string page) => WindowPaint.AssertLikeAnImage(page);

    /// <summary>A part of a long gradient has the colours it has there, though the image holds no more than the part.</summary>
    [Theory]
    [InlineData("linear-gradient(red 50.3%, blue 51.3%)")]
    [InlineData("linear-gradient(to top, red 48.7%, blue 49.7%)")]
    [InlineData("linear-gradient(135deg, red 50.3%, blue 51.3%)")]
    [InlineData("linear-gradient(20deg in oklch, red 48.7%, 49%, lime 49.7%)")]
    [InlineData("linear-gradient(135deg, rgba(255, 0, 0, .8), transparent)")]
    [InlineData("radial-gradient(circle 300px at 20% 3100px, gold, #246)")]
    [InlineData("conic-gradient(from 20deg at 120px 50.8%, red, lime, blue)")]
    [InlineData("linear-gradient(135deg, red, blue)", "background-size:100% 3040px", 2)] // two smooth tiles, both enlarged
    [InlineData("radial-gradient(circle 60px at bottom, gold, #246)", "background-size:100% 3040px")]
    public void So_Does_A_Part_Of_A_Long_One(string gradient, string style = "", int tolerance = 1) =>
        WindowPaint.AssertLikeAnImage($"<div style=\"height:6000px;margin-top:-3000px;background-image:{gradient};{style}\"></div>", tolerance);

    /// <summary>Straight down or across, a gradient has the same colours all along the other axis.</summary>
    [Theory]
    [InlineData("linear-gradient(red, blue)", 1, 100)]
    [InlineData("linear-gradient(-180deg, red, blue)", 1, 100)]
    [InlineData("linear-gradient(90deg, red, blue)", 200, 1)]
    [InlineData("linear-gradient(to left, red, blue)", 200, 1)]
    [InlineData("linear-gradient(90deg, #c00 50%, #fff 50%) 0 0 / 20px 20px", 200, 1)]
    [InlineData("linear-gradient(red, blue) 0 0 / 30px 40px repeat-y", 1, 100)]
    [InlineData("linear-gradient(45deg, red, blue)", 200, 100)]
    public void A_Line_Is_Image_Enough_For_A_Straight_One(string background, int width, int height)
    {
        using var window = new WindowPaint($"<div style=\"height:100px;background:{background}\"></div>");

        Assert.Equal(new BSize(width, height), Assert.Single(window.Images).Image.PixelSize);
    }

    /// <summary>The image is no larger than what shows of the gradient, wherever scrolling or a transform has put it.</summary>
    [Theory]
    [InlineData("height:6000px", "", 200, 100)]
    [InlineData("height:6000px;margin-top:-3000px", "", 200, 100)]
    [InlineData("height:6000px;transform:translateY(-3000px)", "", 200, 100)]
    [InlineData("height:6000px;transform:scale(2)", "", 100, 50)]
    [InlineData("width:400px;height:100px;transform:rotate(90deg) translate(20px,-100px)", "", 80, 100)]
    [InlineData("height:60px;margin:70px 0 0 150px", "", 50, 30)]
    [InlineData("height:6000px", "overflow:hidden;width:80px;height:30px", 80, 30)]
    [InlineData("height:90px;background-size:50px 40px;background-repeat:no-repeat", "", 50, 40)]
    [InlineData("height:90px;background-size:50px 40px;background-repeat:repeat-x", "", 200, 40)]
    [InlineData("height:90px;background-size:50px 40px;background-repeat:repeat-y", "", 50, 90)]
    public void The_Image_Holds_Only_What_Shows(string style, string parentStyle, int width, int height)
    {
        using var window = new WindowPaint(
            $"<div style=\"{parentStyle}\"><div style=\"width:200px;transform-origin:0 0;background:radial-gradient(gold,#246);{style}\"></div></div>");

        var image = Assert.Single(window.Images);
        Assert.Equal(new BSize(width, height), image.Image.PixelSize);
    }

    /// <summary>The image has the pixels of the page, wherever between them the box begins and ends.</summary>
    [Fact]
    public void A_Box_Between_Pixels_Takes_A_Part_Of_The_Image()
    {
        using var window = new WindowPaint(
            "<div style=\"width:100.5px;height:90px;margin:0 0 0 20.75px;background:linear-gradient(red,blue) 0 0 / 100% 30px repeat-y\"></div>");
        using var picture = window.Paint();

        var image = Assert.Single(window.Images);
        Assert.Equal(new BRect(20.75, 0, 100.5, 90), image.Destination);
        Assert.Equal(new BRect(0.75 / 102, 0, 100.5 / 102, 90), image.Source, (one, other) =>
            Math.Abs(one.X - other.X) + Math.Abs(one.Y - other.Y) + Math.Abs(one.Width - other.Width) + Math.Abs(one.Height - other.Height) < 0.0001);
        Assert.Equal(picture.GetPixel(60, 2), picture.GetPixel(60, 62));
        Assert.True(WindowPaint.Difference(picture.GetPixel(60, 2), new BColor(234, 0, 21)) <= 1);
    }

    /// <summary>A display list need not say how large a radial gradient is. It is then as large as its tile.</summary>
    [Fact]
    public void One_Without_Radii_Is_As_Large_As_Its_Tile()
    {
        var list = new DisplayList
        {
            Items =
            [
                new DrawTiledGradientItem
                {
                    FillRect = new RectangleF(0, 0, Width, 900),
                    TileWidth = Width,
                    TileHeight = 900,
                    Repeat = "no-repeat",
                    IsRadial = true,
                    CenterX = 0.5f,
                    CenterY = 0f,
                    Stops = [new GradientStop { Color = new BColor(255, 0, 0), Position = 0 }, new GradientStop { Color = new BColor(0, 0, 255), Position = 1 }],
                },
            ],
        };
        using var expected = new Broiler.HTML.Image.BBitmap(Width, 900);
        using (var g = expected.OpenGraphics(new RectangleF(0, 0, Width, 900)))
            new RGraphicsRasterBackend().Render(list, g);
        using var renderer = new BImageRenderer();
        using var renderList = HtmlGraphicsRenderListBuilder.Build(renderer, list, new RectangleF(0, 0, Width, Height));
        using var actual = renderer.RenderToImage(
            renderList.RenderList, BSurfaceDescriptor.Default(new BSize(Width, Height)), new BFrameContext(BColor.White));

        Assert.All([5, 50, 95], y => Assert.True(WindowPaint.Difference(expected.GetPixel(20, y), actual.GetPixel(20, y)) <= 1));
    }

    [Theory]
    [InlineData("margin-top:500px")]
    [InlineData("transform:translateX(400px)")]
    [InlineData("transform:scale(0)")]
    public void One_That_Does_Not_Show_Has_None(string style)
    {
        using var window = new WindowPaint($"<div style=\"width:200px;height:50px;background:radial-gradient(gold,#246);{style}\"></div>");

        Assert.Empty(window.Images);
    }

    /// <summary>
    /// A smooth gradient is drawn from a small image, enlarged: next to one the size of the box, no colour is off
    /// by more than can be seen.
    /// </summary>
    [Theory]
    [InlineData("radial-gradient(circle 1000px, white, black)", 5)]
    [InlineData("radial-gradient(circle 1000px at 190px 10px, white, #333, white)", 3)]
    [InlineData("radial-gradient(1000px 4000px at 20px 300px, transparent, black)", 5)]
    [InlineData("radial-gradient(circle 1000px, white, transparent)", 5)]
    [InlineData("radial-gradient(circle 1000px at 0 0, white, black) -3100px -3100px / 3040px 3040px", 5)]
    [InlineData("linear-gradient(30deg, #888, #8a8)", 7)]
    [InlineData("linear-gradient(30deg, rgba(255, 255, 255, .3), rgba(0, 0, 0, .3))", 3)]
    [InlineData("linear-gradient(110deg, #fff, #ddd 40%, #fff)", 3)]
    [InlineData("linear-gradient(#eee, #ddd)", 8)]
    [InlineData("linear-gradient(30deg, #888, #8a8 50%, #888 50%)", 1)]
    [InlineData("linear-gradient(30deg in hsl, #888, #8a8)", 5)]
    [InlineData("conic-gradient(#888, #8a8, #888)", 1)]
    public void A_Smooth_One_Takes_A_Smaller_Image(string background, int step)
    {
        string page = $"<div style=\"height:100px;background:{background} #c40\"></div>";

        WindowPaint.AssertLikeAnImage(page, tolerance: 2);
        using var window = new WindowPaint(page);
        Assert.Equal((int)Math.Ceiling(100d / step), Assert.Single(window.Images).Image.PixelSize.Height);
    }

    /// <summary>
    /// Under a border that can be seen through, the next tiles begin, and so they do below a page that is shorter
    /// than the window. What each of them shows is an image of its own then, as small as if it were alone. These
    /// cover every pixel once, and are not smoothed: the page would shine through where they meet.
    /// </summary>
    [Theory]
    [InlineData(Bordered, "linear-gradient(110deg, #fff, #ddd 40%, #fff)", 9)]
    [InlineData(Bordered, "linear-gradient(30deg, rgba(255, 255, 255, .3), rgba(0, 0, 0, .3))", 9)]
    [InlineData(Bordered, "radial-gradient(circle 1000px, white, black)", 9)]
    [InlineData(Bordered, "radial-gradient(circle 1000px, white, black) no-repeat", 1)]
    [InlineData(Bordered, "radial-gradient(circle 1000px, white, black) repeat-x", 3)]
    [InlineData(Bordered, "linear-gradient(#eee, #ddd)", 1)]
    [InlineData(Bordered + ";border-color:#888", "linear-gradient(30deg, #888, #8a8)", 1)]
    [InlineData("border:3.5px solid transparent;width:180.7px;height:80.6px;margin:2.3px;background:{0}", "linear-gradient(30deg, #888, #8a8)", 9)]
    [InlineData("height:100px;background:{0} 0 0 / 50% 50%", "linear-gradient(30deg, #888, #898)", 4)]
    [InlineData("<body style=\"margin:0;background:{0}\"><div style=\"height:60px\"></div>", "linear-gradient(135deg, #f5f7fa, #c3cfe2)", 2)]
    public void Each_Tile_Of_A_Smooth_One_Is_An_Image(string box, string gradient, int count)
    {
        string content = string.Format(box, gradient);
        string page = content.StartsWith("<body", StringComparison.Ordinal) ? content : $"<div style=\"background-color:#c40\"><div style=\"{content}\"></div></div>";

        WindowPaint.AssertLikeAnImage(page, tolerance: 2);
        using var window = new WindowPaint(page);
        var images = window.Images.ToList();
        Assert.Equal(count, images.Count);
        Assert.InRange(images.Sum(static image => image.Image.PixelSize.Width * image.Image.PixelSize.Height), 1, Width * Height / 4);
        Assert.All(images, image => Assert.Equal(count > 1 ? BImageSampling.NearestNeighbor : BImageSampling.Linear, image.Sampling));

        double left = images.Min(static image => image.Destination.Left), right = images.Max(static image => image.Destination.Right);
        double top = images.Min(static image => image.Destination.Top), bottom = images.Max(static image => image.Destination.Bottom);
        for (double y = 0.25; y < Height; y += 0.5)
        {
            for (double x = 0.25; x < Width; x += 0.5)
            {
                int covering = images.Count(image =>
                    x >= image.Destination.Left && x < image.Destination.Right && y >= image.Destination.Top && y < image.Destination.Bottom);
                Assert.Equal(x >= left && x < right && y >= top && y < bottom ? 1 : 0, covering);
            }
        }
    }

    /// <summary>A pattern of many tiles is one image, however smooth they are.</summary>
    [Theory]
    [InlineData("60px 50px")]
    [InlineData("100px 30px")]
    [InlineData("5px 5px")]
    public void A_Pattern_Of_Smooth_Tiles_Is_One_Image(string size)
    {
        string page = $"<div style=\"height:100px;background:linear-gradient(30deg, #888, #898) 0 0 / {size}\"></div>";

        WindowPaint.AssertLikeAnImage(page);
        using var window = new WindowPaint(page);
        Assert.Equal(new BSize(Width, Height), Assert.Single(window.Images).Image.PixelSize);
    }

    private const string Bordered =
        "box-sizing:border-box;height:100px;border:solid transparent;border-width:6px 24px 14px 10px;background:{0}";

    /// <summary>
    /// Graphics hardware refuses an image that is too large, and with it the whole frame. What would need one is
    /// painted smaller and drawn enlarged, in the same place.
    /// </summary>
    [Theory]
    [InlineData("radial-gradient(gold, #246)")]
    [InlineData("linear-gradient(red, blue 1%, red 2%)")]
    [InlineData("radial-gradient(circle at 5px 5px, #246 3px, transparent 4px) 0 0 / 20px 20px")]
    public void No_Image_Is_Too_Large_For_The_Hardware(string background)
    {
        using var container = TiledPaint.Lay($"<div style=\"width:200px;height:20000px;background:{background}\"></div>", Width, Height);
        using var renderer = new BImageRenderer();
        using var list = HtmlGraphicsRenderListBuilder.Build(renderer, container.CreateDisplayList(), new RectangleF(0, 0, 200, 20000));

        var image = Assert.Single(list.RenderList.Commands.OfType<BRenderCommand.DrawImage>());
        Assert.InRange(image.Image.PixelSize.Height, 4096, 8192);
        Assert.Equal(new BRect(0, 0, 200, 20000), image.Destination);
    }

    /// <summary>
    /// A rotated gradient ends where its box does. No clip can see to that: it is the upright rectangle around
    /// the rotated one.
    /// </summary>
    [Theory]
    [InlineData("linear-gradient(30deg, red, blue)")]
    [InlineData("radial-gradient(gold, #246)")]
    public void Its_Image_Is_Drawn_Onto_The_Box(string gradient)
    {
        using var window = new WindowPaint($"<div style=\"width:100px;height:40px;margin:30px;transform:rotate(30deg);background:{gradient}\"></div>");

        Assert.Equal(new BRect(30, 30, 100, 40), Assert.Single(window.Images).Destination);
        Assert.Single(window.List.RenderList.Commands.OfType<BRenderCommand.PushTransform>());
        Assert.Single(window.List.RenderList.Commands.OfType<BRenderCommand.PushClip>());
    }

    /// <summary>
    /// The same through Direct2D, which draws the window on Windows. It enlarges the image with the display and
    /// turns it with its box, where the software renderer of the tests above keeps it upright.
    /// </summary>
    [Theory]
    [InlineData("radial-gradient(gold, #246)")]
    [InlineData("radial-gradient(circle at 5px 5px, #246 3px, transparent 4px)", "background-size:20px 20px")]
    [InlineData("conic-gradient(from 45deg at 30% 60%, red, yellow, lime, blue, red)")]
    [InlineData("linear-gradient(red, blue)")]
    [InlineData("linear-gradient(30deg, rgba(0, 0, 0, .6), transparent)", "opacity:.5")]
    [InlineData("radial-gradient(gold, #246)", "", 1.5)]
    [InlineData("linear-gradient(90deg, red, blue)", "", 1.5)]
    [InlineData("linear-gradient(30deg, #888, #8a8)", "border:5px solid transparent;width:142px;height:62px;margin:20px 32px", 1.25)] // tiles that meet between pixels
    [InlineData("radial-gradient(gold, #246)", "transform:rotate(20deg)")]
    [InlineData("linear-gradient(30deg, red, blue)", "transform:rotate(20deg)")]
    public void Direct2D_Draws_It_Too(string gradient, string style = "", double displayScale = 1)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Direct2D is a part of Windows.");

        using var window = new WindowPaint(
            $"<div style=\"width:140px;height:60px;margin:20px 30px;background-image:{gradient};{style}\"></div>", new Direct2DRenderer());
        using var actual = window.Paint(displayScale);
        using var expected = window.PaintAsImage();

        int off = 0;
        for (int y = 0; y < actual.Height; y++)
        {
            for (int x = 0; x < actual.Width; x++)
            {
                if (WindowPaint.Difference(actual.GetPixel(x, y), expected.GetPixel((int)((x + 0.5) / displayScale), (int)((y + 0.5) / displayScale))) > 6)
                    off++;
            }
        }

        // Each smooths the edge of a rotated box in its own way. It is 400 pixels long, and a box that is not
        // turned, or spills over its corners, is off by thousands.
        Assert.InRange(off, 0, style.Contains("rotate", StringComparison.Ordinal) ? 1000 : 0);
    }

    /// <summary>The images belong to the render list and go with it.</summary>
    [Fact]
    public void Its_Image_Is_Released_With_The_List()
    {
        using var window = new WindowPaint("<div style=\"height:100px;background:conic-gradient(red,blue)\"></div>");
        window.Paint().Dispose();

        window.List.Dispose();

        Assert.Throws<ArgumentException>(() => window.Paint());
    }
}
