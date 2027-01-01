using System.Drawing;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// The HTML that a part of a page is copied as has the styles that the page gives it, so that it looks the same where it is pasted. Chromium 159 writes
/// them in the same way.
/// </summary>
/// <remarks>
/// It had only the <c>style</c> attributes, and the class of an element says nothing where its style sheet is not. Some programs take all of the HTML, and
/// others just the fragment in it. So the outermost elements and texts of that also have what they get from around them.
/// </remarks>
public sealed class CopiedStyleTests
{
    /// <summary>All of a page is copied, and shown again from that.</summary>
    [Theory]
    [InlineData(".x { text-transform: uppercase }", "<p class=\"x\">Hello World</p>")]
    [InlineData(".x { text-transform: uppercase; color: #c00 }", "<div class=\"x\"><p>Hello <b>World</b></p></div>")]
    [InlineData(".x { font-variant: small-caps; font-size: 20px }", "<div class=\"x\"><p>One two</p><p>Three</p></div>")]
    [InlineData("p { color: green } #i { font-weight: bold } p > b { color: red; font-weight: normal } * { letter-spacing: 1px }", "<p id=\"i\">a <b>b</b> c</p>")]
    [InlineData(".a { font-size: 2em } .b { font-size: 150%; letter-spacing: .1em } i { font-size: .5em }", "<div class=\"a\"><p class=\"b\">a <i>b</i></p></div>")]
    [InlineData(":root { --c: #123456 } .x { color: var(--c); font-size: calc(10px + 1em) }", "<p>a <b class=\"x\">b</b> c</p>")]
    [InlineData(".x { color: red !important; font-size: 20px }", "<p class=\"x\" style=\"color: blue; font-weight: bold\">a</p>")]
    [InlineData(".x { color: red } .y { color: inherit; font: italic bold 20px/2 monospace }", "<div class=\"x\"><p class=\"y\">a</p></div>")]
    [InlineData("html { font-size: 10px } p { font-size: 1.6rem; margin: 2rem }", "<div><p>a</p><p>b <small>c</small></p></div>")]
    [InlineData("div { line-height: 2 } b { font-size: 40px }", "<div><p>a</p><p>b <b>c</b></p></div>")]
    [InlineData("body { color: green }", "<p><font color=\"red\" size=\"5\">a <b>b</b></font></p>")]
    [InlineData("ul { list-style: square } li { color: blue }", "<ul><li>a</li><li>b</li></ul>")]
    [InlineData("ul { list-style: none; padding: 0 }", "<ul><li>a</li><li>b</li></ul>")]
    [InlineData("td { color: blue; font-size: 20px } tr { font-style: italic }", "<table><tr><td>a</td><td>b <b>c</b></td></tr></table>")]
    [InlineData("h1 { color: blue }", "<h1>a <i>b</i></h1>")]
    [InlineData("i { color: red } div { font-size: 20px }", "<div>a <i>b<br>c<p>d</p>e</i> f</div>")]
    [InlineData("p::before { content: 'x'; color: red }", "<p>a <b>b</b></p>")]
    [InlineData("@media print { p { color: red } } @media screen { p { color: blue } }", "<p>a</p>")]
    [InlineData("", "<p>a <b>b</b> <code>c</code></p>")]
    public void It_Looks_The_Same_Where_It_Is_Pasted(string style, string page)
    {
        using var container = TiledPaint.Lay($"<style>{style}</style>{page}", 400, 300);
        var (shown, placed) = (Looks(container, withPlaces: false), Looks(container, withPlaces: true));

        string html = CopyAll(container);
        using var fragment = TiledPaint.Lay(FragmentOf(html), 400, 300);
        using var whole = new HtmlContainer { MaxSize = container.MaxSize };
        whole.SetHtmlWithStyleSet($"<!DOCTYPE html>{html}");
        whole.PerformLayout();

        Assert.Equal(shown, Looks(fragment, withPlaces: false));
        Assert.Equal(placed, Looks(whole, withPlaces: true));
    }

