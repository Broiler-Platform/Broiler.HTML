using Broiler.Dom.Html;
using Broiler.HTML.Core.Entities;
using Broiler.HTML.Dom.Utils;
using Broiler.HTML.Image;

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
    public void It_Is_That_Of_The_Page(string page, string expected)
    {
        using var container = TiledPaint.Lay(page, 400, 300);
        container.HandleKeyDown(controlKey: true, aKeyCode: true, cKeyCode: false);

        Assert.Equal(expected, container.GetSelectedText()?.ReplaceLineEndings("\n"));

        string html = DomUtils.GenerateHtml(container.HtmlContainerInt.Root, HtmlGenerationStyle.Inline, onlySelected: true);
        Assert.Equal(expected, HtmlDocumentParser.ParseDocument(html).Document.Descendants().OfType<Broiler.Dom.DomElement>().Single(static element => element.LocalName == "p").TextContent);
    }
}
