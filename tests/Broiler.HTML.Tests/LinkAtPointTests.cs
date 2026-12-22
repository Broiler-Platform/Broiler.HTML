using System.Drawing;
using System.Reflection;
using System.Runtime.CompilerServices;
using Broiler.HTML.Image;
using Broiler.HTML.Orchestration;

namespace Broiler.HTML.Tests;

/// <summary>
/// The link at a point is the one drawn there: an absolutely positioned link outside the box it is in, and a
/// link with an <c>id</c>, are found; an <c>a</c> without an <c>href</c> is no link.
/// </summary>
/// <remarks>
/// <para>
/// The search went into a box only for a point inside the box, but an absolutely positioned link stands where
/// its containing block puts it: one placed 40px down beside a paragraph whose margin collapsed through the
/// body lay below the body's box, and a click on it found nothing. And Layout took any <c>a</c> with an
/// <c>id</c> for a named anchor, which no click follows (Broiler.Layout's <c>CssBox.IsClickable</c>).
/// </para>
/// <para>Chromium draws the link 40px down and follows a click there.</para>
/// </remarks>
public sealed class LinkAtPointTests
{
    private const string PageUrl = "https://example.test/page";

    private static string? LinkAt(string body, float x, float y)
    {
        using var container = new HtmlContainer
        {
            AvoidAsyncImagesLoading = true,
            AvoidImagesLateLoading = true,
            MaxSize = new SizeF(800, 600),
        };
        container.SetHtmlWithStyleSet("<!DOCTYPE html><html><body style=\"margin: 0\">" + body + "</body></html>", null, PageUrl);
        container.PerformLayout();
        return container.GetLinkAt(new PointF(x, y));
    }

    private const string Positioned = "position: absolute; left: 0; top: 40px; width: 80px; height: 30px; display: block";

    /// <summary>A link placed below the body's box by its <c>top</c> is found where it is drawn.</summary>
    [Fact]
    public void A_Positioned_Link_Outside_Its_Parent_Is_Found()
    {
        Assert.Equal("/next", LinkAt($"<a href=\"/next\" style=\"{Positioned}\">Next</a><p>text</p>", 20, 45));
    }

    /// <summary>A link with an <c>id</c> is a link.</summary>
    [Fact]
    public void A_Link_With_An_Id_Is_Found()
    {
        Assert.Equal("/next", LinkAt($"<a id=\"next\" href=\"/next\" style=\"{Positioned}\">Next</a>", 20, 45));
    }

    /// <summary>An <c>a</c> without an <c>href</c> is no link. It was one, with an empty target: the page's own URL.</summary>
    [Fact]
    public void An_A_Without_Href_Is_No_Link()
    {
        Assert.Null(LinkAt($"<a name=\"top\" style=\"{Positioned}\">Top</a>", 20, 45));
    }

    /// <summary>
    /// An open popover's link is found where the popover is drawn, in the middle of the viewport (a scripting host
    /// stamps the open one); a closed one's is not. The open one stood at the top-left corner, in the flow.
    /// </summary>
    [Fact]
    public void An_Open_Popovers_Link_Is_Found_In_The_Middle()
    {
        const string Link = "<a href=\"/menu\" style=\"display: block; width: 100px; height: 30px\">Menu</a>";

        Assert.Null(LinkAt($"<div popover>{Link}</div>", 400, 300));
        Assert.Equal("/menu", LinkAt($"<div popover data-broiler-state=\"popover-open\">{Link}</div>", 400, 300));
    }

    /// <summary>
    /// Controls, which pass before and after: no link where there is none, and none outside a box that clips
    /// what it holds -- a link there is hidden.
    /// </summary>
    [Fact]
    public void Control_No_Link_Where_None_Is_Drawn()
    {
        Assert.Null(LinkAt($"<a href=\"/next\" style=\"{Positioned}\">Next</a>", 200, 45));
        Assert.Null(LinkAt(
            "<div style=\"position: relative; overflow: hidden; width: 100px; height: 50px\">" +
            "<a href=\"/hidden\" style=\"position: absolute; left: 150px; top: 0; width: 80px; height: 30px; display: block\">Hidden</a></div>", 170, 10));
    }

    private const string Menu = "position: absolute; left: 10px; top: 30px; width: 80px; height: 40px; display: block";

