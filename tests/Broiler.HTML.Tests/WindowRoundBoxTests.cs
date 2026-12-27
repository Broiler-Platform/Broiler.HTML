using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Rendering;
using Broiler.Graphics.RenderList;
using Broiler.Graphics.Windows;
using Broiler.HTML.Graphics;

namespace Broiler.HTML.Tests;

/// <summary>
/// The window shows boxes with round corners as a rendered image does (<see cref="RoundCornerTests"/>). Its render list
/// clips with rectangles only and draws boxes whose corners are all alike, so the others are made of parts or images.
/// </summary>
/// <remarks>Every background was a square, whatever the <c>border-radius</c>.</remarks>
public sealed class WindowRoundBoxTests
{
    private const string Place = "position:absolute;box-sizing:border-box;left:30px;top:20px;width:120px;height:50px;padding:0";

    public static TheoryData<string> Styles => new(
    [
        .. RoundCornerTests.Styles.Select(static row => row.Data),
        "background:#c33;border-radius:12px 12px 0 0",
        "background:rgba(200,50,50,.4);border-radius:2px 25px 12px 0 / 20px 25px 5px 0",
        $"background:url({TestContent.Picture()}) 5px 3px,linear-gradient(red,blue);border-radius:15px",
        $"background:url({TestContent.Picture()}) center / cover;border:3px solid rgba(20,100,160,.5);border-radius:20px 0",
        "background:linear-gradient(60deg,rgba(255,0,0,.4),blue);border:9px solid rgba(20,100,160,.5);border-radius:15px",
        "border-radius:14px;box-shadow:inset 2px 3px 9px 2px #26a",
        "height:30px;border-radius:9px 5px 0 0;box-shadow:inset 0 4px 9px 5px #26a",
        "border-radius:9px 5px 0 0;box-shadow:inset 0 0 0 40px rgba(20,100,160,.5)",
        "border-radius:14px;box-shadow:3px 4px 7px 2px #26a",
        "background:#c33;border-radius:0 100%",
        "border:3px solid #26a;border-radius:18px 18px 0 0;background:#fc0",
        "border:1px solid #ccc;border-left:6px solid #26a;border-radius:6px;background:#fffbe8",
        "border:8px solid rgba(20,100,160,.5);border-radius:3px;background:#fc0 padding-box",
        "border:6px solid #26a;border-top-color:#c33;border-radius:25px",
        "border:6px solid #26a;border-radius:999px 0 0 0",
        "width:32px;height:32px;border:9px double #26a;border-radius:13px",
        "background:#c33;border-radius:999px 0 0 999px",
        "background:#c33;border-radius:0 0 60px 60px",
        "width:61px;height:63px;background:#c33;border-radius:50% 3px 3px 999px",
        "width:61px;height:63px;background:rgba(200,50,50,.9);border-radius:50% 3px 3px 999px",
        "border:6px solid #26a;border-radius:0 46px 0 0",
        "border:6px solid rgba(20,100,160,.5);border-radius:0 12px 12px 0",
        "border:3px solid rgba(20,100,160,.5);border-radius:4px 999px",
        "border:9px double rgba(20,100,160,.5);border-radius:14px",
        "border:3px solid rgba(20,100,160,.5);border-left-width:9px;border-radius:4px 999px",
        "left:30.4px;top:20.7px;width:120.3px;height:50.5px;border:4px solid #26a;border-bottom:7px solid #c33;border-radius:14px",
        "left:30.4px;top:20.7px;width:120.3px;height:50.5px;border:6px double #26a;border-radius:14px",
        "border-bottom:5px solid #26a;border-radius:14px;background:#eee",
        "background:#fff;border-radius:14px 14px 0 0;box-shadow:0 2px 8px #26a",
        "border-radius:14px;box-shadow:4px 5px 0 #26a",
        "background:#eee;border-radius:14px;outline:3px solid #c33;outline-offset:3px",
        "left:-20px;background:#c33;border:4px solid #26a;border-radius:20px",
        "left:-20px;border:4px solid #26a;border-left-width:9px;border-radius:20px",
        "left:-5px;border:9px double #26a;border-radius:13px",
        "top:-5px;border:9px double #26a;border-radius:13px",
        "left:85px;border:9px double #26a;border-radius:13px",
        "top:55px;border:9px double #26a;border-radius:13px",
        "left:-20px;top:-9px;border-radius:20px;background:linear-gradient(90deg,red,blue)",
        "top:-15px;height:1200px;border-radius:20px;border:4px solid #26a;background:#fc0",
    ]);

