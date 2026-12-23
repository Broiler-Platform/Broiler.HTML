using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// A picture ends at the round corners that it has (CSS Backgrounds 3 §5.3), and so does all that a box with round corners
/// clips.
/// </summary>
/// <remarks>
/// Both were cut off along a rectangle: a round avatar was a square, and a photo at the top of a card had corners that
/// stuck out of the card.
/// </remarks>
public sealed class RoundClipTests
{
    private const string Place = "position:absolute;box-sizing:border-box;left:30px;top:20px;width:120px;height:50px";

    // A picture of one colour, and that of a box that is to look like it.
    private static readonly string Red = TestContent.Picture(new BColor(200, 50, 50));

    private const string AlsoRed = "rgb(200,50,50)";

    /// <summary>
    /// The corners of a box, how far its content is from its edge, from the left and clockwise, and the corners of that: rounder
    /// on the inside of a border by its width.
    /// </summary>
    public static TheoryData<string, int[], string> Corners => new()
    {
        { "border-radius:12px", [0, 0, 0, 0], "12px" },
        { "border-radius:50%", [0, 0, 0, 0], "50%" },
        { "border-radius:999px", [0, 0, 0, 0], "999px" },
        { "border-radius:20px 0", [0, 0, 0, 0], "20px 0" },
        { "border-radius:4px 30px 12px 0", [0, 0, 0, 0], "4px 30px 12px 0" },
        { "border-radius:30px/10px", [0, 0, 0, 0], "30px/10px" },
        { "border-radius:0 0 14px 14px", [0, 0, 0, 0], "0 0 14px 14px" },
        { "border-radius:0", [0, 0, 0, 0], "0" },
        { "border-radius:20px;border:4px solid #26a", [4, 4, 4, 4], "16px" },
        { "border-radius:20px;border:3px solid #26a;border-bottom-width:12px", [3, 3, 3, 12], "17px/17px 17px 8px 8px" },
        { "border-radius:8px;border:12px solid #26a", [12, 12, 12, 12], "0" },
    };

    /// <summary>A page with a box of its own in the place of the content of another one.</summary>
    private static string Filled(string style, int[] edges, string radius) =>
        $"<div style=\"{Place};{style}\"></div>"
        + $"<div style=\"position:absolute;left:{30 + edges[0]}px;top:{20 + edges[1]}px;width:{120 - edges[0] - edges[2]}px;height:{50 - edges[1] - edges[3]}px;border-radius:{radius};background:{AlsoRed}\"></div>";

    [Theory]
    [MemberData(nameof(Corners))]
    [InlineData("border-radius:20px;padding:6px", new[] { 6, 6, 6, 6 }, "14px")]
    [InlineData("border-radius:20px;padding:3px 9px;border:2px solid #26a", new[] { 11, 5, 11, 5 }, "9px/15px")]
    public void A_Picture_Has_Them(string style, int[] edges, string radius)
    {
        string inFlow = $"width:{120 - edges[0] - edges[2]}px;height:{50 - edges[1] - edges[3]}px";
        foreach (string picture in new[]
        {
            $"<img src=\"{Red}\" style=\"{Place};{style}\">",
            $"<img src=\"{Red}\" style=\"{Place};{style};overflow:hidden\">",
            $"<img src=\"{Red}\" style=\"{Place};{style};overflow-x:clip\">",
            $"<img src=\"{Red}\" style=\"{Place};{style};object-fit:cover\">",
            $"<div style=\"padding:20px 0 0 30px\"><img src=\"{Red}\" style=\"display:block;{inFlow};{style}\"></div>",
            $"<div style=\"padding:20px 0 0 30px;line-height:0\"><img src=\"{Red}\" style=\"{inFlow};{style}\"></div>",
            $"<svg viewBox=\"0 0 1 1\" preserveAspectRatio=\"none\" style=\"{Place};{style}\"><rect width=\"1\" height=\"1\" fill=\"{AlsoRed}\"/></svg>",
            $"<svg viewBox=\"0 0 1 1\" preserveAspectRatio=\"none\" style=\"{Place};{style};overflow:visible\"><rect width=\"1\" height=\"1\" fill=\"{AlsoRed}\"/></svg>",
        })
        {
            RoundCornerTests.AssertSame(Filled(style, edges, radius), picture);
        }
    }

    /// <summary>A picture is drawn from a whole pixel to another, and its corners with it.</summary>
    [Theory]
    [InlineData("border-radius:16px")]
    [InlineData("border-radius:16px;object-fit:cover")]
    [InlineData("border-radius:0")]
    public void A_Picture_Lies_On_Whole_Pixels(string style) => RoundCornerTests.AssertSame(
        $"<img src=\"{TestContent.Picture()}\" style=\"{Place};{style}\">",
        $"<img src=\"{TestContent.Picture()}\" style=\"{Place};{style};left:29.5px;top:20.4px\">");

