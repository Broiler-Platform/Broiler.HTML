using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;

namespace Broiler.HTML.Tests;

/// <summary>What a <c>transform</c> turns shows whole and in its place.</summary>
/// <remarks>
/// It is drawn into a layer first. That was as large as the image, so whatever lay outside of it until it was turned was
/// lost: a ribbon across the corner of a card ended too early, and of a label on its side at the edge of the page only a
/// square was left. And a picture that is a block turned around its corner instead of its middle.
/// </remarks>
public sealed class TurnedContentTests
{
    private const int Width = 200, Height = 100;

    private static readonly string Picture = TestContent.Picture();

    public static TheoryData<string> Contents => new(
    [
        "<div style=\"right:-70px;top:9px;width:90px;height:20px;background:#26a;transform:rotate(90deg);transform-origin:0 0\"></div>",
        "<div style=\"left:60px;top:-60px;width:20px;height:80px;background:#26a;transform:rotate(-90deg);transform-origin:0 100%\"></div>",
        "<div style=\"left:20px;top:110px;width:70px;height:30px;background:linear-gradient(90deg,red,blue);transform:rotate(-90deg);transform-origin:0 0\"></div>",
        "<div style=\"right:-300px;top:9px;width:80px;height:20px;background:#26a;transform:rotate(180deg);transform-origin:-100px 50%\"></div>",
        $"<img src=\"{Picture}\" style=\"left:-80px;top:9px;width:60px;height:30px;transform:rotate(-90deg);transform-origin:100px 0\">",
        "<div style=\"left:-80px;top:9px;width:70px;font:20px/30px sans-serif;color:#26a;transform:rotate(-90deg);transform-origin:100px 0\">Word</div>",
        "<div style=\"left:-80px;top:9px;width:70px;font:20px/30px sans-serif;color:#26a;text-shadow:0 50px #c33;transform:rotate(-90deg);transform-origin:100px 0\">Word</div>",
        "<div style=\"left:-80px;top:9px;width:70px;height:20px;border:4px solid #26a;transform:rotate(-90deg);transform-origin:100px 0\"></div>",
        "<div style=\"left:0;top:0;width:200px;height:100px;overflow:hidden\"><div style=\"right:-70px;top:9px;width:90px;height:20px;background:#26a;transform:rotate(90deg);transform-origin:0 0\"></div></div>",
        "<div style=\"left:0;top:0;width:200px;height:100px;opacity:.5\"><div style=\"right:-70px;top:9px;width:90px;height:20px;background:#26a;transform:rotate(90deg);transform-origin:0 0\"></div></div>",
        "<div style=\"right:-70px;top:9px;width:90px;height:20px;background:#26a;transform:rotate(90deg);transform-origin:0 0\"><div style=\"left:80px;top:0;width:40px;height:20px;background:#c33;transform:rotate(90deg);transform-origin:0 0\"></div></div>",
        "<div style=\"right:-70px;top:9px;width:90px;height:20px;background:#26a;transform:rotate(90deg);transform-origin:0 0\"><div style=\"left:80px;top:0;width:40px;height:20px;background:#c33;opacity:.5\"></div></div>",
        "<div style=\"left:0;top:0;width:200px;height:100px;transform:scale(.5)\"><div style=\"right:-150px;top:9px;width:90px;height:40px;background:#26a;transform:rotate(90deg);transform-origin:0 0\"></div></div>",
        "<div style=\"left:-150px;top:-100px;width:500px;height:300px;background:#fd6;transform:rotate(90deg) scale(.2)\"><div style=\"right:30px;bottom:30px;width:60px;height:40px;background:#26a;transform:rotate(90deg)\"></div><div style=\"right:120px;bottom:30px;width:60px;height:40px;background:#c33;opacity:.5\"></div></div>",
        "<div style=\"left:-50px;right:-50px;top:30px;height:30px;background:#26a;transform:rotate(-8deg)\"></div>",
        "<div style=\"right:-40px;top:20px;width:140px;height:20px;background:#c33;transform:rotate(45deg)\"></div>",
        "<div style=\"left:-30px;top:-30px;width:80px;height:80px;background:#c33;transform:rotate(30deg)\"></div>",
    ]);

