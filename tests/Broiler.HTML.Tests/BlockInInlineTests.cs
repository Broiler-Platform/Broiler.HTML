using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// A block in an inline element, such as a card in a link, has its place between the lines before and after it, and
/// is whole (CSS 2.1 §9.2.1.1).
/// </summary>
/// <remarks>
/// The first such block came after all that follows it. A card with blocks of its own was torn apart, a click on one
/// found no link, and beside nested elements words were lost. Chromium paints the two pages of each case alike, too.
/// </remarks>
public sealed class BlockInInlineTests
{
    private const int Width = 240;
    private const int Height = 200;

    private const string Card = "<div style=\"border:2px solid #369;padding:6px;margin:4px 0;background:#eef\"><h3>Title</h3><p>Text</p></div>";
    private const string FlexCard = "<div style=\"display:flex;gap:4px;padding:6px;background:#eef\"><p>Left</p><p>Right</p></div>";
    private const string Frame = "border:2px solid #c60;background:#fec";

    [Theory]
    [InlineData("one<span><div>two</div></span>three", "one<div>two</div>three")]
    [InlineData("<span><div>one</div></span><span><div>two</div></span>three", "<div>one</div><div>two</div>three")]
    [InlineData("<span><div>one</div></span> <span><div>two</div></span> <span><div>three</div></span>", "<div>one</div><div>two</div><div>three</div>")]
    [InlineData("one <span><font>two<p>three</p></font>four</span> five", "one <span>two</span><p>three</p><span>four</span> five")]
    [InlineData("one <b><i>two <div>three</div></i> four</b> five", "one <b><i>two</i></b><div style=\"font:italic bold 16px/20px sans-serif\">three</div><b>four</b> five")]
    [InlineData("one<span><div>two</div><div>three</div>four<div>five</div></span>", "one<div>two</div><div>three</div>four<div>five</div>")]
    // Whole, with all that is in it.
    [InlineData("<span>CARD</span><span>CARD</span>end", "CARDCARDend")]
    [InlineData("one <span>two CARD three</span> four", "one <span>two</span>CARD<span>three</span> four")]
    [InlineData("<span>FLEX</span><span>FLEX</span>end", "FLEXFLEXend")]
    [InlineData("one<span>two<table><tr><td>three</td></tr></table>four</span>", "one<span>two</span><table><tr><td>three</td></tr></table>four")]
    [InlineData("one<span>two<ul><li>three</li></ul>four</span>", "one<span>two</span><ul><li>three</li></ul>four")]
    [InlineData("one<span>two<img src=\"PICTURE\" style=\"display:block\">three</span>", "one<span>two</span><img src=\"PICTURE\" style=\"display:block\">three")]
    [InlineData("<div style=\"height:80px\">one<span><div style=\"height:50%;background:#fc0\">two</div></span></div>", "<div style=\"height:80px\">one<div style=\"height:50%;background:#fc0\">two</div></div>")]
    [InlineData("<div style=\"height:80px\">one<span><div style=\"max-height:25%;height:60px;background:#fc0\">two</div></span></div>", "<div style=\"height:80px\">one<div style=\"max-height:25%;height:60px;background:#fc0\">two</div></div>")]
    [InlineData("<div style=\"column-count:2;column-gap:0\"><span><p>one</p><p>two</p><p>three</p><p>four</p></span></div>", "<div style=\"column-count:2;column-gap:0\"><p>one</p><p>two</p><p>three</p><p>four</p></div>")]
    // What is no block of the flow does not break the line.
    [InlineData("one <span>two <span style=\"display:inline-block\"><div>three</div></span> four<div>five</div></span>", "one two <span style=\"display:inline-block\"><div>three</div></span> four<div>five</div>")]
    [InlineData("one <span>two <span style=\"display:inline-table\"><span style=\"display:table-cell\">three</span></span> four<div>five</div></span>", "one two <span style=\"display:inline-block\">three</span> four<div>five</div>")]
    [InlineData("<span style=\"display:inline-table\">one</span> <span>two<div style=\"background:#fc0\">three</div></span>", "<span style=\"display:inline-block\">one</span> two<div style=\"background:#fc0\">three</div>")]
    [InlineData("one <span><div style=\"display:none\">two</div>three<div>four</div></span>", "one three<div>four</div>")]
    [InlineData("<span><div style=\"float:right;width:60px;background:#fc0\">one</div>two<div>three</div></span>four", "<div style=\"float:right;width:60px;background:#fc0\">one</div><div>two</div><div>three</div>four")]
    [InlineData("one <span>two <div style=\"float:right;width:60px;background:#fc0\">three</div>four<div>five</div></span>", "<div style=\"float:right;width:60px;background:#fc0\">three</div>one <span>two </span>four<div>five</div>")]
    // A line break ends the line before it, and makes an empty one where there is none.
    [InlineData("one<span>two<br></span>three", "one<span>two</span><br>three")]
    [InlineData("one<span><br><br>two</span>three<div>four</div>", "one<br><br><span>two</span>three<div>four</div>")]
    [InlineData("<span><div>one</div><br>two</span>", "<div>one</div><br>two")]
    [InlineData("one<br><br><span><br></span>two", "one<br><br><br>two")]
    // It holds for the block as well if the element is moved, on top of others, or has an effect.
    [InlineData("<span style=\"position:relative;top:5px;left:7px\">one<div style=\"background:#fc0\">two</div></span>three", "<span style=\"position:relative;top:5px;left:7px\">one</span><div style=\"position:relative;top:5px;left:7px;background:#fc0\">two</div>three")]
    [InlineData("<span style=\"opacity:.4\">one<div style=\"background:#369\">two</div></span>three", "<span style=\"opacity:.4\">one</span><div style=\"opacity:.4;background:#369\">two</div>three")]
    [InlineData("<span style=\"position:relative;z-index:1\">one<div style=\"background:#fc0\">two</div></span><div style=\"position:relative;margin-top:-10px;height:20px;background:#369\"></div>", "<span style=\"position:relative;z-index:1\">one</span><div style=\"position:relative;z-index:1;background:#fc0\">two</div><div style=\"position:relative;margin-top:-10px;height:20px;background:#369\"></div>")]
    [InlineData("<span style=\"filter:invert(1)\">one<div style=\"background:#369\">two</div></span>three", "<span style=\"filter:invert(1)\">one</span><div style=\"filter:invert(1);background:#369\">two</div>three")]
    [InlineData("<div style=\"background:#9cf\"><span style=\"mix-blend-mode:multiply\">one<div style=\"background:#fc0\">two</div></span></div>", "<div style=\"background:#9cf\"><span style=\"mix-blend-mode:multiply\">one</span><div style=\"mix-blend-mode:multiply;background:#fc0\">two</div></div>")]
    // The frame of the element is open where it goes on, and there is none around the block.
    [InlineData("<span style=\"FRAME;padding:0 9px\">one<div>two</div>three<div>four</div>five</span>", "<span style=\"FRAME;border-right:0;padding-left:9px\">one</span><div>two</div><span style=\"FRAME;border-width:2px 0\">three</span><div>four</div><span style=\"FRAME;border-left:0;padding-right:9px\">five</span>")]
    [InlineData("<span style=\"FRAME;padding:0 9px\"><div>one</div>two</span>", "<div>one</div><span style=\"FRAME;border-left:0;padding-right:9px\">two</span>")]
    [InlineData("one<span style=\"FRAME;padding:0 9px\"><div>two</div></span>", "one<span style=\"FRAME;border-right:0;padding-left:9px\"></span><div>two</div>")]
    [InlineData("<span style=\"FRAME;padding:0 9px\">one<div>two</div></span>", "<span style=\"FRAME;border-right:0;padding-left:9px\">one</span><div>two</div>")]
    // It is closed on the line of a line break, if nothing comes after that.
    [InlineData("<span style=\"FRAME;padding:0 9px\">one<br></span>two", "<span style=\"FRAME;padding:0 9px\">one</span><br>two")]
    [InlineData("<span style=\"FRAME;margin:0 9px\">one<br><b style=\"display:none\">two</b></span>three", "<span style=\"FRAME;margin:0 9px\">one</span><br>three")]
    [InlineData("<span style=\"FRAME;padding:0 9px\"><b style=\"FRAME;margin:0 5px\">one<br></b>two</span>", "<span style=\"FRAME;border-right:0;padding-left:9px\"><b style=\"FRAME;margin:0 5px\">one</b></span><br><span style=\"FRAME;border-left:0;padding-right:9px\">two</span>")]
    [InlineData("<span style=\"FRAME;padding:0 9px\">one<br><div>two</div></span>", "<span style=\"FRAME;border-right:0;padding-left:9px\">one</span><br><div>two</div>")]
    [InlineData("<div dir=\"rtl\"><span style=\"FRAME;margin:0 9px\">one<div>two</div>three</span></div>", "<div dir=\"rtl\"><span style=\"FRAME;border-left:0;margin-right:9px\">one</span><div>two</div><span style=\"FRAME;border-right:0;margin-left:9px\">three</span></div>")]
    public void It_Is_Painted_As_If_The_Element_Ended_Before_It(string page, string same)
    {
        using var expected = Paint(same);
        using var actual = Paint(page);

        TestContent.AssertSame(expected, actual);
    }

