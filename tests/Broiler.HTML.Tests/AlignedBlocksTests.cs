using System.Drawing;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// <c>&lt;center&gt;</c> and the <c>align</c> of a <c>&lt;div&gt;</c>, a <c>&lt;p&gt;</c> or a part of a table move the blocks in
/// them that are narrower than they are, and not only the text (HTML Standard §15.3.3, "align descendants").
/// </summary>
/// <remarks>
/// The pages of the nineties are in a table in a <c>&lt;center&gt;</c>, and so is most mail today, in a cell with
/// <c>align="center"</c>. All of it stood on the left. Where the blocks are here is where Chromium has them.
/// </remarks>
public sealed class AlignedBlocksTests
{
    private const string Cells = "<table width=\"100%\" cellspacing=\"0\" cellpadding=\"0\">";
    private const string Green = "height:10px;background:#00c800;";
    private const string Pixel = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==";

    /// <summary>A table, a box and an image, all 100 wide. Each is in the place of <c>BLOCK</c> once, or of its name.</summary>
    private static readonly (string Name, string Html)[] Blocks =
    [
        ("TABLE", $"<table cellspacing=\"0\" cellpadding=\"0\" style=\"width:100px;{Green}STYLE\"><tr><td></td></tr></table>"),
        ("BOX", $"<div style=\"width:100px;{Green}STYLE\"></div>"),
        ("IMAGE", $"<img src=\"{Pixel}\" style=\"display:block;width:100px;{Green}STYLE\">"),
    ];

    [Theory]
    [InlineData("<center>BLOCK</center>", 350)]
    [InlineData("<div align=\"center\">BLOCK</div>", 350)]
    [InlineData("<div align=\"middle\">BLOCK</div>", 350)]
    [InlineData("<DIV ALIGN=RIGHT>BLOCK</DIV>", 700)]
    [InlineData("<div align=\"left\">BLOCK</div>", 0)]
    [InlineData("<div align=\"left\" dir=\"rtl\">BLOCK</div>", 0)]
    [InlineData("<center dir=\"rtl\">BLOCK</center>", 350)]
    // In a cell, by its own attribute or by that of its row or of the rows.
    [InlineData(Cells + "<tr><td align=\"center\">BLOCK</td></tr></table>", 350)]
    [InlineData(Cells + "<tr><th align=\"right\">BLOCK</th></tr></table>", 700)]
    [InlineData(Cells + "<tr align=\"right\"><td>BLOCK</td></tr></table>", 700)]
    [InlineData(Cells + "<tbody align=\"center\"><tr><td>BLOCK</td></tr></tbody></table>", 350)]
    // However deep in it, and beside text. The nearest counts.
    [InlineData("<center><form><div>BLOCK</div></form></center>", 350)]
    [InlineData("<center>one <font size=\"2\">two <b>three BLOCK four</b></font> five</center>", 350)]
    [InlineData("<div align=\"right\"><center>BLOCK</center></div>", 350)]
    [InlineData("<center><div align=\"left\">BLOCK</div></center>", 0)]
    public void Center_And_Align_Move_The_Blocks_In_Them(string page, int left) => AssertLeft(page, string.Empty, left);

    [Theory]
    [InlineData("<div style=\"text-align:center\">BLOCK</div>")]
    [InlineData("<center><div style=\"text-align:center\">BLOCK</div></center>")]
    [InlineData("<h1 align=\"center\">BLOCK</h1>")]
    [InlineData("<form align=\"center\">BLOCK</form>")]
    [InlineData("<center><div align=\"justify\">BLOCK</div></center>")]
    // The page can say otherwise.
    [InlineData("<style>center { text-align: center }</style><center>BLOCK</center>")]
    [InlineData("<style>div { text-align: left }</style><div align=\"right\">BLOCK</div>")]
    // An item of a flex container or a grid is no block in it.
    [InlineData("<center style=\"display:flex\">BLOCK</center>")]
    [InlineData("<center style=\"display:grid;grid-template-columns:200px\">IMAGE</center>")]
    public void Any_Other_Alignment_Is_For_Text_Alone(string page) => AssertLeft(page, string.Empty, 0);

    [Theory]
    [InlineData("center", "margin:0", 350)]
    [InlineData("center", "margin:0 20px", 350)]
    [InlineData("center", "margin-left:auto", 700)]
    [InlineData("center", "margin-right:auto", 0)]
    [InlineData("right", "margin-right:30px", 670)]
    [InlineData("right", "margin:0 auto", 350)]
    [InlineData("center", "position:relative", 350)]
    [InlineData("center", "position:absolute;left:0;right:0", 0)]
    [InlineData("center", "float:right;margin:0 20px", 680)]
    // As wide as there is room, it stays where its margins put it, unless it may not be that wide.
    [InlineData("center", "width:100%;margin:0 20px", 20)]
    [InlineData("center", "width:100%;max-width:100px", 350)]
    public void A_Block_Has_Margins_And_A_Position_Of_Its_Own(string align, string style, int left) =>
        AssertLeft($"<div align=\"{align}\">BLOCK</div>", style, left);

    /// <summary>An image in a line is a part of the text, and moves with it, margins and all.</summary>
    [Fact]
    public void An_Image_In_A_Line_Keeps_Its_Margins() => AssertLeft("<center>IMAGE</center>", "display:inline;margin-left:100px", 400);