    [Theory]
    [MemberData(nameof(Styles))]
    public void They_Look_As_In_An_Image(string style)
    {
        using var window = new WindowPaint($"<div style=\"{Place};{style}\"></div>");

        window.AssertNearAnImage();
        Assert.Empty(window.List.UnsupportedItems);
    }

    /// <summary>Also with smooth edges, and on a scaled display, where the parts of a box may meet within a pixel.</summary>
    [Theory]
    [MemberData(nameof(Styles))]
    public void They_Look_So_On_Any_Display(string style)
    {
        using var window = new WindowPaint($"<div style=\"{Place};{style}\"></div>", new SmoothingRenderer());
        foreach (double scale in ScalesFor(style))
            window.AssertNearAnImage(scale);
    }

    /// <summary>The tiles of a picture and the two halves of a groove meet within a pixel in square boxes, too.</summary>
    private static double[] ScalesFor(string style) =>
        style.Contains("url(", StringComparison.Ordinal) || style.Contains("groove", StringComparison.Ordinal) ? [1, 2] : [1, 1.25, 1.5, 1.75, 2];

    /// <summary>Moved by a part of a pixel or scaled, the parts of a box would meet within one, and turned they do anywhere.</summary>
    [Theory]
    [InlineData("background:#c33;border-radius:12px 12px 0 0")]
    [InlineData("background:rgba(0,0,0,.8);border-radius:12px 12px 0 0")]
    [InlineData("background:linear-gradient(red,blue);border-radius:12px")]
    [InlineData("background:linear-gradient(90deg,#000,#246);border-radius:17px 4px")]
    [InlineData("border:9px solid #c33;border-left-color:#26a;border-radius:12px")]
    [InlineData("border:9px solid rgba(0,0,0,.8);border-left-width:20px;border-radius:12px")]
    public void No_Seam_Shows_In_A_Box_That_Is_Moved(string style)
    {
        foreach (string transform in new[] { "translate(-3.5px,2.5px)", "translate(.3px,-.6px)", "scale(1.1)", "scale(.7,1.3)", "rotate(7deg)", "scaleX(-1)" })
        {
            using var window = new WindowPaint($"<div style=\"{Place};{style};transform:{transform}\"></div>", new SmoothingRenderer());
            foreach (double scale in new[] { 1, 1.25, 1.5 })
                window.AssertNearAnImage(scale);
        }
    }

    /// <summary>What there are commands for needs no image, and most boxes need no more than one or two commands.</summary>
    [Theory]
    [InlineData("background:#c33;border-radius:9px", 1, 0, 0)]
    [InlineData("background:rgba(200,50,50,.4);border-radius:999px", 1, 0, 0)]
    [InlineData("border:2px solid #26a;border-radius:9px", 0, 1, 0)]
    [InlineData("background:#c33;border:2px solid #26a;border-radius:50%", 1, 1, 0)]
    [InlineData("background:#c33;border-radius:9px;outline:2px solid #26a", 1, 1, 0)]
    [InlineData("background:#c33;border-radius:9px;box-shadow:inset 0 0 0 1px #26a", 1, 1, 0)]
    [InlineData("background:#c33;border-radius:9px;box-shadow:0 0 0 2px #26a,3px 3px 0 #000", 3, 0, 0)]
    [InlineData("background:#c33;border-radius:9px 9px 0 0", 2, 0, 4)]
    [InlineData("border:2px solid #26a;border-radius:9px 9px 0 0", 0, 2, 4)]
    public void Even_Ones_Are_Commands(string style, int fills, int strokes, int clips)
    {
        using var window = new WindowPaint($"<div style=\"{Place};{style}\"></div>");
        var commands = window.List.RenderList.Commands;

        Assert.Empty(window.Images);
        Assert.Equal(
            (fills, strokes, clips + 1), // and the one of the page
            (commands.OfType<BRenderCommand.FillRoundedRect>().Count(), commands.OfType<BRenderCommand.StrokeRoundedRect>().Count(), commands.OfType<BRenderCommand.PushClip>().Count()));
    }

