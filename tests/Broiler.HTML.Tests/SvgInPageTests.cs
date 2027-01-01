using System.Drawing;
using Broiler.Dom;
using Broiler.Dom.Html;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using Broiler.HTML.Image.Adapters;
using Broiler.HTML.Orchestration.IR;
using Broiler.Layout.IR;
using static Broiler.HTML.Tests.ShownBoxes;

namespace Broiler.HTML.Tests;

/// <summary>
/// An SVG that stands in a page takes from it what that says about it, and what others in it have to offer. What these pages show is what
/// Chromium shows.
/// </summary>
/// <remarks>Icons out of a sprite did not show at all, and of the styles of a page only colours reached a drawing.</remarks>
public sealed class SvgInPageTests
{
    private const string Rect = "<rect x=\"10\" y=\"5\" width=\"30\" height=\"20\"/>", Shown = "10 5 30 20 #36c";

    /// <summary>A sprite with two icons, of which the second one is made of another part of it.</summary>
    private const string Sprite = "<symbol id=\"one\" viewBox=\"0 0 60 40\">" + Rect + "</symbol><g id=\"part\">" + Rect + "</g><symbol id=\"two\"><use href=\"#part\"/></symbol>";

    private static string Svg(string content, string attributes = "") => $"<svg width=\"60\" height=\"40\" {attributes}>{content}</svg>";

    private static void AssertPage(string page, string boxes) => AssertShows($"<div style=\"font-size:0\">{page}</div>", boxes);

    [Theory]
    [InlineData("<svg style=\"display:none\">" + Sprite + "</svg>{0}")]
    [InlineData("<svg style=\"position:absolute;width:0;height:0\" aria-hidden=\"true\"><defs>" + Sprite + "</defs></svg>{0}")]
    [InlineData("<div hidden><svg>" + Sprite + "</svg></div>{0}")]
    [InlineData("{0}<svg style=\"display:none\">" + Sprite + "</svg>")]
    public void An_Icon_Comes_Out_Of_A_Sprite(string page)
    {
        foreach (string icon in new[] { "<use href=\"#one\"/>", "<use xlink:href=\"#one\"/>", "<use href=\"#two\"/>", "<g><use href=\"#part\"/></g>", "<use href=\"#one\"/><use href=\"#one\"/>" })
        {
            AssertPage(string.Format(page, Svg(icon, "fill=\"#36c\"")), Shown);
            AssertPage($"<style>.i{{fill:currentColor;color:#36c}}</style>" + string.Format(page, Svg(icon, "class=\"i\"")), Shown);
        }

        AssertPage(string.Format(page, Svg("<use href=\"#none\"/>")), "0 0 0 0 #fff");
    }

    /// <summary>Gradients, clips and masks of another SVG work as well, whichever way they are named.</summary>
    [Theory]
    [InlineData("<linearGradient id=\"a\"><stop stop-color=\"#36c\"/></linearGradient>", "fill=\"url(#a)\"")]
    [InlineData("<linearGradient id=\"a\"><stop stop-color=\"#36c\"/></linearGradient>", "style=\"fill:url('#a')\"")]
    [InlineData("<linearGradient id=\"b\"><stop stop-color=\"#36c\"/></linearGradient><linearGradient id=\"a\" href=\"#b\"/>", "class=\"filled\"")]
    [InlineData("<clipPath id=\"a\"><rect x=\"10\" y=\"5\" width=\"30\" height=\"20\"/></clipPath>", "x=\"0\" y=\"0\" width=\"60\" height=\"40\" fill=\"#36c\" clip-path=\"url(#a)\"")]
    [InlineData("<mask id=\"a\"><rect x=\"10\" y=\"5\" width=\"30\" height=\"20\" fill=\"#fff\"/></mask>", "x=\"0\" y=\"0\" width=\"60\" height=\"40\" fill=\"#36c\" mask=\"url(#a)\"")]
    [InlineData("<filter id=\"a\"><feFlood flood-color=\"#36c\"/><feComposite in2=\"SourceGraphic\" operator=\"in\"/></filter>", "filter=\"url(#a)\"")]
    public void What_Others_Define_Can_Be_Used(string definition, string attributes)
    {
        string shape = attributes.Contains("x=\"0\"") ? $"<rect {attributes}/>" : Rect.Replace("/>", $" {attributes}/>");
        AssertPage($"<style>.filled{{fill:url(\"#a\")}}</style><svg width=\"0\" height=\"0\" style=\"position:absolute\">{definition}</svg>" + Svg(shape), Shown);
    }

