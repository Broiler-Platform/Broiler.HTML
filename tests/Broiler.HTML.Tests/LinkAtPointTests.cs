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

    /// <summary>
    /// A link that a block or a line break in it breaks leads from all of its parts, and from the whole row of the block. What
    /// comes after it does not.
    /// </summary>
    [Theory]
    [InlineData("<a href=\"/1\">LINE<br>LINE</a>LINE", 2)]
    [InlineData("<a href=\"/1\"><b>LINE<br>LINE</b>LINE</a>", 3)]
    [InlineData("<a href=\"/1\">LINEBLOCKLINE</a><br>LINE", 3)]
    [InlineData("<a href=\"/1\"><b>LINEBLOCKLINE</b></a><br>LINE", 3)]
    [InlineData("<a href=\"/1\">BLOCK</a>LINE", 1)]
    [InlineData("<a href=\"/1\">BLOCK</a><a href=\"/2\">BLOCK</a>LINE", 1)]
    [InlineData("<b><a href=\"/1\">LINEBLOCK</a></b>LINE", 2)]
    public void A_Broken_Link_Leads_From_All_Of_Its_Parts(string body, int lines)
    {
        body = $"<div style=\"width:90px;font-size:0\">{body.Replace("LINE", "<i style=\"display:inline-block;width:60px;height:20px\"></i>").Replace("BLOCK", "<div style=\"width:60px;height:20px\"></div>")}</div>";

        for (int line = 0; line < lines; line++)
            Assert.Equal("/1", LinkAt(body, 5, (line * 20) + 10));
        Assert.NotEqual("/1", LinkAt(body, 5, (lines * 20) + 10));
        Assert.Equal(body.Contains("<a href=\"/1\"><div") ? "/1" : null, LinkAt(body, 80, 10));
    }

    /// <summary>It is listed with each of these parts, and with nothing else.</summary>
    [Theory]
    [InlineData("<a href=\"/1\">text<div>block</div>text</a>", 3)]
    [InlineData("<a href=\"/1\"><div>block</div>text</a>", 2)]
    [InlineData("<a href=\"/1\"><div>block</div></a>text", 1)]
    public void A_Broken_Link_Is_Listed_With_Its_Parts(string body, int parts)
    {
        using var container = TiledPaint.Lay(body, 200, 100);

        var links = container.GetLinks();
        Assert.Equal(parts, links.Count);
        Assert.All(links, static link => Assert.True(link.Rectangle is { Width: > 0, Height: > 0 }, $"{link.Rectangle} is empty."));
    }

    /// <summary>
    /// It is found by its <c>id</c> where the first of its parts is that has something in it, and not before the block, on a line
    /// without anything.
    /// </summary>
    [Theory]
    [InlineData("<a id=\"x\" href=\"/1\"><div style=\"height:30px\"></div>text</a>", 0, 200, 30)]
    [InlineData("<a id=\"x\" href=\"/1\" style=\"position:relative\"><div style=\"height:30px\"></div>text</a>", 0, 200, 30)]
    [InlineData("<div style=\"height:9px\"></div><a id=\"x\"><b><div style=\"height:30px\"></div></b></a>text", 9, 200, 30)]
    [InlineData("<div style=\"height:80px\"><a id=\"x\" style=\"border-left:3px solid\"><div style=\"height:50%\"></div></a>text</div>", 0, 0, 0)]
    [InlineData("<a><b id=\"x\" style=\"display:none\">hidden</b><div>text</div>text</a>", 0, 0, 0)]
    public void A_Broken_Element_Is_Found_Where_Its_Content_Is(string body, int top, int width, int height)
    {
        using var container = TiledPaint.Lay(body, 200, 100);

        var place = Assert.NotNull(container.GetElementRectangle("x"));
        Assert.Equal((top, width, height), ((int)place.Y, (int)place.Width, (int)place.Height));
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
    [InlineData("<a href=\"/page\" style=\"display: block; height: 100px\">x</a><a href=\"/menu\" style=\"MENU; clip-path: inset(0 0 60% 0)\">x</a>", "/page")]
    [InlineData("<a href=\"/page\" style=\"display: block; height: 100px\">x</a><a href=\"/menu\" style=\"MENU; clip-path: inset(0 0 20% 0)\">x</a>", "/menu")]
    [InlineData("<div style=\"clip-path: polygon(0 0, 100% 0, 0 30%)\"><a href=\"/menu\" style=\"display: block; height: 100px\">x</a></div>", null)]
    [InlineData("<a href=\"/first\" style=\"display: block; height: 100px\">x</a><a href=\"/later\" style=\"display: block; height: 100px; margin-top: -60px\">x</a>", "/later")]
    public void The_Upper_Link_Is_Found(string body, string? link)
    {
        Assert.Equal(link, LinkAt(body.Replace("MENU", Menu), 20, 50));
    }

    private const string OnTop = "position:absolute;left:0;top:0;width:200px;height:60px;";

    /// <summary>What covers a link takes the click. It went to the link behind it, as on the empty part of a menu.</summary>
    /// <param name="cover">What lies on the link, which is 200px wide and 60px high.</param>
    [Theory]
    [InlineData("<div style=\"ON-TOP background:#fff\"></div>")]
    [InlineData("<div style=\"ON-TOP background:rgba(0,0,0,.3)\"></div>")]
    [InlineData("<div style=\"ON-TOP background:linear-gradient(transparent,#000)\"></div>")]
    [InlineData("<div style=\"ON-TOP background:#fff;transform:scale(.5)\"></div>")]
    [InlineData("<div style=\"ON-TOP background:#fff;clip-path:inset(0 50px)\"></div>")]
    [InlineData("<div style=\"ON-TOP background:#fff;border-radius:30px\"></div>")]
    [InlineData("<div style=\"position:relative;top:-60px;height:60px;background:#fff\"></div>")]
    [InlineData("<div style=\"ON-TOP\"><div style=\"height:60px;background:#fff\"></div></div>")]
    [InlineData("<div style=\"ON-TOP visibility:hidden\"><div style=\"height:60px;background:#fff;visibility:visible\"></div></div>")]
    [InlineData("<div style=\"ON-TOP background:#fff\"><a href=\"/menu\">x</a></div>")]
    [InlineData("<img src=\"PICTURE\" style=\"ON-TOP\">")]
    [InlineData("<div style=\"ON-TOP\"><img src=\"PICTURE\" width=\"200\" height=\"60\"></div>")]
    [InlineData("<svg style=\"ON-TOP\"><rect width=\"9\" height=\"9\"/></svg>")]
    [InlineData("<canvas style=\"ON-TOP\"></canvas>")]
    public void A_Covered_Link_Is_Not_Found(string cover) => Assert.Null(LinkBehind(cover, 100, 30));

    /// <summary>It is found where the other box ends, and through one that lets the mouse through or cannot be seen.</summary>
    [Theory]
    [InlineData("<div style=\"ON-TOP background:#fff;pointer-events:none\"></div>")]
    [InlineData("<div style=\"ON-TOP background:#fff;visibility:hidden\"></div>")]
    [InlineData("<div style=\"ON-TOP background:#fff;z-index:-1\"></div>")]
    [InlineData("<div style=\"ON-TOP background:#fff;border-radius:30px\"></div>", 2, 2)]
    [InlineData("<div style=\"ON-TOP background:#fff;transform:scale(.5)\"></div>", 20)]
    [InlineData("<div style=\"ON-TOP background:#fff;clip-path:inset(0 50px)\"></div>", 20)]
    [InlineData("<div style=\"ON-TOP width:50px;overflow:hidden\"><div style=\"width:200px;height:60px;background:#fff\"></div></div>")]

    // Browsers do not find it in these. But it can be seen, and nobody would know why it cannot be clicked.
    [InlineData("<div style=\"ON-TOP\"></div>")]
    [InlineData("<div style=\"ON-TOP\">text</div>")]
    [InlineData("<div style=\"ON-TOP\"><img src=\"PICTURE\" width=\"50\" height=\"60\"></div>")]
    [InlineData("<div style=\"ON-TOP background:#fff;opacity:0\"></div>")]
    public void A_Link_That_Can_Be_Seen_Is_Found(string other, float x = 100, float y = 30) => Assert.Equal("/page", LinkBehind(other, x, y));

    private static string? LinkBehind(string cover, float x, float y)
    {
        cover = cover.Replace("ON-TOP", OnTop).Replace("PICTURE", TestContent.Picture());
        return LinkAt($"<div style=\"position:relative\"><a href=\"/page\" style=\"display:block;width:200px;height:60px\">x</a>{cover}</div>", x, y);
    }

    /// <summary>What floats lies over the blocks beside it. Their boxes reach behind it, and only their text goes around it.</summary>
    [Theory]
    [InlineData("FLOATBLOCK", 20, null)]
    [InlineData("FLOATBLOCK", 100, "/page")]
    [InlineData("<p style=\"margin:0;height:5px\">FLOAT</p>BLOCK", 20, null)]
    [InlineData("<a href=\"/float\">FLOAT</a>BLOCK", 20, "/float")]
    [InlineData("<a href=\"/around\" style=\"display:block\">FLOATx</a>", 20, "/around")]
    [InlineData("<div style=\"float:left;width:80px\">FLOAT<a href=\"/column\" style=\"display:block;height:60px\">x</a></div>BLOCK", 20, null)]
    [InlineData("<div style=\"float:left;width:80px\">FLOAT<a href=\"/column\" style=\"display:block;height:60px\">x</a></div>BLOCK", 60, "/column")]

    // Through something clear it is found, as above.
    [InlineData("<div style=\"float:left;width:80px;height:40px\"></div>BLOCK", 20, "/page")]
    public void What_Floats_Is_On_Top(string body, float x, string? link)
    {
        body = body.Replace("FLOAT", $"<img src=\"{TestContent.Picture()}\" width=\"50\" height=\"40\" style=\"float:left\">")
            .Replace("BLOCK", "<a href=\"/page\" style=\"display:block;height:60px\">x</a>");

        Assert.Equal(link, LinkAt(body, x, 20));
    }

    /// <summary>
    /// A link in a box that a transform has moved, as scripts do with menus, is where it shows, and not where the box was
    /// before. What clips it from outside the box stays in its place.
    /// </summary>
    [Theory]
    [InlineData("translate(0, 40px)", "", 20, 50, "/first")]
    [InlineData("translate(0, 40px)", "", 20, 90, "/second")]
    [InlineData("translate(0, 40px)", "", 20, 10, null)]
    [InlineData("translateY(100%)", "", 20, 90, "/first")]
    [InlineData("scale(2)", "transform-origin: 0 0", 150, 70, "/first")]
    [InlineData("rotate(90deg)", "transform-origin: 40px 40px", 60, 20, "/first")]
    [InlineData("scale(0)", "", 40, 40, null)]
    [InlineData("translate(0, 40px)", "overflow: hidden; height: 60px", 20, 90, "/second")]
    [InlineData("translate(0, 40px)", "overflow: hidden; height: 60px", 20, 105, null)]
    [InlineData("translate(0, 40px) translate(100px, 0)", "position: fixed", 120, 50, "/first")]
    public void The_Link_Of_A_Moved_Box_Is_Found_Where_It_Shows(string transform, string style, float x, float y, string? link)
    {
        const string Entry = "display: block; height: 40px";
        string menu = $"<div style=\"position: absolute; left: 0; top: 0; width: 80px; transform: {transform}; {style}\">"
            + $"<a href=\"/first\" style=\"{Entry}\">x</a><a href=\"/second\" style=\"{Entry}\">x</a></div>";

        Assert.Equal(link, LinkAt(menu, x, y));
        Assert.Equal(link, LinkAt($"<div style=\"overflow: hidden; position: relative; height: 200px\">{menu}</div>", x, y));
        if (!style.Contains("fixed"))
            Assert.Null(LinkAt($"<div style=\"overflow: hidden; position: relative; height: 5px\">{menu}</div>", x, y));
    }

    /// <summary>What a box inside is moved by comes on top, and what clips it there is moved with it.</summary>
    [Fact]
    public void A_Link_In_Several_Moved_Boxes_Is_Found()
    {
        const string Body = "<div style=\"overflow: hidden; height: 100px\"><div style=\"transform: translate(200px, 0)\"><div style=\"overflow: hidden; width: 100px; height: 60px\">"
            + "<a href=\"/menu\" style=\"display: block; width: 80px; height: 40px; transform: translate(50px, 30px)\">x</a></div></div></div>";

        Assert.Equal("/menu", LinkAt(Body, 255, 35));
        Assert.Equal("/menu", LinkAt(Body, 295, 55));
        Assert.Null(LinkAt(Body, 305, 55));
        Assert.Null(LinkAt(Body, 295, 65));
        Assert.Null(LinkAt(Body, 245, 35));
        Assert.Null(LinkAt(Body, 20, 20));
    }

    /// <summary>What clips a box from outside is not moved with it, whether that hides a link or shows it.</summary>
    [Theory]
    [InlineData("top: 150px; transform: translate(0, -100px)", "/menu")]
    [InlineData("top: 0; transform: translate(0, 150px)", null)]
    public void What_Clips_A_Moved_Box_Stays_In_Place(string place, string? link)
    {
        const string Link = "<a href=\"/menu\" style=\"STYLE display: block; height: 40px\">x</a>";
        foreach (string style in new[] { "", "position: relative;" })
        {
            string body = $"<div style=\"position: relative; overflow: hidden; height: 100px\"><div style=\"position: absolute; left: 0; width: 80px; overflow: hidden; {place}\">{Link.Replace("STYLE", style)}</div></div>";

            Assert.Equal(link, LinkAt(body, 20, link is null ? 170 : 70));
        }
    }

    /// <summary>A fixed menu may hang down farther than the page goes, and its links can still be clicked.</summary>
    [Fact]
    public void A_Link_Below_The_End_Of_The_Page_Can_Be_Clicked()
    {
        using var container = new HtmlContainer { AvoidAsyncImagesLoading = true, AvoidImagesLateLoading = true, MaxSize = new SizeF(800, 600) };
        container.SetHtmlWithStyleSet("<!DOCTYPE html><html><body style=\"margin: 0\">x<a href=\"/menu\" style=\"position: fixed; left: 0; top: 200px; width: 80px; height: 40px\">x</a></body></html>", null, PageUrl);
        container.PerformLayout();

        var clicked = new List<string>();
        container.LinkClicked += (_, e) =>
        {
            e.Handled = true;
            clicked.Add(e.Link);
        };
        container.HandleMouseDown(new PointF(20, 220));
        container.HandleMouseUp(new PointF(20, 220));
        container.HandleMouseDown(new PointF(20, 120));
        container.HandleMouseUp(new PointF(20, 120));

        Assert.True(container.ActualSize.Height < 200);
        Assert.Equal(["https://example.test/menu"], clicked);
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
