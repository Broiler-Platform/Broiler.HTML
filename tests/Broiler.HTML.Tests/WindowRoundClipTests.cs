using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Imaging;
using Broiler.Graphics.Rendering;
using Broiler.Graphics.RenderList;
using Broiler.Graphics.Windows;
using Broiler.HTML.Graphics;
using Broiler.HTML.Image;
using Broiler.HTML.Orchestration.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// In the window, too, pictures and what a box clips end at round corners (<see cref="RoundClipTests"/>). Its render list
/// clips with rectangles only: images show what lies at the edge of a corner, and the commands for anything else the rest.
/// </summary>
/// <remarks>They were cut off along a rectangle.</remarks>
public sealed class WindowRoundClipTests
{
    // Its sides end where a pixel does at 125, 150 and 175 percent, too.
    private const string Place = "position:absolute;box-sizing:border-box;left:32px;top:20px;width:120px;height:48px";

    private const string Card = $"{Place};border-radius:16px;overflow:hidden;background:#fd6";

    private static readonly string Picture = TestContent.Picture(), Red = TestContent.Picture(new BColor(200, 50, 50));

    public static TheoryData<string> Pages => new(
    [
        $"<img src=\"{Red}\" style=\"{Place};border-radius:16px\">",
        $"<img src=\"{Red}\" style=\"{Place};border-radius:50%;padding:4px;background:#26a\">",
        $"<img src=\"{Red}\" style=\"{Place};border-radius:20px 0;object-fit:cover;opacity:.5\">",
        $"<svg viewBox=\"0 0 120 48\" style=\"{Place};border-radius:16px\"><rect width=\"120\" height=\"48\" fill=\"#fd6\"/><rect x=\"9\" y=\"-9\" width=\"70\" height=\"30\" fill=\"#26a\" stroke=\"#c33\" stroke-width=\"3\"/><circle cx=\"110\" cy=\"40\" r=\"20\" fill=\"#393\"/><line x1=\"0\" y1=\"30\" x2=\"40\" y2=\"50\" stroke=\"#000\" stroke-width=\"4\"/></svg>",
        $"<div style=\"{Card}\"><div style=\"height:20px;background:#26a\"></div></div>",
        $"<div style=\"{Card}\"><div style=\"margin:-9px;height:90px;background:linear-gradient(60deg,red,blue)\"></div></div>",
        $"<div style=\"{Card}\"><div style=\"margin:-9px;height:90px;background:rgba(20,100,160,.5)\"></div></div>",
        $"<div style=\"{Card};border:4px solid #393\"><div style=\"height:48px;background:#26a\"></div><div style=\"height:9px;margin-top:-20px;background:#c33\"></div></div>",
        $"<div style=\"{Card}\"><div style=\"position:absolute;right:-4px;bottom:-4px;width:40px;height:30px;box-sizing:border-box;border:3px solid #26a\"></div></div>",
        $"<div style=\"{Card}\"><div style=\"position:absolute;right:-4px;bottom:-4px;width:40px;height:30px;border-radius:9px;background:#fff;box-shadow:0 0 6px #000\"></div></div>",
        $"<div style=\"{Card}\"><div style=\"margin:2px;height:44px;border-radius:14px;overflow:hidden;background:#fff\"><div style=\"height:44px;background:linear-gradient(red,blue)\"></div></div></div>",
        $"<div style=\"{Card}\"><div style=\"height:48px;border-radius:16px;overflow:hidden\"><div style=\"height:30px;background:#26a\"></div></div></div>",
        $"<div style=\"{Card}\"><div style=\"width:80px;height:40px;border-radius:16px;overflow:hidden\"><div style=\"height:20px;background:#26a\"></div><div style=\"height:20px;background:#c33\"></div></div></div>",
        $"<div style=\"{Card}\"><div style=\"margin:-9px;height:90px;background-color:#fd6;background-image:linear-gradient(red,blue);background-blend-mode:multiply\"></div></div>",
        $"<div style=\"{Card}\"><div style=\"height:48px;background:#26a;opacity:.5\"></div></div>",
        $"<div style=\"{Card}\"><div style=\"height:48px;background:#26a;transform:rotate(20deg)\"></div></div>",
        $"<div style=\"{Card}\"><div style=\"position:absolute;right:-34px;top:6px;width:100px;height:16px;background:linear-gradient(90deg,red,blue);transform:rotate(45deg)\"></div></div>",
        $"<div style=\"{Card}\"><img src=\"{Red}\" style=\"display:block;width:120px;height:48px;transform:rotate(-30deg) scale(1.2)\"></div>",
        $"<div style=\"{Card}\"><div style=\"height:48px;background:#26a;transform:translate(7px,4px)\"></div></div>",
        $"<div style=\"{Card};transform:scale(1.25)\"><div style=\"height:48px;background:linear-gradient(red,blue)\"></div></div>",
        $"<div style=\"{Card};transform:translate(.4px,-.7px)\"><img src=\"{Red}\" style=\"display:block;width:120px;height:48px\"></div>",
        $"<div style=\"{Card};border-radius:999px\"><img src=\"{Red}\" style=\"display:block;width:60px;height:48px\"></div>",
        $"<div style=\"{Card};border-radius:4px 30px 12px 0\"><img src=\"{Red}\" style=\"display:block;width:120px;height:48px\"></div>",
        $"<div style=\"{Card};border-radius:40px/9px\"><img src=\"{Red}\" style=\"display:block;width:120px;height:48px\"></div>",
        $"<div style=\"{Card};left:30.4px;top:20.7px\"><img src=\"{Red}\" style=\"display:block;width:120px;height:48px\"></div>",
        $"<div style=\"{Card};left:-9px;top:-5px\"><img src=\"{Red}\" style=\"display:block;width:120px;height:48px\"></div>",
        $"<div style=\"{Place};background:#26a;clip-path:circle(20px at 30px 25px)\"></div>",
        $"<div style=\"{Place};clip-path:inset(4px 9px round 14px)\"><div style=\"height:25px;background:#26a\"></div><div style=\"height:25px;background:#c33\"></div></div>",
    ]);

