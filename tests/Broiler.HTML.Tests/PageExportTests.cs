using System.Drawing;
using Broiler.Dom.Html;
using Broiler.HTML.Core.Entities;
using Broiler.HTML.Image;

namespace Broiler.HTML.Tests;

/// <summary>
/// The HTML that a page is written as (<see cref="HtmlContainer.GetHtml"/>) is the page, with the text of what is hidden, and without what the renderer has
/// put into its boxes. A host makes the page that it prints of it, and the controls that it lays over the fields.
/// </summary>
/// <remarks>
/// Only what is seen is made into words, and only words were written. So the options of a drop-down had no text, and a page had lost its style sheets.
/// The value of a field was in there twice, the second time as a text behind the field.
/// </remarks>
public sealed class PageExportTests
{
    /// <summary>A picture of one pixel.</summary>
    private const string Dot = "data:image/gif;base64,R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7";

    [Theory]
    [InlineData("<title>a &amp; b</title><p>x</p>")]
    [InlineData("<style>p > b { font-family: 'A', \"B\" } i::before { content: '<' }</style><p>x</p>")]
    [InlineData("<script>if (a < b && c > d) f('<' + '/p>')</script><p>x</p>")]
    [InlineData("<noscript><p title=\"a > b\">x</p></noscript>")]
    [InlineData("<select><optgroup label=\"G\"><option>One &lt;b&gt;</option></optgroup><option label=\"L\">Two</option><option value=\"3\" selected=\"\">Three</option></select>")]
    [InlineData("<select multiple=\"\"><option>One</option><option hidden=\"\">Two</option></select>")]
    [InlineData("<p hidden=\"\">a <b>b</b> c</p><p style=\"display:none\">d</p><textarea hidden=\"\">e</textarea><button hidden=\"\">f</button>")]
    [InlineData("<progress max=\"2\">half</progress><canvas>no <b>canvas</b></canvas><video>no video</video>")]
    [InlineData("<svg><title>t</title><text>s</text></svg>")]
    [InlineData("<svg><style>a &gt; b { fill: red } &lt;img src=x onerror=f()&gt;</style></svg>")]
    [InlineData("<b>a</b> <i>b</i> <u>c</u>&nbsp;<s>d</s>")]
    [InlineData("<p style=\"font-variant:small-caps\">One <b>Two</b></p><p style=\"font-variant:all-small-caps\">Three</p><xmp style=\"font-variant:small-caps\">a &amp; b</xmp>")]
    [InlineData("<p style=\"text-transform:uppercase\">one stra&szlig;e</p><p style=\"text-transform:capitalize\">two</p><p>a  b</p>")]
    [InlineData("<style>p::before { content: 'X' } p::after { content: url(" + Dot + ") 'Y' }</style><p>a</p><p hidden=\"\">b</p>")]
    [InlineData("<style>i::before { content: counter(c) open-quote; position: absolute }</style><p>a<i>b</i></p>")]
    [InlineData("<p><input value=\"shown\">a<input type=\"password\" value=\"secret\">b<input type=\"date\" value=\"2026-12-29\">c<input type=\"submit\" value=\"Go\"></p>")]
    [InlineData("<p><input type=\"hidden\" value=\"1\">a<input hidden=\"\" value=\"secret\">b<input type=\"button\" hidden=\"\" value=\"Go\">c</p>")]
    [InlineData("<p>a<br>b<img alt=\"words\">c<img alt=\"words\" hidden=\"\">d<img src=\"" + Dot + "\">e</p>")]
    [InlineData("<details open=\"\"><summary>one</summary>two</details><details><summary><h3>three</h3></summary>four</details>")]
    [InlineData("<details><summary><button>one</button></summary>two</details><details><summary><svg width=\"9\" height=\"9\"></svg>three</summary></details>")]
    [InlineData("<style>summary { list-style-type: '+ ' }</style><details><summary>one</summary>two</details><details><summary><button>three</button></summary></details>")]
    [InlineData("<style>summary::marker { content: '+ ' }</style><details><summary>one</summary>two</details>")]
    [InlineData("<style>summary { list-style-position: outside }</style><details><summary>one</summary>two</details>")]
    [InlineData("<p>&amp;lt;b&amp;gt; &amp;copy;</p><pre>if (a &amp;lt; b)</pre><textarea>&amp;lt;</textarea><button>&amp;lt;</button><input value=\"&amp;lt;\">")]
    [InlineData("<p style=\"word-break:break-all\">a &amp;lt; b</p><p style=\"white-space:pre-wrap\">a  &amp;lt; b</p><xmp>&lt;</xmp>")]
    [InlineData("<ol style=\"list-style-position:inside\"><li>one</li><li><p>two</p></li><li>three<p>four</p></li></ol><ul style=\"list-style:'&lt; ' inside\"><li>five</li><li></li></ul>")]
    [InlineData("<style>summary { list-style-type: disc }</style><details><summary>one<ul><li>two</li></ul></summary>three</details>")]
    public void It_Is_The_Page(string page)
    {
        using var container = TiledPaint.Lay(page, 400, 300);

        Assert.Equal(Normal($"<body style=\"margin:0\">{page}</body>"), Normal(container.GetHtml(HtmlGenerationStyle.None)));
    }

