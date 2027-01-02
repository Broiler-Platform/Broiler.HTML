using System.Drawing;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>A list is indented at the side where its lines begin, and its markers are there. All places are Chromium's.</summary>
/// <remarks>
/// The indent was at the left of each list. From right to left, the text began at the edge of the page, and the markers were at its
/// other side.
/// </remarks>
public sealed class RightToLeftListTests
{
    private static HtmlContainer Page(string html)
    {
        var container = TestContent.Container();
        container.MaxSize = new SizeF(400, 200);
        Assert.Empty(TestContent.Render(container, "<!DOCTYPE html><style>body{margin:0;font:16px/20px sans-serif}</style>" + html, "https://example.test/"));
        return container;
    }

    /// <summary>How far the element with the id <c>i</c> is from the left and from the right of the window.</summary>
    private static (float Left, float Right) Indent(string html)
    {
        using var container = Page(html);
        var place = container.GetElementRectangle("i")!.Value;
        return (place.Left, 400 - place.Right);
    }

    [Theory]
    [InlineData("<ul>ITEM</ul>", 40, 0)]
    [InlineData("<ul dir=rtl>ITEM</ul>", 0, 40)]
    [InlineData("<ol dir=rtl>ITEM</ol>", 0, 40)]
    [InlineData("<menu dir=rtl>ITEM</menu>", 0, 40)]
    [InlineData("<ul style='direction:rtl'>ITEM</ul>", 0, 40)]
    [InlineData("<div dir=rtl><ul>ITEM</ul></div>", 0, 40)]
    [InlineData("<div dir=rtl><ul dir=ltr>ITEM</ul></div>", 40, 0)]
    [InlineData("<ul><li><ul dir=rtl>ITEM</ul></ul>", 40, 40)]
    [InlineData("<ul dir=rtl><li><ul>ITEM</ul></ul>", 0, 80)]
    [InlineData("<dl><dd id=i>x</dl>", 40, 0)]
    [InlineData("<dl dir=rtl><dd id=i>x</dl>", 0, 40)]
    public void It_Is_Indented_Where_Its_Lines_Begin(string html, float left, float right) =>
        Assert.Equal((left, right), Indent(html.Replace("ITEM", "<li id=i>x</li>")));

    /// <summary>A page resets the indent in many ways, and none of them goes by the direction.</summary>
    [Theory]
    [InlineData("padding:0", 0, 0, 0, 0)]
    [InlineData("padding-left:0", 0, 0, 0, 40)]
    [InlineData("padding-right:0", 40, 0, 0, 0)]
    [InlineData("padding-left:20px", 20, 0, 20, 40)]
    [InlineData("padding-right:20px", 40, 20, 0, 20)]
    [InlineData("padding:1px 2px 3px 4px", 4, 2, 4, 2)]
    [InlineData("padding-inline-start:0", 0, 0, 0, 0)]
    [InlineData("padding-inline:5px 9px", 5, 9, 9, 5)]
    [InlineData("padding-inline-start:10px;padding-left:20px", 20, 0, 20, 10)]
    [InlineData("padding-left:20px;padding-inline-start:10px", 10, 0, 20, 10)]
    public void The_Page_Can_Reset_The_Indent(string style, float left, float right, float leftInRtl, float rightInRtl)
    {
        string[] pages =
        [
            $"<style>ul{{{style}}}</style><ul DIR><li id=i>x</ul>",
            $"<style>body *{{{style}}}body li{{padding:0}}</style><ul DIR><li id=i>x</ul>",
            $"<ul DIR style='{style}'><li id=i>x</ul>",
        ];

        foreach (string page in pages)
        {
            Assert.Equal((left, right), Indent(page.Replace("DIR", "")));
            Assert.Equal((leftInRtl, rightInRtl), Indent(page.Replace("DIR", "dir=rtl")));
        }
    }

    /// <summary>The marker is in the indent, beside the text, and a number has its full stop on the side of the text.</summary>
    [Fact]
    public void Its_Number_Is_Beside_The_Text()
    {
        using var container = Page("<ol dir=rtl><li>\u05D0</ol>");

        var words = WordsOf(container.LatestFragmentTree!).OrderBy(static word => word.X).ToList();
        Assert.Equal(["\u05D0", " .", "1"], words.Select(static word => word.Text));
        Assert.Equal(360, words[1].X, 0.1f);
        Assert.InRange(words[2].X, 361, 390);
    }

    /// <summary>A list without an indent has its markers outside of the page. Only one that runs from left to right is scrolled to them.</summary>
    [Theory]
    [InlineData("<body><ul dir=rtl style='padding:0'><li>x</ul>", true)]
    [InlineData("<body dir=rtl><ul style='padding:0'><li>x</ul>", false)]
    [InlineData("<html dir=rtl><ul style='padding:0'><li>x</ul>", false)]
    [InlineData("<html dir=rtl><body dir=ltr><ul dir=rtl style='padding:0'><li>x</ul>", true)]
    [InlineData("<body><div style='position:absolute;left:390px;width:50px;height:9px'></div>", true)]
    [InlineData("<body dir=rtl><div style='position:absolute;left:390px;width:50px;height:9px'></div>", false)]
    public void What_Sticks_Out_At_The_Right_Widens_Only_A_Page_That_Begins_At_The_Left(string html, bool widens)
    {
        using var container = Page(html);

        Assert.Equal(widens, container.ActualSize.Width > 401);
    }

    private static IEnumerable<InlineFragment> WordsOf(Fragment fragment) =>
        (fragment.Lines ?? []).SelectMany(static line => line.Inlines).Where(static word => !string.IsNullOrWhiteSpace(word.Text))
            .Concat(fragment.Children.SelectMany(WordsOf));
}
