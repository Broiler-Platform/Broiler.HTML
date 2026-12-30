using System.Drawing;
using Broiler.CSS.Dom;
using Broiler.Dom;
using Broiler.Dom.Html;
using Broiler.Graphics.Color;
using Broiler.HTML.Dom.Parse;
using Broiler.HTML.Image;

namespace Broiler.HTML.Tests;

/// <summary>
/// Which style sheets of a page apply: by the <c>type</c> and the <c>media</c> of their <c>&lt;link&gt;</c> or <c>&lt;style&gt;</c>,
/// and by the set that their <c>title</c> puts them in. The tests expect what Chromium 159 does with the same page.
/// </summary>
/// <remarks>
/// All sheets applied, those for print and the alternates included. The manual of Apache httpd 2.0 links one for print, and its
/// text was 11pt in size instead of 14px.
/// </remarks>
public sealed class ApplicableSheetsTests
{
    /// <summary>Where the page with the sheets is.</summary>
    public enum Place
    {
        Window,

        /// <summary>In a frame, as a document that the host has for it.</summary>
        Frame,

        /// <summary>In a frame, as elements in the document around it.</summary>
        FrameInTree,
    }

    public static TheoryData<string, int, Place> Sheets
    {
        get
        {
            var data = new TheoryData<string, int, Place>();
            foreach (var place in Enum.GetValues<Place>())
            {
                data.Add("""<link rel="stylesheet" media="print" href="p.css">""", 16, place);
                data.Add("""<link rel="stylesheet" media="(max-width: 100px)" href="p.css">""", 16, place);
                data.Add("""<link rel="stylesheet" media="screen" href="p.css">""", 40, place);
                data.Add("""<style media="print">p { font-size: 40px }</style>""", 16, place);
                data.Add("""<style media="(max-width: 100px)">p { font-size: 40px }</style>""", 16, place);
                data.Add("""<link rel="alternate stylesheet" title="Other" href="p.css">""", 16, place);
                data.Add("""<style>@media print { p { font-size: 40px } }</style>""", 16, place);
                data.Add("""<style type="text/less">p { font-size: 40px }</style>""", 16, place);
                data.Add("""<style type="text/css">p { font-size: 40px }</style>""", 40, place);
                data.Add("""<style type="">p { font-size: 40px }</style>""", 40, place);
                data.Add("""<link rel="stylesheet" type="text/less" href="p.css">""", 16, place);
                data.Add("""<link rel="stylesheet" type="text/css; charset=utf-8" href="p.css">""", 40, place);
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Sheets))]
    public void A_Sheet_For_Something_Else_Does_Not_Apply(string sheet, int fontSize, Place place)
    {
        using var container = Lay(sheet, place);

        Assert.Equal(fontSize, container.GetElementRectangle("p")!.Value.Width, 0.5);
    }

    /// <summary>A link may have parameters after its type, and white space around it. The type of a style is compared as it stands.</summary>
    [Theory]
    [InlineData("text/css", "ab")]
    [InlineData("Text/CSS", "ab")]
    [InlineData("", "ab")]
    [InlineData(" ", "a")]
    [InlineData(" text/css", "a")]
    [InlineData("\ttext/css\n", "a")]
    [InlineData("text/css;", "a")]
    [InlineData("text/css; charset=utf-8", "a")]
    [InlineData(" TEXT/CSS ;charset=utf-8", "a")]
    [InlineData("; charset=utf-8", "a")]
    [InlineData("css", "")]
    [InlineData("text", "")]
    [InlineData("text/*", "")]
    [InlineData("text/plain", "")]
    [InlineData("text/x-scss", "")]
    [InlineData("text/css2", "")]
    [InlineData("text/css, text/less", "")]
    [InlineData("\u00A0text/css", "")]
    public void A_Sheet_Of_Another_Type_Does_Not_Apply(string type, string applied)
    {
        Assert.Equal(applied, Applied($"""<link rel="stylesheet" type="{type}" href="a.css"><style type="{type}">#b {Wide}</style>"""));
    }

    /// <summary>Unlike one that is for other media. The host does not hear of it.</summary>
    [Theory]
    [InlineData(Place.Window)]
    [InlineData(Place.Frame)]
    [InlineData(Place.FrameInTree)]
    public void A_Sheet_Of_Another_Type_Is_Not_Loaded(Place place)
    {
        var loaded = new List<string>();

        using var container = Lay(
            """
            <link rel="stylesheet" type="text/less" href="a.css"><link rel="stylesheet" type="text/css; charset=utf-8" href="b.css">
            <link rel="alternate stylesheet" title="Other" type="text/less" href="c.css"><link rel="stylesheet" type="text/css" media="print" href="d.css">
            """,
            place,
            onLoad: loaded.Add);

        Assert.Equal(["b.css", "d.css"], loaded);
        Assert.Equal("b", Applied(container));
    }

