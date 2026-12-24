using System.Drawing;
using Broiler.CSS;
using Broiler.Dom.Html;
using Broiler.Graphics.Color;
using Broiler.Graphics.Rendering;
using Broiler.Graphics.RenderList;
using Broiler.HTML.Core;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// Menus, code blocks, tables and panes that scroll: what a box hides of the content that overflows it, with
/// <c>overflow</c>, <c>overflow-x</c> and <c>overflow-y</c> (CSS Overflow 3 §3.1), and what that does to the page around it.
/// </summary>
/// <remarks>
/// <c>overflow-x</c> and <c>overflow-y</c> did nothing, and neither did <c>overflow</c> with two values. The entries of a long
/// menu ran out below it. What these pages show is what Chromium shows, apart from its scrollbars.
/// </remarks>
public sealed class OverflowTests
{
    private const int Width = 200, Height = 100;

    /// <summary>A box of 60 by 30 pixels whose content sticks out of it by 10, 20 and 30 pixels at its sides.</summary>
    private const string Content = "<div style=\"position:relative;left:-10px;top:-10px;width:90px;height:70px;background:#c33\"></div>";
    private const string Box = "margin:20px 0 0 30px;width:60px;height:30px;background:#ddd";

    private static readonly BColor Red = BColor.FromArgb(255, 204, 51, 51);

    /// <summary>What of the content is to be seen when the box clips in these directions.</summary>
    private static Rectangle Seen(string clips) => clips switch
    {
        "both" => new(30, 20, 60, 30),
        "across" => new(30, 10, 60, 70),
        "down" => new(20, 20, 90, 30),
        _ => new(20, 10, 90, 70),
    };

    private static void AssertClips(string page, string clips)
    {
        using var painted = TestContent.Paint(page, Width, Height);
        Assert.Equal(Seen(clips), PlaceOf(Red, painted));
        WindowPaint.AssertLikeAnImage(page);
    }

    /// <summary>The rectangle that has this colour, which must fill it.</summary>
    private static Rectangle PlaceOf(BColor colour, BBitmap picture)
    {
        var points = (from y in Enumerable.Range(0, picture.Height) from x in Enumerable.Range(0, picture.Width) where picture.GetPixel(x, y) == colour select new Point(x, y)).ToList();
        if (points.Count == 0)
            return Rectangle.Empty;

        var place = Rectangle.FromLTRB(points.Min(static p => p.X), points.Min(static p => p.Y), points.Max(static p => p.X) + 1, points.Max(static p => p.Y) + 1);
        Assert.Equal(place.Width * place.Height, points.Count);
        return place;
    }

    [Theory]
    [InlineData("overflow-y:auto", "both")]
    [InlineData("overflow-y:hidden", "both")]
    [InlineData("overflow-y:scroll", "both")]
    [InlineData("overflow-x:auto", "both")]
    [InlineData("overflow-x:hidden", "both")]
    [InlineData("overflow-x:scroll", "both")]
    [InlineData("overflow:hidden auto", "both")]
    [InlineData("overflow:auto hidden", "both")]
    [InlineData("overflow:hidden visible", "both")]
    [InlineData("overflow:visible hidden", "both")]
    [InlineData("overflow:clip auto", "both")]
    [InlineData("overflow:auto clip", "both")]
    [InlineData("overflow:clip clip", "both")]
    [InlineData("overflow-x:clip;overflow-y:hidden", "both")]
    [InlineData("overflow-x:clip", "across")]
    [InlineData("overflow-y:clip", "down")]
    [InlineData("overflow:clip visible", "across")]
    [InlineData("overflow:visible clip", "down")]
    [InlineData("overflow:visible visible", "neither")]

    // The later one counts, also if one of them is for both directions and the other is not.
    [InlineData("overflow:hidden;overflow-y:visible", "both")]
    [InlineData("overflow:clip;overflow-y:visible", "across")]
    [InlineData("overflow-y:auto;overflow:visible", "neither")]
    [InlineData("overflow-y:auto;overflow:clip visible", "across")]
    [InlineData("overflow:visible!important;overflow-y:auto", "neither")]
    [InlineData("overflow-y:auto!important;overflow:visible", "both")]