    /// <summary>
    /// No part of a box lies outside of it, also if one corner takes up all of a side and leaves no room for the quarters
    /// to overlap.
    /// </summary>
    [Theory]
    [InlineData("background:#c33;border-radius:50% 3px 3px 999px")]
    [InlineData("background:#c33;border-radius:999px 0 0 0")]
    [InlineData("background:#c33;border-radius:9px 9px 0 0")]
    [InlineData("border:4px solid #c33;border-radius:0 0 46px 0")]
    public void Quarters_Stay_Inside_The_Box(string style)
    {
        using var window = new WindowPaint($"<div style=\"{Place};{style};width:61px;height:63px\"></div>");
        var box = new BRect(30, 20, 61, 63);

        Assert.All(window.List.RenderList.Commands.OfType<BRenderCommand.PushClip>().Skip(1), clip =>
        {
            Assert.InRange(clip.Rect.Left, box.Left, box.Right);
            Assert.InRange(clip.Rect.Right, box.Left, box.Right);
            Assert.InRange(clip.Rect.Top, box.Top, box.Bottom);
            Assert.InRange(clip.Rect.Bottom, box.Top, box.Bottom);
        });
    }

    /// <summary>
    /// Direct2D draws a line along the middle of what is to be the border. The software renderer draws it inside of what it
    /// is given.
    /// </summary>
    [Fact]
    public void A_Line_Lies_Where_The_Border_Is()
    {
        const string Page = $"<div style=\"{Place};border:4px solid #26a;border-radius:20px 20px 20px 20px / 15px\"></div>";
        using var direct = new WindowPaint(Page, new SmoothingRenderer());
        using var software = new WindowPaint(Page);

        var line = Assert.Single(direct.List.RenderList.Commands.OfType<BRenderCommand.StrokeRoundedRect>());
        Assert.Equal((new BRect(32, 22, 116, 46), 18d, 13d, 4d), (line.Rect, line.RadiusX, line.RadiusY, line.Thickness));
        line = Assert.Single(software.List.RenderList.Commands.OfType<BRenderCommand.StrokeRoundedRect>());
        Assert.Equal((new BRect(30, 20, 120, 50), 20d, 15d, 4d), (line.Rect, line.RadiusX, line.RadiusY, line.Thickness));
    }

    /// <summary>
    /// Of all others the corners are images, with two pixels for each of the page. What lies between them is drawn as in
    /// any box, so that a large one costs no more than a small one.
    /// </summary>
    [Theory]
    [InlineData("border:1px solid #ccc;border-left:6px solid #26a;border-radius:9px 4px 5px 0", 16)]
    [InlineData("border:6px double #26a;border-radius:9px", 12)]
    [InlineData("background:linear-gradient(red,blue);border-radius:9px", 12)]
    [InlineData("background:linear-gradient(red,blue);border:1px solid #ccc;border-left:6px solid #26a;border-radius:9px", 12)]
    [InlineData("border-radius:9px;box-shadow:inset 0 0 5px #000", 20)]
    [InlineData("border-radius:9px;box-shadow:0 0 5px #000", 24)]
    [InlineData("background:linear-gradient(red,blue);border-radius:9px 9px 0 0", 12)]
    public void Only_Corners_Are_Images(string style, int size)
    {
        foreach (var (width, height) in new[] { (120, 50), (1200, 5000) })
        {
            using var renderer = new SmoothingRenderer();
            using var container = TiledPaint.Lay($"<div style=\"{Place};{style};width:{width}px;height:{height}px\"></div>", 1400, 6000);
            using var window = HtmlGraphicsRenderListBuilder.Build(renderer, container.CreateDisplayList(), new RectangleF(0, 0, 1400, 6000));

            var corners = window.RenderList.Commands.OfType<BRenderCommand.DrawImage>().Select(static image => image.Destination)
                .Where(place => place.Width <= size && place.Height <= size).ToList();
            Assert.InRange(corners.Count, 2, style.Contains("gradient") && style.Contains("border:") ? 8 : 4);
            Assert.InRange(renderer.Images.Sum(static image => image.Width * image.Height), 1, 4 * 4 * size * size * (style.Contains("left") ? 2 : 1) + 6 * 5000);
        }
    }

