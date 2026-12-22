using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using Broiler.Media.Image;

namespace Broiler.HTML.Tests;

/// <summary>
/// Where a background lies in a box that is not simply one rectangle where layout put it: an inline box broken
/// over several lines, and a box that a transform moves or scales.
/// </summary>
/// <remarks>
/// A broken inline box started its background afresh on every line. A background that repeats, which is what
/// they do by default, kept its own size in a scaled box, so a gradient ended early and began again. What a
/// transform or the zoom of the page brought into view from beyond the page's edge had no picture or gradient.
/// </remarks>
public sealed class BackgroundPlacementTests
{
    private const int Width = 240, Height = 120;

    private static readonly string[] Repeated =
    [
        "linear-gradient(90deg,red,blue)",
        "linear-gradient(30deg,red,lime,blue)",
        "radial-gradient(gold,#246)",
        "linear-gradient(90deg,#c00 50%,#06c 50%) 0 0 / 50px 7px",
        "linear-gradient(red,blue) 0 0 / 14px 9px repeat-x",
        $"url({Picture()})",
        $"url({Picture()}) repeat-y right",
    ];

    public static TheoryData<string> RepeatedBackgrounds => new(Repeated);

    public static TheoryData<string> Backgrounds => new(
        [.. Repeated, "linear-gradient(90deg,red,blue) no-repeat right / 70px 20px", $"url({Picture()}) no-repeat 65px 3px"]);

    /// <summary>
    /// The background of a broken box is the one it would have in one piece (<c>box-decoration-break: slice</c>),
    /// each line showing its part of it. From right to left, the first line has the right end.
    /// </summary>
    [Theory]
    [MemberData(nameof(Backgrounds))]
    public void It_Runs_On_From_Line_To_Line(string background)
    {
        foreach (string direction in new[] { "ltr", "rtl" })
        {
            using var whole = Paint(Box(180));
            using var broken = Paint(Box(60));

            for (int line = 0; line < 3; line++)
            {
                int from = direction == "ltr" ? line * 60 : 120 - (line * 60);
                for (int y = 0; y < 30; y++)
                {
                    for (int x = 0; x < 60; x++)
                    {
                        BColor expected = whole.GetPixel(from + x, y), actual = broken.GetPixel(x, (line * 30) + y);
                        Assert.True(expected == actual, $"{direction}, line {line}: ({x}, {y}) is {actual} instead of {expected}.");
                    }
                }
            }

            // Three pieces of 60 by 30 pixels, which sit on one line or on three.
            string Box(int width) =>
                $"<div style=\"width:{width}px;direction:{direction};font-size:0;line-height:0\"><span style=\"background:{background}\">" +
                string.Join("<wbr>", Enumerable.Repeat("<i style=\"display:inline-block;width:60px;height:30px;vertical-align:top\"></i>", 3)) + "</span></div>";
        }
    }

    /// <summary>
    /// What a transform scales, it scales with its background: every pixel becomes a block of them. One that does
    /// not repeat is smoothed as well, like any picture.
    /// </summary>
    [Theory]
    [MemberData(nameof(RepeatedBackgrounds))]
    public void It_Is_Scaled_With_Its_Box(string background)
    {
        using var single = Paint(Box("none"));
        using var tripled = Paint(Box("scale(3)"));
        using var mirrored = Paint(Box("translate(240px) scale(-3,3)"));

        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                var expected = single.GetPixel(x / 3, y / 3);
                Assert.Equal(expected, tripled.GetPixel(x, y));
                Assert.Equal(expected, mirrored.GetPixel(Width - 1 - x, y));
            }
        }

        string Box(string transform) =>
            $"<div style=\"width:80px;height:40px;transform-origin:0 0;transform:{transform};background:{background}\"></div>";
    }

    /// <summary>A background of a single colour covers what the colour itself would, wherever its box comes from.</summary>
    [Theory]
    [InlineData("width:900px;transform:translateX(-500px)")]
    [InlineData("width:100px;margin-left:300px;transform:translate(-200px,-10px)")]
    [InlineData("position:absolute;left:50%;width:200px;transform:translateX(-50%)")]
    [InlineData("width:480px;height:240px;transform:scale(.5);transform-origin:0 0")]
    [InlineData("width:900px;transform:scale(-1,1)")]
    [InlineData("width:300px;height:60px;transform:rotate(90deg);transform-origin:0 0;margin-left:100px")]
    [InlineData("width:400px;transform:translateX(-50%)", "transform:translateX(50px)")]
    [InlineData("width:500px;height:300px;margin:0", "", 0.5f)]
    [InlineData("width:900px;transform:translateX(-500px)", "", 0.8f)]
    public void What_Moves_Into_View_Has_It(string box, string around = "", float zoom = 1f)
    {
        string colour = $"url({Picture(new BColor(0, 102, 204))})";
        using var expected = Paint(Box("#06c"), zoom);
        using var gradient = Paint(Box("linear-gradient(#06c,#06c)"), zoom);
        using var tiles = Paint(Box("linear-gradient(#06c,#06c) 0 0 / 20px 20px"), zoom);
        using var picture = Paint(Box(colour), zoom);
        using var single = Paint(Box($"{colour} no-repeat 0 0 / 100% 100%"), zoom);

        int covered = 0;
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                var pixel = expected.GetPixel(x, y);
                covered += pixel.R < 128 ? 1 : 0;
                Assert.Equal(pixel, gradient.GetPixel(x, y));
                Assert.Equal(pixel, tiles.GetPixel(x, y));
                Assert.Equal(pixel, picture.GetPixel(x, y));
                Assert.Equal(pixel, single.GetPixel(x, y));
            }
        }

        Assert.True(covered > 3000, "Hardly anything has come into view.");

        string Box(string background) => $"<div style=\"{around}\"><div style=\"height:80px;margin-top:20px;{box};background:{background}\"></div></div>";
    }

    /// <summary>What comes after a moved box is where it always was.</summary>
    [Fact]
    public void What_Follows_A_Moved_Box_Is_Whole()
    {
        using var expected = Paint(Page("#06c"));
        using var actual = Paint(Page("linear-gradient(#06c,#06c)"));

        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
                Assert.Equal(expected.GetPixel(x, y), actual.GetPixel(x, y));
        }

        static string Page(string background) =>
            $"<div style=\"height:30px;transform:translate(-200px,-90px) scale(.5);background:{background}\"></div>" +
            $"<div style=\"position:relative;height:60px;background:{background}\"></div>";
    }

    /// <summary>A picture of 20 by 10 pixels, each in a colour of its own unless they are given one.</summary>
    private static string Picture(BColor? colour = null)
    {
        using var bitmap = new BBitmap(20, 10);
        for (int y = 0; y < 10; y++)
        {
            for (int x = 0; x < 20; x++)
                bitmap.SetPixel(x, y, colour ?? new BColor((byte)(x * 12), (byte)(y * 25), 200));
        }

        return "data:image/png;base64," + Convert.ToBase64String(bitmap.Encode(ImageEncodeFormat.Png));
    }

    private static BBitmap Paint(string body, float zoom = 1f)
    {
        using var container = TiledPaint.Lay(body, Width, Height);
        container.ViewportZoom = zoom;
        var bitmap = new BBitmap(Width, Height);
        bitmap.Clear(BColor.White);
        container.PerformPaint(bitmap, new RectangleF(0, 0, Width, Height));
        return bitmap;
    }
}