    // It can be written in other ways, or make no sense.
    [InlineData("OVERFLOW-Y:AUTO", "both")]
    [InlineData("--o:hidden auto;overflow:var(--o)", "both")]
    [InlineData("--o:auto;overflow-y:var(--o)", "both")]
    [InlineData("overflow-y:var(--none,auto)", "both")]
    [InlineData("/* x */overflow/**/:hidden auto", "both")]
    [InlineData("font-family:'a;overflow:visible';overflow:hidden", "both")]
    [InlineData("--o:sometimes;overflow-y:var(--o)", "neither")]
    [InlineData("overflow:auto auto auto", "neither")]
    [InlineData("overflow-y:auto;overflow-y:initial", "neither")]
    public void It_Clips_In_These_Directions(string declarations, string clips) =>
        AssertClips($"<div style=\"{Box};{declarations}\">{Content}</div>", clips);

    [Theory]
    [InlineData(".a{overflow-y:auto}.b{overflow:visible}", "neither")]
    [InlineData(".b{overflow:visible}.a{overflow-y:auto}", "both")]
    [InlineData(".a.b{overflow:visible}.a{overflow-y:auto}", "neither")]
    [InlineData(".a{overflow:visible!important}.a.b{overflow-y:auto}", "neither")]
    [InlineData(".a{overflow-y:auto}@media (min-width:1px){.a{overflow:visible}}", "neither")]
    [InlineData(".a{overflow:visible}@media (min-width:1px){.a{overflow-y:auto}}", "both")]
    [InlineData("@supports (display:grid){@media all{.a{overflow:hidden auto}}}", "both")]
    [InlineData("@layer one,two;@layer two{.a{overflow:visible}}@layer one{.a{overflow-y:auto}}", "neither")]
    [InlineData(".a{&.b{overflow:visible clip}}", "down")]
    public void Rules_For_One_Direction_And_For_Both_Compete(string rules, string clips)
    {
        AssertClips($"<style>{rules}</style><div class=\"a b\" style=\"{Box}\">{Content}</div>", clips);

        // The style attribute counts for more than all of them.
        AssertClips($"<style>{rules.Replace("!important", "", StringComparison.Ordinal)}</style><div class=\"a b\" style=\"{Box};overflow:visible\">{Content}</div>", "neither");
    }

    /// <summary>A style sheet that stands in for the browser's own is no different.</summary>
    [Fact]
    public void Rules_Of_The_User_Agent_Compete_Too()
    {
        using var container = TestContent.Container();
        container.MaxSize = new SizeF(Width, Height);
        container.SetHtmlWithStyleSet(
            $"<!DOCTYPE html><body style=\"margin:0\"><div style=\"{Box}\">{Content}</div>",
            new HtmlStyleSet(userAgentStyleSheet: new CssParser().ParseStyleSheet("html,body,div{display:block}div{overflow-y:auto}div{overflow:visible}")));
        container.PerformLayout();
        using var painted = new BBitmap(Width, Height);
        container.PerformPaint(painted, new RectangleF(0, 0, Width, Height));

        Assert.Equal(Seen("neither"), PlaceOf(Red, painted));
    }

    /// <summary>A box may show some of what it clips, but not one that scrolls.</summary>
    [Theory]
    [InlineData("overflow:clip", 25, 15, 70, 40)]
    [InlineData("overflow-x:clip", 25, 10, 70, 70)]
    [InlineData("overflow-y:clip", 20, 15, 90, 40)]
    [InlineData("overflow-x:hidden", 30, 20, 60, 30)]
    public void A_Margin_Moves_The_Edge(string declarations, int x, int y, int width, int height)
    {
        using var painted = TestContent.Paint($"<div style=\"{Box};overflow-clip-margin:5px;{declarations}\">{Content}</div>", Width, Height);

        Assert.Equal(new Rectangle(x, y, width, height), PlaceOf(Red, painted));
    }