    /// <summary>
    /// It is the table that is aligned, and not what is in its cells, as the text was where the page has a doctype. A
    /// <c>&lt;div&gt;</c> laid out as a table hands the alignment on like any other.
    /// </summary>
    [Theory]
    [InlineData("<center><table width=\"400\" cellspacing=\"0\" cellpadding=\"0\"><tr><td>BLOCK</td></tr></table></center>", 200)]
    [InlineData("<div align=\"right\"><table width=\"400\" cellspacing=\"0\" cellpadding=\"0\"><tr><td>BLOCK</td></tr></table></div>", 400)]
    [InlineData("<center><div style=\"display:table;width:400px\"><div style=\"display:table-cell\">BLOCK</div></div></center>", 350)]
    public void What_Is_In_A_Table_Is_Not_Aligned_With_It(string page, int left)
    {
        AssertLeft(page, string.Empty, left);

        if (page.Contains("<table", StringComparison.Ordinal))
            Assert.Equal(left, Paint(page.Replace("BLOCK", "text", StringComparison.Ordinal)).OfType<DrawTextItem>().First().Bounds.X, 1f);
    }

    /// <summary>The legend stands in the border of its fieldset, at the start or where its own <c>align</c> says.</summary>
    [Theory]
    [InlineData("<center>FIELDSET</center>", "", 250)]
    [InlineData("<div align=\"right\">FIELDSET</div>", "", 500)]
    [InlineData("<center>FIELDSET</center>", "align=\"center\"", 350)]
    [InlineData("<center>FIELDSET</center>", "align=\"right\"", 450)]
    [InlineData("FIELDSET", "", 0)]
    [InlineData("FIELDSET", "align=\"center\"", 100)]
    [InlineData("FIELDSET", "align=\"right\"", 200)]
    [InlineData("<div dir=\"rtl\">FIELDSET</div>", "align=\"left\"", 500)]
    [InlineData("<div dir=\"rtl\" style=\"text-align:center\">FIELDSET</div>", "style=\"width:100%;padding:0 5px;background:#00c800\"", 490)]
    public void A_Legend_Is_Where_Its_Own_Align_Says(string page, string legend, int left)
    {
        string fieldset = $"<fieldset style=\"width:300px;margin:0;border:0;padding:0\"><legend {legend} STYLE><div style=\"width:100px;height:10px\"></div></legend></fieldset>"
            .Replace("STYLE", legend.Contains("style", StringComparison.Ordinal) ? string.Empty : "style=\"padding:0;background:#00c800\"", StringComparison.Ordinal);

        Assert.Equal(left, Left(page.Replace("FIELDSET", fieldset, StringComparison.Ordinal)));
    }

    /// <summary>A line is in the middle by itself, and its <c>align</c> moves it from there.</summary>
    [Theory]
    [InlineData("<hr width=\"100\" LINE>", 350)]
    [InlineData("<hr width=\"100\" align=\"center\" LINE>", 350)]
    [InlineData("<hr width=\"100\" align=\"left\" LINE>", 0)]
    [InlineData("<HR WIDTH=100 ALIGN=RIGHT LINE>", 700)]
    [InlineData("<center><hr width=\"100\" LINE></center>", 350)]
    [InlineData("<center><hr width=\"100\" align=\"left\" LINE></center>", 0)]
    [InlineData("<div align=\"right\"><hr width=\"100\" LINE></div>", 350)]
    [InlineData("<style>hr { margin: 0 }</style><hr width=\"100\" LINE>", 0)]
    [InlineData("<style>hr { margin: 0 }</style><div align=\"right\"><hr width=\"100\" LINE></div>", 700)]
    [InlineData("<style>hr { margin: 0 20px }</style><center><hr LINE></center>", 20)]
    public void A_Line_Is_In_The_Middle(string page, int left)
    {
        const string Line = $"style=\"border:0;{Green}\"";
        Assert.SkipUnless(Left($"<hr style=\"width:100px;margin:0 auto;border:0;{Green}\">") == 350,
            "This Broiler.Layout has no auto margins for lines, as 0.1.0-preview.28 has none.");

        Assert.Equal(left, Left(page.Replace("LINE", Line, StringComparison.Ordinal)));
    }

    private static void AssertLeft(string page, string style, int left)
    {
        foreach (var (name, html) in Blocks)
        {
            string placeholder = page.Contains("BLOCK", StringComparison.Ordinal) ? "BLOCK" : name;
            if (!page.Contains(placeholder, StringComparison.Ordinal))
                continue;

            string block = html.Replace("STYLE", style, StringComparison.Ordinal);
            Assert.Equal((name, left), (name, Left(page.Replace(placeholder, block, StringComparison.Ordinal))));
        }
    }

    /// <summary>The left edge of the green area on a page that is 800 wide.</summary>
    private static int Left(string page) => Paint(page).OfType<FillRectItem>()
        .Where(static item => item.Color is { R: 0, G: 200, B: 0 })
        .Select(static item => (int)Math.Round(item.Bounds.X)).Distinct().Single();

    private static IReadOnlyList<DisplayItem> Paint(string page)
    {
        using var container = new HtmlContainer
        {
            AvoidAsyncImagesLoading = true,
            AvoidImagesLateLoading = true,
            MaxSize = new SizeF(800, 600),
        };
        container.SetHtmlWithStyleSet("<!DOCTYPE html><html><body style=\"margin:0\">" + page + "</body></html>", null, "about:blank");
        container.PerformLayout();
        return container.CreateDisplayList().Items;
    }
}