    [Theory]
    [MemberData(nameof(Corners))]
    public void What_A_Box_Clips_Ends_There(string style, int[] edges, string radius)
    {
        foreach (string clips in new[] { "overflow:hidden", "overflow:auto", "overflow:scroll", "overflow:clip", "overflow-y:auto", "contain:paint" })
        {
            foreach (string inner in new[]
            {
                $"<div style=\"height:50px;background:{AlsoRed}\"></div>",
                $"<div style=\"position:absolute;inset:-9px;background:{AlsoRed}\"></div>",
                $"<img src=\"{Red}\" style=\"display:block;width:100%;height:50px\">",
                $"<div style=\"display:flex\"><div style=\"flex:1;height:50px;background:{AlsoRed}\"></div><div style=\"flex:1;background:{AlsoRed}\"></div></div>",
            })
            {
                RoundCornerTests.AssertSame(Filled(style, edges, radius), $"<div style=\"{Place};{style};{clips}\">{inner}</div>");
            }
        }
    }

    /// <summary>
    /// It takes two sides to make a corner. And a box that is not contained by the one that clips is not clipped, corner
    /// or not.
    /// </summary>
    [Theory]
    [InlineData("overflow-x:clip", "")]
    [InlineData("overflow-y:clip", "")]
    [InlineData("overflow:visible", "")]
    [InlineData("position:static;margin:20px 0 0 30px;overflow:hidden", "position:absolute;left:30px;top:20px;width:120px;")]
    public void Others_Stay_Square(string style, string inner)
    {
        string page = $"<div style=\"{Place};border-radius:20px;{style}\"><div style=\"{inner}height:50px;background:{AlsoRed}\"></div></div>";
        RoundCornerTests.AssertSame($"<div style=\"{Place};background:{AlsoRed}\"></div>", page);

        // A clip along a rectangle is cheaper, too.
        using var container = TiledPaint.Lay(page, 200, 100);
        Assert.Equal(style.EndsWith("hidden", StringComparison.Ordinal), container.CreateDisplayList().Items.OfType<ClipItem>().Any(static clip => clip.CornerNw > 0));
    }

    /// <summary>With a margin around the edge that clips, the corners get rounder by as much. Those of a square box stay square.</summary>
    [Theory]
    [InlineData("20px", "30px")]
    [InlineData("0", "0")]
    [InlineData("50%", "70px 70px 70px 70px / 35px")]
    public void A_Clip_Margin_Grows_Them(string radius, string outer) => RoundCornerTests.AssertSame(
        $"<div style=\"position:absolute;left:20px;top:10px;width:140px;height:70px;border-radius:{outer};background:{AlsoRed}\"></div>",
        $"<div style=\"{Place};border-radius:{radius};overflow:clip;overflow-clip-margin:10px\"><div style=\"position:absolute;inset:-20px;background:{AlsoRed}\"></div></div>");

    /// <summary>A shape for <c>clip-path</c> has the corners that the word <c>round</c> gives it.</summary>
    [Theory]
    [InlineData("inset(0 round 12px)", 0, 0, 0, 0, "12px")]
    [InlineData("inset(5px 20px round 8px)", 5, 20, 5, 20, "8px")]
    [InlineData("INSET(1px 2px 3px 4px ROUND 20px 0)", 1, 2, 3, 4, "20px 0")]
    [InlineData("inset(5px round 2px 8px 16px 30px)", 5, 5, 5, 5, "2px 8px 16px 30px")]
    [InlineData("inset(0 round 10px 20px 30px/4px 8px)", 0, 0, 0, 0, "10px 20px 30px/4px 8px")]
    [InlineData("inset(0 round 999px)", 0, 0, 0, 0, "999px")]
    [InlineData("inset(0 round 50%)", 0, 0, 0, 0, "50%")]
    [InlineData("inset(calc(2px + 3px) round calc(1px + 7px))", 5, 5, 5, 5, "8px")]
    [InlineData("inset(10% round 10%)", 5, 12, 5, 12, "12px/5px")]
    [InlineData("inset(5px)", 5, 5, 5, 5, "0")]
    [InlineData("inset(5px round)", 0, 0, 0, 0, "0")]
    [InlineData("inset(round 5px)", 0, 0, 0, 0, "0")]
    [InlineData("inset(5px round -5px)", 0, 0, 0, 0, "0")]
    [InlineData("inset(5px round 5px/6px/7px)", 0, 0, 0, 0, "0")]
    [InlineData("inset(5px round 1px 1px 1px 1px 1px)", 0, 0, 0, 0, "0")]
    [InlineData("inset(5px rounded 5px)", 0, 0, 0, 0, "0")]
    public void An_Inset_Shape_Has_Them(string shape, int top, int right, int bottom, int left, string radius) => RoundCornerTests.AssertSame(
        $"<div style=\"position:absolute;left:{30 + left}px;top:{20 + top}px;width:{120 - left - right}px;height:{50 - top - bottom}px;border-radius:{radius};background:{AlsoRed}\"></div>",
        $"<div style=\"{Place};background:{AlsoRed};clip-path:{shape}\"></div>");