    [Fact]
    public void It_Can_Be_Inherited()
    {
        AssertClips($"<div style=\"overflow-y:hidden;height:{Height}px\"><div style=\"{Box};overflow:inherit\">{Content}</div></div>", "both");
        AssertClips($"<div style=\"overflow-x:clip;width:{Width}px\"><div style=\"{Box};overflow-x:inherit\">{Content}</div></div>", "across");
    }

    /// <summary>Generated content is clipped like any other.</summary>
    [Fact]
    public void A_Pseudo_Element_Clips_Too()
    {
        const string Style = "display:block;width:60px;white-space:nowrap;overflow-x:hidden;background:#fd6";

        using var generated = TestContent.Paint($"<style>p::before{{content:'Some rather long words';{Style}}}</style><p></p>", Width, Height);
        using var written = TestContent.Paint($"<p><span style=\"{Style}\">Some rather long words</span></p>", Width, Height);

        TestContent.AssertSame(written, generated);
    }

    /// <summary>
    /// What the root element says holds for the window, and so does what the body says unless the root element says something
    /// itself (CSS Overflow 3 §3.3). Only then does the body clip like any other box.
    /// </summary>
    [Theory]
    [InlineData("html{overflow-x:hidden}", "neither")]
    [InlineData("html{overflow:scroll}", "neither")]
    [InlineData("body{overflow:hidden}", "neither")]
    [InlineData("body{overflow-x:hidden}", "neither")]
    [InlineData("body{overflow-x:clip}", "neither")]
    [InlineData("html{display:grid}body{overflow:hidden}", "neither")]
    [InlineData("html,body{overflow-x:hidden}", "both")]
    [InlineData("html{overflow-y:scroll}body{overflow-x:hidden}", "both")]
    [InlineData("html{overflow:clip visible}body{overflow-y:auto}", "both")]
    [InlineData("html,body{overflow-x:clip}", "across")]
    public void The_Overflow_Of_The_Body_Goes_To_The_Window(string rules, string clips)
    {
        using var container = TestContent.Container();
        container.MaxSize = new SizeF(Width, Height);
        Assert.Empty(TestContent.Render(container, $"<!DOCTYPE html><html><head><style>{rules}</style></head><body style=\"{Box}\">{Content}</body></html>", "https://example.test/"));
        using var painted = new BBitmap(Width, Height);
        container.PerformPaint(painted, new RectangleF(0, 0, Width, Height));

        Assert.Equal(Seen(clips), PlaceOf(Red, painted));
    }

    /// <summary>Scripts can add a second body, whose overflow is its own.</summary>
    [Fact]
    public void Only_The_First_Body_Speaks_For_The_Window()
    {
        var document = HtmlDocumentParser.ParseDocument("<!DOCTYPE html><html><head></head><body style=\"margin:0\"></body></html>").Document;
        var second = document.CreateElement("body");
        second.SetAttribute("style", $"{Box};overflow:hidden");
        var content = document.CreateElement("div");
        content.SetAttribute("style", "width:90px;height:70px;background:#c33");
        second.AppendChild(content);
        document.DocumentElement!.AppendChild(second);

        using var container = TestContent.Container();
        container.MaxSize = new SizeF(Width, Height);
        Broiler.Layout.DocumentModeContext.CurrentQuirksMode = false; // whoever hands over a document says its mode
        container.SetDocumentWithStyleSet(document);
        container.PerformLayout();
        using var painted = new BBitmap(Width, Height);
        container.PerformPaint(painted, new RectangleF(0, 0, Width, Height));

        Assert.Equal(Seen("both"), PlaceOf(Red, painted));
    }

