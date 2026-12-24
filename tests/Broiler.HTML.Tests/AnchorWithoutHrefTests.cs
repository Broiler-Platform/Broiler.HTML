using System.Drawing;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// An <c>&lt;a&gt;</c> looks like a link only if it is one, with an <c>href</c>. Without that it is the target of a link, or
/// nothing yet, and text like any other (HTML Standard §15.3.4, Phrasing content).
/// </summary>
/// <remarks>
/// All were blue and underlined. Old pages have their headings in <c>&lt;a name="…"&gt;</c>, and on a dark page these were
/// hard to read. Measured in Chromium, but for the blue, which is another one there.
/// </remarks>
public sealed class AnchorWithoutHrefTests
{
    private const string Red = "<body style=\"color: #cc0000\">";

    [Theory]
    [InlineData(Red + "<a>marker</a>")]
    [InlineData(Red + "<a name=\"news\">marker</a>")]
    [InlineData(Red + "<a id=\"news\">marker</a>")]
    [InlineData(Red + "<a name=\"news\"><h3>marker</h3></a>")]
    [InlineData(Red + "<a onclick=\"open()\" data-href=\"/new\">marker</a>")]
    [InlineData("<body text=\"#cc0000\" link=\"#00ff00\"><a name=\"news\">marker</a>")]
    [InlineData("<style>:link { color: lime }</style>" + Red + "<a name=\"news\">marker</a>")]
    public void It_Is_Text_Like_Any_Other(string page) => Assert.Equal(("cc0000", false), Marker(page));

    [Theory]
    [InlineData("<a href=\"/new\">marker</a>")]
    [InlineData("<a href=\"\">marker</a>")]
    [InlineData("<a href>marker</a>")]
    [InlineData("<a name=\"news\" href=\"/new\">marker</a>")]
    [InlineData("<a href=\"/seen\">marker</a>")]
    public void With_One_It_Is_A_Link(string link) => Assert.Equal(("0055bb", true), Marker(Red + link));

    [Theory]
    [InlineData("a { color: lime }", "00ff00", false)]
    [InlineData("a { text-decoration: underline }", "cc0000", true)]
    public void The_Page_Can_Make_It_Look_Like_One(string css, string color, bool isUnderlined) =>
        Assert.Equal((color, isUnderlined), Marker($"<style>{css}</style>{Red}<a name=\"news\">marker</a>"));

    /// <summary>The colour of the word "marker" on a page, and whether there is a line under it. <c>/seen</c> is a visited link.</summary>
    private static (string Color, bool IsUnderlined) Marker(string page)
    {
        using var container = TestContent.Container();
        container.VisitedLinkPredicate = static url => url.AbsolutePath == "/seen";
        container.MaxSize = new SizeF(300, 200);
        Assert.Empty(TestContent.Render(container, "<!DOCTYPE html>" + page, "https://example.test/"));

        var items = container.CreateDisplayList().Items;
        var color = items.OfType<DrawTextItem>().Single(static text => text.Text.Trim() == "marker").Color;
        return ($"{color.R:x2}{color.G:x2}{color.B:x2}", items.OfType<DrawLineItem>().Any());
    }
}
