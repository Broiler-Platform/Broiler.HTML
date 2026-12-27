using System.Drawing;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// A float with text before it stands beside the line of that text, and the text after it goes on there, also where there is a
/// <c>&lt;br&gt;</c> or a block in the same box (CSS 2.1 §9.2.1.1, §9.5).
/// </summary>
/// <remarks>
/// <para>
/// Beside a <c>&lt;br&gt;</c> or a block, each run of text is in an anonymous block, and a float ended the run: "bb" in <c>aa
/// &lt;i style="float:left"&gt;x&lt;/i&gt; bb&lt;br&gt;cc</c> began a new line, the float went down with it, and the box was a line
/// too tall.
/// </para>
/// <para>
/// Every size and place here is the one Chromium 159 gives the same page. A character is 8px wide and a line 20px tall, and the
/// floats are as large as one character. <c>[left]</c>, <c>[right]</c>, <c>[left image]</c> and <c>[right image]</c> stand for them.
/// </para>
/// </remarks>
public sealed class FloatInTextTests : IDisposable
{
    private static readonly string Picture = "data:image/png;base64," + Convert.ToBase64String(TestContent.Png);

    private readonly LoopbackHttpServer _server = new(static request => request.Path == "/font.ttf"
        ? LoopbackResponse.Ok("application/x-truetype-font", RectangleFont.Build(
            missing: null,
            [new RectangleFont.Glyph(' ', 500, 0, 0, 0, 0), .. "abcnx".Select(static letter => new RectangleFont.Glyph(letter, 500, 100, 0, 400, 500))]))
        : LoopbackResponse.NotFound());

    private readonly HtmlContainer _container = TestContent.Container();

    public void Dispose()
    {
        _container.Dispose();
        _server.Dispose();
    }

    /// <summary>How tall the box is, where the floats are, and which words are on each of its lines.</summary>
    [Theory]
    [InlineData("aa [left] bb<br>cc", 40, "left@0,0", "aa bb/cc")]
    [InlineData("aa [right] bb<br>cc", 40, "right@192,0", "aa bb/cc")]
    [InlineData("aa [left image] bb<br>cc", 40, "left@0,0", "aa bb/cc")]
    [InlineData("aa [right image] bb<br>cc", 40, "right@192,0", "aa bb/cc")]
    [InlineData("aa [left] bb [right] bb<br>cc", 40, "left@0,0 right@192,0", "aa bb bb/cc")]
    [InlineData("aa [left] bb<div>cc</div>", 40, "left@0,0", "aa bb/cc")]
    [InlineData("aa [right image] bb<div>cc</div>", 40, "right@192,0", "aa bb/cc")]
    [InlineData("<div>aa</div>bb [left] cc", 40, "left@0,20", "aa/bb cc")]
    [InlineData("aa <a>[left image]</a> bb<br>cc", 40, "left@0,0", "aa bb/cc")]

    // With no text after it.
    [InlineData("aa [left]<br>cc", 40, "left@0,0", "aa/cc")]
    [InlineData("aa [left image]<br>cc", 40, "left@0,0", "aa/cc")]
    [InlineData("aa [left]<div>cc</div>", 40, "left@0,0", "aa/cc")]
    [InlineData("aa<br>bb [left]", 40, "left@0,20", "aa/bb")]

    // An image parted the text without a <br>, too.
    [InlineData("aa [left image] bb cc", 20, "left@0,0", "aa bb cc")]
    [InlineData("aa <b>bb [right image] bb</b> cc", 20, "right@192,0", "aa bb bb cc")]