    /// <summary>A box that scrolls lays out its content by itself, and one that only clips does not.</summary>
    [Theory]
    [InlineData("overflow-x:hidden", 60)]
    [InlineData("overflow-y:auto", 60)]
    [InlineData("overflow-x:clip", 20)]
    [InlineData("--o:sometimes;overflow-y:var(--o)", 20)]
    [InlineData("", 20)]
    public void Margins_Stay_In_A_Box_That_Scrolls(string declarations, float height) =>
        Assert.Equal(height, PlaceIn($"<div id=\"a\" style=\"{declarations}\"><div style=\"margin:20px 0;height:20px\"></div></div>", "a").Height);

    private static RectangleF PlaceIn(string body, string id)
    {
        using var container = TiledPaint.Lay(body, Width, Height);
        return Assert.NotNull(container.GetElementRectangle(id));
    }

    /// <summary>
    /// The items of a grid stay in their columns when they clip. Layout put them all below each other then, also with
    /// <c>overflow: hidden</c>, as cards with round corners have it.
    /// </summary>
    [Theory]
    [InlineData("overflow:hidden")]
    [InlineData("overflow:clip")]
    [InlineData("overflow-x:auto")]
    [InlineData("overflow-y:auto")]
    [InlineData("overflow-y:clip")]
    [InlineData("overflow:hidden", "contents")]
    [InlineData("overflow:hidden", null, "inline-grid")]
    [InlineData("overflow:hidden", null, "grid", "grid-auto-flow:column;grid-auto-columns:80px")]
    [InlineData("")]
    public void Cards_In_A_Grid_Stay_Side_By_Side(string declarations, string? around = null, string display = "grid", string columns = "grid-template-columns:repeat(2,80px)")
    {
        string card = $"<div id=\"a\" style=\"{declarations}\"><div style=\"height:70px\"></div></div>";
        string body = $"<div style=\"display:{display};vertical-align:top;{columns};gap:10px\">"
            + (around is null ? card : $"<div style=\"display:{around}\">{card}</div>")
            + $"<div id=\"b\" style=\"{declarations}\"><div style=\"height:40px\"></div></div></div>";

        Assert.Equal(new RectangleF(0, 0, 80, 70), PlaceIn(body, "a"));
        Assert.Equal(new RectangleF(90, 0, 80, 70), PlaceIn(body, "b"));
    }

    /// <summary>Cards below each other, in a grid without columns, keep their gaps and rows. Layout ignored both.</summary>
    [Theory]
    [InlineData("gap:10px", "", 30, 30, 70)]
    [InlineData("gap:10px", "width:100%", 30, 30, 70)]
    [InlineData("gap:10px;grid-auto-flow:row", "grid-column:auto", 30, 30, 70)]
    [InlineData("grid-template-rows:30px auto 40px", "", 30, 30, 60)]
    [InlineData("gap:10px;height:150px;grid-template-rows:auto 1fr auto", "", 30, 90, 130)]
    public void Cards_Below_Each_Other_Keep_Their_Gaps(string grid, string card, float top, float height, float next)
    {
        string body = $"<div style=\"display:grid;width:200px;{grid}\"><div style=\"height:20px\"></div><b style=\"position:absolute;width:50%\"></b>"
            + $"<div id=\"a\" style=\"overflow:hidden;{card}\"><div style=\"height:30px\"></div></div><div id=\"b\" style=\"height:20px\"></div></div>";

        Assert.Equal(new RectangleF(0, top, 200, height), PlaceIn(body, "a"));
        Assert.Equal(new RectangleF(0, next, 200, 20), PlaceIn(body, "b"));
    }

