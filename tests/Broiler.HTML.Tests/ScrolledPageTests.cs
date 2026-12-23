using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;

namespace Broiler.HTML.Tests;

/// <summary>
/// A page that its host scrolls, which it does without a new layout: it sets <see cref="HtmlContainer.ScrollOffset"/> and
/// paints again. What sticks to the window is held in it, and what an anchor on the page places in it goes with that. What
/// is there can be pressed, too.
/// </summary>
/// <remarks>
/// Each picture is Chromium's, in a window of 1024 by 768 pixels. A header went away with the page, as only a layout moved
/// it, and that is of a page that is not scrolled. A menu stayed as far down the window as it is laid out down the page.
/// </remarks>
public sealed class ScrolledPageTests
{
    private const int Width = 1024, Height = 768;

    private const string Styles =
        "body{margin:0} .p{height:300px;background:#dddddd} .e{height:2000px;background:#ffffcc} .q{height:3000px;width:3000px;background:#eeeeee}" +
        ".s{height:50px;background:#cc3333;position:sticky} .t{height:30px;background:#2266aa;position:sticky} button{display:block;box-sizing:border-box;margin:0;border:0;padding:0}";

    private const string Before = "<div class=p></div>", Rest = "<div class=e></div>", After = "<div class=q></div>";

    private static readonly Dictionary<string, BColor> Colours = new()
    {
        ["before"] = new(0xDD, 0xDD, 0xDD), ["rest"] = new(0xFF, 0xFF, 0xCC), ["after"] = new(0xEE, 0xEE, 0xEE), ["white"] = new(0xFF, 0xFF, 0xFF),
        ["header"] = new(0xCC, 0x33, 0x33), ["other"] = new(0x22, 0x66, 0xAA), ["between"] = new(0xCC, 0xCC, 0xFF), ["green"] = new(0x33, 0x99, 0x33),
        ["purple"] = new(0x99, 0x33, 0x99), ["faded"] = new(229, 153, 128),
    };

