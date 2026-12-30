using System.Drawing;
using Broiler.CSS;
using Broiler.Dom;
using Broiler.Dom.Html;
using Broiler.HTML.Core;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// The colours in the attributes of the <c>&lt;body&gt;</c>: <c>text</c> for the page's text, <c>link</c>, <c>vlink</c>
/// and <c>alink</c> for its links.
/// </summary>
/// <remarks>
/// They were not read. A page with <c>&lt;body bgcolor="#000000" text="#ffffff"&gt;</c> had black text on black, and dark
/// blue links. The expected colours are Chromium's.
/// </remarks>
public sealed class BodyColorAttributeTests
{
    /// <summary>A text, a link and a visited one, and each of them again with the mouse button held down on it.</summary>
    private const string Links =
        "<p>text</p><a href=\"/new\">link</a> <a href=\"/seen\">visited</a>" +
        "<p data-broiler-user-action=\"active\">held</p>" +
        "<a href=\"/new\" data-broiler-user-action=\"active\">pressed</a> <a href=\"/seen\" data-broiler-user-action=\"active\">again</a>";

    /// <summary>A pressed link without an <c>alink</c> stays as it is, as before. In Chromium it is red then.</summary>
    [Theory]
    [InlineData("text=\"112233\" link=\"445566\" vlink=\"778899\" alink=\"aabbcc\"", "112233", "445566", "778899", "aabbcc", "aabbcc")]
    [InlineData("text=\"112233\"", "112233", null, null, null, null)]
    [InlineData("link=\"445566\"", "000000", "445566", null, "445566", null)]
    [InlineData("vlink=\"778899\"", "000000", null, "778899", null, "778899")]
    [InlineData("alink=\"aabbcc\"", "000000", null, null, "aabbcc", "aabbcc")]
    public void Each_Is_For_Its_Part_Of_The_Page(string attributes, string text, string? link, string? visited, string? pressed, string? again)
    {
        var unchanged = Paint($"<body>{Links}")["link"];

        var page = Paint($"<body {attributes}>{Links}");

        Assert.Equal(text, page["text"]);
        Assert.Equal(text, page["held"]);
        Assert.Equal(link ?? unchanged, page["link"]);
        Assert.Equal(visited ?? unchanged, page["visited"]);
        Assert.Equal(pressed ?? unchanged, page["pressed"]);
        Assert.Equal(again ?? unchanged, page["again"]);
    }

    /// <summary>They are colours by the old rules, as <c>bgcolor</c> is. Without a colour they do nothing.</summary>
    [Theory]
    [InlineData("#ffcc00", "ffcc00", "ffcc00")]
    [InlineData("ffcc00", "ffcc00", "ffcc00")]
    [InlineData(" Grey ", "808080", "808080")]
    [InlineData("light blue", "000be0", "000be0")]
    [InlineData("", "000000", null)]
    [InlineData("transparent", "000000", null)]
    public void The_Old_Rules_Are_For_Them_Too(string value, string text, string? link)
    {
        var page = Paint($"<body text=\"{value}\" link=\"{value}\">{Links}");

        Assert.Equal(text, page["text"]);
        Assert.Equal(link ?? Paint($"<body>{Links}")["link"], page["link"]);
    }

    /// <summary>They are hints: any of the page's own CSS comes before them.</summary>
    [Theory]
    [InlineData("body { color: lime }", "00ff00", "445566")]
    [InlineData("html { color: lime }", "112233", "445566")]
    [InlineData("a { color: lime }", "112233", "00ff00")]
    [InlineData(":where(a) { color: lime }", "112233", "00ff00")]
    [InlineData("@layer base { a { color: lime } }", "112233", "00ff00")]
    [InlineData("* { color: lime }", "00ff00", "00ff00")]
    [InlineData("a { color: inherit }", "112233", "112233")]
    public void The_Pages_Css_Overrides_Them(string css, string text, string link)
    {
        var page = Paint($"<style>{css}</style><body text=\"112233\" link=\"445566\">{Links}");

        Assert.Equal(text, page["text"]);
        Assert.Equal(link, page["link"]);
    }

    /// <summary>The browser's sheet does not, whatever its selectors are.</summary>
    [Fact]
    public void The_Browsers_Css_Does_Not_Override_Them()
    {
        var browser = new CssParser().ParseStyleSheet("html body { color: red } html body a:link { color: red }");

        var page = Paint($"<body text=\"112233\" link=\"445566\">{Links}", new HtmlStyleSet(userAgentStyleSheet: browser));

        Assert.Equal("112233", page["text"]);
        Assert.Equal("445566", page["link"]);
    }

    /// <summary>The colour is the link's own, and what is in the link can have another one.</summary>
    [Fact]
    public void A_Font_Colours_A_Link_From_Inside_Only()
    {
        var page = Paint(
            "<body link=\"445566\"><font color=\"ff0000\"><a href=\"/new\">inside</a></font> <a href=\"/new\"><font color=\"ff0000\">around</font></a>");

        Assert.Equal("445566", page["inside"]);
        Assert.Equal("ff0000", page["around"]);
    }

