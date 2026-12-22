using System.Drawing;
using Broiler.Graphics.Windows;
using Broiler.HTML.Image;

namespace Broiler.HTML.Tests;

/// <summary>
/// The window shows a background of several images as a rendered image does (<see cref="LayeredBackgroundTests"/>).
/// Its render list cannot blend, so a background whose images do so (<c>background-blend-mode</c>) is one image.
/// </summary>
/// <remarks>Unblended, a gradient that is to colour the photo below it hides the photo.</remarks>
public sealed class WindowLayerTests
{
    private const string Dark = "linear-gradient(rgba(0,0,0,.6),rgba(0,0,0,.6))";
    private const string Solid = "linear-gradient(90deg,#c84,#48c)";
    private const string Veil = "linear-gradient(60deg,rgba(255,0,0,.7),rgba(0,0,255,.2))";

    private static readonly string Photo = $"url({TestContent.Picture()})";

    public static TheoryData<string> Plain => new(
    [
        $"<div style=\"height:80px;background:{Dark},{Photo}\"></div>",
        $"<div style=\"height:80px;background:{Photo} no-repeat 30px 20px,{Solid}\"></div>",
        $"<div style=\"height:80px;border:8px solid #333;background:{Dark},{Photo}\"></div>",
        $"<div style=\"height:80px;background:{Dark},{Photo} no-repeat fixed 50px 40px\"></div>",
        $"<body style=\"margin:0;height:50px;background:{Dark},{Photo}\">",
        $"<body style=\"margin:20px;height:50px;background:{Solid} no-repeat,{Photo} fixed #fc0\">",
    ]);

    public static TheoryData<string> Blended => new(
    [
        $"<div style=\"height:80px;background:{Solid},{Photo};background-blend-mode:multiply\"></div>",
        $"<div style=\"height:80px;background:{Solid},{Photo} center / cover;background-blend-mode:soft-light\"></div>",
        $"<div style=\"height:80px;background:{Dark},{Solid},{Photo} no-repeat #fc0;background-blend-mode:normal,luminosity\"></div>",
        $"<div style=\"height:80px;background:{Photo} repeat-x #fc0;background-blend-mode:multiply\"></div>",
        $"<div style=\"padding:10px;background:#0a0\"><div style=\"height:60px;background:{Dark},{Photo} no-repeat;background-blend-mode:multiply\"></div></div>",
        $"<div style=\"height:80px;opacity:.5;background:{Solid},{Photo};background-blend-mode:multiply\"></div>",
        $"<div style=\"height:9000px;margin-top:-4500px;background:{Solid},{Photo};background-blend-mode:multiply\"></div>",
        $"<div style=\"height:80px;transform:translate(-30px,20px);background:{Solid},{Photo};background-blend-mode:multiply\"></div>",
        $"<div style=\"box-sizing:border-box;height:80px;padding:12px;background:{Solid} content-box,{Photo};background-blend-mode:multiply\"></div>",
        $"<body style=\"margin:0;height:50px;background:{Solid},{Photo};background-blend-mode:multiply\">",
        $"<body style=\"margin:0;height:50px;background:{Solid} no-repeat,{Photo} #fc0;background-blend-mode:multiply\">",

        // A translucent gradient that is smaller than its box. Where it does not repeat, nothing lies beside its tile.
        $"<div style=\"height:80px;background:{Veil} 30px 20px / 90px 40px no-repeat,{Photo};background-blend-mode:multiply\"></div>",
        $"<div style=\"height:80px;background:{Veil} 30px 20px / 90px 40px repeat-x,{Photo};background-blend-mode:multiply\"></div>",
        $"<div style=\"height:80px;background:{Veil} 30px 20px / 90px 40px repeat-y,{Photo};background-blend-mode:multiply\"></div>",
        $"<div style=\"height:80px;background:{Veil} 30px 20px / 90px 40px,{Photo};background-blend-mode:multiply\"></div>",
        $"<div style=\"height:80px;background:radial-gradient(red,rgba(0,0,255,.5)) 30px 20px / 90px 40px no-repeat,{Photo};background-blend-mode:multiply\"></div>",
        $"<div style=\"height:60px;border:10px solid transparent;background:{Veil} no-repeat,{Photo};background-blend-mode:multiply\"></div>",
    ]);