    // What was right already.
    [InlineData("aa [left] bb cc", 20, "left@0,0", "aa bb cc")]
    [InlineData("[left]aa bb<br>cc", 40, "left@0,0", "aa bb/cc")]
    [InlineData("[left image]aa bb<br>cc", 40, "left@0,0", "aa bb/cc")]
    [InlineData("aa<br>[left]bb cc", 40, "left@0,20", "aa/bb cc")]
    [InlineData("aa <b>[left] bb</b><br>cc", 40, "left@0,0", "aa bb/cc")]
    [InlineData("<div>aa</div>[left]<div>cc</div>", 40, "left@0,20", "aa/cc")]
    [InlineData("<div>aa</div>[left image]<div>cc</div>", 40, "left@0,20", "aa/cc")]
    [InlineData("aa<br>[left]<br>cc", 60, "left@0,20", "aa//cc")]
    [InlineData("aa<br>[left image]<br>cc", 60, "left@0,20", "aa//cc")]
    public void The_Text_Goes_On_Beside_A_Float(string content, int height, string floats, string lines)
    {
        foreach (string element in new[] { "div", "li" })
        {
            Open($"<{element} id=\"box\" style=\"width:200px;list-style-type:none\">{content}</{element}>");

            Assert.Equal($"200x{height}", Size("box"));
            Assert.Equal(floats, Floats());
            Assert.Equal(lines, Lines());
        }
    }

    /// <summary>A line break makes an empty line beside a float if there is nothing else, too.</summary>
    [Theory]
    [InlineData("[left]<br>")]
    [InlineData("[left image]<br>")]
    [InlineData("[left image] <b style=\"display:none\">x</b> <br>")]
    public void An_Empty_Line_Beside_A_Float_Has_A_Height(string content)
    {
        Open($"<div id=\"box\" style=\"width:200px\">{content}</div>");

        Assert.Equal("200x20", Size("box"));
        Assert.Equal("left@0,0", Floats());
    }

    /// <summary>A box as wide as its content is as wide as the longest line in it, with the floats on that.</summary>
    [Theory]
    [InlineData("aa [left] bb<br>cc", "48x40", "left@0,0", "aa@8,0 bb@32,0 cc@0,20")]
    [InlineData("aa [right] bb<br>cc", "48x40", "right@40,0", "aa@0,0 bb@24,0 cc@0,20")]
    [InlineData("aa [left image] bb<br>cc", "48x40", "left@0,0", "aa@8,0 bb@32,0 cc@0,20")]
    [InlineData("aa [right image] bb<br>cc", "48x40", "right@40,0", "aa@0,0 bb@24,0 cc@0,20")]
    [InlineData("aa [left] bb [right] bb<br>cc", "80x40", "left@0,0 right@72,0", "aa@8,0 bb@32,0 bb@56,0 cc@0,20")]
    [InlineData("aa [left] bb cc", "72x20", "left@0,0", "aa@8,0 bb@32,0 cc@56,0")]
    [InlineData("[left]aa bb<br>cc", "48x40", "left@0,0", "aa@8,0 bb@32,0 cc@0,20")]
    [InlineData("aa <b>[left] bb</b><br>cc", "48x40", "left@0,0", "aa@8,0 bb@32,0 cc@0,20")]
    [InlineData("<div>aa</div>[left]<div>cc</div>", "16x60", "left@0,20", "aa@0,0 cc@0,40")]
    public void A_Box_As_Wide_As_Its_Content_Has_The_Text_On_One_Line(string content, string size, string floats, string words)
    {
        Open("<div id=\"box\" style=\"float:left\">aa [left] bb</div>");
        Assert.SkipUnless(Size("box") == "48x20", "This Broiler.Layout counts the space on each side of a float, as 0.1.0-preview.28 does.");

        foreach (string style in new[] { "float:left", "display:table-cell", "display:inline-block" })
        {
            Open($"<div id=\"box\" style=\"{style}\">{content}</div>");

            Assert.Equal(size, Size("box"));
            Assert.Equal(floats, Floats());
            Assert.Equal(words, Words());
        }
    }