    /// <summary>What there is from the top of the window down, and where each of it begins, wherever the page is scrolled to.</summary>
    [Theory]
    // At the top, until the end of the block that the header is in.
    [InlineData("<div><div class=s style=top:0></div>REST</div>",
        "0: 0 before 300 header 350 rest | 299: 0 before 1 header 51 rest | 400: 0 header 50 rest | 2290: 0 header 50 rest 60 after | 2320: 0 header 30 after")]
    // It is at whole pixels: 5% are 38.4.
    [InlineData("<div><div class=s style=top:5%></div>REST</div>", "0: 0 before 300 header 350 rest | 400: 0 rest 38 header 88 rest")]
    [InlineData("<div>REST<div class=s style=bottom:0></div><div style=height:500px></div></div>",
        "0: 0 before 300 rest 718 header | 400: 0 rest 718 header | 1600: 0 rest 700 header 750 white | 2300: 0 header 50 white 550 after")]
    [InlineData("<div>REST<div class=s style=top:0;bottom:0></div><div style=height:50px></div></div>",
        "0: 0 before 300 rest 718 header | 1600: 0 rest 700 header 750 white | 2290: 0 rest 10 header 60 white 110 after | 2370: 0 header 30 after")]
    // Two in one block lie over each other, unless the second one leaves room for the first.
    [InlineData("<div><div class=s style=top:0></div><div style=height:400px;background:#ccccff></div><div class=t style=top:0></div><div style=height:1600px;background:#ffffcc></div></div>",
        "400: 0 header 50 between 350 other 380 rest | 730: 0 header 20 other 50 rest | 760: 0 other 30 header 50 rest | 2310: 0 other 30 header 50 rest 70 after | 2330: 0 other 30 header 50 after")]
    [InlineData("<div><div class=s style=top:0></div><div style=height:400px;background:#ccccff></div><div class=t style=top:50px></div><div style=height:1600px;background:#ffffcc></div></div>",
        "400: 0 header 50 between 350 other 380 rest | 760: 0 header 50 other 80 rest")]
    // One in another.
    [InlineData("<div><div class=s style=top:0;height:400px><div class=t style=top:20px></div></div><div style=height:1000px;background:#ffffcc></div></div>",
        "310: 0 header 20 other 50 header 400 rest | 1500: 0 header 20 other 50 header 200 after | 1640: 0 header 20 other 50 header 60 after")]
    // By its z-index it goes under some of what comes by, and over the rest.
    [InlineData("<div><div class=s style=top:0;z-index:1></div><div style=height:200px;background:#ccccff></div><div style=position:relative;z-index:2;height:100px;background:#339933></div>" +
        "<div style=position:relative;height:100px;background:#993399></div>REST</div>",
        "520: 0 header 30 green 130 purple 230 rest | 560: 0 green 90 purple 190 rest | 640: 0 green 10 header 50 purple 110 rest")]
    // The heading of a table: its cells, or its row, or the group of its rows. What sums it up below sticks as well.
    [InlineData("<table style=border-spacing:0;width:1024px><tr><th class=s style=top:0;padding:0;height:50px></th></tr><tr><td class=e style=padding:0></td></tr></table>",
        "299: 0 before 1 header 51 rest | 400: 0 header 50 rest | 2290: 0 header 50 rest 60 after | 2330: 0 header 20 after")]
    [InlineData("<table style=border-spacing:0;width:1024px><tr style=position:sticky;top:0><th style=padding:0;height:50px;background:#cc3333></th></tr><tr><td class=e style=padding:0></td></tr></table>",
        "299: 0 before 1 header 51 rest | 400: 0 header 50 rest | 2290: 0 header 50 rest 60 after | 2330: 0 header 20 after")]
    [InlineData("<table style=border-spacing:0;width:1024px><thead style=position:sticky;top:0><tr><th style=padding:0;height:50px;background:#cc3333></th></tr></thead><tr><td class=e style=padding:0></td></tr></table>",
        "299: 0 before 1 header 51 rest | 400: 0 header 50 rest | 2290: 0 header 50 rest 60 after | 2330: 0 header 20 after")]
    [InlineData("<table style=border-spacing:0;width:1024px><tr><td class=e style=padding:0></td></tr><tfoot style=position:sticky;bottom:0><tr><th style=padding:0;height:50px;background:#cc3333></th></tr></tfoot></table>",
        "0: 0 before 300 rest 718 header | 400: 0 rest 718 header | 1600: 0 rest 700 header 750 after | 1650: 0 rest 650 header 700 after")]
    // A box that only clips stays on the page, and shows what sticks in it for as long as it is there. One that scrolls holds it.
    [InlineData("<div style=overflow:clip><div class=s style=top:0></div>REST</div>", "400: 0 header 50 rest | 2290: 0 header 50 rest 60 after | 2320: 0 header 30 after")]
    [InlineData("<div style=overflow:hidden><div class=s style=top:0></div>REST</div>", "400: 0 rest")]
    // What it clips itself goes with it.
    [InlineData("<div><div class=s style=top:0;overflow:hidden><div style=height:80px;background:#339933;margin-top:20px></div></div>REST</div>", "400: 0 header 20 green 50 rest")]
    // It sticks to where the window is before the page is transformed.
    [InlineData("<div style=transform:translateY(20px)><div class=s style=top:0></div>REST</div>", "400: 0 rest 20 header 70 rest | 2330: 0 header 40 after")]
    // What is fixed in it stays in the window, and what is absolute goes with it. In a box that is fixed it stays with this.
    [InlineData("<div><div class=s style=top:0><div style=position:fixed;top:200px;height:60px;width:1024px;background:#339933></div></div>REST</div>", "400: 0 header 50 rest 200 green 260 rest")]
    [InlineData("<div><div class=s style=top:0><div style=position:absolute;top:100%;height:60px;width:1024px;background:#339933></div></div>REST</div>",
        "0: 0 before 300 header 350 green 410 rest | 400: 0 header 50 green 110 rest")]
    [InlineData("<div style=position:fixed;top:100px;width:1024px;height:300px;background:#339933><div class=s style=top:0></div></div>REST",
        "0: 0 before 100 header 150 green 400 rest | 400: 0 rest 100 header 150 green 400 rest")]
    [InlineData("<div><div class=s style=top:0;opacity:.5></div>REST</div>", "400: 0 faded 50 rest")]
    public void What_Sticks_Is_Held_In_The_Window(string body, string expected)
    {
        using var container = Page(Before + body.Replace("REST", Rest) + After);
        Assert.Equal(expected, string.Join(" | ", expected.Split(" | ").Select(static part => int.Parse(part.Split(':')[0])).Select(
            scroll => $"{scroll}: {Down(container, scroll)}")));
    }

    /// <summary>Across the page a header goes with that, unless it has an inset for this as well.</summary>
    [Fact]
    public void A_Page_Is_Scrolled_Across()
    {
        using var container = Page(
            $"{Before}<div style=width:3000px;height:2000px><div class=s style=top:0;width:200px></div><div class=t style=left:10px;top:60px;width:200px;margin-left:300px></div></div>{After}");

        Assert.Equal((new Rectangle(0, 300, 200, 50), new Rectangle(300, 350, 200, 30)), Both(0, 0));
        Assert.Equal((new Rectangle(0, 0, 100, 50), new Rectangle(200, 60, 200, 30)), Both(100, 400));
        Assert.Equal((default, new Rectangle(10, 60, 200, 30)), Both(400, 400));

        (Rectangle, Rectangle) Both(int x, int y)
        {
            using var picture = Paint(container, x, y);
            return (BoxOf(picture, "header"), BoxOf(picture, "other"));
        }
    }

