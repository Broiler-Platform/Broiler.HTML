using System.Drawing;
using System.Text.RegularExpressions;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using static Broiler.HTML.Tests.ShownBoxes;

namespace Broiler.HTML.Tests;

/// <summary>
/// A block or a line break in an inline box, as in a link around a card, breaks that box: what is before it lies on lines above
/// it, and the rest on lines below (CSS 2.1 §9.2.1.1). All of it stays as it is, in its order.
/// </summary>
/// <remarks>
/// <para>
/// A block that was all there is in the inline box came after everything that followed that: a heading in a link stood below
/// the text next to it. Next to other content a card, a table, a list or a float in the inline box fell apart, and only what
/// was in it was left. In an inline block, or beside another block in a flex item, such a block was not painted at all.
/// </para>
/// <para>What was in a second inline box around the break lost the first one, with its background and its link.</para>
/// </remarks>
public sealed partial class BrokenInlineBoxTests
{
    private static readonly string A = Letter("14x10", "#c33"), B = Letter("20x12", "#393"), C = Letter("9x10", "#36c"), Block = Box("40x8", "#a4a"), Card = Box("50x26", "#fd6", "padding:3px", Box("40x9", "#4aa") + Box("30x9", "#aa4"));

    /// <summary>What there can be in an inline box, which is <c>&lt;b></c> or <c>&lt;em></c> here.</summary>
    private static readonly Dictionary<string, string> Contents = new()
    {
        ["a block"] = $"<b>{A}{Block}{B}</b>",
        ["a block, then more"] = $"<b>{Block}{A}</b>{B}",
        ["nothing but a block"] = $"<b>{Block}</b>",
        ["nothing but a block, more after it"] = $"<b><em>{Block}</em></b>{B}",
        ["a block in a box in it"] = $"{C}<b>{A}<em>{B}{Block}{A}</em>{C}</b>",
        ["a line break"] = $"<b>{A}<br>{B}</b>",
        ["a line break in a box in it"] = $"{C}<b>{A}<em>{B}<br>{A}</em>{C}</b>",
        ["both"] = $"<b>{A}<br><em>{B}{Block}</em>{C}<br>{A}</b>",
        ["a block, others around it"] = $"{Block}<b>{A}{Block}{B}</b>{Block}",
        ["a card"] = $"<b>{A}{Card}{B}</b>",
        ["a card with a broken box"] = $"<b>{A}{Box("50x40", "#fd6", "", $"{Block}<em>{Block}{B}</em>{C}")}{B}</b>",
        ["a table"] = $"<b>{A}<table style=\"border-spacing:2px;background:#cfc\"><tr><td style=\"padding:0\">{Block}<td style=\"padding:0\">{Block}</table>{B}</b>",
        ["a list"] = $"<b>{A}<ul style=\"margin:0;padding:0 0 0 9px;list-style:none;background:#cfc\"><li>{A}<li>{B}</ul>{B}</b>",
        ["a flex box"] = $"<b>{A}<div style=\"display:flex;background:#cfc\">{Block}{Block}</div>{B}</b>",
        ["a box on a line"] = $"<b>{A}<span style=\"display:inline-block;vertical-align:top;padding:2px;background:#cfc\">{Block}</span><br>{B}</b>",
        ["a table on a line"] = $"<b>{A}<table style=\"display:inline-table;vertical-align:top;border-spacing:2px;background:#cfc\"><tr><td style=\"padding:0\">{Block}</table><br>{B}</b>",
    };

    private const string Room = "background:#eee;padding:3px";

    /// <summary>Where the lines of the inline box can be.</summary>
    private static readonly Dictionary<string, string> Places = new()
    {
        ["a block"] = $"<div style=\"width:110px;{Room}\">*</div>",
        ["an inline block"] = $"{C}<div style=\"display:inline-block;vertical-align:top;width:110px;{Room}\">*</div>{C}",
        ["a float"] = $"{C}<div style=\"float:left;width:110px;{Room}\">*</div>",
        ["a flex item"] = $"<div style=\"display:flex\"><div style=\"width:110px;{Room}\">*</div>{Block}</div>",
        ["an item on a line"] = $"{C}<div style=\"display:inline-flex;vertical-align:top\"><div style=\"width:110px;{Room}\">*</div></div>",
        ["a grid item"] = $"<div style=\"display:grid\"><div style=\"width:110px;{Room}\">*</div></div>",
        ["a cell"] = $"<table style=\"border-spacing:0\"><tr><td style=\"width:110px;{Room}\">*</table>",
        ["a positioned box"] = $"<span>{C}<div style=\"position:absolute;left:9px;top:9px;width:110px;{Room}\">*</div></span>",
        ["a card in a link"] = $"<a href=\"x\">{C}<div style=\"width:110px;{Room}\">*</div></a>{C}",
    };

    public static MatrixTheoryData<string, string> Pages => new(Places.Keys, Contents.Keys);

