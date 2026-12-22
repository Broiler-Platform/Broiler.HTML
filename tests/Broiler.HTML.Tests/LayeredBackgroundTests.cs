using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;

namespace Broiler.HTML.Tests;

/// <summary>
/// A background of several images shows all of them, gradients and pictures alike: the first one named on top, the
/// last one on the colour.
/// </summary>
/// <remarks>
/// A gradient beside a picture was left out. A photo darkened by a gradient, so that a headline can be read on it,
/// was not dark.
/// </remarks>
public sealed class LayeredBackgroundTests
{
    private const int Width = 240, Height = 120;

    private const string Dark = "linear-gradient(rgba(0,0,0,.6),rgba(0,0,0,.6))";
    private const string Fade = "linear-gradient(90deg,rgba(255,0,0,.7),transparent)";
    private const string Vignette = "radial-gradient(transparent 40%,#000)";
    private const string Wheel = "conic-gradient(rgba(255,0,0,.5),rgba(0,0,255,.5))";
    private const string Solid = "linear-gradient(red,blue)";

    private static readonly string Photo = $"url({TestContent.Picture()})";
    private static readonly string Green = $"url({TestContent.Picture(new BColor(0, 160, 60))})";

    public static TheoryData<string[]> Layers => new(
    [
        [Dark, $"{Photo} center / cover"],
        ["linear-gradient(transparent,rgba(0,0,0,.8))", $"{Photo} center / cover no-repeat"],
        [Fade, Photo],
        [Vignette, $"{Photo} 0 0 / 50% auto"],
        [$"{Green} no-repeat 30px 20px", Solid],
        [$"{Green} no-repeat 30px 20px", Wheel, Photo],
        [Fade, $"{Green} no-repeat right 5px bottom 5px", Dark, $"{Photo} repeat-x", Solid],
        [$"{Solid} no-repeat right 10px top 5px / 40px 30px", Fade, Photo],
        [Fade, $"{Photo} no-repeat center", "#fc0"],
        ["none", Fade, "none", Photo],
        [Fade, "url(data:image/png;base64,AAAA)", Photo],
        [Fade, $"{Green} no-repeat fixed 100px 70px", Photo],
        [$"{Fade} fixed", $"{Photo} fixed"],
    ]);

    [Theory]
    [MemberData(nameof(Layers))]
    public void A_Box_Shows_All_Of_Them(string[] layers)
    {
        foreach (string box in new[] { "", "box-sizing:border-box;border:9px solid rgba(0,0,0,.3)", "box-sizing:border-box;padding:7px 12px" })
        {
            using var expected = Paint(Stack(layers, box));
            using var actual = Paint(Box($"{box};background:{string.Join(",", layers[..^1])}{(layers[^1][0] == '#' ? " " : ",")}{layers[^1]}"));
            AssertSame(expected, actual);
        }
    }

    /// <summary>Lists that are shorter than that of the images start over; what is no image counts as well.</summary>
    [Fact]
    public void Each_Has_Its_Own_Place_In_Every_List()
    {
        string lists =
            $"background-image:{Green},none,{Solid},{Fade},{Photo};background-size:30px 20px,90px 25px;" +
            "background-repeat:no-repeat,repeat-y,repeat-x;background-position:20px 30px,right 9px top 4px,center;" +
            "background-origin:padding-box,border-box,content-box;background-clip:border-box,content-box";
        string[] layers =
        [
            $"{Green} 20px 30px / 30px 20px no-repeat padding-box border-box",
            $"{Solid} center / 30px 20px repeat-x content-box border-box",
            $"{Fade} 20px 30px / 90px 25px no-repeat padding-box content-box",
            $"{Photo} right 9px top 4px / 30px 20px repeat-y border-box",
        ];
        const string Box = "box-sizing:border-box;border:5px solid transparent;padding:11px";

        using var expected = Paint(Stack(layers, Box));
        using var actual = Paint(LayeredBackgroundTests.Box($"{Box};{lists}"));

        AssertSame(expected, actual);
    }

    /// <summary>Like a picture, a gradient begins inside the border and goes on below it.</summary>
    [Fact]
    public void A_Gradient_Begins_Inside_The_Border()
    {
        using var image = Paint(Box("box-sizing:border-box;border:20px solid transparent;background:linear-gradient(90deg,red 50%,blue 50%)"));

        Assert.Equal(
            [Blue, Red, Red, Blue, Blue, Red],
            new[] { 10, 20, 99, 100, 179, 180 }.Select(x => image.GetPixel(x, 45)));
    }

    /// <summary>The usual way to a border of a gradient with round corners: another one on it, clipped to the padding box.</summary>
    [Fact]
    public void Each_Is_Clipped_To_Its_Own_Box()
    {
        using var image = Paint(Box(
            "box-sizing:border-box;border:10px solid transparent;border-radius:30px;" +
            "background:linear-gradient(white,white) padding-box,linear-gradient(90deg,red,red) border-box"));

        Assert.Equal(BColor.White, image.GetPixel(1, 1));
        Assert.Equal(Red, image.GetPixel(100, 5));
        Assert.Equal(Red, image.GetPixel(5, 45));
        Assert.Equal(BColor.White, image.GetPixel(100, 45));
        Assert.Equal(Red, image.GetPixel(13, 13)); // inside the padding box, but outside its round corner
    }