    [Theory]
    [InlineData("", true)]
    [InlineData(" \n", true)]
    [InlineData("all", true)]
    [InlineData("Screen", true)]
    [InlineData("PRINT", false)]
    [InlineData("print, screen", true)]
    [InlineData("print, projection", false)]
    [InlineData("not print", true)]
    [InlineData("only screen and (min-width: 600px)", true)]
    [InlineData("only screen and (min-width: 601px)", false)]
    [InlineData("only screen\n  and (min-width: 100px)\n\tand (max-width: 1000px)", true)]
    [InlineData("none", false)]
    [InlineData("screen and", false)]
    public void Media_Are_Read_As_In_A_Media_Block(string media, bool applies)
    {
        var sheets = $"""<link rel="stylesheet" media="{media}" href="a.css"><style media="{media}">#b {Wide}</style>""";

        Assert.Equal(applies ? "ab" : "", Applied(sheets));
    }

    /// <summary>A sheet comes and goes with the width of the window. The page has to be styled again, as for a media block.</summary>
    [Theory]
    [InlineData(Place.Window)]
    [InlineData(Place.Frame)]
    [InlineData(Place.FrameInTree)]
    public void A_Sheet_Applies_Once_The_Window_Has_Its_Size(Place place)
    {
        using var container = Lay(
            $$"""
            <link rel="stylesheet" media="(max-width: 100px)" href="a.css">
            <style media="(max-width: 100px)">#b {{Wide}}</style>
            <style>@media (max-width: 100px) { #c {{Wide}} }</style>
            <link rel="stylesheet" media="(min-width: 101px)" href="d.css">
            """,
            place);
        Assert.Equal("d", Applied(container));

        Resize(100);
        Assert.Equal("abc", Applied(container));

        Resize(600);
        Assert.Equal("d", Applied(container));

        void Resize(float width)
        {
            container.MaxSize = new SizeF(width, 400);
            container.RestyleDocument();
            container.PerformLayout();
        }
    }

    [Theory]
    [InlineData(Place.Window)]
    [InlineData(Place.Frame)]
    [InlineData(Place.FrameInTree)]
    public void A_Printed_Page_Has_Its_Sheets_For_Print(Place place)
    {
        const string Sheets = $"""
            <link rel="stylesheet" media="print" href="a.css"><link rel="stylesheet" media="screen" href="b.css">
            <style media="print">#c {Wide}</style><style media="screen">#d {Wide}</style>
            """;

        using (CssPagedMedia.Pin(600, 400))
            Assert.Equal("ac", Applied(Sheets, place));

        Assert.Equal("bd", Applied(Sheets, place));
    }

    /// <summary>
    /// A frame that is painted as an image of its own is printed with the page around it. The queries in it are about its own width.
    /// </summary>
    [Fact]
    public void A_Frame_In_A_Printed_Page_Has_Its_Sheets_For_Print()
    {
        const string Page = """
            <!DOCTYPE html><body style="margin: 0"><iframe width="200" height="100" style="border: 0" srcdoc="<!DOCTYPE html>
            <style media='print and (width: 200px)'>html { background: rgb(0, 128, 0) }</style>
            <style media='screen'>html { background: rgb(0, 0, 255) }</style>"></iframe>
            """;

        using (CssPagedMedia.Pin(600, 400))
            Assert.Equal(BColor.FromArgb(255, 0, 128, 0), ColourOfFrame());

        Assert.Equal(BColor.FromArgb(255, 0, 0, 255), ColourOfFrame());

        static BColor ColourOfFrame()
        {
            using var image = HtmlRender.RenderToImageWithStyleSet(Page, 600, 400);
            return image.GetPixel(100, 50);
        }
    }

    /// <summary>Browsers do so as well. The sheet for print is there when the page is printed, and a host hears of each one.</summary>
    [Fact]
    public void Sheets_That_Do_Not_Apply_Are_Loaded()
    {
        var loaded = new List<string>();

        using var container = Lay(
            """
            <link rel="stylesheet" media="print" href="a.css"><link rel="stylesheet" media="(max-width: 100px)" href="b.css">
            <link rel="alternate stylesheet" title="Other" href="c.css">
            """,
            onLoad: loaded.Add);

        Assert.Equal(["a.css", "b.css", "c.css"], loaded);
        Assert.Equal("", Applied(container));
    }

