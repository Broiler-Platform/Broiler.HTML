using System.Drawing;
using Broiler.HTML.Image;
using Broiler.Layout.Diagnostics;
using static Broiler.HTML.Tests.ShownBoxes;

namespace Broiler.HTML.Tests;

/// <summary>
/// How large an SVG file is in a page that does not say it, or only in part (SVG 2 §8.2 and CSS 2.1 §10.3.2). These sizes are those of
/// Chromium.
/// </summary>
/// <remarks>
/// One without both sides was 300 by 150 pixels, and one side of it was taken for the whole. So a logo of 60 by 60 came out as 60 by 30.
/// </remarks>
public sealed class SvgPictureSizeTests
{
    /// <summary>A file whose drawing fills all of it.</summary>
    private static string File(string attributes) =>
        "data:image/svg+xml," + Uri.EscapeDataString($"<svg xmlns=\"http://www.w3.org/2000/svg\" {attributes}><rect width=\"100%\" height=\"100%\" fill=\"#36c\"/></svg>");

    /// <summary>A page of 200 pixels, on which a picture shows as this box.</summary>
    private static void AssertSize(string file, string style, string box, string page = "<div style=\"font-size:0\">{0}</div>") =>
        AssertShows(string.Format(page, $"<img src=\"{File(file)}\" {style}>"), box.Length == 0 ? "0 0 0 0 #fff" : box + " #36c");

    [Theory]
    // It has both sides, or one of them and a shape, from which the other one follows.
    [InlineData("width=\"60\" height=\"20\"", "0 0 60 20")]
    [InlineData("width=\"60\" height=\"20\" viewBox=\"0 0 3 1\"", "0 0 60 20")]
    [InlineData("width=\"60\" viewBox=\"0 0 2 2\"", "0 0 60 60")]
    [InlineData("height=\"30\" viewBox=\"0 0 4 1\"", "0 0 120 30")]
    [InlineData("width=\"60\" height=\"100%\" viewBox=\"0 0 3 1\"", "0 0 60 20")]
    // With a shape alone, it is as wide as there is room.
    [InlineData("viewBox=\"0 0 2 1\"", "0 0 200 100")]
    [InlineData("viewBox=\"0 0 4 1\" width=\"100%\" height=\"100%\"", "0 0 200 50")]
    [InlineData("viewBox=\"0 0 4 1\" width=\"50%\"", "0 0 200 50")]
    // Without one, a side that is open is that of anything without a size.
    [InlineData("width=\"60\"", "0 0 60 120")]
    [InlineData("height=\"30\"", "0 0 200 30")]
    [InlineData("", "0 0 200 120")]
    // One that can be stretched has no shape, and no side unless it has both.
    [InlineData("viewBox=\"0 0 4 1\" preserveAspectRatio=\"none\"", "0 0 200 120")]
    [InlineData("viewBox=\"0 0 4 1\" preserveAspectRatio=\" none slice\"", "0 0 200 120")]
    [InlineData("width=\"60\" viewBox=\"0 0 2 1\" preserveAspectRatio=\"none\"", "0 0 200 120")]
    [InlineData("height=\"30\" preserveAspectRatio=\"none\"", "0 0 200 120")]
    [InlineData("width=\"60\" height=\"20\" preserveAspectRatio=\"none\"", "0 0 60 20")]
    [InlineData("viewBox=\"0 0 4 1\" preserveAspectRatio=\"NONE\"", "0 0 200 50")]
    public void It_Has_The_Size_That_It_Asks_For(string file, string box) => AssertSize(file, "", box);