    [Theory]
    [MemberData(nameof(Pages))]
    public void They_Look_As_In_An_Image(string page)
    {
        // The software renderer turns no picture, and in a box that is scaled its hard edges may lie a pixel further out.
        bool hasPicture = page.Contains("<img", StringComparison.Ordinal) || page.Contains("gradient", StringComparison.Ordinal);
        if ((hasPicture && page.Contains("rotate", StringComparison.Ordinal)) || page.Contains("transform:scale", StringComparison.Ordinal))
            return;

        // The round box that lies under a corner has such edges as well.
        using var window = new WindowPaint(page);
        window.AssertNearAnImage(tolerance: 64);
        Assert.Empty(window.List.UnsupportedItems);
    }

    /// <summary>Also with smooth edges, and on a scaled display, where parts may meet within a pixel.</summary>
    [Theory]
    [MemberData(nameof(Pages))]
    public void They_Look_So_On_Any_Display(string page)
    {
        using var window = new WindowPaint(page, new SmoothingRenderer());
        foreach (double scale in new[] { 1, 1.25, 1.5, 1.75, 2 })
            window.AssertNearAnImage(scale);
    }

    /// <summary>And with the renderer that draws the window on Windows.</summary>
    [Theory]
    [MemberData(nameof(Pages))]
    public void Direct2D_Draws_Them_Too(string page)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Direct2D is a part of Windows.");