    /// <summary>Not only the rules of a sheet go with its media.</summary>
    [Fact]
    public void Keyframes_Go_With_Their_Sheet()
    {
        Assert.Equal("a", Applied($$"""
            <style media="screen">@keyframes on-screen { from, to {{Wide}} }</style>
            <style media="print">@keyframes in-print { from, to {{Wide}} }</style>
            <style>#a { animation-name: on-screen; animation-duration: 9s } #b { animation-name: in-print; animation-duration: 9s }</style>
            """));
    }

    [Fact]
    public void Fonts_Go_With_Their_Sheet()
    {
        using var server = new LoopbackHttpServer(static _ => LoopbackResponse.Ok("font/woff2", TestContent.Font));
        using var container = TestContent.Container();

        TestContent.Render(
            container,
            $$"""
            <style media="screen">@font-face { font-family: OnScreen; src: url({{server.Url("/screen.woff2")}}) }</style>
            <style media="print">@font-face { font-family: InPrint; src: url({{server.Url("/print.woff2")}}) }</style>
            """,
            server.Url("/page"));

        Assert.Equal(["/screen.woff2"], server.Requests.Select(static request => request.Path));
    }

    /// <summary>
    /// When anchored boxes are placed, these are read from the page once more. The box does not fit in at the right of its anchor,
    /// and takes the other place that the last of the sheets has for it.
    /// </summary>
    [Theory]
    [InlineData("""media="print" """, 40)]
    [InlineData("""media="screen" """, 5)]
    [InlineData("""type="text/less" """, 40)]
    [InlineData("""type="text/css; charset=utf-8" """, 40)]
    [InlineData("""type="TEXT/CSS" """, 5)]
    public void Position_Try_Rules_Go_With_Their_Sheet(string attributes, float left)
    {
        using var container = Container();
        container.PlacesAnchoredBoxes = true;
        container.SetHtmlWithStyleSet($$"""
            <!DOCTYPE html><style>
            #around { position: relative; width: 100px; height: 100px }
            #anchor { position: absolute; left: 70px; top: 70px; width: 20px; height: 20px; anchor-name: --a }
            #box { position: absolute; left: anchor(--a right); top: 10px; width: 30px; height: 30px; position-try-fallbacks: --other }
            @position-try --other { left: auto; right: anchor(--a left) }
            </style>
            <style {{attributes}}>@position-try --other { left: 5px }</style>
            <body style="margin: 0"><div id="around"><div id="anchor"></div><div id="box"></div></div>
            """);
        container.PerformLayout();

        Assert.Equal(left, container.GetElementRectangle("box")!.Value.Left, 0.5);
    }

    /// <summary>Such a sheet is switched on by its load handler. No script runs here, but what the handler says is known.</summary>
    [Theory]
    [InlineData("""media="print" onload="this.media='all'" """, true)]
    [InlineData("""media="print" onload="this.onload=null;this.media=&quot;screen&quot;;" """, true)]
    [InlineData("""media="none" onload="if(media!='all')media='all'" """, true)]
    [InlineData("""media="print" onload="this.media='all';this.media='print'" """, false)]
    [InlineData("""media="print" onload="this.media='(min-width: 601px)'" """, false)]
    [InlineData("""media="print" onload="this.setAttribute('media', 'print')" """, false)]
    [InlineData("""media="print" onload="this.removeAttribute('media')" """, true)]
    [InlineData("""media="print" data-media="all" onload="this.media=this.dataset.media; delete this.dataset.media" """, true)]
    [InlineData("""media="print" onload="preloaded(this)" """, false)]
    [InlineData("""rel="alternate stylesheet" title="A" onload="this.title='';this.rel='stylesheet'" """, true)]
    [InlineData("""rel="alternate stylesheet" title="A" onload="preloaded(this)" """, false)]
    public void A_Sheet_That_Is_Not_To_Hold_Up_The_Page_Applies(string attributes, bool applies)
    {
        Assert.Equal(applies ? "a" : "", Applied($"""<link {attributes} rel="stylesheet" href="a.css">"""));
    }

    [Theory]
    [InlineData("media", "print", "all")]
    [InlineData("type", "text/less", "text/css")]
    public void A_Script_Changes_The_Media_Or_The_Type_Of_A_Sheet(string attribute, string value, string changed)
    {
        var document = HtmlDocumentParser.ParseDocument(Page($"""<link rel="stylesheet" {attribute}="{value}" href="a.css">""")).Document;
        using var container = Container();
        TestContent.SetDocument(container, document, null, "about:blank");
        container.PerformLayout();
        Assert.Equal("", Applied(container));

        document.Head!.ChildNodes.OfType<DomElement>().Single(static e => e.LocalName == "link").SetAttribute(attribute, changed);
        container.PerformLayout();

        Assert.Equal("a", Applied(container));
    }