    /// <summary>Of two parts with the same name, the first one in the page counts, even if the other one is in the same drawing.</summary>
    [Fact]
    public void The_First_One_With_A_Name_Counts()
    {
        string first = "<rect id=\"r\" x=\"10\" y=\"5\" width=\"30\" height=\"20\" fill=\"#36c\"/>", drawing = Svg("<defs><rect id=\"r\" width=\"60\" height=\"40\" fill=\"red\"/></defs><use href=\"#r\"/>");
        AssertPage($"<svg style=\"display:none\">{first}</svg>{drawing}", Shown);
        AssertPage(drawing.Replace("<defs>", $"<defs>{first}") + $"<svg style=\"display:none\"><rect id=\"r\" width=\"60\" height=\"40\" fill=\"red\"/></svg>", Shown);
    }

    [Theory]
    // Lines, as those of most icons are styled.
    [InlineData(".i{fill:none;stroke:#36c;stroke-width:10;stroke-linecap:square}", "<path d=\"M15 20H35\"/>", "10 15 30 10 #36c")]
    [InlineData(".i path{stroke:#36c;stroke-width:10px;stroke-dasharray:10 5;stroke-dashoffset:-5}", "<path d=\"M0 20H60\"/>", "5 15 10 10 #36c, 20 15 10 10 #36c, 35 15 10 10 #36c, 50 15 10 10 #36c")]
    [InlineData(".i{fill:#36c;fill-rule:evenodd}", "<path d=\"M10 5h40v30h-40zM20 10h20v20h-20z\"/>", "10 5 40 30 #36c, 20 10 20 20 #fff")]
    [InlineData("rect{fill:#36c;x:10px;y:5px;width:30px;height:20px}", "<rect/>", Shown)]
    [InlineData("rect{fill:#36c;transform:translate(10px,5px)}", "<rect width=\"30\" height=\"20\"/>", Shown)]
    [InlineData("rect{fill:#36c;translate:10px 5px;scale:.5}", "<rect width=\"60\" height=\"40\"/>", Shown)]
    [InlineData("rect{fill:#36c;transform:scale(.5);transform-origin:center;transform-box:fill-box}", "<rect x=\"-5\" y=\"-5\" width=\"60\" height=\"40\"/>", Shown)]
    [InlineData("rect{fill:#36c;clip-path:url(#c)}", "<clipPath id=\"c\"><rect x=\"10\" y=\"5\" width=\"30\" height=\"20\"/></clipPath><rect width=\"60\" height=\"40\"/>", Shown)]
    [InlineData(".i *{fill:red;visibility:hidden}.i .v{fill:#36c;visibility:visible}", "<rect width=\"60\" height=\"40\"/><rect class=\"v\" x=\"10\" y=\"5\" width=\"30\" height=\"20\"/>", Shown)]
    [InlineData(".i>rect:nth-child(2){fill:#36c}.i>rect:first-child{display:none}", "<rect width=\"60\" height=\"40\"/>" + Rect, Shown)]
    [InlineData("rect{fill:#36c;opacity:.5}", Rect, "10 5 30 20 rgba(51,102,204,.5)")]
    [InlineData("div{fill:#36c;stroke-width:9}.i{stroke:none}", Rect, Shown)]
    // The media are those of the page, and not of the drawing, which is much smaller.
    [InlineData("rect{fill:#36c}@media(max-width:100px){rect{fill:red;display:none}}:root>rect{stroke:red}", Rect, Shown)]
    public void The_Styles_Of_The_Page_Reach_It(string rules, string content, string boxes)
    {
        AssertPage($"<style>{rules}</style>" + Svg(content, "class=\"i\""), boxes);

        // Those in one are for the whole page as well.
        AssertPage(Svg(content, "class=\"i\"") + $"<svg style=\"display:none\"><style>{rules}</style></svg>", boxes);
        AssertPage(Svg($"{content}<style>{rules}</style>", "class=\"i\""), boxes);
    }