    [GeneratedRegex("</?(b|em)>")]
    private static partial Regex InlineBox();

    /// <summary>Without a style of its own an inline box makes no difference.</summary>
    [Theory]
    [MemberData(nameof(Pages))]
    public void All_Is_As_Without_The_Box(string place, string content)
    {
        string page = $"<div style=\"font-size:0\">{Places[place].Replace("*", Contents[content])}</div>";

        AssertAlike(InlineBox().Replace(page, ""), page);
    }

    /// <summary>What is not in the flow breaks no line: a float, a positioned box, or one that is hidden, even with a block in it.</summary>
    [Theory]
    [InlineData("float:right", "0 0 14 10 #c33, 14 0 20 12 #393, 0 12 40 8 #a4a, 0 20 9 10 #36c, 56 0 44 12 #cfc, 56 0 40 8 #a4a")]
    [InlineData("position:absolute;left:140px;top:90px", "0 0 14 10 #c33, 14 0 20 12 #393, 0 12 40 8 #a4a, 0 20 9 10 #36c, 140 90 44 12 #cfc, 140 90 40 8 #a4a")]
    [InlineData("display:none", "0 0 14 10 #c33, 14 0 20 12 #393, 0 12 40 8 #a4a, 0 20 9 10 #36c")]
    public void Boxes_Out_Of_The_Flow_Stay_Whole(string style, string boxes) => AssertShows(
        $"<div style=\"width:100px;font-size:0\"><span>{A}{Box("44x12", "#cfc", style, Block)}{B}{Block}{C}</span></div>", boxes);

    /// <summary>Nor does a box that stands on a line like a letter, whatever is in it.</summary>
    [Theory]
    [InlineData("<span style=\"display:inline-block;vertical-align:top;padding:2px;background:#cfc\">*</span>")]
    [InlineData("<span style=\"display:inline-flex;vertical-align:top;padding:2px;background:#cfc\">*</span>")]
    [InlineData("<table style=\"display:inline-table;vertical-align:top;border-spacing:2px;background:#cfc\"><tr><td style=\"padding:0\">*</table>")]
    public void Boxes_On_A_Line_Stay_There(string box)
    {
        const string Boxes = "0 0 14 10 #c33, 14 0 44 12 #cfc, 16 2 40 8 #a4a, 58 0 20 12 #393";
        string line = A + box.Replace("*", Block) + B;

        AssertShows($"<div style=\"font-size:0\">{line}</div>", Boxes);
        AssertShows($"<div style=\"font-size:0\"><b>{line}</b></div>", Boxes);
        AssertShows($"<div style=\"font-size:0\"><b>{line}<br>{C}</b></div>", Boxes + ", 0 12 9 10 #36c");
        AssertShows($"<div style=\"font-size:0\"><b>{line}{Block}{C}</b></div>", Boxes + ", 0 12 40 8 #a4a, 0 20 9 10 #36c");
        AssertShows($"<div style=\"font-size:0\">{box.Replace("*", Block)}<b>{A}<br>{B}</b></div>", "0 0 44 12 #cfc, 2 2 40 8 #a4a, 44 0 14 10 #c33, 0 12 20 12 #393");
    }

    /// <summary>An item of a flex box or a grid is one item still.</summary>
    [Theory]
    [InlineData("display:flex")]
    [InlineData("display:inline-flex")]
    [InlineData("display:grid;grid-template-columns:40px 40px")]
    public void An_Item_Stays_One(string style) => AssertShows(
        $"<div style=\"font-size:0;{style}\"><b>{A}{Block}{B}</b>{C}</div>", "0 0 14 10 #c33, 0 10 40 8 #a4a, 0 18 20 12 #393, 40 0 9 10 #36c");

    /// <summary>In a box that stands on a line itself, or lies elsewhere, a float has its place beside the last line after a break.</summary>
    [Fact]
    public void A_Float_Stays_Beside_The_Last_Line() => AssertShows(
        $"<div style=\"font-size:0\"><span>{A}<div style=\"position:absolute;left:30px;top:20px;width:60px;background:#eee\">{A}<b><br>{B}</b>{C}{Box("15x8", "#fc0", "float:right")}</div></span></div>",
        "0 0 14 10 #c33, 30 20 60 22 #eee, 30 20 14 10 #c33, 30 30 20 12 #393, 50 30 9 10 #36c, 75 30 15 8 #fc0");

    /// <summary>
    /// A float between blocks makes a box that stands on a line as high as it is. One before a line belongs to that, so that a
    /// cell has room for both.
    /// </summary>
    [Theory]
    [InlineData("<div style=\"display:inline-block;width:60px;background:#eee\"><b>BLOCK</b>FLOAT</div>", "0 0 60 28 #eee, 0 0 40 8 #a4a, 45 8 15 20 #fc0")]
    [InlineData("<div style=\"display:inline-block;width:60px;background:#eee\">FLOAT<b>BLOCK</b></div>", "0 0 60 20 #eee, 0 0 40 8 #a4a, 45 0 15 20 #fc0")]
    [InlineData("<div style=\"display:inline-block;width:60px;background:#eee\"><b>BLOCK</b>FLOAT<b>BLOCK</b></div>", "0 0 60 28 #eee, 0 0 40 8 #a4a, 0 8 40 8 #a4a, 45 8 15 20 #fc0")]
    [InlineData("<table style=\"border-spacing:0\"><tr><td style=\"padding:0;background:#eee\">FLOATLETTER<b>LETTERBLOCK</b></table>", "0 0 49 20 #eee, 0 12 40 8 #a4a, 34 0 15 20 #fc0, 0 0 14 10 #c33, 14 0 20 12 #393")]
    public void A_Float_Has_Room(string content, string boxes)
    {
        string letters = content.Replace("<b>LETTER", "<b>" + B).Replace("LETTER", A);

        AssertShows($"<div style=\"font-size:0\">{letters.Replace("BLOCK", Block).Replace("FLOAT", Box("15x20", "#fc0", "float:right"))}</div>", boxes);
    }

    /// <summary>A positioned box in the block is placed by the inline box, from its first part on.</summary>
    [Fact]
    public void It_Still_Holds_Positioned_Boxes_In_The_Block() => AssertShows(
        $"<div style=\"padding:20px;font-size:0\"><span style=\"position:relative\">{A}{Box("40x8", "#a4a", "", Box("9x5", "#fc0", "position:absolute;left:5px;top:2px"))}{B}</span></div>",
        "20 20 14 10 #c33, 20 30 40 8 #a4a, 20 38 20 12 #393, 25 22 9 5 #fc0");

    /// <summary>Every line has the background of all boxes around it.</summary>
    [Theory]
    [InlineData("one <b>two<br>three</b> four", "one <b>two</b>", "<b>three</b> four")]
    [InlineData("<b>two<br>three</b> four", "<b>two</b>", "<b>three</b> four")]
    [InlineData("<b>two<br>three</b>", "<b>two</b>", "<b>three</b>")]
    [InlineData("one<br><b>two<br>three</b> four", "one", "<b>two</b>", "<b>three</b> four")]
    [InlineData("one <i>1 <b>two<br>three</b> 2</i> four", "one <i>1 <b>two</b></i>", "<i><b>three</b> 2</i> four")]
    [InlineData("one <b>two<br>three<br>four</b> five", "one <b>two</b>", "<b>three</b>", "<b>four</b> five")]
    public void It_Keeps_Its_Background_On_Every_Line(string content, params string[] lines)
    {
        static string Page(string text) => "<div style=\"font:16px/24px sans-serif\">" + text.Replace("<u>", "<span style=\"background:#fd6\">").Replace("</u>", "</span>").Replace("<b>", "<b style=\"background:#9cf\">") + "</div>";

        AssertAlike(Page(string.Join("<br>", lines.Select(static line => $"<u>{line}</u>"))), Page($"<u>{content}</u>"));
    }

    /// <summary>It also keeps its place in the stacking order.</summary>
    [Theory]
    [InlineData("", "0 0 40 20 #c33, 0 20 40 20 #393, 0 10 60 40 #9cf")]
    [InlineData("position:relative", "0 10 60 40 #9cf, 0 0 40 20 #c33, 0 20 40 20 #393")]
    [InlineData("position:relative;z-index:1", "0 10 60 40 #9cf, 0 0 40 20 #c33, 0 20 40 20 #393")]
    [InlineData("position:relative;z-index:-1", "0 0 40 20 #c33, 0 20 40 20 #393, 0 10 60 40 #9cf")]
    [InlineData("will-change:opacity", "0 10 60 40 #9cf, 0 0 40 20 #c33, 0 20 40 20 #393")]
    public void It_Keeps_Its_Place_In_The_Order(string style, string boxes) => AssertShows(
        $"<div style=\"position:relative;z-index:0;font-size:0\"><span style=\"{style}\">{Letter("40x20", "#c33")}<br>{Letter("40x20", "#393")}</span><div style=\"margin-top:-30px\">{Letter("60x40", "#9cf")}</div></div>", boxes);

    /// <summary>A body that is an inline box gives the page its background, even if a block is all there is in it.</summary>
    [Theory]
    [InlineData("<p>text</p>")]
    [InlineData("<b><p>text</p></b>")]
    [InlineData("<p>text</p>text")]
    public void A_Body_Gives_The_Page_Its_Background(string content)
    {
        using var container = TestContent.Container();
        container.MaxSize = new SizeF(Width, Height);
        Assert.Empty(TestContent.Render(container, $"<!DOCTYPE html><body style=\"display:inline;background:#393\">{content}</body>", "https://example.test/"));
        using var image = new BBitmap(Width, Height);
        container.PerformPaint(image, new RectangleF(0, 0, Width, Height));

        Assert.Equal(new BColor(0x33, 0x99, 0x33), image.GetPixel(Width - 1, Height - 1));
    }
}