    /// <summary>
    /// The menu of a button is at that wherever the page is scrolled to. A script engine that shows it writes the button into
    /// its style by name (Broiler.HtmlBridge).
    /// </summary>
    [Theory]
    [InlineData("position-area:bottom span-right", "0: 300,640,120,60 | 400: 300,240,120,60 | 645: 300,0,120,55 | 750: none")]
    [InlineData("position-area:top", "0: 290,540,120,60 | 400: 290,140,120,60 | 645: 290,0,120,15")]
    [InlineData("position-area:right", "0: 400,590,120,60 | 580: 400,10,120,60 | 600: 400,0,120,60 | 620: 400,0,120,40")]
    [InlineData("top:anchor(bottom);left:100px", "0: 100,640,120,60 | 400: 100,240,120,60")]
    [InlineData("position-anchor:none;top:anchor(--a bottom);left:anchor(--a left)", "0: 300,640,120,60 | 400: 300,640,120,60")]
    [InlineData("position-anchor:none;top:80px;left:50px", "0: 50,80,120,60 | 400: 50,80,120,60")]
    [InlineData("position-anchor:none;position:absolute;top:640px;left:50px", "0: 50,640,120,60 | 400: 50,240,120,60")]
    public void A_Menu_Goes_With_Its_Button(string style, string expected)
    {
        using var container = Page(
            $"{Before}<div style=height:300px></div><button style=\"anchor-name:--a;margin-left:300px;width:100px;height:40px\"></button>{Menu(style)}{After}");
        AssertMenuAt(container, expected);
    }

    /// <summary>
    /// It changes sides once it does not fit where it is, and stays there for as long as it fits: also when the page is
    /// scrolled back.
    /// </summary>
    [Theory]
    [InlineData("position-area:bottom span-right;position-try-fallbacks:flip-block")]
    [InlineData("position-area:bottom span-right;position-try-fallbacks:--above")]
    [InlineData("top:anchor(bottom);left:anchor(left);position-try-fallbacks:--above-by-function")]
    public void A_Menu_Changes_Sides(string style)
    {
        using var container = Page(
            "<style>@position-try --above{position-area:top span-right} @position-try --above-by-function{top:auto;bottom:anchor(top)}</style>" +
            $"{Before}<div style=height:420px></div><button style=\"anchor-name:--a;margin-left:300px;width:100px;height:40px\"></button>{Menu(style)}{After}");
        AssertMenuAt(container,
            "0: 300,660,120,60 | 60: 300,600,120,60 | 400: 300,260,120,60 | 700: 300,60,120,60 | 725: 300,35,120,60 | 400: 300,360,120,60 | 40: 300,620,120,60 | 0: 300,660,120,60");
    }