    /// <summary>
    /// The text of a pane that scrolls wraps in any grid without columns, and something in it that is too wide does not make it wider. It is
    /// only as wide as its content where a column is that does not take all of the grid.
    /// </summary>
    /// <param name="sizes">The size of the pane with text in it, with a table that is too wide, and with a little box.</param>
    [Theory]
    [InlineData("grid-template-rows:auto 1fr auto;height:90px", "", "200x70, 200x70, 200x70")]
    [InlineData("gap:10px", "", "200x40, 200x20, 200x20")]
    [InlineData("justify-content:center", "", "200x40, 200x20, 30x20")]
    [InlineData("grid-auto-flow:column", "", "200x40, 200x20, 115x20")]
    [InlineData("grid-auto-columns:60px;display:inline-grid;vertical-align:top", "", "60x160, 60x20, 60x20")]
    [InlineData("", "width:50%", "100x80, 100x20, 100x20")]
    [InlineData("", "grid-column:2", "200x40, 200x20, 115x20")]
    public void The_Text_Of_A_Pane_Wraps(string grid, string pane, string sizes)
    {
        string text = string.Concat(Enumerable.Repeat("<i style=\"display:inline-block;vertical-align:top;width:45px;height:20px\"></i> ", 8));
        string[] contents = [text, "<div style=\"width:300px;height:20px\"></div>", "<div style=\"width:30px;height:20px\"></div>"];

        Assert.Equal(sizes, string.Join(", ", contents.Select(PaneWith).Select(static size => $"{size.Width:0.#}x{size.Height:0.#}")));

        SizeF PaneWith(string content) => PlaceIn(
            $"<div style=\"width:200px;font-size:0\"><div style=\"display:grid;{grid}\"><div style=\"height:20px\"></div><div id=\"a\" style=\"overflow:auto;{pane}\">{content}</div></div></div>", "a").Size;
    }

    /// <summary>Layout is not told of it, but whoever reads what has been laid out is.</summary>
    [Fact]
    public void The_Finished_Page_Says_What_The_Items_Of_A_Grid_Do()
    {
        using var container = TiledPaint.Lay("<div style=\"display:grid;grid-template-columns:50px 50px\"><p style=\"overflow:auto\">a</p><p style=\"overflow:hidden\">b</p><p>c</p></div>", Width, Height);

        Assert.Equal(["auto", "hidden", "visible"], AllIn(container.LatestFragmentTree!).Where(static f => f.Style.TagName == "p").Select(static f => f.Style.Overflow));

        static IEnumerable<Fragment> AllIn(Fragment fragment) => fragment.Children.SelectMany(AllIn).Prepend(fragment);
    }

    /// <summary>An item that scrolls gets as narrow as its flex box wants, unless it has a minimum width.</summary>
    [Theory]
    [InlineData("overflow:hidden", 140)]
    [InlineData("overflow-x:auto", 140)]
    [InlineData("overflow-y:auto", 140)]
    [InlineData("overflow-x:auto;min-width:auto", 140)]
    [InlineData("overflow-x:auto;min-width:170px", 170)]
    [InlineData("overflow-x:auto;min-inline-size:170px", 170)]
    [InlineData("overflow-x:clip", 300)]
    [InlineData("", 300)]
    [InlineData("overflow-x:auto", 140, "inline-flex")]
    [InlineData("overflow-x:auto", 140, "flex", "contents")]
    public void A_Pane_Is_Narrower_Than_Its_Content(string declarations, float width, string display = "flex", string? around = null)
    {
        string pane = $"<div id=\"a\" style=\"flex:1;{declarations}\"><div style=\"width:300px;height:20px\"></div></div>";
        string body = $"<div style=\"display:{display};width:{Width}px\">"
            + (around is null ? pane : $"<div style=\"display:{around}\">{pane}</div>")
            + "<div style=\"flex:none;width:60px\"></div></div>";

        Assert.Equal(width, PlaceIn(body, "a").Width);
    }

    /// <summary>A picture that is cut to a square in a gallery.</summary>
    [Theory]
    [InlineData("overflow:hidden", 80)]
    [InlineData("overflow:hidden;min-height:90px", 90)]
    [InlineData("overflow:clip", 120)]
    public void A_Square_In_A_Grid_Is_Lower_Than_Its_Content(string declarations, float height) =>
        Assert.Equal(height, PlaceIn(
            $"<div style=\"display:grid;grid-template-columns:80px 80px;align-items:start\"><div id=\"a\" style=\"aspect-ratio:1;{declarations}\"><div style=\"height:120px\"></div></div></div>", "a").Height);

