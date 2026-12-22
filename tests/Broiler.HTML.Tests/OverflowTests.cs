using System.Drawing;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// Menus, tables and panes that scroll: what a box hides of the content that overflows it (CSS Overflow 3 §3.1), and what
/// that does to the page around it. What these pages show is what Chromium shows, apart from its scrollbars.
/// </summary>
public sealed class OverflowTests
{
    private const int Width = 200, Height = 100;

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