        using var window = new WindowPaint(page, new Direct2DRenderer());
        foreach (double scale in new[] { 1, 1.25, 1.5, 1.75, 2 })
            window.AssertNearAnImage(scale);
    }

    public static TheoryData<string, string> Movements()
    {
        var data = new TheoryData<string, string>();
        foreach (string content in new[]
        {
            $"<img src=\"{Red}\" style=\"PLACE\">",
            $"<div style=\"PLACE;overflow:hidden\"><img src=\"{Red}\" style=\"display:block;margin:-9px;width:200px;height:99px\"></div>",
            "<div style=\"PLACE;background:linear-gradient(90deg,rgb(200,50,50),rgb(200,50,51))\"></div>",
        })
        {
            foreach (string shape in new[] { "border-radius:50%", "border-radius:13px", "border-radius:0 28px 6px 0" })
                data.Add(content.Replace("PLACE", $"{Place};transform-origin:0 0;{shape}"), shape);
        }

        return data;
    }

    /// <summary>
    /// No line shows where two parts meet, also not where the box is moved by a part of a pixel or scaled: they meet where a
    /// pixel of the page ends.
    /// </summary>
    /// <remarks>
    /// At more than 200 percent the images are magnified. What is beside a part in its image is then mixed in at the edge of the
    /// part.
    /// </remarks>
    [Theory]
    [MemberData(nameof(Movements))]
    public void Nothing_Shines_Through_Between_Parts(string page, string shape) => AssertFilled(page, shape, static () => new SmoothingRenderer());

    [Theory]
    [MemberData(nameof(Movements))]
    public void Nor_Does_Anything_With_Direct2D(string page, string shape)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Direct2D is a part of Windows.");

        AssertFilled(page, shape, static () => new Direct2DRenderer());
    }

    private static void AssertFilled(string page, string shape, Func<IBroilerRenderer> renderer)
    {
        foreach (var (move, scale) in new[] { (0f, 1f), (0.3f, 1f), (-2.5f, 1f), (0f, 1.1f), (1.7f, 0.8f) })
        {
            using var window = new WindowPaint(page.Replace(shape, FormattableString.Invariant($"{shape};transform:translate({move}px,{move}px) scale({scale})")), renderer());
            foreach (double display in new[] { 1, 1.25, 1.5, 2.5, 3 })
            {
                using var picture = window.Paint(display);
                AssertFilled(picture, new RectangleF(32 + move, 20 + move, 120 * scale, 48 * scale), shape == "border-radius:50%" ? 60 * scale : 28 * scale, (float)display);
            }
        }
    }

    /// <summary>A turned box has no such places. It is one image then, or two with that of the picture.</summary>
    [Theory]
    [MemberData(nameof(Movements))]
    public void A_Turned_Box_Is_Not_Divided(string page, string shape)
    {
        foreach (string turn in new[] { "rotate(9deg)", "scaleX(-1)" })
        {
            using var window = new WindowPaint(page.Replace(shape, $"{shape};transform-origin:50% 50%;transform:{turn}"), new SmoothingRenderer());
            var image = Assert.Single(window.Images);
            Assert.Equal(new BSize(120, 48), new BSize(image.Destination.Width, image.Destination.Height));
            window.AssertNearAnImage();
        }
    }

    // All but the outer pixels and the corners has the colour that the box is filled with.
    private static void AssertFilled(Broiler.Graphics.Imaging.BBitmap picture, RectangleF box, float radius, float display)
    {
        var inner = RectangleF.Inflate(box, -2f, -2f);
        var shape = new RoundBox(inner, new SizeF(radius, Math.Min(radius, inner.Height / 2)), new SizeF(radius, Math.Min(radius, inner.Height / 2)), new SizeF(radius, Math.Min(radius, inner.Height / 2)), new SizeF(radius, Math.Min(radius, inner.Height / 2))).Fit();
        int looked = 0;
        for (int y = 0; y < picture.Height; y++)
        {
            for (int x = 0; x < picture.Width; x++)
            {
                if (shape.CoverageAt((x + 0.5f) / display, (y + 0.5f) / display) < 1f)
                    continue;

                looked++;
                if (WindowPaint.Difference(new BColor(200, 50, 50), picture.GetPixel(x, y)) > 2)
                    Assert.Fail($"({x}, {y}) is {picture.GetPixel(x, y)} at a scale of {display}.");
            }
        }

        Assert.InRange(looked, 1000, int.MaxValue);
    }

    /// <summary>
    /// Images have two pixels for one of the page, and hold no more than the edge of the corners that something reaches into, with
    /// a pixel of what is around each part. One serves for all corners.
    /// </summary>
    [Theory]
    [InlineData("<div style=\"CARD\"><div style=\"height:20px;background:#26a\"></div></div>", 1, 2 * 32 * 32)]
    [InlineData("<div style=\"CARD\"><img src=\"PICTURE\" style=\"display:block;width:120px;height:20px\"></div>", 2, (2 * 32 * 32) + 200)]
    [InlineData("<div style=\"CARD\"><div style=\"height:48px;width:20px;background:#26a\"></div></div>", 1, 32 * 96)]
    [InlineData("<div style=\"CARD\"><div style=\"height:48px;background:#26a\"></div></div>", 0, 0)]
    [InlineData("<div style=\"CARD\"><div style=\"margin:9px;height:30px;background:#26a\"></div></div>", 0, 0)]
    [InlineData("<div style=\"CARD\"><div style=\"margin:9px;height:30px;box-sizing:border-box;border:2px solid #26a\"></div></div>", 0, 0)]
    [InlineData("<div style=\"CARD\"><div style=\"margin:9px;height:9px;background:#26a\"></div><div style=\"margin:9px;height:9px;background:#26a\"></div></div>", 0, 0)]
    [InlineData("<div style=\"CARD\"><div style=\"height:48px;background-color:#fd6;background-image:linear-gradient(red,blue);background-blend-mode:multiply\"></div></div>", 1, 244 * 100)]
    [InlineData("<div style=\"CARD;overflow:visible\"><div style=\"height:20px;background:#26a\"></div></div>", 0, 0)]
    [InlineData("<div style=\"CARD;overflow-x:clip;overflow-y:visible\"><div style=\"height:20px;background:#26a\"></div></div>", 0, 0)]
    [InlineData("<div style=\"CARD;left:300px\"><div style=\"height:20px;background:#26a\"></div></div>", 0, 0)]
    [InlineData("<div style=\"CARD;width:48px;height:48px;border-radius:50%\"><div style=\"height:20px;background:#26a\"></div></div>", 1, 96 * 48)]
    [InlineData("<div style=\"CARD;left:0;top:0;width:600px;height:600px;border-radius:50%\"><div style=\"height:900px;margin:9px;background:#26a\"></div></div>", 1, 4 * 2048)]
    [InlineData("<div style=\"CARD;opacity:0\"><div style=\"height:20px;background:#26a\"></div></div>", 0, 0)]
    public void Only_The_Edge_Of_Corners_Is_An_Image(string page, int images, int pixels)
    {
        using var renderer = new SmoothingRenderer();
        using var window = new WindowPaint(page.Replace("CARD", Card).Replace("PICTURE", Red), renderer);

        Assert.Equal(images, renderer.Images.Count);
        Assert.InRange(renderer.Images.Sum(static image => image.Width * image.Height), 0, pixels);
        Assert.All(window.Images.Where(static image => image.Image.PixelSize != new BSize(20, 10)), static image =>
            Assert.Equal((2d, 2d), (image.Source.Width / image.Destination.Width, image.Source.Height / image.Destination.Height)));
    }

    /// <summary>In an image of several parts each looks as on the page, however many there are. Its outer pixels go on around it.</summary>
    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 2)]
    [InlineData(5, 3)]
    [InlineData(99, 2)]
    public void Parts_Share_An_Image(int count, int scale)
    {
        using var container = TiledPaint.Lay(
            "<div style=\"height:100px;background:linear-gradient(60deg,red,blue)\"><div style=\"width:150px;height:70px;border-radius:30px;background:rgba(255,255,0,.4)\">Some words</div></div>", 200, 100);
        var page = container.CreateDisplayList();
        var parts = Enumerable.Range(0, count).Select(static index => new RectangleF(5 + (index * 37 % 150), 5 + (index * 13 % 80), 40, 8 + (index % 3))).ToList();

        var whole = HtmlRender.CreatePixelBuffer(page, new RectangleF(0, 0, 200, 100), scale, out _);
        var image = HtmlRender.CreatePixelBuffer(page, parts, scale, out var sources);

        Assert.InRange(image.Width, 1, 1024);
        foreach (var (part, source) in parts.Zip(sources))
        {
            Assert.Equal(part.Size * scale, source.Size);
            for (int y = -scale; y < source.Height + scale; y++)
            {
                for (int x = -scale; x < source.Width + scale; x++)
                {
                    var onPage = PixelAt(whole, (part.X * scale) + Math.Clamp(x, 0, source.Width - 1), (part.Y * scale) + Math.Clamp(y, 0, source.Height - 1));
                    Assert.InRange(WindowPaint.Difference(onPage, PixelAt(image, source.X + x, source.Y + y)), 0, 1);
                }
            }
        }

        static BColor PixelAt(BPixelBuffer image, float x, float y)
        {
            var pixel = image.Rgba.AsSpan((((int)y * image.Width) + (int)x) * 4, 4);
            return new BColor(pixel[0], pixel[1], pixel[2], pixel[3]);
        }
    }

    /// <summary>Text looks like any other, unless its letters reach into the corner. The room around them on their line does not count.</summary>
    [Theory]
    [InlineData("padding:9px", 0, 1)]
    [InlineData("padding:0 10px;height:24px;line-height:24px;font-size:12px;border-radius:12px", 0, 1)]
    [InlineData("padding:0;line-height:20px", 1, 4)]
    public void Text_Beside_A_Corner_Is_Text(string style, int images, int most)
    {
        using var window = new WindowPaint($"<div style=\"{Card};font:16px/20px sans-serif;{style}\">Word</div>");

        Assert.Equal(images, window.Images.Select(static image => image.Image).Distinct().Count());
        Assert.InRange(window.Texts.Count(), 1, most);
        Assert.All(window.Texts, static text => Assert.Equal("Word", text.Text.Text));
    }

    /// <summary>A shadow far from its text is a part of it.</summary>
    [Theory]
    [InlineData("16px/20px")]
    [InlineData("10px/12px")]
    public void The_Shadow_Of_A_Text_Is_Cut_With_It(string font)
    {
        using var window = new WindowPaint($"<div style=\"{Card};background:none;font:{font} sans-serif;color:transparent;text-shadow:0 30px #c33\">Some words</div>");
        using var actual = window.Paint();
        using var expected = window.PaintAsImage();

        Assert.InRange(Reddish(expected.GetPixel), 50, 500);
        Assert.InRange(Reddish(actual.GetPixel), Reddish(expected.GetPixel) * 0.7, Reddish(expected.GetPixel) * 1.3);

        static int Reddish(Func<int, int, BColor> pixelAt)
        {
            int count = 0;
            for (int y = 40; y < 70; y++)
            {
                for (int x = 30; x < 100; x++)
                    count += pixelAt(x, y).B < 200 ? 1 : 0;
            }

            return count;
        }
    }

    /// <summary>
    /// The sides of a box that lie within a pixel are as strong as with square corners: neither the clips of the parts nor the
    /// images of the corners take anything more away, or give it back. They are weaker where what is in the box ends with it.
    /// </summary>
    [Theory]
    [InlineData("margin:-9px;height:99px", 128)]
    [InlineData("height:48px", 191)]
    public void Straight_Sides_Are_As_Strong_As_Ever(string style, int expectedGrey)
    {
        string page = $"<div style=\"{Place};left:32.5px;top:20.5px;overflow:hidden;CORNERS\"><div style=\"{style};background:#000\"></div><div style=\"height:9px;margin-top:-20px;background:#246\"></div></div>";
        using var round = new WindowPaint(page.Replace("CORNERS", "border-radius:12px"), new SmoothingRenderer());
        using var square = new WindowPaint(page.Replace("CORNERS", ""), new SmoothingRenderer());
        using var actual = round.Paint();
        using var expected = square.Paint();

        Assert.NotEmpty(round.Images);
        Assert.Equal(expectedGrey, expected.GetPixel(32, 44).R);
        foreach (var (x, y) in new[] { (32, 44), (152, 44), (90, 20), (90, 68), (32, 38), (60, 20), (46, 20), (138, 20), (32, 34), (152, 34) })
            Assert.Equal(expected.GetPixel(x, y), actual.GetPixel(x, y));
    }

    /// <summary>In a box that is turned the software renderer cuts along a rectangle, as it can neither turn round boxes nor images.</summary>
    [Theory]
    [InlineData("rotate(20deg)")]
    [InlineData("scaleX(-1)")]
    public void Turned_It_Is_Square_In_Software(string transform)
    {
        string page = $"<div style=\"{Place};overflow:hidden;transform:{transform};CORNERS\"><div style=\"height:48px;background:#26a\"></div><div style=\"height:9px;margin-top:-48px;background:#c33\"></div></div>";
        using var round = new WindowPaint(page.Replace("CORNERS", "border-radius:16px"));
        using var square = new WindowPaint(page.Replace("CORNERS", ""));

        Assert.Empty(round.Images);
        Assert.Equal(square.List.RenderList.Commands, round.List.RenderList.Commands);
    }
}