    private const string Tall = "<div style=\"width:50px;height:600px;background:#c33\"></div>", Wide = "<div style=\"width:600px;height:20px;background:#c33\"></div>";

    /// <summary>
    /// The page ends where its content does. It went on for what a box hides, so that a window could be scrolled to nothing,
    /// and an image that ends with the page had an empty end.
    /// </summary>
    [Theory]
    [InlineData("<div style=\"height:60px;overflow-y:auto\">TALL</div>", 0, 200, 60)]
    [InlineData("<div style=\"height:60px;overflow:hidden\">TALL</div>", 0, 200, 60)]
    [InlineData("<div style=\"height:0;overflow:hidden\">TALL</div>", 0, 200, 0)]
    [InlineData("<div style=\"height:60px;overflow-y:clip\">TALL</div>", 0, 200, 60)]
    [InlineData("<div style=\"height:60px;overflow-x:clip\">TALL</div>", 0, 200, 600)]
    [InlineData("<div style=\"height:60px;overflow:auto\">TALL</div><div style=\"margin-top:10px;height:20px\"></div>", 0, 200, 90)]
    [InlineData("<div style=\"height:60px;overflow:auto\">TALL</div><div style=\"position:absolute;top:100px;width:10px;height:20px\"></div>", 0, 200, 120)]
    [InlineData("<div style=\"overflow-x:auto\">WIDE</div>", 0, 200, 20)]
    [InlineData("<div style=\"width:80px;overflow:auto\">WIDE</div>WIDE", 0, 600, 40)]

    // A box that contains no menu does not hide it, and one that is moved does not take what it hides along.
    [InlineData("<div style=\"height:20px;overflow:auto\">TALL<div style=\"position:absolute;top:10px;width:10px;height:100px\"></div></div>", 0, 200, 110)]
    [InlineData("<div style=\"height:60px;overflow:auto;transform:translate(0,30px)\">TALL</div>", 0, 200, 90)]
    [InlineData("<div style=\"height:60px;overflow:auto\"><div style=\"transform:translate(0,30px)\">TALL</div></div>", 0, 200, 60)]
    [InlineData("<div style=\"height:60px;overflow:auto\"><div style=\"transform:translate(0,30px)\"><div style=\"position:relative\">TALL</div></div></div>", 0, 200, 60)]

    // What is fixed belongs to the window. An image that ends with the page has none, and leaves the room there was.
    [InlineData("<div style=\"height:20px;overflow:auto\">TALL</div><div style=\"position:fixed;top:0;width:50px;height:80px\"></div>", 100, 200, 20)]
    [InlineData("<div style=\"height:20px;overflow:auto\">TALL</div><div style=\"position:fixed;top:0;width:50px;height:80px\"></div>", 0, 200, 80)]
    [InlineData("<div style=\"height:20px\"></div><div style=\"position:fixed;top:0;width:50px;height:80px\"></div>", 0, 200, 20)]
    public void The_Page_Ends_Where_Its_Content_Shows(string body, float windowHeight, float width, float height) =>
        Assert.Equal(new SizeF(width, height), SizeOf(body, new SizeF(Width, windowHeight)));