    /// <summary>
    /// The colour is clipped with the image at the bottom, if that is none as well. A clip for which there is no image
    /// does not count.
    /// </summary>
    [Theory]
    [InlineData(0, "content-box,border-box", 20)]
    [InlineData(1, "content-box,border-box", 20)]
    [InlineData(2, "border-box,content-box", 20)]
    [InlineData(2, "content-box,padding-box,border-box", 10)]
    [InlineData(3, "content-box,border-box", 20)]
    [InlineData(3, "border-box,padding-box", 0)]
    public void The_Colour_Lies_Under_The_Last_Of_Them(int images, string clips, int inset)
    {
        string image = images == 0 ? "none" : string.Join(",", Enumerable.Repeat("linear-gradient(transparent,transparent)", images));
        using var painted = Paint(Box(
            $"box-sizing:border-box;border:10px solid transparent;padding:10px;background-image:{image};background-clip:{clips};background-color:blue"));

        Assert.Equal(inset, Enumerable.Range(0, Height).First(y => painted.GetPixel(100, y) == Blue));
        Assert.Equal(inset, Enumerable.Range(0, Width).First(x => painted.GetPixel(x, 45) == Blue));
    }

    /// <summary>
    /// They blend with what the background has below them (<c>background-blend-mode</c>), each in its own mode: here the
    /// gradient with the picture and the colour. The page behind the box has no part in it.
    /// </summary>
    [Theory]
    [InlineData("white")]
    [InlineData("#06c")]
    public void They_Blend_With_Each_Other(string page)
    {
        const string Gradient = "linear-gradient(90deg,#c84,#48c)";
        using var gradient = Paint(Box($"background:{Gradient}"));
        using var below = Paint(Box($"background:{Photo} repeat-x #fc0"));
        using var blended = Paint($"<body style=\"margin:0;background:{page}\"><div style=\"width:200px;height:90px;background:{Gradient},{Photo} repeat-x #fc0;background-blend-mode:multiply,normal\"></div>");

        for (int y = 0; y < 90; y++)
        {
            for (int x = 0; x < 200; x++)
            {
                BColor one = gradient.GetPixel(x, y), other = below.GetPixel(x, y);
                var expected = new BColor((byte)((one.R * other.R + 127) / 255), (byte)((one.G * other.G + 127) / 255), (byte)((one.B * other.B + 127) / 255));
                Assert.Equal(expected, blended.GetPixel(x, y));
            }
        }
    }

    /// <summary>Where the background has nothing below them, there is nothing to blend with, whatever is behind the box.</summary>
    [Theory]
    [InlineData("<body style=\"margin:0;background:#0f0\"><div style=\"height:100px;{0}\"></div>")]
    public void Over_Nothing_They_Keep_Their_Colours(string page)
    {
        using var image = Paint(string.Format(page, $"background:linear-gradient(#c84,#c84),{Green} no-repeat;background-blend-mode:multiply"));

        Assert.Equal(new BColor(0, 85, 16), image.GetPixel(5, 5));
        Assert.Equal(new BColor(204, 136, 68), image.GetPixel(100, 50));
    }

    private static readonly BColor Red = new(255, 0, 0), Blue = new(0, 0, 255);

    private static string Box(string style) => $"<body style=\"margin:0\"><div style=\"width:200px;height:90px;{style}\"></div>";

    /// <summary>Boxes on top of each other, each with one of the layers, and one with the border that lies on them.</summary>
    private static string Stack(string[] layers, string box) =>
        "<body style=\"margin:0\">" + string.Concat(layers.Reverse().Select(layer =>
            $"<div style=\"position:absolute;left:0;top:0;width:200px;height:90px;{box};border-color:transparent;background:{layer}\"></div>")) +
        $"<div style=\"position:absolute;left:0;top:0;width:200px;height:90px;{box}\"></div>";

    private static BBitmap Paint(string page)
    {
        using var container = TestContent.Container();
        container.MaxSize = new SizeF(Width, Height);

        // Some of the pages name a picture that is none. With this address, layout does not look for it on the network.
        TestContent.Render(container, "<!DOCTYPE html>" + page, "about:blank");
        var bitmap = new BBitmap(Width, Height);
        bitmap.Clear(BColor.White);
        container.PerformPaint(bitmap, new RectangleF(0, 0, Width, Height));
        return bitmap;
    }

    private static void AssertSame(BBitmap expected, BBitmap actual)
    {
        var colours = new HashSet<BColor>();
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                colours.Add(expected.GetPixel(x, y));
                if (expected.GetPixel(x, y) != actual.GetPixel(x, y))
                    Assert.Fail($"({x}, {y}) is {actual.GetPixel(x, y)} instead of {expected.GetPixel(x, y)}.");
            }
        }

        Assert.True(colours.Count > 3, "Hardly anything was painted.");
    }
}