    /// <summary>It is as in the middle of a larger image, where all of it is inside before it is turned as well.</summary>
    [Theory]
    [MemberData(nameof(Contents))]
    public void It_Does_Not_Matter_Where_It_Was(string content)
    {
        string styled = "<style>div,img{position:absolute}</style>" + content;
        using var expected = TestContent.Paint($"<div style=\"left:400px;top:400px;width:{Width}px;height:{Height}px\">{styled}</div>", 1000, 900);
        using var actual = TestContent.Paint(styled, Width, Height);

        int coloured = 0;
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                Assert.Equal(expected.GetPixel(400 + x, 400 + y), actual.GetPixel(x, y));
                coloured += actual.GetPixel(x, y) == BColor.White ? 0 : 1;
            }
        }

        Assert.InRange(coloured, 100, Width * Height);
    }

    /// <summary>
    /// A layer needs no more memory than for what can be seen, however large and far away its content is. If that is too much,
    /// as for a page that is drawn at a thousandth of its size, it is as large as the image.
    /// </summary>
    [Theory]
    [InlineData(-1e6f, -1e6f, 2e6f, 2e6f, 1)]
    [InlineData(-9999, 0, 500, 20, 1)]
    [InlineData(0, 0, 1e30f, 10, 1)]
    [InlineData(-300, -300, 600, 600, 1)]
    [InlineData(-1e6f, -1e6f, 2e6f, 2e6f, 0.001f)]
    public void A_Layer_Is_No_Larger_Than_It_Has_To_Be(float x, float y, float width, float height, float scale)
    {
        using var bitmap = new BBitmap(Width, Height);
        using var canvas = new BCanvas(bitmap);
        var content = new RectangleF(x, y, width, height);
        canvas.FillRect(new RectangleF(0, 0, 1, 1), BColor.White);

        long before = GC.GetAllocatedBytesForCurrentThread();
        Assert.True(canvas.TrySaveWarpLayer([0.6f * scale, 0.8f * scale, -0.8f * scale, 0.6f * scale, 0f, 0f], 100, 50, content));
        canvas.FillRect(content, BColor.Black);
        canvas.RestoreWarpLayer();

        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 8 * 4 * Width * Height);
        Assert.Equal(content.Contains(100.5f, 50.5f) && scale == 1f ? BColor.Black : BColor.Transparent, bitmap.GetPixel(100, 50));
    }

    /// <summary>In a page that is painted in tiles by several threads, each of them has layers of its own.</summary>
    [Fact]
    public void Tiles_Meet_Without_A_Seam() => TiledPaint.AssertSeamless(
        string.Concat(Contents.Select(static row => $"<div style=\"position:relative;height:{Height}px\">{row.Data.Replace("style=\"", "style=\"position:absolute;")}</div>")),
        Width, Height * Contents.Count);

    /// <summary>A picture turns, grows and is cut like any box of its size, whatever lines it lies in.</summary>
    [Theory]
    [InlineData("transform:rotate(30deg)")]
    [InlineData("transform:rotate(90deg)")]
    [InlineData("transform:scale(1.5)")]
    [InlineData("transform:scale(.5);transform-origin:0 0")]
    [InlineData("transform:rotate(10deg);transform-origin:right bottom")]
    [InlineData("transform:translate(-50%,25%)")]
    [InlineData("clip-path:circle(40%)")]
    [InlineData("clip-path:inset(20% 10% round 9px)")]
    [InlineData("clip-path:polygon(50% 0,100% 100%,0 100%)")]
    public void A_Picture_Has_The_Middle_Of_Its_Box(string style)
    {
        string red = TestContent.Picture(new BColor(200, 50, 50));
        string page = $"<div style=\"padding:20px 60px;line-height:0\"><div style=\"width:60px;height:40px;background:rgb(200,50,50);{style}\"></div></div>";

        RoundCornerTests.AssertSame(page, $"<div style=\"padding:20px 60px;line-height:0\"><img src=\"{red}\" style=\"display:block;width:60px;height:40px;{style}\"></div>");
        RoundCornerTests.AssertSame(page, $"<div style=\"padding:20px 60px;line-height:0\"><img src=\"{red}\" style=\"width:60px;height:40px;{style}\"></div>");
        RoundCornerTests.AssertSame(page, $"<div style=\"padding:20px 60px;line-height:0;display:flex\"><img src=\"{red}\" style=\"width:60px;height:40px;{style}\"></div>");
    }
}
