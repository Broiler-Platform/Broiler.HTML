using System.Drawing;
using Broiler.HTML.Image;

namespace Broiler.HTML.Tests;

/// <summary>
/// The cells of a table are apart unless the page says otherwise for that table, also where the borders of the one around
/// it are collapsed. In a browser its style sheet sees to that, as <c>border-collapse</c> is inherited.
/// </summary>
/// <remarks>
/// The renderer's style sheet set the space between the cells and left this out. So a table in a table with collapsed
/// borders had collapsed ones too, and no space between its cells. The expected places are Chromium's.
/// </remarks>
public sealed class NestedTableTests
{
    /// <summary>The size of the table, and then the place of each cell in it and its size.</summary>
    private const string Apart = "54x18, 2,2 24x14, 28,2 24x14", Collapsed = "46x14, 1,1 22x12, 23,1 22x12";

    [Theory]
    [InlineData("<table class=\"c\"><tr><td>TABLE</td></tr></table>", Apart)]
    [InlineData("<table class=\"c\"><tr><td><section><div>TABLE</div></section></td></tr></table>", Apart)]
    [InlineData("<table class=\"c\"><tr><td><table><tr><td>TABLE</td></tr></table></td></tr></table>", Apart)]
    [InlineData("<table class=\"c\"><caption>TABLE</caption><tr><td></td></tr></table>", Apart)]
    [InlineData("<section class=\"c\">TABLE</section>", Apart)]
    // The page's own CSS comes before the style sheet of the renderer, and can go back to it.
    [InlineData("<style>table { border-collapse: collapse }</style><table><tr><td>TABLE</td></tr></table>", Collapsed)]
    [InlineData("<style>td table { border-collapse: collapse }</style><table><tr><td>TABLE</td></tr></table>", Collapsed)]
    [InlineData("<style>table { border-collapse: collapse } td table { border-collapse: revert }</style><table><tr><td>TABLE</td></tr></table>", Apart)]
    public void A_Table_Does_Not_Take_Collapsed_Borders_From_Outside(string body, string expected) =>
        Assert.Equal(expected, PlacesIn(body.Replace("TABLE", "<table id=\"t\"><tr><td id=\"a\"><div></div></td><td id=\"b\"><div></div></td></tr></table>")));

    /// <summary>Where they are collapsed there is no space between the cells, whatever the page says about it.</summary>
    [Theory]
    [InlineData("cellspacing=\"6\"")]
    [InlineData("style=\"border-spacing: 6px\"")]
    public void The_Space_Between_Its_Cells_Counts(string spacing) =>
        Assert.Equal("66x26, 6,6 24x14, 36,6 24x14", PlacesIn(
            $"<table class=\"c\"><tr><td><table id=\"t\" {spacing}><tr><td id=\"a\"><div></div></td><td id=\"b\"><div></div></td></tr></table></td></tr></table>"));

    /// <summary>The style sheet is about the element. What is only displayed as a table does inherit it.</summary>
    [Fact]
    public void Another_Element_Displayed_As_A_Table_Takes_Them() =>
        Assert.Equal(Collapsed, PlacesIn(
            "<table class=\"c\"><tr><td><section id=\"t\" style=\"display: table\"><section style=\"display: table-row\">" +
            "<section id=\"a\" class=\"cell\"><div></div></section><section id=\"b\" class=\"cell\"><div></div></section></section></section></td></tr></table>"));

    /// <summary>The size of the element <c>t</c> in <paramref name="body"/>, and where <c>a</c> and <c>b</c> are in it.</summary>
    private static string PlacesIn(string body)
    {
        using var container = TestContent.Container();
        container.MaxSize = new SizeF(800, 600);
        container.SetHtmlWithStyleSet(
            "<!DOCTYPE html><html><head><style>.c { border-collapse: collapse } td, .cell { border: 2px solid; padding: 0 } .cell { display: table-cell } " +
            "div:empty { width: 20px; height: 10px }</style></head><body>" + body + "</body></html>", null, "about:blank");
        container.PerformLayout();

        var table = Of("t");
        return string.Join(", ", new[] { "a", "b" }.Select(Of).Select(cell => $"{cell.X - table.X},{cell.Y - table.Y} {cell.Width}x{cell.Height}")
            .Prepend($"{table.Width}x{table.Height}"));

        RectangleF Of(string id) => container.GetElementRectangle(id) ?? throw new InvalidOperationException($"No #{id}.");
    }
}