    /// <summary>A page shows the sheets without a title, and the set of the first one that has a title and is no alternate.</summary>
    [Theory]
    [InlineData("""<link rel="alternate stylesheet" title="A" href="a.css">""", "")]
    [InlineData("""<link rel="STYLESHEET Alternate" title="A" href="a.css">""", "")]
    [InlineData("""<link rel="alternate stylesheet" href="a.css"><link rel="alternate stylesheet" title="" href="b.css">""", "")]
    [InlineData("""<link rel="stylesheet" href="a.css"><link rel="stylesheet" title="B" href="b.css"><link rel="alternate stylesheet" title="C" href="c.css">""", "ab")]
    [InlineData("""<link rel="stylesheet" title="A" href="a.css"><link rel="stylesheet" title="B" href="b.css"><link rel="stylesheet" href="c.css">""", "ac")]
    [InlineData("""<link rel="alternate stylesheet" title="B" href="a.css"><link rel="stylesheet" title="B" href="b.css"><link rel="alternate stylesheet" title="B" href="c.css">""", "abc")]
    [InlineData("""<link rel="stylesheet" title="A" href="a.css"><link rel="stylesheet" title="a" href="b.css"><link rel="stylesheet" title=" A" href="c.css">""", "a")]
    [InlineData($"""<style title="A">#a {Wide}</style><style title="B">#b {Wide}</style><link rel="stylesheet" title="B" href="c.css">""", "a")]
    [InlineData("""<link rel="stylesheet" title="A" media="print" href="a.css"><link rel="stylesheet" title="B" href="b.css"><link rel="stylesheet" title="A" href="c.css">""", "c")]
    [InlineData("""<link rel="stylesheet" title="A"><link rel="icon" title="A" href="a.png"><link rel="stylesheet" title="B" href="b.css">""", "b")]
    [InlineData($"""<style title="A" type="text/plain">#a {Wide}</style><style title="B">#b {Wide}</style><link rel="stylesheet" title="A" href="c.css">""", "b")]
    [InlineData("""<link rel="stylesheet" title="A" type="text/less" href="a.css"><link rel="stylesheet" title="B" href="b.css"><link rel="stylesheet" title="A" href="c.css">""", "b")]
    [InlineData("""<link rel="stylesheet" title="A" type="text/css; charset=utf-8" href="a.css"><link rel="stylesheet" title="B" href="b.css">""", "a")]
    [InlineData("""<meta http-equiv="Default-Style" content="B"><link rel="stylesheet" title="A" href="a.css"><link rel="alternate stylesheet" title="B" href="b.css">""", "b")]
    [InlineData("""<link rel="stylesheet" title="A" href="a.css"><meta http-equiv="default-style" content="B"><link rel="stylesheet" title="B" href="b.css">""", "a")]
    [InlineData("""<meta http-equiv="default-style" content=""><link rel="stylesheet" title="A" href="a.css"><link rel="stylesheet" title="B" href="b.css">""", "a")]
    public void One_Set_Of_Sheets_Applies(string sheets, string applied)
    {
        Assert.Equal(applied, Applied(sheets));
    }

    /// <summary>What is in a template is not in use yet. The parser keeps it apart, and a host may have it among the elements.</summary>
    [Fact]
    public void A_Template_Names_No_Set()
    {
        var document = HtmlDocumentParser.ParseDocument(Page("""<link rel="stylesheet" title="A" href="a.css"><link rel="stylesheet" title="B" href="b.css">""")).Document;
        var first = document.Head!.ChildNodes.OfType<DomElement>().First(static e => e.LocalName == "link");
        var template = document.CreateElement("template");
        document.Head!.InsertBefore(template, first);
        template.AppendChild(first);
        using var container = Container();
        TestContent.SetDocument(container, document, null, "about:blank");
        container.PerformLayout();

        Assert.Equal("b", Applied(container));
    }

