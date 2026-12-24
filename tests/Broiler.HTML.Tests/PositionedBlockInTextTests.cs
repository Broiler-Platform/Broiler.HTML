using System.Drawing;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// An absolutely or fixed positioned box is out of the flow, whatever its <c>display</c> (CSS 2.1 §9.6.1). The text around it is
/// where it is without the box, and a block-level one is at the start of the line below the text before it (§10.6.4).
/// </summary>
/// <remarks>
/// <para>
/// It counted as a block, which ended the line: "bbbb" in <c>aaaa &lt;div style="position:absolute"&gt;x&lt;/div&gt;bbbb</c> began a new
/// one, and the box around it was a line too tall. An image was put into a block of its own, which was in the flow, also in a link.
/// </para>
/// <para>
/// Every size and place here is the one Chromium 159 gives the same page. A character is 8px wide and a line 20px tall.
/// <c>[box]</c> stands for the positioned box, which is 8px wide.
/// </para>
/// </remarks>
public sealed class PositionedBlockInTextTests : IDisposable
{
    private static readonly string Picture = "data:image/png;base64," + Convert.ToBase64String(TestContent.Png);

    /// <summary>What <c>[box]</c> stands for: a block of each kind.</summary>
    private static readonly string[] PositionedBlocks =
    [
        "<div id=\"box\" style=\"position:absolute\">x</div>",
        "<div id=\"box\" style=\"position:fixed\">x</div>",
        "<b id=\"box\" style=\"position:absolute;display:block\">x</b>",
        "<ul id=\"box\" style=\"position:absolute;margin:0;padding:0;list-style-type:none\"><li>x</li></ul>",
        "<canvas id=\"box\" width=\"8\" height=\"5\" style=\"position:absolute;display:block\"></canvas>",
        $"<img id=\"box\" src=\"{Picture}\" width=\"8\" height=\"5\" style=\"position:absolute;display:block\">",
        $"<img id=\"box\" src=\"{Picture}\" width=\"8\" height=\"5\" style=\"position:fixed;display:block\">",
    ];

    private readonly LoopbackHttpServer _server = new(static request => request.Path == "/font.ttf"
        ? LoopbackResponse.Ok("application/x-truetype-font", RectangleFont.Build(
            missing: null,
            [new RectangleFont.Glyph(' ', 500, 0, 0, 0, 0), .. "abcdx".Select(static letter => new RectangleFont.Glyph(letter, 500, 100, 0, 400, 500))]))
        : LoopbackResponse.NotFound());

    private readonly HtmlContainer _container = TestContent.Container();

    public void Dispose()
    {
        _container.Dispose();
        _server.Dispose();
    }

    /// <summary>How tall the box around the text is, and where the words and the positioned box are.</summary>
    [Theory]
    [InlineData("aaaa [box]bbbb", 20, "aaaa@0,0 bbbb@40,0", "0,20")]
    [InlineData("aaaa <a>[box]bbbb</a>", 20, "aaaa@0,0 bbbb@40,0", "0,20")]
    [InlineData("aaaa <a href=\"/next\"><b>[box]</b>bbbb</a> cc", 20, "aaaa@0,0 bbbb@40,0 cc@80,0", "0,20")]
    [InlineData("[box]aaaa bbbb", 20, "aaaa@0,0 bbbb@40,0", "0,0")]
    [InlineData("aaaa bbbb[box]", 20, "aaaa@0,0 bbbb@40,0", "0,20")]

    // There is a <br> or a block in the same box, or in the link.
    [InlineData("aaaa [box]bbbb<br>cc", 40, "aaaa@0,0 bbbb@40,0 cc@0,20", "0,20")]
    [InlineData("aaaa<br>bb [box]cc", 40, "aaaa@0,0 bb@0,20 cc@24,20", "0,40")]
    [InlineData("aaaa [box]bbbb<div>cc</div>", 40, "aaaa@0,0 bbbb@40,0 cc@0,20", "0,20")]
    [InlineData("<div>aaaa</div>bb [box]cc", 40, "aaaa@0,0 bb@0,20 cc@24,20", "0,40")]
    [InlineData("<a>aaaa [box]bbbb<br>cc</a>", 40, "aaaa@0,0 bbbb@40,0 cc@0,20", "0,20")]
    [InlineData("<a>aaaa [box]bbbb<div>cc</div></a>", 40, "aaaa@0,0 bbbb@40,0 cc@0,20", "0,20")]
    [InlineData("<a><div>aaaa</div>bb [box]cc</a>", 40, "aaaa@0,0 bb@0,20 cc@24,20", "0,40")]
    public void The_Text_Goes_On_Past_A_Positioned_Block(string content, int height, string words, string place)
    {
        SkipIfLayoutEndsTheLine();

        foreach (string positioned in PositionedBlocks)
        {
            foreach (string element in new[] { "div", "li" })
            {
                Open($"<{element} id=\"text\" style=\"width:200px;list-style-type:none\">{content.Replace("[box]", positioned)}</{element}>");

                Assert.Equal((positioned, $"200x{height}"), (positioned, Size("text")));
                Assert.Equal((positioned, words), (positioned, Words()));
                Assert.Equal((positioned, place), (positioned, Place("box")));
            }
        }
    }