    /// <summary>What the page says about one side goes for the other one as well.</summary>
    [Theory]
    [InlineData("width=\"60\"", "0 0 60 30")]
    [InlineData("height=\"30\"", "0 0 60 30")]
    [InlineData("width=\"60\" height=\"60\"", "0 15 60 30")]
    [InlineData("style=\"width:60px\"", "0 0 60 30")]
    [InlineData("style=\"height:30px\"", "0 0 60 30")]
    [InlineData("style=\"width:50%\"", "0 0 100 50")]
    [InlineData("style=\"width:auto;height:3em;font-size:10px\"", "0 0 60 30")]
    [InlineData("style=\"max-width:60px\"", "0 0 60 30")]
    [InlineData("style=\"max-width:100%;height:auto\"", "0 0 200 100")]
    [InlineData("style=\"max-height:30px\"", "0 0 60 30")]
    [InlineData("style=\"display:block\"", "0 0 200 100")]
    [InlineData("style=\"display:block;margin:0 40px\"", "40 0 120 60")]
    [InlineData("style=\"border:solid #fff;border-width:0 20px;padding:0 10px\"", "30 0 140 70")]
    public void The_Page_Can_Give_It_A_Side(string style, string box) => AssertSize("viewBox=\"0 0 2 1\"", style, box);

    [Theory]
    [InlineData("<div style=\"font-size:0;width:80px\">{0}</div>", "", "0 0 80 40")]
    [InlineData("<div style=\"font-size:0;width:80px;padding-left:20px\">{0}</div>", "", "20 0 80 40")]
    [InlineData("<div style=\"font-size:0;width:160px\"><div style=\"width:50%\"><a href=\"#\">{0}</a></div></div>", "", "0 0 80 40")]
    [InlineData("<div style=\"font-size:0;width:80px\">{0}</div>", "style=\"float:left\"", "0 0 80 40")]
    [InlineData("<div style=\"font-size:0;width:80px\">{0}</div>", "style=\"float:right\"", "0 0 80 40")]
    // In a flex box, and in a grid.
    [InlineData("<div style=\"display:flex;width:80px\">{0}</div>", "", "0 0 80 40")]
    [InlineData("<div style=\"display:flex;width:80px\">{0}</div>", "style=\"width:40px\"", "0 0 40 20")]
    [InlineData("<div style=\"display:flex;flex-direction:column;width:80px\">{0}</div>", "", "0 0 80 40")]
    [InlineData("<div style=\"display:flex;flex-direction:column;align-items:center;width:80px\">{0}</div>", "", "0 0 80 40")]
    [InlineData("<div style=\"display:grid;width:80px\">{0}</div>", "", "0 0 80 40")]
    [InlineData("<div style=\"display:grid;grid-template-columns:80px 40px;width:120px\">{0}</div>", "", "0 0 80 40")]
    // What is around it, and leaves its width to it, has none.
    [InlineData("<div style=\"font-size:0;float:left\">{0}</div>", "", "")]
    [InlineData("<div style=\"font-size:0;display:inline-block\">{0}</div>", "", "")]
    [InlineData("<div style=\"font-size:0;position:absolute\">{0}</div>", "", "")]
    [InlineData("<div style=\"font-size:0;float:left\"><div style=\"width:80px\"></div>{0}</div>", "", "0 0 80 40")]
    [InlineData("<div style=\"font-size:0;float:left\">{0}</div>", "width=\"60\"", "0 0 60 30")]
    // One with a position goes by the box that this refers to.
    [InlineData("<div style=\"position:relative;width:80px;height:80px;padding:0 10px\">{0}</div>", "style=\"position:absolute;left:0;top:0\"", "0 0 100 50")]
    [InlineData("<div style=\"position:relative;width:80px;height:80px\"><p style=\"width:10px;margin:0\">{0}</p></div>", "style=\"position:absolute;left:20px;top:0\"", "20 0 60 30")]
    [InlineData("<div style=\"position:relative;width:80px;height:80px\">{0}</div>", "style=\"position:absolute;left:10%;right:10%;top:0\"", "8 0 64 32")]
    public void It_Is_As_Wide_As_There_Is_Room(string page, string style, string box) => AssertSize("viewBox=\"0 0 2 1\"", style, box, page);

