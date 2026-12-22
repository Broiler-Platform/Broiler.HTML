using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// Menus, tables and panes that scroll: what a box hides of the content that overflows it (CSS Overflow 3 §3.1), and what
/// that does to the page around it. What these pages show is what Chromium shows, apart from its scrollbars.
/// </summary>
public sealed class OverflowTests
{
    private const int Width = 200, Height = 100;

    private static readonly BColor Red = BColor.FromArgb(255, 204, 51, 51);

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
    [InlineData("overflow:hidden", "contents")]
    [InlineData("overflow:hidden", null, "inline-grid")]
    [InlineData("")]
    public void Cards_In_A_Grid_Stay_Side_By_Side(string declarations, string? around = null, string display = "grid")
    {
        string card = $"<div id=\"a\" style=\"{declarations}\"><div style=\"height:70px\"></div></div>";
        string body = $"<div style=\"display:{display};vertical-align:top;grid-template-columns:repeat(2,80px);gap:10px\">"
            + (around is null ? card : $"<div style=\"display:{around}\">{card}</div>")
            + $"<div id=\"b\" style=\"{declarations}\"><div style=\"height:40px\"></div></div></div>";

        Assert.Equal(new RectangleF(0, 0, 80, 70), PlaceIn(body, "a"));
        Assert.Equal(new RectangleF(90, 0, 80, 70), PlaceIn(body, "b"));
    }

    /// <summary>Layout is not told of it, but whoever reads what has been laid out is.</summary>
    [Fact]
    public void The_Finished_Page_Says_What_The_Items_Of_A_Grid_Do()
    {
        using var container = TiledPaint.Lay("<div style=\"display:grid;grid-template-columns:50px 50px\"><p style=\"overflow:auto\">a</p><p style=\"overflow:hidden\">b</p><p>c</p></div>", Width, Height);

        Assert.Equal(["auto", "hidden", "visible"], AllIn(container.LatestFragmentTree!).Where(static f => f.Style.TagName == "p").Select(static f => f.Style.Overflow));

        static IEnumerable<Fragment> AllIn(Fragment fragment) => fragment.Children.SelectMany(AllIn).Prepend(fragment);
    }

    private const string Tall = "<div style=\"width:50px;height:600px;background:#c33\"></div>", Wide = "<div style=\"width:600px;height:20px;background:#c33\"></div>";

    /// <summary>
    /// The page ends where its content does. It went on for what a box hides, so that a window could be scrolled to nothing,
    /// and an image that ends with the page had an empty end.
    /// </summary>
    [Theory]
    [InlineData("<div style=\"height:60px;overflow:hidden\">TALL</div>", 0, 200, 60)]
    [InlineData("<div style=\"height:0;overflow:hidden\">TALL</div>", 0, 200, 0)]
    [InlineData("<div style=\"height:60px;overflow:auto\">TALL</div><div style=\"margin-top:10px;height:20px\"></div>", 0, 200, 90)]
    [InlineData("<div style=\"height:60px;overflow:auto\">TALL</div><div style=\"position:absolute;top:100px;width:10px;height:20px\"></div>", 0, 200, 120)]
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
    [InlineData("<div style=\"width:80px;overflow:hidden\">WIDE</div>", 80, 20)]
    [InlineData("<div style=\"width:80px\"><div style=\"overflow:auto\">WIDE</div></div>", 80, 20)]
    [InlineData("<div style=\"max-width:80px;overflow:hidden\">WIDE</div>", 80, 20)]
    [InlineData("<div style=\"float:right;width:30px;height:20px\"></div><div style=\"width:80px;overflow:hidden\">WIDE</div>", 80, 40)]
    [InlineData("<div style=\"overflow:auto\">WIDE</div>", 600, 20)]
    [InlineData("<div style=\"height:50px\"></div>", 0, 50)]
    [InlineData("<div style=\"overflow:hidden\"><div style=\"float:left;width:80px;height:20px\"></div></div>", 80, 20)]
    [InlineData("<div style=\"width:30px;overflow:hidden\">WIDE</div><div style=\"overflow:hidden\"><div style=\"float:left;width:80px;height:20px\"></div></div>", 80, 40)]
    [InlineData("<div style=\"display:grid;width:160px;grid-template-columns:80px 80px\"><div style=\"height:20px;overflow:hidden\"></div><div style=\"height:20px\"></div></div>", 160, 20)]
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
    [InlineData("<div style=\"display:flex;flex-direction:column;height:100vh\"><div style=\"height:20px\"></div><div style=\"flex:1;overflow:auto\">TALL</div></div>", 620)]
    [InlineData("<div style=\"height:90px;overflow:auto\">TALL</div>", 90)]
    [InlineData("<div style=\"height:100vh;overflow:hidden\">TALL</div>", 100)]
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