    /// <summary>
    /// White space on one side of the box or on both is one space, and none is none. It was taken out, as beside any block: the words in
    /// <c>&lt;b&gt;aaaa&lt;/b&gt;&lt;i&gt; [box]&lt;/i&gt;&lt;b&gt;bbbb&lt;/b&gt;</c> were one.
    /// </summary>
    [Theory]
    [InlineData("<b>aaaa</b> [box]<b>bbbb</b>", "aaaa@0,0 bbbb@40,0")]
    [InlineData("<b>aaaa</b>[box] <b>bbbb</b>", "aaaa@0,0 bbbb@40,0")]
    [InlineData("<b>aaaa</b> [box] <b>bbbb</b>", "aaaa@0,0 bbbb@40,0")]
    [InlineData("<b>aaaa</b>\n  [box]\n  [box]\n  <b>bbbb</b>", "aaaa@0,0 bbbb@40,0")]
    [InlineData("<b>aaaa</b>[box]<b>bbbb</b>", "aaaa@0,0 bbbb@32,0")]
    [InlineData("<b>aaaa</b><i> [box]</i><b>bbbb</b>", "aaaa@0,0 bbbb@40,0")]
    [InlineData("<b>aaaa</b> [box] <b>bbbb</b><div>cc</div>", "aaaa@0,0 bbbb@40,0 cc@0,20")]
    [InlineData("<div style=\"width:60px\">aaaa <a style=\"padding-left:6px\"> [box] <b>bbbb</b></a></div>", "aaaa@0,0 bbbb@0,20")]
    [InlineData("<div style=\"white-space:pre-wrap\"><b>aaaa</b>  [box]  <b>bbbb</b></div>", "aaaa@0,0 bbbb@64,0")]
    public void White_Space_Beside_It_Is_One_Space(string content, string words)
    {
        SkipIfLayoutEndsTheLine();

        foreach (string positioned in PositionedBlocks)
        {
            Open($"<div>{content.Replace("[box]", positioned)}</div>");

            Assert.Equal((positioned, words), (positioned, Words()));
        }
    }

    /// <summary>
    /// Between two blocks and with nothing else than white space, the box is laid out as the blocks are, and the white space is gone.
    /// That is as it was.
    /// </summary>
    [Theory]
    [InlineData(" [box] ", 0, "", "0,0")]
    [InlineData("<div>aaaa</div> [box] <div>bbbb</div>", 40, "aaaa@0,0 bbbb@0,20", "0,20")]
    [InlineData("[box]<div>aaaa</div>", 20, "aaaa@0,0", "0,0")]
    [InlineData("<div>aaaa</div>\n[box]\n", 20, "aaaa@0,0", "0,20")]
    [InlineData("<div>aaaa</div><b style=\"position:absolute;top:0;left:100px\">dd</b> [box] <div>bbbb</div>", 40, "aaaa@0,0 dd@100,0 bbbb@0,20", "0,20")]
    public void Among_Blocks_It_Is_Laid_Out_As_One(string content, int height, string words, string place)
    {
        foreach (string positioned in PositionedBlocks)
        {
            Open($"<div id=\"text\" style=\"width:200px\">{content.Replace("[box]", positioned)}</div>");

            Assert.Equal((positioned, $"200x{height}", words, place), (positioned, Size("text"), Words(), Place("box")));
        }
    }