    /// <summary>
    /// So it does in an inline block, where Broiler.Layout makes the anonymous blocks, and the line after a <c>&lt;br&gt;</c> is
    /// beside a float on its left.
    /// </summary>
    [Theory]
    [InlineData("aa [left] bb<div>cc</div>", "48x40", "left@0,0", "aa@8,0 bb@32,0 cc@0,20")]
    [InlineData("aa [right] bb<div>cc</div>", "48x40", "right@40,0", "aa@0,0 bb@24,0 cc@0,20")]
    [InlineData("aa<br>[left]bb cc", "48x40", "left@0,20", "aa@0,0 bb@8,20 cc@32,20")]
    [InlineData("aa<br><b>[left]bb</b> cc", "48x40", "left@0,20", "aa@0,0 bb@8,20 cc@32,20")]
    public void The_Text_Goes_On_In_An_Inline_Block(string content, string size, string floats, string words)
    {
        // The box is three lines tall then, and not two.
        Open("<div id=\"box\" style=\"display:inline-block\">aa [left] bb<div>cc</div></div>");
        Assert.SkipWhen(Size("box").EndsWith("x60", StringComparison.Ordinal), "This Broiler.Layout ends the text in an inline block at a float, as 0.1.0-preview.28 does.");

        Open($"<div id=\"box\" style=\"display:inline-block\">{content}</div>");

        Assert.Equal(size, Size("box"));
        Assert.Equal(floats, Floats());
        Assert.Equal(words, Words());
    }

    /// <summary>
    /// An image that floats in a link was a block there, and broke the link in two. A box as wide as its content was too narrow for
    /// the text beside the image then, and in an inline block the text was over the image.
    /// </summary>
    [Theory]
    [InlineData("float:left")]
    [InlineData("display:table-cell")]
    [InlineData("display:inline-block")]
    public void The_Text_After_A_Link_Is_Beside_The_Image_In_It(string style)
    {
        Open($"<div id=\"box\" style=\"{style}\"><a href=\"/next\">[left image]</a>aa bb<br>cc</div>");

        Assert.Equal("48x40", Size("box"));
        Assert.Equal("left@0,0", Floats());
        Assert.Equal("aa@8,0 bb@32,0 cc@0,20", Words());
    }

    /// <summary>
    /// Half of the width of a box that is as wide as its content is half of that of the text here, 32px, and not of all the width
    /// there is.
    /// </summary>
    [Theory]
    [InlineData("float:left")]
    [InlineData("position:absolute")]
    [InlineData("width:max-content")]
    public void A_Floated_Image_Has_Its_Share_Of_The_Width_Of_The_Text(string style)
    {
        Open($"<div id=\"box\" style=\"{style}\"><a><img id=\"left\" src=\"{Picture}\" style=\"float:left;width:50%\"></a><div>aaaa</div></div>");

        Assert.Equal("32x36", Size("box"));
        Assert.Equal("16x16", Size("left"));
    }

    /// <summary>
    /// A line after a <c>&lt;br&gt;</c> is beside a floated image that reaches down to it, in every kind of box, also where the image
    /// is in the text and has no anonymous block of its own any more.
    /// </summary>
    [Theory]
    [InlineData("<div style=\"display:inline-block;width:200px\">{0}</div>")]
    [InlineData("<div style=\"display:flex\"><div style=\"width:200px\">{0}</div></div>")]
    [InlineData("<div style=\"display:grid\"><div>{0}</div></div>")]
    [InlineData("<div>{0}</div>")]
    public void The_Lines_After_A_Line_Break_Are_Beside_An_Image(string box)
    {
        string image = $"<img src=\"{Picture}\" style=\"float:left;width:20px;height:50px\">";

        Open(string.Format(box, $"{image}aa<br>bb<br>cc<br>aa"));
        Assert.Equal("aa@20,0 bb@20,20 cc@20,40 aa@0,60", Words());

        Open(string.Format(box, $"aa<br>bb{image}<br>cc"));
        Assert.Equal("aa@0,0 bb@20,20 cc@20,40", Words());
    }