    /// <summary>An image is as wide as what shows, too, if nothing says how wide it should be.</summary>
    [Theory]
    [InlineData("<div style=\"width:80px;overflow-x:auto\">WIDE</div>", 80, 20)]
    [InlineData("<div style=\"width:80px;overflow:hidden\">WIDE</div>", 80, 20)]
    [InlineData("<div style=\"width:80px\"><div style=\"overflow:auto\">WIDE</div></div>", 80, 20)]
    [InlineData("<div style=\"max-width:80px;overflow:hidden\">WIDE</div>", 80, 20)]
    [InlineData("<div style=\"width:80px;overflow-y:clip\">WIDE</div>", 600, 20)]
    [InlineData("<div style=\"float:right;width:30px;height:20px\"></div><div style=\"width:80px;overflow:hidden\">WIDE</div>", 80, 40)]
    [InlineData("<div style=\"overflow:auto\">WIDE</div>", 600, 20)]
    [InlineData("<div style=\"height:50px\"></div>", 0, 50)]
    [InlineData("<div style=\"overflow:hidden\"><div style=\"float:left;width:80px;height:20px\"></div></div>", 80, 20)]
    [InlineData("<div style=\"width:30px;overflow:hidden\">WIDE</div><div style=\"overflow:hidden\"><div style=\"float:left;width:80px;height:20px\"></div></div>", 80, 40)]
    [InlineData("<div style=\"display:grid;width:160px;grid-template-columns:80px 80px\"><div style=\"height:20px;overflow:hidden\"></div><div style=\"height:20px\"></div></div>", 160, 20)]
    [InlineData("<div style=\"width:30px;height:20px;overflow-x:auto;font:16px/20px sans-serif\">Donaudampfschifffahrt</div>", 30, 20)]
    public void An_Image_Is_As_Wide_As_What_Shows(string body, float width, float height) =>
        Assert.Equal(new SizeF(width, height), SizeOf(body, SizeF.Empty));

    private static SizeF SizeOf(string body, SizeF window)
    {
        using var container = TestContent.Container();
        container.MaxSize = window;
        Assert.Empty(TestContent.Render(container, "<!DOCTYPE html><body style=\"margin:0\">" + body.Replace("TALL", Tall).Replace("WIDE", Wide), "https://example.test/"));
        return container.ActualSize;
    }

    /// <summary>
    /// Many pages are a frame as high as the window, in which one box scrolls. In a window that can only scroll the page,
    /// what is in there can still be read.
    /// </summary>
    [Theory]
    [InlineData("<div style=\"height:100vh;overflow:auto\">TALL</div>", 600)]
    [InlineData("<div style=\"height:100vh;overflow-y:auto\">TALL</div>", 600)]
    [InlineData("<div style=\"height:100vh;overflow:hidden auto\">TALL</div>", 600)]
    [InlineData("<div style=\"display:flex;flex-direction:column;height:100vh\"><div style=\"height:20px\"></div><div style=\"flex:1;overflow:auto\">TALL</div></div>", 620)]
    [InlineData("<div style=\"height:90px;overflow:auto\">TALL</div>", 90)]
    [InlineData("<div style=\"height:100vh;overflow:hidden\">TALL</div>", 100)]
    [InlineData("<div style=\"height:100vh;overflow:auto hidden\">TALL</div>", 100)]
    public void A_Box_That_Ends_With_The_Window_Goes_On(string body, float height)
    {
        body = body.Replace("TALL", Tall, StringComparison.Ordinal);

        Assert.Equal(height, SizeOf(body, new SizeF(Width, Height)).Height);
        using var scrolled = TestContent.Paint(body, Width, Height, scroll: 300);
        Assert.Equal(height > Height ? new Rectangle(0, 0, 50, Height) : Rectangle.Empty, PlaceOf(Red, scrolled));
    }

    /// <summary>The same if the page is not drawn at the corner of the window.</summary>
    [Fact]
    public void It_Ends_With_The_Window_Where_The_Page_Lies()
    {
        using var container = TestContent.Container();
        container.MaxSize = new SizeF(Width, Height);
        container.Location = new PointF(10, 25);
        Assert.Empty(TestContent.Render(container, $"<!DOCTYPE html><body style=\"margin:0\"><div style=\"height:100vh;overflow:auto\">{Tall}</div>", "https://example.test/"));

        Assert.Equal(new SizeF(Width, 600), container.ActualSize);
    }