    /// <summary>It is so in every kind of box around it.</summary>
    [Theory]
    [InlineData("<div style=\"float:left;width:90px\">", "</div>")]
    [InlineData("<div style=\"position:absolute;top:9px;left:9px\">", "</div>")]
    [InlineData("<div style=\"display:inline-block\">", "</div>")]
    [InlineData("<div style=\"display:flex\"><div>", "</div></div>")]
    [InlineData("<table><tr><td>", "</td></tr></table>")]
    [InlineData("<font><table><tr><td>", "</td></tr></table></font>")]
    [InlineData("<ul><li>", "</li></ul>")]
    public void In_Any_Box(string start, string end)
    {
        using var expected = Paint($"{start}one<div>two</div><div>three</div>four{end}");
        using var actual = Paint($"{start}one<span><div>two</div></span><span><div>three</div></span>four{end}");

        TestContent.AssertSame(expected, actual);
    }

    /// <summary>
    /// What is positioned is out of the flow. The line around it goes on, and it is below that, or where it says: in the
    /// element, if that is positioned as well, even from inside a block.
    /// </summary>
    [Theory]
    [InlineData("one <span>two <div style=\"position:absolute\">out</div>three<div>four</div></span>", "one:0 two:0 out:1 three:0 four:1")]
    [InlineData("<p>one</p>two <span style=\"position:relative\">three <div style=\"position:absolute;top:0;left:0\">out</div>four<div>five</div></span>", "one:0 two:1 three:1 out:1 four:1 five:2")]
    [InlineData("<p>one</p><span style=\"position:relative\">two<div>three<b style=\"position:absolute;top:0;left:90px\">out</b></div></span>four", "one:0 two:1 three:2 out:1 four:3")]
    [InlineData("<p>one</p><span style=\"position:sticky\">two<div>three<b style=\"position:absolute;top:0;left:90px\">out</b></div></span>four", "one:0 two:1 three:2 out:1 four:3")]
    [InlineData("<p>one</p><span style=\"position:relative\"><div>two<div style=\"position:absolute\">out</div></div><div>three</div></span>", "one:0 two:1 out:2 three:2")]
    public void What_Is_Positioned_Has_Its_Place(string page, string lines)
    {
        using var container = Lay(page);
        var drawn = container.CreateDisplayList().Items.OfType<DrawTextItem>().ToDictionary(static text => text.Text.Trim());

        Assert.Equal(lines, string.Join(' ', lines.Split(' ').Select(line => line.Split(':')[0]).Select(word => $"{word}:{Math.Round(drawn[word].Bounds.Top / 20)}")));
    }