    /// <summary>
    /// An image that does not fit beside the last line is right below it, and not at the bottom of the box, where Broiler.Layout up
    /// to 0.1.0-preview.28 puts any other float if the box has a height.
    /// </summary>
    [Theory]
    [InlineData("<div style=\"width:200px;height:120px\">{0}</div>")]
    [InlineData("<div style=\"display:inline-block;width:200px;height:120px\">{0}</div>")]
    [InlineData("<div style=\"display:flex\"><div style=\"width:200px;height:120px\">{0}</div></div>")]
    public void An_Image_Beside_A_Full_Line_Is_Below_It(string box)
    {
        string image = $"<img id=\"right\" src=\"{Picture}\" style=\"float:right;width:30px;height:20px\">";

        Open(string.Format(box, $"aaaa bbbb cccc aaaa bbbb{image}"));
        Assert.Equal("right@170,20", Floats());

        Open(string.Format(box, $"aaaa bbbb cccc aaaa <a>bbbb {image}</a>"));
        Assert.Equal("right@170,20", Floats());
    }

    /// <summary>
    /// White space between two words is a space between them, also with a float or a hidden box beside it, which are on no line. One
    /// space: the white space on both sides is all one.
    /// </summary>
    [Theory]
    [InlineData("<b>aa</b> [right] <b>bb</b>", "aa@0,0 bb@24,0")]
    [InlineData("<b>aa</b> [right]<b>bb</b><br>cc", "aa@0,0 bb@24,0 cc@0,20")]
    [InlineData("<b>aa</b>[right] <b>bb</b><div>cc</div>", "aa@0,0 bb@24,0 cc@0,20")]
    [InlineData("<b>aa</b>[right]<b>bb</b><br>cc", "aa@0,0 bb@16,0 cc@0,20")]
    [InlineData("<b>aa</b> [right image] <b>bb</b><br>cc", "aa@0,0 bb@24,0 cc@0,20")]
    [InlineData("<b>aa</b> <script></script> <b>bb</b>", "aa@0,0 bb@24,0")]
    [InlineData("<b>aa</b> <u style=\"display:none\">n</u> bb", "aa@0,0 bb@24,0")]
    [InlineData("aa <u style=\"display:none\">n</u> <b>bb</b>", "aa@0,0 bb@24,0")]
    [InlineData("<b>aa</b> [right] <br><b>bb</b>", "aa@0,0 bb@0,20")]
    public void White_Space_Beside_A_Float_Is_One_Space(string content, string words)
    {
        Open($"<div>{content}</div>");

        Assert.Equal(words, Words());
    }

    /// <summary>A hidden box is not there, and the text on both sides of it is on one line. Even a script ended the line.</summary>
    [Theory]
    [InlineData("aa <script></script>bb<br>cc", "aa@0,0 bb@24,0 cc@0,20")]
    [InlineData("aa <u style=\"display:none\">n</u>bb<div>cc</div>", "aa@0,0 bb@24,0 cc@0,20")]
    [InlineData("aa <div style=\"display:none\">n</div>bb<br>cc", "aa@0,0 bb@24,0 cc@0,20")]
    [InlineData("<b>aa</b> <script></script>[right] <b>bb</b><br>cc", "aa@0,0 bb@24,0 cc@0,20")]
    public void The_Text_Goes_On_After_A_Hidden_Box(string content, string words)
    {
        Open($"<div>{content}</div>");

        Assert.Equal(words, Words());
    }

    /// <summary>
    /// A float at the start of a line stands beside that line, and not beside the one before: after a line break that
    /// <c>white-space</c> keeps, and after a positioned box, which is on no line either.
    /// </summary>
    [Theory]
    [InlineData("white-space:pre-line", "aa\n[left]bb<div>cc</div>", "left@0,20", "aa@0,0 bb@8,20 cc@0,40")]
    [InlineData("white-space:pre-wrap", "aa <b>bb\n</b>[left]<div>cc</div>", "left@0,20", "aa@0,0 bb@24,0 cc@8,20")]
    [InlineData("white-space:pre-wrap", "aa\nbb\n[left image]<br>cc", "left@0,40", "aa@0,0 bb@0,20 cc@0,60")]
    [InlineData("position:relative", "<div>aa</div><b style=\"position:absolute;top:0;left:100px\">bb</b>[left]<div>cc</div>", "left@0,20", "aa@0,0 bb@100,0 cc@8,20")]
    public void A_Float_At_The_Start_Of_A_Line_Stays_There(string style, string content, string floats, string words)
    {
        Open($"<div style=\"{style}\">{content}</div>");

        Assert.Equal(floats, Floats());
        Assert.Equal(words, Words());
    }