    /// <summary>What a drawing shows of others gets into its markup. A copy of the page has it only where the page has it.</summary>
    [Fact]
    public void What_Others_Define_Is_Exported_Once()
    {
        string drawing = Svg("<use href=\"#r\"></use>").Replace(" >", ">"), others = $"<svg><defs>{Rect.Replace("/>", " id=\"r\"></rect>")}</defs></svg>";
        using var container = TiledPaint.Lay(drawing + others, Width, Height);

        Assert.Contains(container.CreateDisplayList().Items, static item => item is DrawImageItem);
        Assert.Contains(drawing + others, container.GetHtml());
    }

    /// <summary>A filter and a mask that are drawn themselves are something that only the drawing can apply.</summary>
    [Theory]
    [InlineData("filter:url(#f)", "0 0 60 40 #36c")]
    [InlineData("mask:url(#m)", "10 5 30 20 #fc0")]
    [InlineData("clip-path:url(#c)", "10 5 30 20 #fc0")]
    [InlineData("filter:url(#f);mask:url(#m)", Shown)]
    [InlineData("filter:invert(1)", "0 0 60 40 #03f")]
    public void What_It_Refers_To_Applies_To_It(string style, string boxes)
    {
        const string Defined = "<filter id=\"f\"><feFlood flood-color=\"#36c\"/><feComposite in2=\"SourceGraphic\" operator=\"in\"/></filter><mask id=\"m\" fill=\"#fff\">" + Rect + "</mask><clipPath id=\"c\">" + Rect + "</clipPath>";
        const string All = "<rect width=\"60\" height=\"40\" fill=\"#fc0\"/>";
        AssertPage(Svg(Defined + All, $"style=\"{style}\""), boxes);
        AssertPage($"<style>.s{{{style}}}</style>" + Svg(Defined + All, "class=\"s\""), boxes);
        AssertPage(Svg(Defined + All, string.Concat(style.Split(';').Select(static one => $"{one.Replace(":", "=\"")}\" "))), boxes);
        AssertPage(Svg(Defined) + Svg(All, $"style=\"{style};position:absolute;left:0;top:0\""), boxes);
        AssertPage(Svg($"{Defined}<g style=\"{style}\">{All}</g>"), boxes);
    }

    /// <summary>To the page, a drawing is a box like any other. What that box has does not apply to what is in it a second time.</summary>
    [Theory]
    [InlineData("opacity:.5", "opacity:.5")]
    [InlineData("transform:rotate(90deg)", "transform:rotate(90deg)")]
    [InlineData("clip-path:inset(10px)", "clip-path:inset(10px)")]
    [InlineData("filter:invert(1)", "filter:invert(1)")]
    [InlineData("background:#fc0;border:3px solid red;padding:4px;margin:5px", "background:#fc0;border:3px solid red;padding:4px;margin:5px")]
    [InlineData("border-radius:20px;background:#fc0", "border-radius:20px;background:#fc0;overflow:hidden")]
    [InlineData("position:absolute;left:50px;top:20px", "position:absolute;left:50px;top:20px")]
    public void As_A_Box_It_Is_Styled_Once(string style, string same) => AssertAlike(
        $"<div style=\"display:block;width:60px;height:40px;{same}\"><div style=\"width:30px;height:20px;background:#36c;position:relative;left:10px;top:5px\"></div></div>",
        $"<svg style=\"display:block;width:60px;height:40px;{style}\"><rect x=\"10\" y=\"5\" width=\"30\" height=\"20\" fill=\"#36c\"/></svg>");

    /// <summary>An attribute for the whole drawing counts as long as no style says something else.</summary>
    [Theory]
    [InlineData("opacity=\".5\"", "10 5 30 20 rgba(51,102,204,.5)")]
    [InlineData("opacity=\".5\" style=\"opacity:1\"", Shown)]
    [InlineData("transform=\"rotate(180)\"", "20 15 30 20 #36c")]
    [InlineData("transform=\"rotate(180)\" style=\"transform:none\"", Shown)]
    [InlineData("fill=\"red\" style=\"fill:#36c\"", Shown)]
    public void Attributes_Of_The_Drawing_Count(string attributes, string boxes) => AssertPage(Svg($"<g fill=\"{(attributes.Contains("fill") ? "inherit" : "#36c")}\">{Rect}</g>", attributes), boxes);

    /// <summary>The numbers in it are pixels of the page, unless it has a box of its own. Then that fits in its place.</summary>
    [Theory]
    [InlineData("width=\"60\" height=\"40\"", Shown)]
    [InlineData("width=\"30\" height=\"20\" style=\"width:60px;height:40px\"", Shown)]
    [InlineData("style=\"width:60px;height:40px\" viewBox=\"10 5 60 40\"", "0 0 30 20 #36c")]
    [InlineData("style=\"width:120px;height:80px\" viewBox=\"0 0 60 40\"", "20 10 60 40 #36c")]
    [InlineData("style=\"width:120px;height:40px\" viewBox=\"0 0 60 40\"", "40 5 30 20 #36c")]
    [InlineData("style=\"width:120px;height:40px\" viewBox=\"0 0 60 40\" preserveAspectRatio=\"none\"", "20 5 60 20 #36c")]
    [InlineData("style=\"width:120px\" viewBox=\"0 0 60 40\"", "20 10 60 40 #36c")]
    public void It_Fits_In_Its_Place(string attributes, string boxes) => AssertPage($"<svg {attributes} fill=\"#36c\">{Rect}</svg>", boxes);

    /// <summary>It is cut at its box, unless that says something else for both directions.</summary>
    [Theory]
    [InlineData("", "20 10 40 30 #36c")]
    [InlineData("style=\"overflow:visible\"", "20 10 60 50 #36c")]
    [InlineData("style=\"overflow:Visible\"", "20 10 60 50 #36c")]
    [InlineData("overflow=\"visible\"", "20 10 60 50 #36c")]
    [InlineData("overflow=\"VISIBLE\"", "20 10 60 50 #36c")]
    [InlineData("overflow=\"visible\" style=\"overflow:hidden\"", "20 10 40 30 #36c")]
    [InlineData("style=\"overflow-x:visible\"", "20 10 40 30 #36c")]
    [InlineData("style=\"overflow:visible;overflow-y:hidden\"", "20 10 40 30 #36c")]
    [InlineData("style=\"overflow:auto\"", "20 10 40 30 #36c")]
    [InlineData("style=\"overflow:visible;border-radius:30px\"", "20 10 60 50 #36c")]
    public void It_May_Show_What_Is_Beyond_Its_Box(string attributes, string boxes) => AssertPage(Svg("<rect x=\"20\" y=\"10\" width=\"60\" height=\"50\" fill=\"#36c\"/>", attributes), boxes);

    /// <summary>That holds for all sides, for lines and what is in groups, but not for what is miles away.</summary>
    [Fact]
    public void It_May_Go_Beyond_All_Sides()
    {
        const string Style = "overflow:visible;position:absolute;left:50px;top:40px";
        AssertPage(Svg("<g transform=\"translate(-20 -10)\"><path d=\"M0 5H100\" stroke=\"#36c\" stroke-width=\"10\"/></g>", $"style=\"{Style}\""), "30 30 100 10 #36c");
        AssertPage(Svg("<rect width=\"20\" height=\"10\" fill=\"#36c\"/><rect x=\"-1e6\" y=\"1e6\" width=\"9\" height=\"9\"/>", $"style=\"{Style}\""), "50 40 20 10 #36c");
        AssertPage(Svg("<svg x=\"40\" width=\"40\" height=\"10\" overflow=\"visible\"><rect width=\"50\" height=\"10\" fill=\"#36c\"/></svg>", $"style=\"{Style}\""), "90 40 50 10 #36c");
        AssertPage($"<style>.n{{overflow:visible}}</style>" + Svg("<svg class=\"n\" width=\"20\" height=\"10\"><rect width=\"50\" height=\"10\" fill=\"#36c\"/></svg>"), "0 0 50 10 #36c");
    }

    /// <summary>One in another is a part of it, and no box of the page.</summary>
    [Theory]
    [InlineData("<svg x=\"10\" y=\"5\" width=\"30\" height=\"20\"><rect width=\"60\" height=\"40\"/></svg>")]
    [InlineData("<svg x=\"10\" y=\"5\" width=\"30\" height=\"20\" style=\"display:block\"><rect width=\"60\" height=\"40\"/></svg>")]
    [InlineData("<g><svg x=\"10\" y=\"5\" width=\"30\" height=\"20\" viewBox=\"0 0 3 2\"><rect width=\"60\" height=\"40\"/></svg></g>")]
    public void One_In_Another_Is_Shown_Once(string inner) => AssertPage(Svg(inner, "fill=\"#36c\""), Shown);

    /// <summary>A part of the page can be in it, with icons of its own.</summary>
    [Fact]
    public void The_Page_Goes_On_In_It()
    {
        const string Html = "<foreignObject x=\"10\" y=\"5\" width=\"30\" height=\"20\"><div style=\"width:30px;height:20px\">{0}</div></foreignObject>";
        AssertPage(Svg(string.Format(Html, "<svg width=\"30\" height=\"20\" style=\"display:block\"><use href=\"#r\"/></svg>") + "<defs><rect id=\"r\" width=\"60\" height=\"40\"/></defs>", "fill=\"#36c\""), Shown);
        AssertPage($"<style>.a div{{background:#36c}}</style>" + Svg(string.Format(Html, ""), "class=\"a\""), Shown);
    }

    /// <summary>In a page, attributes may have any names.</summary>
    [Theory]
    [InlineData("@click=\"a()\" :class=\"{b: c}\"")]
    [InlineData("x-on:click.prevent=\"open = !open\" x-bind:d=\"e\"")]
    [InlineData("(tap)=\"f()\" [style.color]=\"g\" *ngIf=\"h\"")]
    [InlineData("inkscape:label=\"Icon\" xmlns:sodipodi=\"i\"")]
    [InlineData("data-title=\"a &lt; b &amp;&amp; c > d\"")]
    public void Any_Attribute_Can_Be_On_It(string attributes) => AssertPage(Svg($"<g {attributes}>{Rect.Replace("/>", $" {attributes}/>")}</g>", $"fill=\"#36c\" {attributes}"), Shown);

    /// <summary>A frame has a page of its own, whose icons take nothing from the one around it.</summary>
    [Fact]
    public void A_Frame_Has_Icons_Of_Its_Own()
    {
        static DomDocument Page(string body) => HtmlDocumentParser.ParseDocument($"<!DOCTYPE html><html><body style=\"margin:0;font-size:0\">{body}</body></html>").Document;
        var inner = Page($"<style>rect{{fill:#36c}}</style><svg style=\"display:none\"><g id=\"r\">{Rect}</g></svg>" + Svg("<use href=\"#r\"/>"));
        var outer = Page("<style>rect{fill:red;stroke:red}</style><svg style=\"display:none\"><rect id=\"r\" width=\"60\" height=\"40\"/></svg><iframe style=\"border:0;width:60px;height:40px\"></iframe>"
            + Svg("<use href=\"#r\"/>"));

        using var container = TestContent.Container();
        container.MaxSize = new SizeF(Width, Height);
        container.ContentDocumentResolver = element => element.LocalName == "iframe" ? inner : null;
        container.SetDocumentWithStyleSet(outer, null, "about:blank");
        container.PerformLayout();
        using var picture = new BBitmap(Width, Height);
        container.PerformPaint(picture, new RectangleF(0, 0, Width, Height));

        Assert.Equal(new BColor(51, 102, 204), picture.GetPixel(20, 10));
        Assert.Equal(0, picture.GetPixel(5, 30).A);
        Assert.Contains(Enumerable.Range(0, Width * Height), pixel => picture.GetPixel(pixel % Width, pixel / Width) == new BColor(255, 0, 0));
    }

    /// <summary>What stands in a link has no look because of that, unless it is HTML.</summary>
    [Fact]
    public void A_Link_In_It_Looks_Like_The_Rest()
    {
        const string Page = "<svg width=\"60\" height=\"40\" fill=\"currentColor\" color=\"#36c\"><a href=\"#\">{0}</a></svg>";
        AssertPage(string.Format(Page, Rect), Shown);
        AssertPage("<style>a{color:#fc0}</style>" + string.Format(Page, Rect), Shown.Replace("#36c", "#fc0"));

        const string Words = "<{0} style=\"font-size:16px;color:#36c\">{1}</{0}>", Link = "<a href=\"#\">words</a>";
        string svg = "<svg width=\"120\" height=\"40\"><foreignObject width=\"120\" height=\"40\">{0}</foreignObject></svg>";
        AssertAlike(string.Format(Words, "div", Link), string.Format(svg, string.Format(Words, "div", Link)));
    }

    /// <summary>A drawing that looks as it did before is the same picture, however often the page is painted, and one like it as well.</summary>
    [Fact]
    public void A_Drawing_Is_Drawn_Once()
    {
        using var container = TiledPaint.Lay(Svg(Rect) + Svg(Rect) + Svg(Rect, "fill=\"red\"") + Svg("<defs/>", "style=\"width:90px;height:90px\""), 300, 100);
        object[] Pictures() => [.. container.CreateDisplayList().Items.OfType<DrawImageItem>().Select(static item => item.ImageHandle!)];

        var first = Pictures();
        Assert.Equal(3, first.Length);
        Assert.Same(first[0], first[1]);
        Assert.NotSame(first[0], first[2]);
        Assert.Equal(first, Pictures());
        container.PerformLayout();
        Assert.Equal(first, Pictures());
    }

    /// <summary>One that the page has stopped to show is forgotten.</summary>
    [Fact]
    public void Drawings_Are_Not_Kept_Forever()
    {
        var drawings = new PageDrawings(CompatProvider.ImageAdapter);
        object Picture() => drawings.Of(Svg(Rect), new SizeF(60, 40), isCut: true)!.Value.Picture;

        drawings.Begin();
        var first = Picture();
        drawings.Begin();
        Assert.Same(first, Picture());
        drawings.Begin();
        drawings.Begin();
        Assert.NotSame(first, Picture());
    }

    /// <summary>Where the page is zoomed, so are the units of a drawing.</summary>
    [Fact]
    public void It_Is_Zoomed_With_The_Page()
    {
        var zoom = typeof(Fragment).Assembly.GetType("Broiler.Layout.Engine.NativeZoom")!.GetField("Enabled")!;
        zoom.SetValue(null, true);
        try
        {
            AssertPage($"<div style=\"zoom:2\"><svg style=\"display:block;width:60px;height:40px\" fill=\"#36c\">{Rect}</svg></div>", "20 10 60 40 #36c");
            AssertPage("<div style=\"zoom:2\"><svg style=\"display:block;width:60px;height:40px\"><rect width=\"50%\" height=\"50%\" fill=\"#36c\"/></svg></div>", "0 0 60 40 #36c");
            AssertPage("<div style=\"zoom:2\"><svg style=\"display:block;width:60px;height:40px;overflow:visible\"><rect width=\"80\" height=\"5\" fill=\"#36c\"/></svg></div>", "0 0 160 10 #36c");
        }
        finally
        {
            zoom.SetValue(null, false);
        }
    }

    /// <summary>A large drawing with little in it takes no more space than that.</summary>
    [Theory]
    [InlineData("<rect x=\"100\" y=\"50\" width=\"20\" height=\"10\"/>", 100, 50, 20, 10)]
    [InlineData("<path d=\"M10.500 20H30\" stroke=\"red\" stroke-width=\"3\"/>", 10, 18, 20, 4)]
    [InlineData("<rect x=\"190\" width=\"99\" height=\"99\"/>", 190, 0, 10, 99)]
    [InlineData("<rect x=\"300\" width=\"99\" height=\"99\"/>", 0, 0, 0, 0)]
    [InlineData("<filter id=\"f\" filterUnits=\"userSpaceOnUse\" x=\"10\" y=\"20\" width=\"50\" height=\"30\"><feGaussianBlur stdDeviation=\"2\"/></filter><rect x=\"30\" y=\"30\" width=\"9\" height=\"9\" filter=\"url(#f)\"/>", 10, 20, 50, 30)]
    public void Only_What_Is_In_It_Takes_Space(string content, int x, int y, int width, int height)
    {
        var picture = SvgMarkupAdapter.Read($"<svg>{content}</svg>", new SizeF(200, 100), isCut: true);

        Assert.Equal(new RectangleF(x, y, width, height), picture?.Area ?? RectangleF.Empty);
        Assert.Equal((width, height), ((int)(picture?.Width ?? 0), (int)(picture?.Height ?? 0)));
        if (content.StartsWith("<rect"))
            AssertPage($"<svg width=\"200\" height=\"100\">{content}</svg>", $"{x} {y} {width} {height} #000");
    }
}
