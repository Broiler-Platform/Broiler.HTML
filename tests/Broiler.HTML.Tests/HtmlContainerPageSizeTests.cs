using System.Drawing;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// <see cref="HtmlContainer.PageSize"/>, the page a print path lays a document out on: a page
/// height that paginates, and the continuous default that does not.
/// </summary>
public sealed class HtmlContainerPageSizeTests
{
    private const string TwoSections =
        "<html><body style=\"margin:0\">" +
        "<div id=\"first\" style=\"height:50px\">first</div>" +
        "<div id=\"second\" style=\"break-before:page;height:50px\">second</div>" +
        "</body></html>";

    [Fact]
    public void A_Forced_Break_Starts_The_Next_Page_When_The_Layout_Paginates()
    {
        using var container = new HtmlContainer { AvoidAsyncImagesLoading = true, AvoidImagesLateLoading = true };
        container.SetHtmlWithStyleSet(TwoSections);
        container.MaxSize = new SizeF(300, 200);
        container.PageSize = new SizeF(300, 200);

        container.PerformLayout(new RectangleF(0, 0, 300, 200));

        Assert.Equal(new SizeF(300, 200), container.PageSize);
        RectangleF? second = container.GetElementRectangle("second");
        Assert.NotNull(second);
        Assert.True(second!.Value.Top >= 199.5f, $"The broken-to section starts at {second.Value.Top}, not on the second page.");
    }

    [Fact]
    public void The_Default_Page_Is_Continuous_Media()
    {
        using var container = new HtmlContainer { AvoidAsyncImagesLoading = true, AvoidImagesLateLoading = true };
        container.SetHtmlWithStyleSet(TwoSections);
        container.MaxSize = new SizeF(300, 200);

        container.PerformLayout(new RectangleF(0, 0, 300, 200));

        Assert.Equal(new SizeF(99999, 99999), container.PageSize);
        Assert.Equal(50f, container.GetElementRectangle("second")!.Value.Top, 1);
    }

    [Fact]
    public void A_Leading_Heading_Prints_On_The_First_Page()
    {
        // CSS 2.1's sample print sheet breaks before every h1; no browser does, and with that rule a
        // page that opens with its title printed a blank first page.
        using IDisposable print = Broiler.CSS.Dom.CssPagedMedia.Pin(300, 200);
        using var container = new HtmlContainer { AvoidAsyncImagesLoading = true, AvoidImagesLateLoading = true };
        container.SetHtmlWithStyleSet("<!DOCTYPE html><html><body><h1 id=\"title\">Title</h1><p>body</p></body></html>");
        container.MaxSize = new SizeF(300, 200);
        container.PageSize = new SizeF(300, 200);

        container.PerformLayout(new RectangleF(0, 0, 300, 200));

        Assert.True(container.GetElementRectangle("title")!.Value.Top < 100, "The heading was pushed off the first page.");
    }

    [Theory]
    [InlineData("<!DOCTYPE html><html><body>x</body></html>", false)]
    [InlineData("<html><body>x</body></html>", true)]
    public void The_Document_Mode_Survives_Where_The_Serialization_Drops_It(string html, bool quirks)
    {
        using var container = new HtmlContainer();
        container.SetHtmlWithStyleSet(html);

        Assert.Equal(quirks, container.IsQuirksMode);
        Assert.DoesNotContain("DOCTYPE", container.GetHtml(), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The end of a page is between two rows of a grid, or between two lines in a row that is longer than a page. Rows that are not at the end of
    /// one are not moved.
    /// </summary>
    /// <param name="above">How high the box above the grid is, on pages of 100 pixels.</param>
    /// <param name="items">What is in them, separated by waves, with a style in front of a bar.</param>
    /// <param name="lines">Where the lines are, each 20 pixels high.</param>
    [Theory]
    [InlineData(50, "one~two~three~four~five~six~seven~eight", "50 50 70 70 100 100 120 120")]
    [InlineData(70, "one<br>two~three~four<br>five~six", "100 120 100 140 160 140")]
    [InlineData(10, "one~1<br>2<br>3<br>4<br>5<br>6<br>7~two~three", "10 10 30 50 70 100 120 140 160 160")]
    [InlineData(70, "<img style=\"display:block;width:10px;height:40px\" src=\"PICTURE\">~two~three~four", "100 100 140 140")]
    [InlineData(40, "one~two~break-before:page|three~four", "40 40 100 100")]
    [InlineData(40, "break-after:page|one~two~three~four", "40 40 100 100")]
    public void A_Page_Ends_Between_The_Rows_Of_A_Grid(int above, string items, string lines)
    {
        string cells = string.Concat(items.Replace("PICTURE", TestContent.Picture()).Split('~').Select(static item => item.Split('|'))
            .Select(static item => $"<div style=\"{item[..^1].FirstOrDefault()}\">{item[^1]}</div>"));
        using var container = TestContent.Container();
        container.SetHtmlWithStyleSet($"<!DOCTYPE html><html><body style=\"margin:0;font:14px/20px sans-serif\"><div style=\"height:{above}px\"></div>"
            + $"<div style=\"display:grid;grid-template-columns:1fr 1fr\">{cells}</div></body></html>");
        container.MaxSize = container.PageSize = new SizeF(300, 100);

        container.PerformLayout(new RectangleF(0, 0, 300, 100));

        Assert.Equal(lines, string.Join(' ', LinesIn(container.LatestFragmentTree!).Select(static top => $"{Math.Floor(top / 10) * 10:0}")));

        static IEnumerable<float> LinesIn(Fragment fragment) =>
            (fragment.Lines ?? []).Where(static line => line.Inlines.Count > 0).Select(static line => line.Inlines[0].Y).Concat(fragment.Children.SelectMany(LinesIn));
    }
}