    /// <summary>The round end of a button is one image, as nothing is between its corners. The square end needs none.</summary>
    [Theory]
    [InlineData("width:117px;height:49px;border-radius:999px 0 0 999px")]
    [InlineData("width:117px;height:49px;border-radius:0 999px 999px 0")]
    [InlineData("width:49px;height:75px;border-radius:999px 999px 0 0")]
    [InlineData("width:49px;height:75px;border-radius:0 0 999px 999px")]
    public void A_Round_End_Is_One_Image(string shape)
    {
        using var window = new WindowPaint($"<div style=\"{Place};left:33px;top:21px;background:#c33;{shape}\"></div>", new SmoothingRenderer());

        var end = Assert.Single(window.Images).Destination;
        var fills = window.List.RenderList.Commands.OfType<BRenderCommand.FillRect>().Select(static fill => fill.Rect).ToList();
        Assert.NotEmpty(fills);
        Assert.All(fills, fill =>
        {
            Assert.InRange(fill.Left, 33, 200);
            Assert.InRange(fill.Top, 21, 100);
            Assert.InRange(fill.Right, 33, Math.Max(end.Right, 33 + (shape.Contains("width:117px") ? 117 : 49)));
            Assert.InRange(fill.Bottom, 21, Math.Max(end.Bottom, 21 + (shape.Contains("height:75px") ? 75 : 49)));
        });
    }

    /// <summary>The corners end where a pixel does on a scaled display too, if there is room.</summary>
    [Fact]
    public void The_Parts_Meet_Between_Pixels()
    {
        using var window = new WindowPaint($"<div style=\"{Place};border:1px solid #ccc;border-left:6px solid #26a;border-radius:9px\"></div>", new SmoothingRenderer());

        Assert.Equal(
            [new BRect(30, 20, 10, 12), new BRect(140, 20, 10, 12), new BRect(140, 60, 10, 10), new BRect(30, 60, 10, 10)],
            window.Images.Select(static image => image.Destination));

        // Under a transform they may meet within a pixel. What is opaque covers that, but for the pixels at its edge.
        Assert.Equal(
            [new BRect(40, 20, 100, 1), new BRect(30, 32, 6, 28), new BRect(31, 31, 4, 2), new BRect(31, 59, 4, 2), new BRect(149, 32, 1, 28), new BRect(40, 69, 100, 1)],
            Sides(window));
        using var seeThrough = new WindowPaint($"<div style=\"{Place};border:1px solid rgba(0,0,0,.2);border-left-width:6px;border-radius:9px\"></div>", new SmoothingRenderer());
        Assert.Equal([new BRect(40, 20, 100, 1), new BRect(30, 32, 6, 28), new BRect(149, 32, 1, 28), new BRect(40, 69, 100, 1)], Sides(seeThrough));

        static IEnumerable<BRect> Sides(WindowPaint window) => window.List.RenderList.Commands.OfType<BRenderCommand.FillRect>().Select(static side => side.Rect);
    }

    /// <summary>
    /// Dashes run on around a corner, and two opposite corners may leave nothing between them. Then what shows of the box
    /// is one image, but one that is large has no more pixels than the page.
    /// </summary>
    [Theory]
    [InlineData("border:3px dashed #26a;border-radius:9px", 240, 100)]
    [InlineData("background:linear-gradient(red,blue);border-radius:0 100%", 240, 100)]
    [InlineData("left:-100px;border:3px dashed #26a;border-radius:9px", 40, 100)]
    [InlineData("left:0;top:0;width:900px;height:900px;border:3px dashed #26a;border-radius:9px", 400, 200)]
    public void Dashes_Are_One_Image(string style, int width, int height)
    {
        using var renderer = new SmoothingRenderer();
        using var window = new WindowPaint($"<div style=\"{Place};{style}\"></div>", renderer);

        Assert.Equal(new BSize(width, height), Assert.Single(renderer.Images));
        Assert.Single(window.Images);
    }

    /// <summary>The edge of a small shadow is sharp on a scaled display, too. A wide one is soft anyway, and takes many steps.</summary>
    [Theory]
    [InlineData(5, 2)]
    [InlineData(30, 1)]
    public void Small_Shadows_Have_More_Pixels(int blur, int scale)
    {
        using var window = new WindowPaint($"<div style=\"{Place};border-radius:9px;box-shadow:inset 0 0 {blur}px #000\"></div>", new SmoothingRenderer());

        Assert.NotEmpty(window.Images);
        Assert.All(window.Images, image => Assert.Equal(scale, image.Source.Width / image.Destination.Width));
    }