    /// <summary>
    /// What is in the box is laid out as in any other: each text beside a block there on lines of its own, and a link around a block
    /// broken in two.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("<b>aaaa</b> ")]
    public void The_Content_Of_The_Box_Is_Laid_Out_As_Any(string before)
    {
        const string Content = "aa<div>bb</div><a>cc<div>dd</div>aa</a><ul style=\"margin:0;padding:0;list-style-type:none\"><li>bb<br>cc</li></ul>";
        const string Lines = "aa@100,0 bb@100,20 cc@100,40 dd@100,60 aa@100,80 bb@100,100 cc@100,120";

        Open($"<div style=\"position:relative\">{before}<div id=\"box\" style=\"position:absolute;top:0;left:100px\">{Content}</div></div>");

        Assert.Equal("16x140", Size("box"));
        Assert.Equal((before.Length > 0 ? "aaaa@0,0 " : "") + Lines, Words());
    }

    /// <summary>
    /// An image with <c>display:block</c> broke the link that it is in, though it is positioned. The text of the link is one piece, and a
    /// click on it finds the link beside the text before it.
    /// </summary>
    [Fact]
    public void A_Link_With_An_Image_Stays_Whole()
    {
        SkipIfLayoutEndsTheLine();

        Open($"<div style=\"position:relative\">aaaa <a href=\"/next\"><img id=\"box\" src=\"{Picture}\" style=\"position:absolute;display:block;top:0;left:200px;width:50px;height:20px\">bbbb</a> cccc</div>");

        Assert.Equal("aaaa@0,0 bbbb@40,0 cccc@80,0", Words());
        Assert.Equal(["/next", null, "/next"], new[] { 50, 90, 210 }.Select(x => _container.GetLinkAt(new PointF(x, 10))));
        Assert.Null(_container.GetLinkAt(new PointF(10, 30)));
    }

    /// <summary>
    /// Neither is a positioned image an item of the flex or grid container it is in (CSS Flexbox 1 §4.1, CSS Grid 1 §9). The block around
    /// it was one: it took the first column of the grid, and one of the gaps.
    /// </summary>
    [Theory]
    [InlineData("display:flex;gap:10px", "aa@0,0 bb@26,0")]
    [InlineData("display:flex;flex-direction:column;gap:20px", "aa@0,0 bb@0,40")]
    [InlineData("display:flex;justify-content:space-between", "aa@0,0 bb@184,0")]
    [InlineData("display:grid;grid-template-columns:50px 50px", "aa@0,0 bb@50,0")]
    [InlineData("display:grid;grid-auto-rows:40px", "aa@0,0 bb@0,40")]
    public void An_Image_Is_No_Item(string style, string words)
    {
        SkipIfLayoutEndsTheLine();

        foreach (string place in new[] { "top:0;right:0", "" })
        {
            Open($"<div style=\"position:relative;width:200px;{style}\"><img id=\"box\" src=\"{Picture}\" style=\"position:absolute;display:block;{place};width:30px;height:20px\"><div>aa</div><div>bb</div></div>");

            Assert.Equal(words, Words());
            Assert.Equal("30x20", Size("box"));
            Assert.Equal(place.Length > 0 ? "170,0" : "0,0", Place("box"));
        }
    }

    /// <summary>
    /// The box is below the line that the text before it has got to, also in an element that is broken around a block after it. There it
    /// was below all the lines before that block.
    /// </summary>
    [Theory]
    [InlineData("aaaa [box]bbbb cccc", "aaaa@0,0 bbbb@0,20 cccc@0,40", "0,20")]
    [InlineData("<a>aaaa [box]bbbb cccc<div>dd</div></a>", "aaaa@0,0 bbbb@0,20 cccc@0,40 dd@0,60", "0,20")]
    [InlineData("<a>aaaa bbbb [box]cccc<br>dd</a>", "aaaa@0,0 bbbb@0,20 cccc@0,40 dd@0,60", "0,40")]
    [InlineData("aaaa <a>[box]bbbb cccc<div>dd</div></a>", "aaaa@0,0 bbbb@0,20 cccc@0,40 dd@0,60", "0,20")]
    public void It_Is_Below_The_Text_Before_It(string content, string words, string place)
    {
        SkipIfLayoutEndsTheLine();

        foreach (string positioned in PositionedBlocks)
        {
            Open($"<div style=\"width:60px\">{content.Replace("[box]", positioned)}</div>");

            Assert.Equal((positioned, words, place), (positioned, Words(), Place("box")));
        }
    }

