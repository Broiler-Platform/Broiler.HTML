using System.Drawing;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// The text of a <c>&lt;th&gt;</c> is where that of its row or its table is, or the text around the table. It is in the middle
/// only if there is no alignment there (HTML Standard §15.3.8).
/// </summary>
/// <remarks>
/// It was in the middle everywhere: with <c>table { text-align: left }</c> the headers did not stand over their columns.
/// What each cell has here is what it has in Chromium.
/// </remarks>
public sealed class HeaderCellAlignmentTests
{
    private const string Table = "<table><tr><th>header</th><td>cell</td></tr></table>";

    [Theory]
    [InlineData("<table style=\"text-align:left\"><tr><th>header</th></tr></table>", "left")]
    [InlineData("<table style=\"text-align:right\"><tbody><tr><th>header</th></tr></tbody></table>", "right")]
    [InlineData("<table style=\"text-align:end\"><tr><th>header</th></tr></table>", "end")]
    [InlineData("<style>table { text-align: justify }</style>" + Table, "justify")]
    [InlineData("<style>body { text-align: left }</style>" + Table, "left")]
    [InlineData("<div style=\"text-align:right\">" + Table + "</div>", "right")]
    [InlineData("<table><thead style=\"text-align:right\"><tr><th>header</th></tr></thead></table>", "right")]
    [InlineData("<table style=\"text-align:right\"><tr style=\"text-align:left\"><th>header</th></tr></table>", "left")]
    // By an attribute, too.
    [InlineData("<table><tr align=\"right\"><th>header</th></tr></table>", "-webkit-right")]
    [InlineData("<TABLE><THEAD ALIGN=LEFT><TR><TH>header</TH></TR></THEAD></TABLE>", "-webkit-left")]
    [InlineData("<table style=\"text-align:left\"><tr align=\"center\"><th>header</th></tr></table>", "-webkit-center")]
    // And in a table in a cell.
    [InlineData("<table style=\"text-align:left\"><tr><td>" + Table + "</td></tr></table>", "left")]
    public void It_Takes_The_Alignment_Of_Its_Row_Or_Table(string page, string expected) =>
        Assert.Equal(expected, AlignmentOf("th", page));

    [Theory]
    [InlineData(Table)]
    [InlineData("<table style=\"text-align:start\"><tr><th>header</th></tr></table>")]
    [InlineData("<table style=\"text-align:left\"><tr style=\"text-align:start\"><th>header</th></tr></table>")]
    // These place the table, and not what is in it.
    [InlineData("<table align=\"right\"><tr><th>header</th></tr></table>")]
    [InlineData("<div align=\"right\">" + Table + "</div>")]
    [InlineData("<table><tr><td align=\"right\">" + Table + "</td></tr></table>")]
    // A table on a page without a doctype takes no alignment from outside.
    [InlineData("<div style=\"text-align:right\">" + Table + "</div>", "")]
    public void It_Is_In_The_Middle_Where_There_Is_None(string page, string doctype = "<!DOCTYPE html>") =>
        Assert.Equal("center", AlignmentOf("th", page, doctype));

    [Theory]
    [InlineData("<table style=\"text-align:left\"><tr><th align=\"right\">header</th></tr></table>", "-webkit-right")]
    [InlineData("<table style=\"text-align:left\"><tr align=\"right\"><th style=\"text-align:center\">header</th></tr></table>", "center")]
    [InlineData("<style>th { text-align: center }</style><table style=\"text-align:left\"><tr><th>header</th></tr></table>", "center")]
    [InlineData("<style>* { text-align: left }</style>" + Table, "left")]
    // As Bootstrap has it.
    [InlineData("<style>th { text-align: inherit }</style>" + Table, "start")]
    [InlineData("<style>th { text-align: inherit }</style><table style=\"text-align:right\"><tr><th>header</th></tr></table>", "right")]
    public void Its_Own_Alignment_Counts_First(string page, string expected) =>
        Assert.Equal(expected, AlignmentOf("th", page));

    /// <summary>The header is over its column, and other cells are as they were.</summary>
    [Theory]
    [InlineData("left", 0)]
    [InlineData("start", null)]
    public void It_Stands_Over_Its_Column(string align, int? left)
    {
        string page = $"<table width=\"400\" cellspacing=\"0\" cellpadding=\"0\" style=\"text-align:{align}\"><tr><th>x</th></tr><tr><td>x</td></tr></table>";
        var text = Lay(page, "<!DOCTYPE html>", static container => container.CreateDisplayList().Items.OfType<DrawTextItem>().ToArray());

        Assert.Equal(0, text[1].Bounds.X, 1f);
        if (left is { } expected)
            Assert.Equal(expected, text[0].Bounds.X, 1f);
        else
            Assert.Equal(200, text[0].Bounds.X + text[0].Bounds.Width / 2, 1f);
    }

    private static string AlignmentOf(string tag, string page, string doctype = "<!DOCTYPE html>")
    {
        var tree = Lay(page, doctype, static container => container.LatestFragmentTree ?? throw new InvalidOperationException("No fragment tree."));
        var cell = Flatten(tree).Last(fragment => fragment.Style.TagName == tag);
        return cell.Style.TextAlign is { Length: > 0 } align ? align : "start";
    }

    private static T Lay<T>(string page, string doctype, Func<HtmlContainer, T> read)
    {
        using var container = new HtmlContainer
        {
            AvoidAsyncImagesLoading = true,
            AvoidImagesLateLoading = true,
            MaxSize = new SizeF(800, 600),
        };
        container.SetHtmlWithStyleSet(doctype + "<html><body style=\"margin:0\">" + page + "</body></html>", null, "about:blank");
        container.PerformLayout();
        return read(container);
    }

    private static IEnumerable<Fragment> Flatten(Fragment fragment) => fragment.Children.SelectMany(Flatten).Prepend(fragment);
}