    /// <summary>It is placed from inside the frame of the element, even if that has nothing before the block.</summary>
    [Fact]
    public void A_Place_Counts_From_Inside_The_Frame()
    {
        using var container = Lay("<span style=\"position:relative;border-left:9px solid #369\"><div>one<b style=\"position:absolute;top:0;left:0\">out</b></div>two</span>");

        Assert.Equal(9, container.CreateDisplayList().Items.OfType<DrawTextItem>().Single(static text => text.Text.Trim() == "out").Bounds.X, 1f);
    }

    [Theory]
    [InlineData("<a href=\"/1\"><div>one</div></a><a href=\"/2\"><div>two</div></a>", "one", "/1")]
    [InlineData("<a href=\"/1\"><div>one</div></a><a href=\"/2\"><div>two</div></a>", "two", "/2")]
    [InlineData("<a href=\"/1\">CARD</a> <a href=\"/2\">FLEX</a>", "Text", "/1")]
    [InlineData("<a href=\"/1\">CARD</a> <a href=\"/2\">FLEX</a>", "Right", "/2")]
    [InlineData("one <a href=\"/1\"><b>two<div>three</div></b>four</a> five", "three", "/1")]
    [InlineData("one <a href=\"/1\"><b>two<div>three</div></b>four</a> five", "four", "/1")]
    [InlineData("one <a href=\"/1\"><b>two<div>three</div></b>four</a> five", "five", null)]
    public void A_Block_In_A_Link_Can_Be_Clicked(string page, string word, string? link)
    {
        using var container = Lay(page);
        var bounds = container.CreateDisplayList().Items.OfType<DrawTextItem>().Single(text => text.Text.Trim() == word).Bounds;

        Assert.Equal(link, container.GetLinkAt(new PointF(bounds.X + 2, bounds.Y + (bounds.Height / 2))));
    }

    /// <summary>The element has a box of its own even where blocks are all that is in it. The page takes its background from that.</summary>
    [Fact]
    public void An_Inline_Body_Colours_The_Page()
    {
        using var container = TestContent.Container();
        container.MaxSize = new SizeF(100, 90);
        Assert.Empty(TestContent.Render(container, "<!DOCTYPE html><body style=\"display:inline;background:#8c8\"><p>one</p><p>two</p></body>", "https://example.test/"));
        using var page = new BBitmap(100, 90);
        page.Clear(BColor.White);
        container.PerformPaint(page, new RectangleF(0, 0, 100, 90));

        Assert.Equal(new BColor(0x88, 0xcc, 0x88), page.GetPixel(95, 85));
    }

    private static BBitmap Paint(string body) => TestContent.Paint(Content(body), Width, Height);

    private static HtmlContainer Lay(string body) => TiledPaint.Lay(Content(body), Width, Height);

    private static string Content(string body) =>
        "<style>body{font:16px/20px sans-serif} h3,p,ul{margin:0;font-size:16px}</style>" +
        body.Replace("CARD", Card).Replace("FLEX", FlexCard).Replace("FRAME", Frame).Replace("PICTURE", TestContent.Picture());
}
