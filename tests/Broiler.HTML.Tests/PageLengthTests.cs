using System.Drawing;
using Broiler.HTML.Image;

namespace Broiler.HTML.Tests;

/// <summary>A page is as long as what shows on it in the end (CSS Overflow 3 §2.2). The lengths are Chromium's.</summary>
/// <remarks>
/// It was as long as layout had got on its way, with what is hidden and with places that boxes did not keep. A window could be scrolled
/// to nothing, and an image that ends with the page had an empty end.
/// </remarks>
public sealed class PageLengthTests
{
    /// <summary>A box of 20 pixels at the top of each page, and three lines of text in one that is as low. Each word is on its own line.</summary>
    private const string Above = "<div style='height:20px'></div>", Text = "<div style='height:20px;width:1px'>x x x</div>";

    private static SizeF SizeOf(string html)
    {
        using var container = TestContent.Container();
        container.MaxSize = new SizeF(300, 10);
        Assert.Empty(TestContent.Render(container, "<!DOCTYPE html>" + html, "https://example.test/"));
        return container.ActualSize;
    }

    private static SizeF SizeWith(string body) =>
        SizeOf($"<body style='margin:0;font:16px/20px sans-serif'>{Above}{body.Replace("TEXT", Text).Replace("PICTURE", TestContent.Picture())}");

    [Theory]
    [InlineData("<div style='display:none;height:500px'></div>")]
    [InlineData("<div hidden style='float:left;height:500px'></div>")]
    [InlineData("<div style='display:none;position:absolute;top:300px;width:50px;height:500px'></div>")]
    [InlineData("<div style='display:none;position:absolute;left:400px;width:500px;height:10px'></div>")]
    [InlineData("<ul style='display:none;position:absolute'><li style='height:500px'>x</ul>")]
    [InlineData("<table style='display:none;position:absolute'><td style='height:500px'>x</table>")]
    [InlineData("<dialog style='height:500px'>x</dialog>")]
    [InlineData("<video hidden height=400></video>")]
    [InlineData("<iframe hidden height=400></iframe>")]
    public void A_Box_That_Is_Not_There_Makes_It_No_Longer(string hidden) => Assert.Equal(new SizeF(300, 20), SizeWith(hidden));

    [Fact]
    public void Closed_Details_Are_As_High_As_Their_Summary() =>
        Assert.Equal(40, SizeWith("<details><summary>x</summary><div style='height:500px'></div></details>").Height);

    /// <summary>Layout puts the items of a flex box below each other first, and a grid can get lower when it is stretched.</summary>
    [Theory]
    [InlineData("<div style='display:flex'><div style='width:50px;height:300px'></div><div style='width:50px;height:500px'></div></div>", 520)]
    [InlineData("<div style='display:flex;flex-wrap:wrap;width:100px'>CARDCARDCARD</div>", 420)]
    [InlineData("<div style='display:flex'><div style='display:flex'>CARD<div style='width:50px;height:400px'></div></div>CARD</div>", 420)]
    [InlineData("<div style='display:flex'><div>x<br>x<br>x</div><div>x<br>x</div></div>", 80)]
    [InlineData("<div style='display:flex;height:90px'><div style='flex:1;display:grid;grid-template-rows:repeat(3,1fr)'><i></i>CARD<i></i></div></div>", 220)]
    public void It_Is_As_Long_As_The_Longest_Of_What_Is_Beside_Each_Other(string body, float length) =>
        Assert.Equal(length, SizeWith(body.Replace("CARD", "<div style='width:50px;height:200px'></div>")).Height);

    [Theory]
    [InlineData("<div style='position:fixed;top:0;left:0;display:grid'>TALL</div>")]
    [InlineData("<div style='position:fixed;top:0;left:0'><div style='display:grid'>TALL</div></div>")]
    [InlineData("<div style='position:fixed;top:0;left:290px;display:grid'>TALL</div>")]
    [InlineData("<div style='position:fixed;top:0;left:0;display:flex'>TALL</div>")]
    public void What_Is_Fixed_In_The_Window_Makes_It_No_Longer(string body) =>
        Assert.Equal(new SizeF(300, 20), SizeWith(body.Replace("TALL", "<div style='width:50px;height:500px'></div>")));

    /// <summary>A text that does not fit into its box goes on below it, wherever the box has been moved.</summary>
    /// <remarks>A line counted where it was before that. The page ended too early or too late.</remarks>
    [Theory]
    [InlineData("TEXT", 80)]
    [InlineData("<div style='position:relative;top:100px'>TEXT</div>", 180)]
    [InlineData("<div style='position:relative;top:100px;height:20px;width:1px'>x x x</div>", 180)]
    [InlineData("<div style='position:relative;height:300px'><div style='position:absolute;bottom:0'>TEXT</div></div>", 360)]
    [InlineData("<div style='display:flex;height:300px;align-items:flex-end'>TEXT</div>", 360)]
    [InlineData("<div style='display:flex;height:20px;align-items:center'><div style='width:1px'>x x x</div></div>", 60)]
    [InlineData("<div style='display:grid;grid-template-rows:60px 20px'><i></i><div style='border:2px solid'>TEXT</div></div>", 142)]
    [InlineData("<table cellspacing=0 cellpadding=0><td style='height:300px;vertical-align:bottom'>TEXT</table>", 360)]
    [InlineData("<span style='position:relative;top:100px'><i style='display:inline-block;width:9px;height:20px;vertical-align:top'></i></span>", 140)]
    [InlineData("<div style='height:20px;line-height:60px'>x</div>", 80)]
    public void A_Text_Counts_Where_Its_Box_Is(string body, float length) => Assert.Equal(length, SizeWith(body).Height, tolerance: 0.1f);

    [Theory]
    [InlineData("<div style='position:absolute;top:400px;height:10px'></div>")]
    [InlineData("<div style='position:absolute;top:400px;width:10px'></div>")]
    [InlineData("<span style='position:absolute;top:400px'></span>")]
    public void A_Box_Without_A_Size_Does_Not_Count(string body) => Assert.Equal(20, SizeWith(body).Height);

    [Fact]
    public void The_Margins_Of_The_Page_Count() =>
        Assert.Equal(90, SizeOf($"<html style='margin:30px 0 40px'><body style='margin:0'>{Above}").Height);

    /// <summary>It stands on no line, and has no room for the letters of one below it.</summary>
    [Fact]
    public void A_Picture_That_Is_A_Block_Ends_The_Page() =>
        Assert.Equal(60, SizeWith("<img src='PICTURE' style='display:block;width:10px;height:40px'>").Height);

    [Fact]
    public void An_Image_Ends_With_The_Longest_Column()
    {
        using var image = HtmlRender.RenderToImageAutoSizedWithStyleSet(
            "<!DOCTYPE html><body style='margin:0'><div style='display:flex'><div style='width:50px;height:60px'></div><div style='width:50px;height:80px'></div></div>",
            maxWidth: 300);

        Assert.Equal(80, image.Height);
    }
}