    /// <summary>It does not make the box around it wider, but it does make it higher.</summary>
    [Fact]
    public void What_Is_Around_It_Goes_Around_It()
    {
        string image = $"<img src=\"{File("viewBox=\"0 0 2 1\"")}\" style=\"display:block\">";

        AssertShows($"<div style=\"width:80px;background:#fc0;padding:5px\">{image}</div><div style=\"width:20px;height:10px;background:#c33\"></div>", "0 0 90 50 #fc0, 5 5 80 40 #36c, 0 50 20 10 #c33");
        AssertShows($"<div style=\"float:left;background:#fc0;padding:5px\"><div style=\"width:60px;height:5px\"></div>{image}</div>", "0 0 70 45 #fc0, 5 10 60 30 #36c");
    }

    /// <summary>When the page gets another width, or another picture, so does it.</summary>
    [Fact]
    public void It_Follows_The_Page()
    {
        using var container = TiledPaint.Lay($"<img src=\"{File("viewBox=\"0 0 2 1\"")}\" style=\"display:block\">", 200, 120);
        Assert.Equal(new SizeF(200, 100), Shown(container));

        container.MaxSize = new SizeF(100, 120);
        container.PerformLayout();
        Assert.Equal(new SizeF(100, 50), Shown(container));

        container.PerformLayout();
        Assert.Equal(new SizeF(100, 50), Shown(container));

        static SizeF Shown(HtmlContainer container) => Assert.Single(container.CreateDisplayList().Items.OfType<Broiler.Layout.IR.DrawImageItem>()).DestRect.Size;
    }

    /// <summary>One with a side of its own has a size, too, as it has a shape.</summary>
    [Theory]
    [InlineData("width=\"30\" viewBox=\"0 0 3 2\"", "15 10 30 20")]
    [InlineData("height=\"20\" viewBox=\"0 0 3 2\"", "15 10 30 20")]
    [InlineData("width=\"30\" height=\"20\"", "15 10 30 20")]
    [InlineData("viewBox=\"0 0 3 2\"", "0 0 60 40")]
    public void It_Can_Be_Shown_In_Its_Own_Size(string file, string box) => AssertSize(file, "style=\"width:60px;height:40px;object-fit:none\"", box);

    /// <summary>Only a page with such a picture is laid out twice.</summary>
    [Theory]
    [InlineData("viewBox=\"0 0 2 1\"", "", 2)]
    [InlineData("viewBox=\"0 0 2 1\"", "width=\"60\"", 1)]
    [InlineData("viewBox=\"0 0 2 1\"", "height=\"30\"", 1)]
    [InlineData("width=\"60\" viewBox=\"0 0 2 1\"", "", 1)]
    [InlineData("", "", 1)]
    public void Other_Pages_Are_Laid_Out_Once(string file, string style, int passes)
    {
        LayoutPassCounter.Enabled = true;
        try
        {
            using var container = TiledPaint.Lay($"<img src=\"{File(file)}\" {style}>", 200, 120);
            LayoutPassCounter.Reset();
            container.MaxSize = new SizeF(190, 120);
            container.PerformLayout();
            Assert.Equal(passes, LayoutPassCounter.Passes);
        }
        finally
        {
            LayoutPassCounter.Enabled = false;
        }
    }

    /// <summary>Other elements show files, too.</summary>
    [Theory]
    [InlineData("<object data=\"{0}\" type=\"image/svg+xml\" style=\"display:block\"></object>", "0 0 200 100")]
    [InlineData("<object data=\"{0}\" type=\"image/svg+xml\" width=\"60\" style=\"display:block\"></object>", "0 0 60 30")]
    [InlineData("<picture><source srcset=\"{0}\"><img src=\"other.png\" width=\"60\" style=\"display:block\"></picture>", "0 0 60 30")]
    [InlineData("<style>i::before{{content:url(\"{0}\")}}</style><div style=\"font-size:0;width:60px\"><i></i></div>", "0 0 60 30")]
    public void Other_Elements_Show_It_As_Well(string page, string box) => AssertShows(string.Format(page, File("viewBox=\"0 0 2 1\"")), box + " #36c");
}