    /// <summary>
    /// A script that switches to another set disables all sheets with a title, and enables those of the set again. A host hands the
    /// page on with what is left of that in its markup.
    /// </summary>
    [Theory]
    [InlineData("""<link rel="stylesheet" title="A" href="a.css" disabled><link rel="alternate stylesheet" title="B" href="b.css"><link rel="alternate stylesheet" title="C" href="c.css" disabled>""", "b")]
    [InlineData("""<link rel="stylesheet" title="A" href="a.css"><link rel="alternate stylesheet" title="B" href="b.css" disabled><link rel="alternate stylesheet" title="C" href="c.css" disabled>""", "a")]
    [InlineData("""<link rel="stylesheet" title="A" href="a.css" disabled><link rel="stylesheet" title="B" href="b.css"><link rel="stylesheet" href="c.css">""", "bc")]
    [InlineData("""<link rel="stylesheet" href="a.css"><link rel="alternate stylesheet" title="B" href="b.css" disabled><link rel="alternate stylesheet" title="C" href="c.css">""", "ac")]
    [InlineData("""<link rel="stylesheet" title="A" type="text/less" href="a.css" disabled><link rel="alternate stylesheet" title="B" href="b.css">""", "")]
    public void A_Script_Switches_To_Another_Set(string sheets, string applied)
    {
        Assert.Equal(applied, Applied(sheets));
    }

    [Theory]
    [InlineData(Place.Frame)]
    [InlineData(Place.FrameInTree)]
    public void A_Frame_Has_Sets_Of_Its_Own(Place place)
    {
        const string InPage = """<link rel="stylesheet" href="a.css"><link rel="alternate stylesheet" title="B" href="b.css">""";
        const string InFrame = """<link rel="alternate stylesheet" title="A" href="c.css"><link rel="stylesheet" title="B" href="d.css">""";

        using var container = Lay(InFrame, place, InPage);

        Assert.Equal("d", Applied(container));
        Assert.Equal(40, container.GetElementRectangle("page-a")!.Value.Width, 0.5);
        Assert.NotEqual(40, container.GetElementRectangle("page-b")!.Value.Width, 0.5);
    }

    private const string Wide = "{ width: 40px }";

    /// <summary>The names of the sheets that apply: <c>a.css</c> makes the box <c>a</c> 40 pixels wide, and so on.</summary>
    private static string Applied(string sheets, Place place = Place.Window)
    {
        using var container = Lay(sheets, place);
        return Applied(container);
    }

    private static string Applied(HtmlContainer container) =>
        string.Concat("abcd".Where(name => Math.Abs(container.GetElementRectangle(name.ToString())!.Value.Width - 40) < 0.5));

    private static HtmlContainer Lay(string sheets, Place place = Place.Window, string sheetsAround = "", Action<string>? onLoad = null)
    {
        var container = Container(onLoad);
        if (place == Place.Window)
        {
            container.SetHtmlWithStyleSet(Page(sheets), null, "about:blank");
        }
        else
        {
            var frame = HtmlDocumentParser.ParseDocument(Page(sheets)).Document;
            var page = HtmlDocumentParser.ParseDocument(
                $"""<!DOCTYPE html><html><head>{sheetsAround}</head><body><div id="page-a" class="a"></div><div id="page-b" class="b"></div><iframe width="600" height="400"></iframe></body></html>""").Document;
            var iframe = page.Body!.ChildNodes.OfType<DomElement>().Single(static e => e.LocalName == "iframe");
            if (place == Place.Frame)
                container.ContentDocumentResolver = element => ReferenceEquals(element, iframe) ? frame : null;
            else
                iframe.AppendChild(new HostElement(page, DocumentBaseUrl.NestedDocumentRootName)).AppendChild(page.ImportNode(frame.DocumentElement!, true));

            TestContent.SetDocument(container, page, null, "about:blank");
        }

        container.PerformLayout();
        return container;
    }

    private static HtmlContainer Container(Action<string>? onLoad = null)
    {
        var container = TestContent.Container();
        container.MaxSize = new SizeF(600, 400);
        container.StylesheetLoad += (_, load) =>
        {
            onLoad?.Invoke(load.Src);
            var name = Path.GetFileNameWithoutExtension(load.Src);
            load.SetStyleSheet = name == "p" ? "p { font-size: 40px }" : $"#{name}, .{name} {Wide}";
        };
        return container;
    }

    private static string Page(string sheets) =>
        $$"""
        <!DOCTYPE html><html><head><style>div { width: 10px; height: 5px }</style>{{sheets}}</head><body>
        <p id="p" style="width: 1em">x</p><div id="a"></div><div id="b"></div><div id="c"></div><div id="d"></div></body></html>
        """;

    /// <summary>An element that no parser makes: the root that a host gives a document in a frame.</summary>
    private sealed class HostElement(DomDocument document, string name)
        : DomElement(document, DomName.CreateLocal(DomNamespaces.Html, name), DomNodeType.Element);
}