    /// <summary>A field has a background of its own, and keeps its black text on it.</summary>
    [Fact]
    public void Text_Is_Not_For_Form_Fields()
    {
        var page = Paint("<body bgcolor=\"000000\" text=\"ffffff\">text <input value=\"field\"> <button>button</button>");

        Assert.Equal("ffffff", page["text"]);
        Assert.Equal("000000", page["field"]);
        Assert.Equal("000000", page["button"]);
    }

    /// <summary>
    /// A frame shows a page of its own, with a <c>&lt;body&gt;</c> of its own. Its host has that page as another document,
    /// or in the tree of the page around it.
    /// </summary>
    [Theory]
    [InlineData(false, "", "", "000000", null)]
    [InlineData(true, "", "", "000000", null)]
    [InlineData(false, "778899", "aabbcc", "778899", "aabbcc")]
    [InlineData(true, "778899", "aabbcc", "778899", "aabbcc")]
    public void A_Frame_Has_The_Colours_Of_Its_Own_Page(bool inTree, string innerText, string innerLink, string text, string? link)
    {
        var outer = HtmlDocumentParser.ParseDocument($"<!DOCTYPE html><html><body text=\"112233\" link=\"445566\">{Links}<iframe></iframe></body></html>").Document;
        var iframe = outer.Body!.ChildNodes.OfType<DomElement>().Single(static element => element.LocalName == "iframe");
        var inner = inTree ? outer : new DomDocument();
        var html = Element("html", Element("body", Element("p", inner.CreateTextNode("inside")), Element("a", inner.CreateTextNode("framed"))));
        var body = (DomElement)html.FirstChild!;
        body.SetAttribute("text", innerText);
        body.SetAttribute("link", innerLink);
        ((DomElement)body.LastChild!).SetAttribute("href", "/new");
        if (inTree)
            iframe.AppendChild(new HostElement(outer, "#subdoc-root")).AppendChild(html);
        else
            inner.AppendChild(html);

        var page = Paint(outer, frames: element => !inTree && ReferenceEquals(element, iframe) ? inner : null);

        Assert.Equal("112233", page["text"]);
        Assert.Equal("445566", page["link"]);
        Assert.Equal(text, page["inside"]);
        Assert.Equal(link ?? Paint($"<body>{Links}")["link"], page["framed"]);

        DomElement Element(string name, params DomNode[] children)
        {
            var element = inner.CreateElement(name);
            foreach (var child in children)
                element.AppendChild(child);
            return element;
        }
    }

    /// <summary>A host that runs scripts can hand over the page in an element of its own around the <c>&lt;html&gt;</c>.</summary>
    [Fact]
    public void They_Are_Found_In_The_Tree_Of_A_Host()
    {
        var document = HtmlDocumentParser.ParseDocument($"<html><body text=\"112233\" link=\"445566\">{Links}</body></html>").Document;
        var html = document.DocumentElement!;
        document.RemoveChild(html);
        document.AppendChild(new HostElement(document, "#document")).AppendChild(html);

        var page = Paint(document);

        Assert.Equal("112233", page["text"]);
        Assert.Equal("445566", page["link"]);
    }

    /// <summary>Only the <c>&lt;body&gt;</c> has these attributes.</summary>
    [Fact]
    public void On_Another_Element_They_Are_Nothing() =>
        Assert.Equal(
            Paint($"<body><div>{Links}</div>"),
            Paint($"<body><div text=\"ff0000\" link=\"ff0000\" vlink=\"ff0000\" alink=\"ff0000\">{Links}</div>"));

    /// <summary>The words of a page, each with the colour it is drawn in. A link to <c>/seen</c> is a visited one.</summary>
    private static Dictionary<string, string> Paint(string body, HtmlStyleSet? styles = null) =>
        Paint(HtmlDocumentParser.ParseDocument("<!DOCTYPE html><html>" + body).Document, styles);

    private static Dictionary<string, string> Paint(DomDocument document, HtmlStyleSet? styles = null, Func<DomElement, DomDocument?>? frames = null)
    {
        using var container = new HtmlContainer
        {
            AvoidAsyncImagesLoading = true,
            AvoidImagesLateLoading = true,
            MaxSize = new SizeF(800, 600),
            VisitedLinkPredicate = static url => url.AbsolutePath == "/seen",
            ContentDocumentResolver = frames,
        };
        TestContent.SetDocument(container, document, styles, "https://example.test/page");
        container.PerformLayout();
        return container.CreateDisplayList().Items.OfType<DrawTextItem>()
            .Where(static item => !string.IsNullOrWhiteSpace(item.Text))
            .ToDictionary(static item => item.Text.Trim(), static item => $"{item.Color.R:x2}{item.Color.G:x2}{item.Color.B:x2}");
    }

    /// <summary>An element the parser cannot create, as a host has it around a page.</summary>
    private sealed class HostElement(DomDocument document, string name)
        : DomElement(document, DomName.CreateLocal(DomNamespaces.Html, name), DomNodeType.Element);
}
