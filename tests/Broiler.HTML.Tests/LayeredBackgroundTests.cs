using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;

namespace Broiler.HTML.Tests;

/// <summary>
/// A background of several images shows all of them, gradients and pictures alike: the first one named on top, the
/// last one on the colour. That of the page does so as well.
/// </summary>
/// <remarks>
/// A gradient beside a picture was left out in a box, and so was a picture beside a gradient in the page's own
/// background. A photo darkened by a gradient, so that a headline can be read on it, was not dark, or not there.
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

    /// <summary>What names a picture is a picture, whatever else is in its name.</summary>
    [Fact]
    public void The_Address_Of_A_Picture_Is_No_Gradient()
    {
        const string Svg = "url(\"data:image/svg+xml,<svg xmlns='http://www.w3.org/2000/svg' width='20' height='10'>" +
            "<!-- linear-gradient(red,red) --><rect width='20' height='10' fill='blue'/></svg>\")";
        using var image = Paint($"<style>div {{ width: 200px; height: 90px; background: {Fade} no-repeat 0 0 / 50px 50px, {Svg} }}</style><body style=\"margin:0\"><div></div>");

        Assert.Equal(Blue, image.GetPixel(100, 45));
        Assert.True(image.GetPixel(2, 2).R > 150, "The gradient on the picture is missing.");
    }

    /// <summary>A fixed background lies in the window, except in a box that a transform has moved.</summary>
    [Fact]
    public void Fixed_Ones_Move_With_A_Transformed_Box()
    {
        const string Style = "position:absolute;left:10px;top:20px;width:150px;height:60px;background:";
        using var still = Paint($"<body style=\"margin:0\"><div style=\"{Style}{Fade} fixed,{Photo} fixed\"></div>");
        using var expected = Paint($"<body style=\"margin:0\"><div style=\"transform:translate(13px,7px)\"><div style=\"{Style}{Fade},{Photo}\"></div></div>");
        using var moved = Paint($"<body style=\"margin:0\"><div style=\"transform:translate(13px,7px)\"><div style=\"{Style}{Fade} fixed,{Photo} fixed\"></div></div>");

        AssertSame(expected, moved);
        Assert.NotEqual(still.GetPixel(60, 40), moved.GetPixel(73, 47));
    }

    /// <summary>With <c>background-clip: border-area</c>, colour, gradient and picture show in the border and nowhere else.</summary>
    [Theory]
    [InlineData("blue")]
    [InlineData("linear-gradient(blue,blue)")]
    [InlineData("PICTURE")]
    [InlineData("PICTURE 0 0 / 7px 5px")]
    public void The_Border_Can_Have_It_Alone(string background)
    {
        foreach (string picture in new[] { TestContent.Picture(Blue), TestContent.Picture() })
        {
            using var image = Paint(Box(
                "box-sizing:border-box;border:solid transparent;border-width:4px 20px 10px 0;" +
                $"background:{background.Replace("PICTURE", $"url({picture})")};background-clip:border-area"));

            for (int y = 0; y < 90; y += 3)
            {
                for (int x = 1; x < 200; x += 7)
                    Assert.True((x >= 180 || y is < 4 or >= 80) == (image.GetPixel(x, y) != BColor.White), $"({x}, {y}) is {image.GetPixel(x, y)}.");
            }
        }
    }

    /// <summary>
    /// The background of the page, whether body gives it or html, is that of a box as large as the page. A fixed one
    /// is, however large the root element.
    /// </summary>
    [Theory]
    [MemberData(nameof(Layers))]
    public void The_Page_Shows_All_Of_Them(string[] layers)
    {
        string background = string.Join(",", layers[..^1]) + (layers[^1][0] == '#' ? " " : ",") + layers[^1];

        using var expected = Paint($"<body style=\"margin:0\"><div style=\"height:{Height}px;background:{background}\"></div>");
        using var ofBody = Paint($"<html style=\"height:100%\"><body style=\"margin:0;background:{background}\">");
        using var ofHtml = Paint($"<html style=\"height:100%;background:{background}\"><body style=\"margin:0\">");

        AssertSame(expected, ofBody);
        AssertSame(expected, ofHtml);
    }

    [Theory]
    [InlineData("center / cover")]
    [InlineData("no-repeat center / contain")]
    [InlineData("0 0 / 100% 100%")]
    [InlineData("0 0 / 30px")]
    [InlineData("no-repeat right bottom")]
    public void A_Picture_Of_The_Page_Has_Its_Size_And_Place(string place)
    {
        using var expected = Paint($"<body style=\"margin:0\"><div style=\"height:{Height}px;background:{Photo} {place}\"></div>");
        using var actual = Paint($"<html style=\"height:100%\"><body style=\"margin:0;background:{Photo} {place}\">");
        using var isFixed = Paint($"<body style=\"margin:0;background:{Photo} {place} fixed\"><p style=\"height:20px\">");

        AssertSame(expected, actual);
        AssertSame(expected, isFixed);
    }

    /// <summary>
    /// It lies in the root element's box, also if body gives it, and repeats from there over the whole page. Body's
    /// margins do not move it.
    /// </summary>
    [Fact]
    public void The_Page_Has_It_Where_The_Root_Element_Is()
    {
        using var image = Paint(
            "<html style=\"margin:10px;border:5px solid transparent\">" +
            $"<body style=\"margin:0 20px;height:30px;background:{Green} no-repeat,linear-gradient(90deg,red 50%,blue 50%)\">");

        // The box inside the border: from 15 to 225 across, and from 15 to 45 down.
        Assert.Equal([Blue, new BColor(0, 160, 60), Red, Red, Blue, Blue, Red], new[] { 14, 15, 35, 119, 120, 224, 225 }.Select(x => image.GetPixel(x, 20)));
        Assert.Equal([Red, new BColor(0, 160, 60), Red, Red], new[] { 14, 15, 25, 119 }.Select(y => image.GetPixel(20, y)));
    }

    /// <summary>The root element's background is that of the page if it has any, even one that cannot be shown. Body keeps its own then.</summary>
    [Theory]
    [InlineData("url(data:image/png;base64,AAAA)", "blue", 0xFFFFFF)]
    [InlineData("none,none", "blue", 0x0000FF)]
    [InlineData("linear-gradient(red,red)", "blue", 0xFF0000)]
    [InlineData("none", "linear-gradient(red,red)", 0xFF0000)]
    public void One_Element_Gives_The_Page_All_Of_It(string ofHtml, string ofBody, int ofPage)
    {
        using var image = Paint($"<html style=\"background-image:{ofHtml}\"><body style=\"margin:0 40px;height:50px;background:{ofBody}\">");

        Assert.Equal(BColor.FromArgb(255, ofPage >> 16, (ofPage >> 8) & 255, ofPage & 255), image.GetPixel(10, 100));
        Assert.Equal(ofBody == "blue" ? Blue : Red, image.GetPixel(100, 20));
    }

    /// <summary>
    /// Body keeps its background where containment is active on it or on html. Html gives its own in any case, and
    /// neither does without a box.
    /// </summary>
    [Theory]
    [InlineData("", "", 0x0000FF)]
    [InlineData("", "contain:paint", 0xFFFFFF)]
    [InlineData("", "content-visibility:auto", 0xFFFFFF)]
    [InlineData("contain:layout", "", 0xFFFFFF)]
    [InlineData("contain:none", "contain:none", 0x0000FF)]
    [InlineData("contain:paint;background:linear-gradient(red,red)", "", 0xFF0000)]
    [InlineData("", "display:none", 0xFFFFFF)]
    [InlineData("", "display:contents", 0xFFFFFF)]
    [InlineData("display:none;background:linear-gradient(red,red)", "", 0xFFFFFF)]
    [InlineData("display:contents;background:red", "", 0xFF0000)]
    public void Body_May_Keep_Its_Background(string html, string body, int ofPage)
    {
        // Its size is given, as the root element has no height, and a gradient none there either, if body has no box.
        const string Squares = "background:linear-gradient(blue,blue) 0 0 / 10px 10px";
        using var image = Paint($"<html style=\"{html}\"><body style=\"margin:0 40px;height:50px;{Squares};{body}\">");

        Assert.Equal(BColor.FromArgb(255, ofPage >> 16, (ofPage >> 8) & 255, ofPage & 255), image.GetPixel(10, 100));
    }

    /// <summary>What is fixed stays in the window when the page is scrolled. The rest moves with the page.</summary>
    [Theory]
    [InlineData("", 7)]
    [InlineData("fixed", 0)]
    public void The_Page_Is_Scrolled_With_It(string attachment, int moved)
    {
        string page = $"<body style=\"margin:0;height:900px;background:{Fade} {attachment},{Photo} {attachment}\">";
        using var still = Paint(page);
        using var scrolled = Paint(page, scroll: -7);

        for (int y = 0; y + moved < Height; y++)
        {
            for (int x = 0; x < Width; x++)
                Assert.Equal(still.GetPixel(x, y + moved), scrolled.GetPixel(x, y));
        }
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
    [InlineData("<body style=\"margin:0;height:60px;{0}\">")]
    public void Over_Nothing_They_Keep_Their_Colours(string page)
    {
        using var image = Paint(string.Format(page, $"background:linear-gradient(#c84,#c84),{Green} no-repeat;background-blend-mode:multiply"));

        Assert.Equal(new BColor(0, 85, 16), image.GetPixel(5, 5));
        Assert.Equal(new BColor(204, 136, 68), image.GetPixel(100, 50));
    }

    /// <summary>The page fades with the root element, its colour and images as one. The opacity of body is for its content.</summary>
    [Fact]
    public void The_Page_Fades_With_The_Root_Element()
    {
        string background = $"background:{Fade} no-repeat,{Photo} no-repeat center #06c";
        using var whole = Paint($"<body style=\"margin:0;height:60px;{background}\">");
        using var ofBody = Paint($"<body style=\"margin:0;height:60px;opacity:.2;{background}\">");
        using var faded = Paint($"<html style=\"opacity:.2\"><body style=\"margin:0;height:60px;{background}\">");

        AssertSame(whole, ofBody);
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                BColor colour = whole.GetPixel(x, y);
                var expected = new BColor(Fifth(colour.R), Fifth(colour.G), Fifth(colour.B));
                Assert.InRange(WindowPaint.Difference(expected, faded.GetPixel(x, y)), 0, 1);
            }
        }

        static byte Fifth(byte channel) => (byte)Math.Round(255 - ((255 - channel) * 0.2));
    }

    private static readonly BColor Red = new(255, 0, 0), Blue = new(0, 0, 255);

    private static string Box(string style) => $"<body style=\"margin:0\"><div style=\"width:200px;height:90px;{style}\"></div>";

    /// <summary>Boxes on top of each other, each with one of the layers, and one with the border that lies on them.</summary>
    private static string Stack(string[] layers, string box) =>
        "<body style=\"margin:0\">" + string.Concat(layers.Reverse().Select(layer =>
            $"<div style=\"position:absolute;left:0;top:0;width:200px;height:90px;{box};border-color:transparent;background:{layer}\"></div>")) +
        $"<div style=\"position:absolute;left:0;top:0;width:200px;height:90px;{box}\"></div>";

    private static BBitmap Paint(string page, float scroll = 0f)
    {
        using var container = TestContent.Container();
        container.MaxSize = new SizeF(Width, Height);

        // Some of the pages name a picture that is none. With this address, layout does not look for it on the network.
        TestContent.Render(container, "<!DOCTYPE html>" + page, "about:blank");
        container.ScrollOffset = new PointF(0f, scroll);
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
