using System.Drawing;
using Broiler.Dom.Html;
using Broiler.HTML.Core.Entities;
using Broiler.HTML.Dom.Utils;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// What is copied from a page is its text, and not the letters that <c>font-variant</c> and <c>text-transform</c> show for that. They must not get into
/// a copy (CSS Text 3 §2.1).
/// </summary>
/// <remarks>
/// A text in small capitals was copied in capitals. In the HTML, all of its words that begin with a small letter were one, as the space between two
/// elements was missing there. The texts are those that Chromium 159 puts on the clipboard.
/// </remarks>
public sealed class CopiedTextTests
{
    [Theory]
    [InlineData("<p style=\"font-variant:small-caps\">Hello brave new World</p>", "Hello brave new World")]
    [InlineData("<p style=\"font-variant:all-small-caps\">Hello World</p>", "Hello World")]
    [InlineData("<p style=\"font-variant:small-caps;text-transform:capitalize\">hello wORLD</p>", "hello wORLD")]
    [InlineData("<p style=\"font-variant:small-caps;text-transform:lowercase\">HELLO World</p>", "HELLO World")]
    [InlineData("<p style=\"font-variant:small-caps\">One <b>Two</b> three<i>four</i></p>", "One Two threefour")]
    [InlineData("<p style=\"font-variant:small-caps\">Ab-cd, e1f (gh) &lt;i&gt;</p>", "Ab-cd, e1f (gh) <i>")]
    [InlineData("<p style=\"font-variant:small-caps;width:40px;overflow-wrap:break-word\">Helloworld again</p>", "Helloworld again")]
    [InlineData("<p style=\"font-variant:small-caps;writing-mode:vertical-rl\">Hello World</p>", "Hello World")]
    [InlineData("<p style=\"text-transform:uppercase\">Hello \n  big World</p>", "Hello big World")]
    [InlineData("<p style=\"text-transform:uppercase;width:40px;word-break:break-all\">Hello big World</p>", "Hello big World")]
    [InlineData("<p style=\"text-transform:uppercase;white-space:pre-wrap\">a  b\n  c</p>", "a  b\n  c")]
    [InlineData("<p dir=\"rtl\" style=\"text-transform:uppercase\">abc \u05d0\u05d1\u05d2 (def)</p>", "abc \u05d0\u05d1\u05d2 (def)")]
    [InlineData("<p style=\"text-transform:uppercase\">été straße&nbsp; x</p>", "été straße\u00a0 x")]
    [InlineData("<p><b>a</b> <i>b</i> c</p>", "a b c")]
    [InlineData("<p>Hello &amp; World</p>", "Hello & World")]
    // A part of it. The space before the last word was missing if an element ends or begins there.
    [InlineData("<p>read <a href=\"/x\">the docs</a> first please</p>", "the docs first", "the", "first")]
    [InlineData("<p>read <a href=\"/x\">the docs</a> first</p>", "read the", "read", "the")]
    [InlineData("<p>a <b>b</b> cccc</p>", "b cc", "b", "cccc", .5f)]
    [InlineData("<p>a<b> b </b>c</p>", "a b", "a", "b")]
    [InlineData("<p>a <b>b</b><i> <u> c</u></i></p>", "b c", "b", "c")]
    [InlineData("<p>a <b>b</b> \n c&nbsp;d</p>", "b c\u00a0d", "b", "c\u00a0d")]
    [InlineData("<p>a <span style=\"display:inline-block\">b</span> c</p>", "b c", "b", "c")]
    [InlineData("<p style=\"width:20px\">a <b>bbbb</b> cccc</p>", "bbbb cccc", "bbbb", "cccc")]
    [InlineData("<p style=\"text-transform:uppercase\">a <b>b</b> c</p>", "b c", "B", "C")]
    [InlineData("<p style=\"white-space:pre-wrap\">a <b>b</b>  c</p>", "b  c", "b", "c")]
    [InlineData("<p>a<b>b</b>c</p>", "abc", "a", "c")]
    [InlineData("<p>a <b>b</b> c</p>", "b", "b", "b")]
    [InlineData("<p>a <b>b</b> c</p>", "c", "c", "c")]
    public void It_Is_That_Of_The_Page(string page, string expected, string? from = null, string? to = null, float partOfLast = 1)
    {
        using var container = TiledPaint.Lay(page, 400, 300);
        if (from is null || to is null)
            container.HandleKeyDown(controlKey: true, aKeyCode: true, cKeyCode: false);
        else
            Select(container, PlaceOf(container, from), PlaceOf(container, to), partOfLast);

        Assert.Equal(expected, container.GetSelectedText()?.ReplaceLineEndings("\n"));

        string html = DomUtils.GenerateHtml(container.HtmlContainerInt.Root, HtmlGenerationStyle.Inline, onlySelected: true);
        Assert.Equal(expected, HtmlDocumentParser.ParseDocument(html).Document.Descendants().OfType<Broiler.Dom.DomElement>().Single(static element => element.LocalName == "p").TextContent);
    }

    private static void Select(HtmlContainer container, RectangleF first, RectangleF last, float partOfLast)
    {
        var end = new PointF(last.Left + last.Width * partOfLast - .5f, last.Top + 5);

        container.HandleMouseDown(new PointF(first.Left + .5f, first.Top + 5));
        container.HandleMouseMove(end, leftButton: true);
        container.HandleMouseUp(end);
    }

    private static RectangleF PlaceOf(HtmlContainer container, string text) =>
        container.CreateDisplayList().Items.OfType<DrawTextItem>().Single(item => item.Text.Trim(' ') == text).Bounds;
}
