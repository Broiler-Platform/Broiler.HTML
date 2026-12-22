using System.Drawing;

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