    /// <summary>
    /// A click finds what the eye does: a link in a menu that hangs out of a box with <c>overflow: hidden</c>, unless that
    /// contains it, and of two links that lie over each other the upper one, wherever they stand in the document.
    /// </summary>
    [Theory]
    [InlineData("<div style=\"overflow: hidden; height: 20px\"><a href=\"/menu\" style=\"MENU\">x</a></div>", "/menu")]
    [InlineData("<div style=\"overflow: hidden; height: 20px; position: relative\"><a href=\"/menu\" style=\"MENU\">x</a></div>", null)]
    [InlineData("<div style=\"position: relative; z-index: 1\"><a href=\"/menu\" style=\"MENU\">x</a></div><a href=\"/page\" style=\"display: block; height: 100px\">x</a>", "/menu")]
    [InlineData("<a href=\"/page\" style=\"display: block; height: 100px\">x</a><a href=\"/menu\" style=\"MENU\">x</a>", "/menu")]
    [InlineData("<a href=\"/first\" style=\"MENU\">x</a><a href=\"/later\" style=\"MENU\">x</a>", "/later")]
    [InlineData("<a href=\"/first\" style=\"MENU; z-index: 5\">x</a><a href=\"/later\" style=\"MENU; z-index: 2\">x</a>", "/first")]
    [InlineData("<a href=\"/below\" style=\"MENU; z-index: -1\">x</a><a href=\"/page\" style=\"display: block; height: 100px\">x</a>", "/page")]
    [InlineData("<a href=\"/below\" style=\"MENU; z-index: -1\">x</a>", "/below")]
    [InlineData("<a href=\"/page\" style=\"display: block; height: 100px\">x</a><a href=\"/below\" style=\"MENU; z-index: -1\">x</a>", "/page")]
    [InlineData("<a href=\"/page\" style=\"display: block; height: 100px\">x</a><a href=\"/go\">x<span style=\"MENU; z-index: -1\"></span></a>", "/page")]
    [InlineData("<a href=\"/upper\" data-broiler-top-layer=2 style=\"MENU\">x</a><a href=\"/lower\" data-broiler-top-layer=1 style=\"MENU\">x</a>", "/upper")]
    [InlineData("<a href=\"/go\">x<span style=\"MENU; display: none\">x</span></a>", null)]
    [InlineData("<a href=\"/go\"><span style=\"MENU\"></span></a>", "/go")]
    [InlineData("<a href=\"/go\">x<span style=\"MENU; visibility: hidden\">tooltip</span></a>", null)]
    [InlineData("<a href=\"/go\">x<span style=\"MENU; visibility: hidden\"><b style=\"visibility: visible; display: block; height: 40px\">x</b></span></a>", "/go")]
    [InlineData("<a href=\"/go\">x<span style=\"MENU; height: 10px\"><b style=\"display: block; height: 40px\">x</b></span></a>", "/go")]
    [InlineData("<a href=\"/go\">x<span style=\"MENU; height: 10px; overflow: hidden\"><b style=\"display: block; height: 40px\">x</b></span></a>", null)]
    [InlineData("<a href=\"/go\" style=\"visibility: hidden\">x<span style=\"MENU; visibility: visible\">x</span></a>", "/go")]
    [InlineData("<div style=\"overflow: hidden; height: 20px; transform: translate(0)\"><div data-broiler-top-layer=1 style=\"MENU; position: fixed\"><a href=\"/dialog\" style=\"display: block; height: 40px\">x</a></div></div>", "/dialog")]
    [InlineData("<div style=\"overflow: hidden; height: 20px\"><a href=\"/page\" style=\"display: block; height: 100px\">x</a></div>", null)]
    [InlineData("<div style=\"overflow: hidden; height: 20px; padding: 20px\"><a href=\"/page\" style=\"display: block; height: 100px\">x</a></div>", "/page")]
    [InlineData("<div style=\"overflow: hidden; height: 0\"><a href=\"/closed\" style=\"display: block; height: 100px\">x</a></div>", null)]
    [InlineData("<div style=\"contain: paint; height: 20px\"><a href=\"/page\" style=\"display: block; height: 100px\">x</a></div>", null)]
    [InlineData("<a href=\"/first\" style=\"display: block; height: 100px\">x</a><a href=\"/later\" style=\"display: block; height: 100px; margin-top: -60px\">x</a>", "/later")]
    public void The_Upper_Link_Is_Found(string body, string? link)
    {
        Assert.Equal(link, LinkAt(body.Replace("MENU", Menu), 20, 50));
    }

    /// <summary>
    /// A page that has been replaced has no links, and the memory for its boxes can be used again, though it is still
    /// painted until the next page has been laid out.
    /// </summary>
    [Fact]
    public void A_Page_That_Is_Gone_Has_No_Links()
    {
        using var container = new HtmlContainer { AvoidAsyncImagesLoading = true, AvoidImagesLateLoading = true, MaxSize = new SizeF(800, 600) };
        var boxes = Show(container);

        container.SetHtmlWithStyleSet("<!DOCTYPE html><p>x</p>", null, PageUrl);
        GC.Collect();

        Assert.Null(container.GetLinkAt(new PointF(20, 50)));
        Assert.False(boxes.IsAlive);
        Assert.NotEmpty(container.CreateDisplayList().Items);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static WeakReference Show(HtmlContainer container)
        {
            container.SetHtmlWithStyleSet($"<!DOCTYPE html><body style=\"overflow: hidden\"><div style=\"overflow: hidden\"><a href=\"/menu\" style=\"{Menu}\">x</a><a href=\"/dialog\" data-broiler-top-layer=1 style=\"{Menu}\">x</a></div></body>", null, PageUrl);
            container.PerformLayout();
            Assert.Equal("/dialog", container.GetLinkAt(new PointF(20, 50)));
            return new WeakReference(typeof(HtmlContainerInt).GetProperty("Root", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!.GetValue(container.HtmlContainerInt));
        }
    }

    /// <summary>A header with a fixed position stays where it is when the page is scrolled, and so do its links.</summary>
    [Fact]
    public void Links_In_A_Fixed_Header_Stay_In_Place()
    {
        using var container = new HtmlContainer { AvoidAsyncImagesLoading = true, AvoidImagesLateLoading = true, MaxSize = new SizeF(800, 600) };
        container.SetHtmlWithStyleSet(
            "<!DOCTYPE html><html><body style=\"margin: 0\"><div style=\"position: fixed; top: 0; left: 0; width: 300px; height: 30px\">" +
            $"<a href=\"/home\" style=\"display: block; width: 80px; height: 30px\">x</a><a href=\"/menu\" style=\"{Menu}\">x</a></div>" +
            "<a href=\"/page\" style=\"display: block; margin-top: 400px; height: 2000px\">x</a></body></html>", null, PageUrl);
        container.PerformLayout();

        container.ScrollOffset = new PointF(0, -300);

        Assert.Equal("/home", container.GetLinkAt(new PointF(20, 10)));
        Assert.Equal("/menu", container.GetLinkAt(new PointF(20, 50)));
        Assert.Null(container.GetLinkAt(new PointF(200, 50)));
        Assert.Equal("/page", container.GetLinkAt(new PointF(200, 150)));
    }
}