    /// <summary>What has no style in the page is copied as it was, and the others with what the page says.</summary>
    [Theory]
    [InlineData("", "<p>a <b>b</b></p>", "a <b>b</b>")]
    [InlineData("", "<p class=\"x\">a</p><p style=\"margin: 0\">b</p>", "<p class=\"x\">a</p><p style=\"margin: 0;\">b</p>")]
    [InlineData("i { color: red }", "<p style=\"mso-list: l0; margin: 0; font: bold 12px Arial\">a</p>", "<p style=\"mso-list: l0; margin: 0; font: bold 12px Arial;\">a</p>")]
    [InlineData(".x { text-transform: uppercase }", "<p class=\"x\">a</p>", "<p class=\"x\" style=\"text-transform: uppercase;\">a</p>")]
    [InlineData("p { color: #c00 }", "<p>a <b>b</b> c</p>", "<span style=\"color: #c00;\">a </span><b style=\"color: #c00;\">b</b><span style=\"color: #c00;\"> c</span>")]
    [InlineData("p { text-decoration: underline }", "<p>a <b>b</b></p>", "<span style=\"text-decoration: underline;\">a </span><b style=\"text-decoration: underline;\">b</b>")]
    [InlineData("p { text-decoration: none }", "<p>a <b>b</b></p>", "a <b>b</b>")]
    // A shorthand is there, and what differs from it. A list style has to be looked at on its own, and so have the sides of a flow.
    [InlineData(".x { margin: 1px 2px; border: 2px solid red; background: yellow }", "<p class=\"x\">a</p>", "<p class=\"x\" style=\"margin: 1px 2px; border: 2px solid red; background: yellow;\">a</p>")]
    [InlineData(".x { margin-top: 2px !important } .y { margin: 1px }", "<p class=\"x y\">a</p>", "<p class=\"x y\" style=\"margin: 1px; margin-top: 2px;\">a</p>")]
    [InlineData(".x { margin: 1px !important }", "<p class=\"x\" style=\"margin: 0; mso-list: l0\">a</p>", "<p class=\"x\" style=\"margin: 1px; mso-list: l0;\">a</p>")]
    [InlineData("ul { list-style: none; margin-inline: 1px 2px }", "<ul><li>a</li></ul><p>b</p>", "<ul style=\"list-style: none; margin-left: 1px; margin-right: 2px;\"><li>a</li></ul><p>b</p>")]
    [InlineData("ul { list-style: square }", "<ul><li>a</li><li>b</li></ul>", "<li style=\"list-style-type: square;\">a</li><li style=\"list-style-type: square;\">b</li>")]
    // What goes by something that is not copied is in pixels.
    [InlineData("html { font-size: 10px } p { margin: 2rem; text-indent: calc(1rem + 1px) } b { font-size: 2rem; content: '1rem' }", "<p>a <b>b</b></p><p>c</p>",
        "<p style=\"margin: 20px; text-indent: calc(10px + 1px); font-size: 10px;\">a <b style=\"font-size: 20px; content: &#39;1rem&#39;;\">b</b></p><p style=\"margin: 20px; text-indent: calc(10px + 1px); font-size: 10px;\">c</p>")]
    [InlineData("div { font-size: 2em } p { font-size: 50% }", "<div><p>a</p><h1>b</h1></div>", "<p style=\"font-size: 16px;\">a</p><h1 style=\"font-size: 64px;\">b</h1>")]
    // A colour for light text goes with it, and so does one that marks a text.
    [InlineData("body { background: #111; color: #eee }", "<p>a</p><p>b</p>", "<p style=\"color: #eee; background-color: #111111;\">a</p><p style=\"color: #eee; background-color: #111111;\">b</p>")]
    [InlineData("body { background: #fafafa; color: #222 }", "<p>a</p><p>b</p>", "<p style=\"color: #222;\">a</p><p style=\"color: #222;\">b</p>")]
    [InlineData("i { background: rgba(255, 0, 0, .2) }", "<p><i>a <b>b</b></i></p>", "<span style=\"font-style: italic; background-color: #ffcccc;\">a </span><b style=\"font-style: italic; background-color: #ffcccc;\">b</b>")]
    // An element that is broken is in several parts.
    [InlineData("i { color: red }", "<p>a <i>b<br>c</i></p>", "a <i style=\"color: red;\">b</i><br/><i style=\"color: red;\">c</i>")]
    // A link, a button and a table are copied with what is in them.
    [InlineData("p { font-style: italic }", "<p><a href=\"/x\">a <b>b</b></a></p>", "<a href=\"/x\" style=\"font-style: italic;\">a <b>b</b></a>")]
    [InlineData("a { color: lime }", "<p>a <a href=\"/x\">b</a></p>", "a <a href=\"/x\" style=\"color: lime;\">b</a>")]
    [InlineData("button { color: lime }", "<button>a <b>b</b></button>", "<button style=\"color: lime;\">a <b>b</b></button>")]
    [InlineData("td { padding: 1px }", "<table><tr><td>a</td><td>b</td></tr></table>", "<table><tbody><tr><td style=\"padding: 1px;\">a</td><td style=\"padding: 1px;\">b</td></tr></tbody></table>")]
    public void It_Has_What_The_Page_Says(string style, string page, string expected)
    {
        using var container = TiledPaint.Lay($"<style>{style}</style>{page}", 400, 300);

        Assert.Equal(expected, FragmentOf(CopyAll(container)));
    }