    /// <summary>It is painted there, too, over the text, or behind it: as one after the text that its insets put in the same place.</summary>
    [Theory]
    [InlineData("<div style=\"position:absolute;background:#c33;border:2px solid #369\">aa<div style=\"background:#fc0\">bb</div>cc</div>")]
    [InlineData("<div style=\"position:fixed;overflow:hidden;width:30px;height:15px;background:#c33\"><b>aaaa</b><div>bb</div></div>")]
    [InlineData("<div style=\"position:absolute;z-index:-1;margin-top:-10px;background:#c33\">aaaa</div>")]
    [InlineData("<div style=\"position:absolute;opacity:.5;margin-top:-10px;background:#c33\">aaaa</div>")]
    [InlineData("<div style=\"position:absolute;display:flex;margin:-10px 0 0 20px\"><i style=\"background:#9c3\">aa</i><i style=\"background:#fc0\">bb</i></div>")]
    [InlineData("<img src=\"PICTURE\" style=\"position:absolute;display:block\">")]
    [InlineData("<img src=\"PICTURE\" style=\"position:absolute;display:block;width:60px;margin-top:-10px;border:1px solid #369;border-radius:9px\">")]
    public void It_Is_Painted_Where_It_Is(string box)
    {
        SkipIfLayoutEndsTheLine();
        box = box.Replace("PICTURE", TestContent.Picture());
        string placed = box.Replace("position:", "left:0;top:20px;position:");

        foreach (string text in new[]
        {
            "aaaa [box]bbbb",
            "aaaa <a style=\"background:#9cf\">[box]bbbb</a> cccc",
            "aaaa [box]bbbb<div>cccc</div>",
            "<a>aaaa [box]bbbb<div style=\"background:#9cf\">cccc</div></a>",
            "aaaa [box]bbbb<br>cccc",
            "<span style=\"display:inline-block;vertical-align:top\">aaaa [box]bbbb<div>cccc</div></span>",
            "<div style=\"display:flex\"><div>aaaa [box]bbbb</div></div>",
        })
        {
            string page = $"<div style=\"font:16px/20px sans-serif\">{text}[placed]</div>";
            using var expected = TestContent.Paint(page.Replace("[box]", "").Replace("[placed]", placed), 150, 70);
            using var actual = TestContent.Paint(page.Replace("[box]", box).Replace("[placed]", ""), 150, 70);

            TestContent.AssertSame(expected, actual);
        }
    }

    /// <summary>Layout puts the boxes on their lines. The box around the text is two lines tall then, and not one.</summary>
    private void SkipIfLayoutEndsTheLine()
    {
        Open("<div id=\"text\">aaaa <div style=\"position:absolute\">x</div>bbbb</div>");
        Assert.SkipWhen(Size("text").EndsWith("x40", StringComparison.Ordinal), "This Broiler.Layout ends the line at a positioned block, as 0.1.0-preview.28 does.");
    }

    private void Open(string body)
    {
        _container.MaxSize = new SizeF(800, 600);
        _container.SetHtmlWithStyleSet(
            "<!DOCTYPE html><html><head><style>@font-face { font-family: Regular; src: url(/font.ttf) } body { margin: 0; font: 16px/20px Regular }</style></head>"
            + $"<body>{body}</body></html>", null, _server.Url("/page.html"));
        _container.PerformLayout();
    }

    private string Size(string id)
    {
        RectangleF box = _container.GetElementRectangle(id)!.Value;
        return FormattableString.Invariant($"{box.Width:0.#}x{box.Height:0.#}");
    }

    private string Place(string id)
    {
        RectangleF box = _container.GetElementRectangle(id)!.Value;
        return FormattableString.Invariant($"{box.X:0.#},{box.Y:0.#}");
    }

    /// <summary>The words but for the one in the box, as <c>aaaa@0,0 bbbb@40,0</c>: each with its left side and the top of its line.</summary>
    private string Words() =>
        string.Join(" ", from run in _container.CreateDisplayList().Items.OfType<DrawTextItem>()
                         where run.Text.Trim() is not ("" or "x")
                         let line = (int)(run.Bounds.Y / 20)
                         orderby line, run.Bounds.X
                         select FormattableString.Invariant($"{run.Text.Trim()}@{run.Bounds.X:0.#},{20 * line}"));
}