    [Fact]
    public void A_Large_Image_Has_The_Pixels_Of_The_Page()
    {
        using var container = TiledPaint.Lay("<div style=\"box-sizing:border-box;height:1000px;border:3px dashed red;border-radius:9px\"></div>", 1000, 1000);
        using var renderer = new SmoothingRenderer();
        using var list = HtmlGraphicsRenderListBuilder.Build(renderer, container.CreateDisplayList(), new RectangleF(0, 0, 1000, 1000));

        Assert.Equal(new BSize(1000, 1000), Assert.Single(renderer.Images));
    }

    /// <summary>
    /// The window fades every item by itself. So nothing may lie under a faded box that is only hidden by it: its shadow
    /// would show through.
    /// </summary>
    [Theory]
    [InlineData("opacity:.5", "")]
    [InlineData("", "opacity:.5")]
    public void No_Shadow_Shows_Through_A_Faded_Box(string outer, string inner)
    {
        string Page(string shadow) => $"<div style=\"{outer}\"><div style=\"{Place};background:#fff;border-radius:12px;{inner};box-shadow:{shadow}\"></div></div>";
        using var window = new WindowPaint(Page("0 3px 9px #000"));
        using var actual = window.Paint();

        Assert.Equal(BColor.White, actual.GetPixel(90, 45));
        Assert.InRange(actual.GetPixel(90, 71).R, 100, 210);

        // What comes after it is not faded.
        using var next = new WindowPaint($"{Page("none")}<div style=\"{Place};background:#fff;border-radius:12px;box-shadow:0 3px 9px #000\"></div>");
        Assert.Empty(next.Images);
    }

    /// <summary>The software renderer cannot turn or mirror a round box or an image. It keeps square ones there, in their place.</summary>
    [Theory]
    [InlineData("rotate(20deg)")]
    [InlineData("scaleX(-1)")]
    [InlineData("scale(1,-1)")]
    public void Turned_They_Stay_Square_In_Software(string transform)
    {
        const string Box = $"{Place};border:3px solid #26a;border-left-width:12px;background:#fc0";
        using var round = new WindowPaint($"<div style=\"{Box};transform:{transform};border-radius:15px\"></div>");
        using var square = new WindowPaint($"<div style=\"{Box};transform:{transform}\"></div>");
        using var actual = round.Paint();
        using var expected = square.Paint();

        Assert.Empty(round.Images);
        using var next = new WindowPaint($"<div style=\"{Box};transform:{transform};border-radius:15px\"></div><div style=\"{Place};background:#c33;border-radius:15px\"></div>");
        Assert.Single(next.List.RenderList.Commands.OfType<BRenderCommand.FillRoundedRect>());

        for (int y = 0; y < WindowPaint.Height; y++)
        {
            for (int x = 0; x < WindowPaint.Width; x++)
                Assert.Equal(expected.GetPixel(x, y), actual.GetPixel(x, y));
        }

        // Direct2D does turn images. The parts of a turned box would not end between two pixels: it is not divided.
        using var direct = new WindowPaint($"<div style=\"{Box};transform:{transform};border-radius:15px\"></div>", new SmoothingRenderer());
        Assert.Single(direct.Images);
    }

    /// <summary>
    /// Through Direct2D, which draws the window on Windows, on displays of several scales. No seam shows between the parts
    /// of a box.
    /// </summary>
    [Theory]
    [MemberData(nameof(Styles))]
    [InlineData("background:rgba(255,204,0,.4);border-radius:14px;box-shadow:4px 5px 0 #26a")]
    public void Direct2D_Draws_Them_Too(string style)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Direct2D is a part of Windows.");

        using var window = new WindowPaint($"<div style=\"{Place};{style}\"></div>", new Direct2DRenderer());
        foreach (double scale in ScalesFor(style))
            window.AssertNearAnImage(scale);
    }

    /// <summary>Those of the box and of its line, turned or mirrored.</summary>
    [Theory]
    [InlineData("scaleX(-1)")]
    [InlineData("scale(1,-1)")]
    public void Direct2D_Mirrors_Them(string transform)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Direct2D is a part of Windows.");

        using var window = new WindowPaint(
            $"<div style=\"{Place};border:3px solid #26a;border-left:12px solid #c33;border-radius:20px 5px 0 12px;background:#fc0;transform:{transform}\"></div>", new Direct2DRenderer());
        window.AssertNearAnImage();
    }
}