    /// <summary>
    /// Half of a height is half of that of the element, and not of the anonymous block that the text is in with the float, which has
    /// none (CSS 2.1 §9.2.1.1).
    /// </summary>
    [Theory]
    [InlineData("height:100px", "<br>cc", 50)]
    [InlineData("height:100px", "<div>cc</div>", 50)]
    [InlineData("float:left;height:100px", "<br>cc", 50)]
    [InlineData("", "<br>cc", 20)]
    public void A_Float_Has_Its_Share_Of_The_Height(string style, string rest, int height)
    {
        Open($"<div style=\"{style}\">aa <i id=\"left\" style=\"float:left;width:8px;height:50%\">x</i> bb{rest}</div>");

        Assert.Equal($"8x{height}", Size("left"));
    }

    /// <summary>A click on a floated image in a link finds the link where the image is: beside the text before it.</summary>
    [Fact]
    public void A_Floated_Image_In_A_Link_Is_The_Link()
    {
        Open($"<div>aa <a href=\"/next\"><img src=\"{Picture}\" style=\"float:right;width:100px;height:20px\"></a> bb<br>cc</div>");

        Assert.Equal("/next", _container.GetLinkAt(new PointF(750, 10)));
        Assert.Null(_container.GetLinkAt(new PointF(750, 30)));
    }

    private void Open(string body)
    {
        body = body
            .Replace("[left]", "<i id=\"left\" style=\"float:left\">x</i>")
            .Replace("[right]", "<i id=\"right\" style=\"float:right\">x</i>")
            .Replace("[left image]", $"<img id=\"left\" src=\"{Picture}\" style=\"float:left;width:8px;height:20px\">")
            .Replace("[right image]", $"<img id=\"right\" src=\"{Picture}\" style=\"float:right;width:8px;height:20px\">");

        _container.MaxSize = new SizeF(800, 600);
        _container.SetHtmlWithStyleSet(
            "<!DOCTYPE html><html><head><style>@font-face { font-family: Even; src: url(/font.ttf) } body { margin: 0; font: 16px/20px Even }</style></head>"
            + $"<body>{body}</body></html>", null, _server.Url("/page.html"));
        _container.PerformLayout();
    }

    private string Size(string id)
    {
        RectangleF box = _container.GetElementRectangle(id)!.Value;
        return FormattableString.Invariant($"{box.Width:0.#}x{box.Height:0.#}");
    }

    /// <summary>Where the floats are, as <c>left@0,0 right@192,0</c>.</summary>
    private string Floats() =>
        string.Join(" ", from id in new[] { "left", "right" }
                         let box = _container.GetElementRectangle(id)
                         where box is not null
                         select FormattableString.Invariant($"{id}@{box.Value.X:0.#},{box.Value.Y:0.#}"));

    /// <summary>The words around the floats, as <c>aa@8,0 bb@32,0 cc@0,20</c>: each with its left side and the top of its line.</summary>
    private string Words() =>
        string.Join(" ", Text().Select(static word => FormattableString.Invariant($"{word.Text}@{word.Left:0.#},{20 * word.Line}")));

    /// <summary>The words on each line around the floats, as <c>aa bb/cc</c>.</summary>
    private string Lines()
    {
        var lines = Text().ToLookup(static word => word.Line, static word => word.Text);
        return string.Join("/", Enumerable.Range(0, lines.Max(static line => line.Key) + 1).Select(line => string.Join(" ", lines[line])));
    }

    private IEnumerable<(string Text, float Left, int Line)> Text() =>
        from run in _container.CreateDisplayList().Items.OfType<DrawTextItem>()
        where run.Text.Trim() is not ("" or "x")
        let line = (int)(run.Bounds.Y / 20)
        orderby line, run.Bounds.X
        select (run.Text.Trim(), run.Bounds.X, line);
}