    /// <summary>A link is where it shows. In a corner that is cut away it does not, be it that of the link or of a box around it.</summary>
    [Theory]
    [InlineData(32, 22, false)]
    [InlineData(147, 67, false)]
    [InlineData(38, 28, true)]
    [InlineData(31, 45, true)]
    [InlineData(90, 21, true)]
    [InlineData(29, 45, false)]
    public void A_Link_Ends_There(float x, float y, bool isFound)
    {
        foreach (string page in new[]
        {
            $"<div style=\"{Place};border-radius:20px;overflow:hidden\"><a href=\"/x\" style=\"display:block;height:50px\"></a></div>",
            $"<div style=\"{Place};border-radius:20px;overflow:hidden;transform:rotate(180deg)\"><a href=\"/x\" style=\"display:block;height:50px\"></a></div>",
            $"<div style=\"{Place};border-radius:20px;overflow:hidden;transform:translate(0,0)\"><a href=\"/x\" style=\"display:block;height:50px\"></a></div>",
            $"<a href=\"/x\" style=\"{Place};border-radius:20px\"></a>",
            $"<a href=\"/x\" style=\"{Place};border-radius:0 0 20px 0/0 0 24px 0;border-top-left-radius:20px;border-top-right-radius:20px\"></a>",
            "<div style=\"padding:20px 0 0 30px\"><a href=\"/x\" style=\"display:inline-block;width:120px;height:50px;border-radius:20px\"></a></div>",
        })
        {
            Assert.Equal(isFound ? "/x" : null, LinkAt(page, x, y));
        }
    }

    /// <summary>The pointer is as large as a pixel, as in browsers. It is enough if any of that is in the link.</summary>
    [Theory]
    [InlineData(35, 25, true)]
    [InlineData(34, 25, false)]
    [InlineData(144, 25, true)]
    [InlineData(145, 25, false)]
    [InlineData(144, 64, true)]
    [InlineData(145, 64, false)]
    [InlineData(35, 64, true)]
    [InlineData(34, 64, false)]
    public void Any_Of_A_Pixel_Is_Enough(float x, float y, bool isFound)
    {
        Assert.Equal(isFound ? "/x" : null, LinkAt($"<a href=\"/x\" style=\"{Place};border-radius:20px\"></a>", x, y));
        Assert.Equal(isFound ? "/x" : null, LinkAt($"<div style=\"{Place};border-radius:20px;overflow:hidden\"><a href=\"/x\" style=\"display:block;height:50px\"></a></div>", x, y));
    }

    /// <summary>A link that is broken over two lines has two round corners on each. What is in one shows also where that is cut away.</summary>
    [Fact]
    public void A_Broken_Link_Has_Them_At_Its_Ends()
    {
        const string Page = "<div style=\"padding:10px;width:100px;font:20px/30px sans-serif\"><a href=\"/x\" style=\"border-radius:12px;PADDING\">Two words</a></div>";
        string wide = Page.Replace("PADDING", "padding:0 25px");

        Assert.Null(LinkAt(wide, 11, 15));
        Assert.Equal("/x", LinkAt(wide, 11, 25));
        Assert.Equal("/x", LinkAt(wide, 11, 45));
        Assert.Equal("/x", LinkAt(Page.Replace("PADDING", ""), 11, 15));
    }

    private static string? LinkAt(string page, float x, float y)
    {
        using var container = TiledPaint.Lay(page, 200, 100);
        container.CreateDisplayList();
        return container.GetLinkAt(new PointF(x, y));
    }

    /// <summary>All of it holds in a page that is painted in tiles by several threads.</summary>
    [Fact]
    public void Tiles_Meet_Without_A_Seam() => TiledPaint.AssertSeamless(
        string.Concat(Corners.Select(static row => row.Data.Item1).Select(style =>
            $"<div style=\"height:140px;margin:9px;overflow:hidden;background:#fd6;{style}\"><img src=\"{TestContent.Picture()}\" style=\"width:90%;height:110px;{style}\"></div>")),
        300, 1800);
}