    /// <summary>The elements that are in the copy around the fragment have their own styles, too.</summary>
    [Theory]
    [InlineData("three", "four", "<p class=\"y\" style=\"font-size: 20px;\"><!--StartFragment--><span style=\"color: red; font-size: 20px;\">three </span><b style=\"color: red; font-size: 20px;\">four</b><!--EndFragment--></p>")]
    [InlineData("two", "three", "<!--StartFragment--><p class=\"x\" style=\"text-transform: uppercase; color: red;\">two</p><p class=\"y\" style=\"font-size: 20px; color: red;\">three</p><!--EndFragment-->")]
    public void A_Part_Of_The_Page_Has_Them(string from, string to, string expected)
    {
        using var container = TiledPaint.Lay(
            "<style>div { color: red } .x { text-transform: uppercase } .y { font-size: 20px }</style><div><p class=\"x\">one two</p><p class=\"y\">three <b>four</b></p></div>", 400, 300);
        var (first, last) = (PlaceOf(container, from), PlaceOf(container, to));

        container.HandleMouseDown(new PointF(first.Left + 1, first.Top + 5));
        container.HandleMouseMove(new PointF(last.Right - 1, last.Top + 5), leftButton: true);
        container.HandleMouseUp(new PointF(last.Right - 1, last.Top + 5));

        Assert.Equal($"<html><body style=\"margin: 0;\"><div style=\"color: red;\">{expected}</div></body></html>", container.HtmlContainerInt.GetSelectedHtml());
    }

    /// <summary>Another page may read what is pasted into it, and the links that the user has visited are not its business.</summary>
    [Fact]
    public void It_Does_Not_Say_Which_Links_Have_Been_Visited()
    {
        const string Page = "<!DOCTYPE html><style>a:link { color: blue } a:visited { color: purple }</style><p>a <a href=\"https://a.test/\">b <i>c</i></a></p>";
        string[] copies = [.. new[] { true, false }.Select(static isVisited =>
        {
            using var container = new HtmlContainer { MaxSize = new SizeF(400, 300), VisitedLinkPredicate = _ => isVisited };
            container.SetHtmlWithStyleSet(Page);
            container.PerformLayout();
            Assert.Equal(isVisited, container.CreateDisplayList().Items.OfType<DrawTextItem>().Any(static text => text.Color.ToString() == "#FF800080"));
            return CopyAll(container);
        })];

        Assert.Contains("<a href=\"https://a.test/\" style=\"color: blue;\">b <i>c</i></a>", copies[0]);
        Assert.Equal(copies[1], copies[0]);
    }

    /// <summary>The HTML that a page is written as keeps its style sheets, and the elements need no more than they have.</summary>
    [Fact]
    public void All_Of_A_Page_Is_Written_Without_Them()
    {
        using var container = TiledPaint.Lay("<style>p { color: red }</style><p class=\"x\">a</p>", 400, 300);

        Assert.Contains("<p class=\"x\">a</p>", container.GetHtml());
    }

    private static string CopyAll(HtmlContainer container)
    {
        container.HandleKeyDown(controlKey: true, aKeyCode: true, cKeyCode: false);
        return Assert.IsType<string>(container.HtmlContainerInt.GetSelectedHtml());
    }

    private static string FragmentOf(string html)
    {
        const string Start = "<!--StartFragment-->";
        return html[(html.IndexOf(Start, StringComparison.Ordinal) + Start.Length)..html.IndexOf("<!--EndFragment-->", StringComparison.Ordinal)];
    }

    private static RectangleF PlaceOf(HtmlContainer container, string text) =>
        container.CreateDisplayList().Items.OfType<DrawTextItem>().Single(item => item.Text.Trim().Equals(text, StringComparison.OrdinalIgnoreCase)).Bounds;

    /// <summary>The texts with their font, as it is seen in the size of each, and their colour.</summary>
    private static List<string> Looks(HtmlContainer container, bool withPlaces) =>
        [.. container.CreateDisplayList().Items.OfType<DrawTextItem>().Where(static text => text.Text.Trim().Length > 0)
            .Select(text => $"{text.Text.Trim()} {text.FontFamily} {text.Bounds.Width:0.0}x{text.Bounds.Height:0.0} {text.Color}{(withPlaces ? $" at {text.Bounds.X:0.0} {text.Bounds.Y:0.0}" : "")}")];
}