    /// <summary>The page that is made of it looks the same.</summary>
    [Fact]
    public void A_Page_That_Is_Made_Of_It_Is_The_Same()
    {
        using var container = TiledPaint.Lay(
            "<style>div > p { font: 20px Arial } p::before { content: 'before ' } .no { display: none }</style>" +
            "<div><p><b>one</b> <i>two</i></p><p class=\"no\">three</p><input value=\"four\"><input class=\"no\" value=\"five\"></div>" +
            "<details open><summary>six</summary>seven</details><details><summary><button>eight</button></summary>nine</details>" +
            "<ol style=\"list-style-position:inside\"><li>&amp;lt;ten&amp;gt;</li></ol>", 400, 300);
        using var copy = TiledPaint.Lay(container.GetHtml(), 400, 300);

        var words = Words(container);
        Assert.Equal(["before", "one", "two", "four", "\u25BC", "six", "seven", "\u25BA", "eight", "1.", "&lt;ten&gt;"], words.Select(static word => word.Text.Trim()).Where(static word => word.Length > 0));
        Assert.Equal(words, Words(copy));
    }

    /// <summary>The marker of a <c>summary</c> is up to the page there as well, also if the built-in sheet is in the header of the HTML.</summary>
    [Theory]
    [InlineData("summary { list-style: none }")]
    [InlineData("summary { display: flex }")]
    [InlineData("summary { list-style-type: '+ ' }")]
    [InlineData("summary { list-style-type: disc }")]
    public void A_Summary_Has_The_Same_Marker(string style)
    {
        using var container = TiledPaint.Lay($"<style>{style}</style><details><summary>one</summary>two</details><details open><summary>three</summary>four</details>", 400, 300);

        foreach (var kind in Enum.GetValues<HtmlGenerationStyle>())
        {
            using var copy = TiledPaint.Lay(container.GetHtml(kind), 400, 300);
            Assert.Equal(Words(container), Words(copy));
        }
    }

    /// <summary>
    /// The text in it is that of the page, and not as it is shown. It had the capitals that small letters are shown as, and so they were large ones in
    /// a page that was made of it.
    /// </summary>
    [Theory]
    [InlineData("font-variant: small-caps")]
    [InlineData("font-variant: all-small-caps")]
    [InlineData("font-variant: small-caps; text-transform: capitalize")]
    [InlineData("text-transform: uppercase")]
    [InlineData("text-transform: lowercase")]
    [InlineData("text-transform: full-width")]
    public void Letters_Are_Shown_As_In_The_Page(string style)
    {
        using var container = TiledPaint.Lay($"<p style=\"{style}\">One <b>two</b> straße</p>", 400, 300);
        using var copy = TiledPaint.Lay(container.GetHtml(), 400, 300);

        Assert.Equal(Words(container), Words(copy));
    }

    private static List<(string Text, RectangleF Bounds)> Words(HtmlContainer container) =>
        [.. container.CreateDisplayList().Items.OfType<Broiler.Layout.IR.DrawTextItem>().Select(static item => (item.Text, item.Bounds))];

    /// <summary>A page as the parser reads it.</summary>
    private static string Normal(string html) => HtmlSerializer.Serialize(HtmlDocumentParser.ParseDocument(html).Document.DocumentElement!);
}