    [Theory]
    [MemberData(nameof(Plain))]
    [MemberData(nameof(Blended))]
    public void They_Look_As_In_An_Image(string page) => WindowPaint.AssertLikeAnImage(page);

    /// <summary>
    /// Where translucent tiles meet between two pixels, the pixel there is not painted by both. Nor is one left out: in
    /// the last two cases a tile ends, as a float, where the next does not quite begin.
    /// </summary>
    [Theory]
    [InlineData("30.5px 20.3px / 90.4px 40.6px")]
    [InlineData("10.2px 7.7px / 33.3% 51%")]
    [InlineData("30.8px 0 / 84.6px 40px")]
    [InlineData("0 4.2px / 100px 59.9px")]
    public void Tiles_Meet_Without_A_Seam(string placed) => WindowPaint.AssertLikeAnImage(
        $"<div style=\"height:80px;background:{Veil} {placed},{Photo};background-blend-mode:multiply\"></div>", tolerance: 2);

    /// <summary>It is one image, no larger than what shows of it, and lies between what comes before and after it.</summary>
    [Theory]
    [MemberData(nameof(Blended))]
    public void A_Blended_Background_Is_One_Image(string page)
    {
        using var window = new WindowPaint(page);

        var image = Assert.Single(window.Images);
        Assert.InRange(image.Destination.Width, 1, WindowPaint.Width);
        Assert.InRange(image.Destination.Height, 1, WindowPaint.Height);
        Assert.Equal((image.Destination.Width, image.Destination.Height), (image.Source.Width, image.Source.Height));
        Assert.Empty(window.List.UnsupportedItems);
    }

    /// <summary>A graphics device fails the whole frame over an image that is too large for it.</summary>
    [Fact]
    public void A_Huge_One_Is_Painted_Smaller()
    {
        using var container = TiledPaint.Lay(
            $"<div style=\"height:9000px;background:linear-gradient(red,blue),{Photo};background-blend-mode:luminosity,normal\"></div>", 40, 9000);

        var image = HtmlRender.CreatePixelBuffer(container.CreateDisplayList(), new RectangleF(0, 0, 40, 9000), 1, out var source);

        Assert.InRange(image.Height, 7000, 8000);
        Assert.InRange(image.Width, 35, 36);
        Assert.Equal(new SizeF(40f * 8000 / 9000, 8000), source.Size);
    }

    /// <summary>The image belongs to the render list and goes with it.</summary>
    [Fact]
    public void Its_Image_Is_Released_With_The_List()
    {
        using var window = new WindowPaint($"<div style=\"height:80px;background:{Solid},{Photo};background-blend-mode:multiply\"></div>");
        window.Paint().Dispose();

        window.List.Dispose();

        Assert.Throws<ArgumentException>(() => window.Paint());
    }

    /// <summary>What blends with the page, or has text in it, is drawn unblended and named as something the window lacks.</summary>
    [Theory]
    [InlineData("<div style=\"height:80px;background:#fc0;mix-blend-mode:multiply\"></div>")]
    [InlineData("<div style=\"isolation:isolate\"><div style=\"height:80px;background:#fc0;mix-blend-mode:multiply\">text</div></div>")]
    public void Other_Groups_Are_Still_Missing(string page)
    {
        using var window = new WindowPaint(page);

        Assert.Empty(window.Images);
        Assert.Equal(["BlendModeItem"], window.List.UnsupportedItems);
    }

    /// <summary>The same through the renderer of the real window.</summary>
    [Theory]
    [MemberData(nameof(Blended))]
    public void Direct2D_Shows_Them(string page)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Direct2D is a part of Windows.");

        using var window = new WindowPaint(page, new Direct2DRenderer());
        using var actual = window.Paint();
        using var expected = window.PaintAsImage();

        for (int y = 5; y < WindowPaint.Height; y += 10)
        {
            for (int x = 5; x < WindowPaint.Width; x += 10)
                Assert.InRange(WindowPaint.Difference(expected.GetPixel(x, y), actual.GetPixel(x, y)), 0, 2);
        }
    }
}