    /// <summary>
    /// A button in a header that sticks takes its menu along, and so does one in a menu. One that is fixed in the window has its
    /// menu there, but not one that is on the page.
    /// </summary>
    [Fact]
    public void A_Menu_Goes_With_What_Its_Button_Goes_With()
    {
        const string Header = "<div class=s style=top:0><button style=\"anchor-name:--a;margin-left:200px;width:100px;height:40px\"></button></div><div style=height:1500px></div>";
        const string OnThePage = "position:absolute;position-area:bottom span-right;background:#339933";
        foreach (string menu in new[] { Menu("position-area:bottom span-right;background:#339933"), Menu(OnThePage), Menu(OnThePage, isShown: false) })
        {
            using var header = Page($"{Before}<div>{Header}</div>{menu}{After}");
            AssertMenuAt(header, "0: 200,340,120,60 | 299: 200,41,120,60 | 400: 200,40,120,60 | 1840: 200,0,120,60", "green");
        }

        // In the block of the header it goes above that at the end, where there is no room below, and stays there.
        using var block = Page($"{Before}<div style=position:relative>{Header}{Menu(OnThePage + ";position-try-fallbacks:flip-block", isShown: false)}</div>{After}");
        AssertMenuAt(block, "0: 200,340,120,60 | 400: 200,40,120,60 | 1780: none | 400: none | 0: 200,340,120,60", "green");

        using var submenu = Page(
            $"{Before}<div style=height:300px></div><button style=\"anchor-name:--b;margin-left:300px;width:100px;height:40px\"></button>" +
            $"{Menu("position-anchor:--b;position-area:bottom span-right;background:#eeeeee;anchor-name:--a")}{Menu("position-area:right span-bottom;background:#339933")}{After}");
        AssertMenuAt(submenu, "0: 420,640,120,60 | 400: 420,240,120,60", "green");

        const string Window = $"{Before}{Rest}<button style=\"position:fixed;left:200px;top:100px;anchor-name:--a;width:100px;height:40px\"></button>{After}";
        using var window = Page(Window + Menu("position-area:bottom span-right"));
        AssertMenuAt(window, "0: 200,140,120,60 | 400: 200,140,120,60");

        using var page = Page(Window + Menu("position:absolute;position-area:bottom span-right", isShown: false));
        AssertMenuAt(page, "0: 200,140,120,60 | 100: 200,40,120,60 | 400: none | 0: 200,140,120,60");
    }

    /// <summary>A background that is fixed to the window is so also in what stays there itself. It was as far down as the page was scrolled.</summary>
    [Theory]
    [InlineData("position:sticky;top:0")]
    [InlineData("position:fixed;top:0;width:100%")]
    public void A_Fixed_Background_Is_In_The_Window(string position)
    {
        using var container = Page(
            $"<div style=\"{position};height:100px;background:linear-gradient(#339933 50px,#993399 50px) fixed\"></div>{Rest}{After}");

        Assert.Equal("0 green 50 purple 100 rest", Down(container, 400));
    }

    /// <summary>
    /// A press goes to what is drawn: a link and a field in a header that sticks, and not what is behind it. A host that puts
    /// an editor over the field finds it there.
    /// </summary>
    [Fact]
    public void A_Press_Goes_To_What_Is_Drawn()
    {
        using var container = Page(
            $"{Before}<div><div class=s style=top:0><a id=home href=/home style=display:block;width:100px;height:50px></a>" +
            "<input id=field style=\"position:absolute;box-sizing:border-box;left:400px;top:10px;width:200px;height:30px\"></div>" +
            $"<a href=/rest style=display:block><div class=e></div></a></div><a href=/fixed style=\"position:fixed;left:300px;top:10px;width:50px;height:20px\"></a>{After}");
        Scroll(container, 0, 400);

        Assert.Equal(["/home", "/rest", "/fixed"], new[] { new PointF(50, 20), new PointF(50, 70), new PointF(310, 20) }.Select(container.GetLinkAt));
        Assert.Equal(new RectangleF(0, 400, 100, 50), container.GetElementRectangle("home"));

        var field = container.GetEditableInputAt(new PointF(450, 25));
        Assert.Equal(new RectangleF(400, 410, 200, 30), field?.Rectangle);
        Assert.Equal(field!.Rectangle, container.GetElementRectangle("field"));
        Assert.Null(container.GetEditableInputAt(new PointF(450, 60)));
        Assert.True(container.SetEditableInputValueAtDocumentPoint(new PointF(450, 425), "typed"));
        Assert.Equal("typed", container.GetEditableInputAt(new PointF(450, 25))?.Value);

        // Where it was laid out, there is the page now.
        Scroll(container, 0, 280);
        Assert.Equal(["/home", null], new[] { new PointF(50, 25), new PointF(50, 10) }.Select(container.GetLinkAt));
    }

    /// <summary>
    /// The text of a header that sticks, or of a menu, can be marked where it is, and the text of the page beside it. Where it
    /// was laid out has nothing to do with that.
    /// </summary>
    [Theory]
    [InlineData("position:sticky;top:0", 25)]
    [InlineData("position:fixed;top:0;left:0;right:0", 25)]
    [InlineData("position:fixed;position-anchor:--a;position-area:bottom span-right;width:1024px", 265)]
    public void Text_Is_Marked_Where_It_Is_Drawn(string position, float y)
    {
        using var container = Page(
            $"<body style=\"font:20px/50px monospace\">{Before}<div style=height:300px></div><button style=\"anchor-name:--a;width:100px;height:40px\"></button>" +
            $"<div style=\"{position};height:50px;background:#cc3333\">HEADER</div><div style=height:600px></div>{string.Concat(Enumerable.Range(0, 9).Select(static i => $"<p style=margin:0>line{i}</p>"))}{After}");

        // As it is drawn on a page that is scrolled, and one of the lines of that.
        float scroll = position.Contains("sticky", StringComparison.Ordinal) ? 700 : 400;
        Scroll(container, 0, scroll);
        float line = Assert.IsType<RectangleF>(WordAt(container, "line0")).Top;

        Assert.Equal("HEADER", Mark(container, y));
        Assert.Equal("line0", Mark(container, line + 5));
        Assert.True(container.HasSelectableTextAt(new PointF(20, y)));
    }

    /// <summary>The page can be painted for as long as there is no new one, although its boxes are gone.</summary>
    [Fact]
    public void A_Page_Is_Painted_Without_Its_Boxes()
    {
        using var container = Page(
            $"{Before}<div><div class=s style=top:0></div><button style=\"anchor-name:--a;width:100px;height:40px\"></button>{Rest}</div>{Menu("position-area:bottom span-right;background:#339933")}{After}");
        Assert.Equal("0 header 50 rest", Down(container, 400));

        container.SetHtmlWithStyleSet("<!DOCTYPE html><p>Another page", null, "https://example.test/next");

        Assert.Equal("0 header 50 rest", Down(container, 500));
    }

    // ── The pages ────────────────────────────────────────────────────────────

    /// <summary>A menu as a script engine that has shown it writes it, or one that is no popover.</summary>
    private static string Menu(string style, bool isShown = true) =>
        $"<div {(isShown ? "popover data-broiler-top-layer=1 data-broiler-state=popover-open" : "")} style=\"box-sizing:border-box;border:0;padding:0;margin:0;inset:auto;width:120px;height:60px;background:#cc3333;position:fixed;position-anchor:--a;{style}\"></div>";

    private static HtmlContainer Page(string body)
    {
        var container = TestContent.Container();
        container.PlacesAnchoredBoxes = true;
        container.MaxSize = new SizeF(Width, Height);
        Assert.Empty(TestContent.Render(container, $"<!DOCTYPE html><style>{Styles}</style>{body}", "https://example.test/"));
        return container;
    }

    private static void Scroll(HtmlContainer container, float x, float y) => container.ScrollOffset = new PointF(-x, -y);

    private static BBitmap Paint(HtmlContainer container, float x, float y)
    {
        Scroll(container, x, y);
        var picture = new BBitmap(Width, Height);
        picture.Clear(BColor.White);
        container.PerformPaint(picture, new RectangleF(0, 0, Width, Height));
        return picture;
    }

    /// <summary>What there is in the middle of the window from the top down, and where each of it begins.</summary>
    private static string Down(HtmlContainer container, float scroll)
    {
        using var picture = Paint(container, 0, scroll);
        var parts = new List<string>();
        string? last = null;
        for (int y = 0; y < Height; y++)
        {
            string name = NameOf(picture.GetPixel(500, y));
            if (name != last)
                parts.Add($"{y} {last = name}");
        }

        return string.Join(' ', parts);
    }

    private static string NameOf(BColor colour) => Colours.FirstOrDefault(known =>
        Math.Abs(known.Value.R - colour.R) <= 2 && Math.Abs(known.Value.G - colour.G) <= 2 && Math.Abs(known.Value.B - colour.B) <= 2).Key ?? colour.ToString();

    /// <summary>Where something with a colour of its own is in the window; empty if it is not there.</summary>
    private static Rectangle BoxOf(BBitmap picture, string name)
    {
        var colour = Colours[name];
        var (left, top, right, bottom) = (Width, Height, 0, 0);
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                if (picture.GetPixel(x, y) == colour)
                    (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x + 1), Math.Max(bottom, y + 1));
            }
        }

        return right > left ? Rectangle.FromLTRB(left, top, right, bottom) : default;
    }

    private static void AssertMenuAt(HtmlContainer container, string expected, string colour = "header") =>
        Assert.Equal(expected, string.Join(" | ", expected.Split(" | ").Select(static part => int.Parse(part.Split(':')[0])).Select(scroll =>
        {
            using var picture = Paint(container, 0, scroll);
            var box = BoxOf(picture, colour);
            return $"{scroll}: {(box.IsEmpty ? "none" : $"{box.X},{box.Y},{box.Width},{box.Height}")}";
        })));

    private static RectangleF? WordAt(HtmlContainer container, string text) =>
        container.CreateDisplayList().Items.OfType<Broiler.Layout.IR.DrawTextItem>().FirstOrDefault(item => item.Text == text)?.Bounds;

    /// <summary>Drags over a word that begins at the left edge of the window.</summary>
    private static string? Mark(HtmlContainer container, float y)
    {
        container.HandleMouseDown(new PointF(1, y));
        container.HandleMouseMove(new PointF(90, y), leftButton: true);
        container.HandleMouseUp(new PointF(90, y));
        return container.GetSelectedText()?.Trim();
    }
}