    /// <summary>Nobody can click what is not there.</summary>
    [Theory]
    [InlineData("overflow-y:auto", null)]
    [InlineData("overflow:hidden auto", null)]
    [InlineData("overflow-y:clip", null)]
    [InlineData("overflow-x:clip", "https://example.test/x")]
    [InlineData("", "https://example.test/x")]
    public void A_Link_That_Is_Hidden_Is_Not_Found(string declarations, string? link)
    {
        using var container = TiledPaint.Lay(
            $"<div style=\"width:60px;height:30px;{declarations}\"><a href=\"https://example.test/x\" style=\"display:block;width:50px;height:80px\">x</a></div>", Width, Height);

        Assert.Equal("https://example.test/x", container.GetLinkAt(new PointF(20, 20)));
        Assert.Equal(link, container.GetLinkAt(new PointF(20, 50)));
    }

    /// <summary>
    /// What is in a box without any room does not show, as in a closed menu, and what comes after it does. The window showed all
    /// of it.
    /// </summary>
    [Theory]
    [InlineData("height:0")]
    [InlineData("width:0;height:9px")]
    [InlineData("height:0;border-radius:9px")]
    [InlineData("height:0;overflow-y:clip;overflow-x:visible")]
    [InlineData("height:0;border-bottom:3px solid #26a")]
    public void A_Closed_Box_Shows_Nothing(string style)
    {
        const string Content = "<div style=\"height:40px;background:#c33\">Text<div style=\"height:20px;border-radius:9px;overflow:hidden;opacity:.5\"><div style=\"height:20px;background:#393\"></div></div><div style=\"position:relative;height:9px;background:#fd6\"></div></div>";
        string page = $"<div style=\"padding:20px\"><div style=\"overflow:hidden;{style}\">CONTENT</div><p style=\"margin:0;height:20px;background:#26a\">After</p></div>";
        foreach (Func<IBroilerRenderer> renderer in new Func<IBroilerRenderer>[] { static () => new BImageRenderer(), static () => new SmoothingRenderer() })
        {
            using var window = new WindowPaint(page.Replace("CONTENT", Content), renderer());
            using var empty = new WindowPaint(page.Replace("CONTENT", ""), renderer());

            Assert.Equal(Drawn(empty), Drawn(window));
            Assert.Equal("After", Assert.Single(window.Texts).Text.Text);
        }

        static IEnumerable<BRenderCommand> Drawn(WindowPaint window) => window.List.RenderList.Commands.Where(static command => command is BRenderCommand.FillRect or BRenderCommand.FillRoundedRect or BRenderCommand.DrawImage);
    }

    /// <summary>
    /// The bullets of a list lie in its padding, as in every browser. They lay in its margin, where a list that scrolls hides
    /// them, and one without a margin had none.
    /// </summary>
    [Theory]
    [InlineData("ul", "overflow-y:auto")]
    [InlineData("ol", "overflow:hidden")]
    public void A_List_That_Scrolls_Keeps_Its_Bullets(string tag, string declarations)
    {
        string List(string style) => $"<{tag} style=\"margin:0;font:16px/20px sans-serif;height:40px;{style}\"><li>One</li><li>Two</li></{tag}>";

        using var plain = TestContent.Paint(List(""), Width, Height);
        using var scrolling = TestContent.Paint(List(declarations), Width, Height);
        using var bare = TestContent.Paint(List("list-style:none"), Width, Height);

        TestContent.AssertSame(plain, scrolling);
        Assert.True(Enumerable.Range(0, 40).Any(y => Enumerable.Range(0, 40).Any(x => plain.GetPixel(x, y) != bare.GetPixel(x, y))), "There are no bullets.");
        Assert.Equal(40, PlaceIn($"<{tag} style=\"margin:0\"><li id=\"a\">One</li></{tag}>", "a").X);
        Assert.Equal(0, PlaceIn($"<{tag} style=\"margin:0;padding:0\"><li id=\"a\">One</li></{tag}>", "a").X);
        Assert.Equal(40, PlaceIn("<dl><dt>One</dt><dd id=\"a\">Two</dd></dl>", "a").X);
    }
}
