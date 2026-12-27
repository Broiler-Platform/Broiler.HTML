using System.Drawing;

namespace Broiler.HTML.Tests;

/// <summary>
/// An <c>&lt;svg&gt;</c> with a <c>viewBox</c> and without a width is as wide as its ratio makes its height, whatever that is given
/// in (SVG 2 §8.2, CSS 2.1 §10.3.2).
/// </summary>
/// <remarks>
/// <para>
/// It was so only for a height in pixels. Beside any other its width was <c>100%</c>: an icon with <c>height: 1em</c> was as wide as
/// its block, with the drawing in the middle, and the text after it was on the next line. One with <c>height="24"</c> and
/// <c>height: 100%</c> in a block without a height was even a square that wide.
/// </para>
/// <para>
/// Every place and size here is the one Chromium 159 gives. The ratio is 2, and an em is 16px.
/// </para>
/// </remarks>
public sealed class SvgWidthTests
{
    /// <summary>On a line, as a block, as a float and positioned, in a block of 300px by 60px.</summary>
    [Theory]
    [InlineData("", "height:2em", "64x32")]
    [InlineData("", "height:2em;font-size:10px", "40x20")]
    [InlineData("", "height:2rem", "64x32")]
    [InlineData("", "height:18pt", "48x24")]
    [InlineData("", "height:calc(1em + 8px)", "48x24")]
    [InlineData("height='2em'", "", "64x32")]
    [InlineData("height='24'", "height:2em", "64x32")]
    [InlineData("", "height:2em;aspect-ratio:1", "32x32")]

    // Within limits, and with an inside that is smaller than itself.
    [InlineData("", "height:2em;max-height:12px", "24x12")]
    [InlineData("", "height:1em;min-height:36px", "72x36")]
    [InlineData("", "height:2em;padding:4px", "72x40")]
    [InlineData("", "height:2em;padding:4px;box-sizing:border-box", "56x32")]

    // In percent of the 60px.
    [InlineData("", "height:100%", "120x60")]
    [InlineData("", "height:50%", "60x30")]
    [InlineData("height='50%'", "", "60x30")]
    [InlineData("height='24'", "height:50%", "60x30")]

    // Of its content, which is what the attribute says.
    [InlineData("height='24'", "height:fit-content", "48x24")]
    [InlineData("height='24'", "height:max-content", "48x24")]
    [InlineData("height='24'", "height:min-content", "48x24")]
    [InlineData("height='1em'", "height:fit-content", "32x16")]
    public void It_Is_As_Wide_As_Its_Height_Makes_It(string attributes, string style, string size)
    {
        foreach (string place in (string[])["vertical-align:top", "display:block", "float:left", "position:absolute"])
        {
            using var page = Page("position:relative;height:60px", attributes, $"{place};{style}");
            Assert.Equal($"{place} 0,0 {size}", $"{place} {Place(page, "svg")}");
        }
    }

    /// <summary>A percentage of a height that is not given is <c>auto</c>, and the attribute counts.</summary>
    [Theory]
    [InlineData("height='24'", "48x24")]
    [InlineData("height='1em'", "32x16")]
    [InlineData("", "300x150")]
    public void A_Percentage_Of_Nothing_Is_No_Height(string attributes, string size)
    {
        foreach (string height in (string[])["100%", "50%"])
        {
            using var page = Page("", attributes, $"display:block;height:{height}");
            Assert.Equal($"{height} 0,0 {size}", $"{height} {Place(page, "svg")}");
        }
    }

    /// <summary>
    /// Nor is a percentage of a block whose own height is a percentage of nothing. And the size stays the same each time the page is
    /// laid out, as it is when the window gets another size.
    /// </summary>
    /// <remarks>
    /// Broiler.Layout 0.1.0-preview.28 takes such a percentage of the height that the block has so far, or had in the last layout.
    /// Beside a drawing that fills the block, the <c>&lt;svg&gt;</c> was thousands of pixels high, and more each time.
    /// </remarks>
    [Theory]
    [InlineData("<div style='height:100%'>SVG<br>text</div>", "height:100%", "0,0 48x24")]
    [InlineData("<div style='height:100%'>SVG text</div>", "float:left;height:100%", "0,0 48x24")]
    [InlineData("<div style='height:100%'>SVG<svg viewBox='0 0 18 49'></svg></div>", "float:left;height:100%", "0,0 48x24")]
    [InlineData("<div style='height:50%'><div style='height:50%'>SVG<br>text</div></div>", "height:50%", "0,0 48x24")]
    [InlineData("<div style='display:inline-block;height:100%'><svg viewBox='0 0 16 32' style='height:50%;display:block'></svg>SVG</div>", "height:100%", "0,96 48x24")]
    [InlineData("<div style='display:inline-block;height:100%'>SVG</div>", "display:block;height:50%", "0,0 48x24")]
    [InlineData("<div style='display:flex'><a style='height:100%'>SVG</a><i style='height:90px'></i></div>", "height:100%", "0,0 48x24")]

    // As an item, it is not stretched by a row, but by a column.
    [InlineData("<div style='display:flex;height:100%'>SVG<i style='height:90px'></i></div>", "height:100%", "0,0 48x24")]
    [InlineData("<div style='display:flex;height:100%;flex-direction:column'>SVG</div>", "height:100%;margin:0 6px", "6,0 288x144")]
    [InlineData("<div style='display:grid;height:100%'>SVG</div>", "height:100%", "0,0 48x24")]

    // Within limits, which are none if they are such percentages.
    [InlineData("<div style='height:100%'>SVG<br>text</div>", "height:100%;min-height:36px", "0,0 72x36")]
    [InlineData("<div style='height:100%'>SVG<br>text</div>", "height:100%;max-width:30px", "0,0 30x15")]
    [InlineData("<div style='height:100%'>SVG<br>text</div>", "height:2em;max-height:50%", "0,0 64x32")]
    [InlineData("<div style='height:100%'>SVG<br>text</div>", "height:2em;min-height:100%", "0,0 64x32")]

    // Of a height that is given, it is that.
    [InlineData("<div style='height:60px'><div style='display:inline-block;height:100%'>SVG</div></div>", "height:100%", "0,0 120x60")]
    [InlineData("<div style='height:60px'><div style='display:inline-block;height:50%'>SVG</div></div>", "height:100%", "0,0 60x30")]
    public void It_Stays_The_Same_In_A_Percentage(string page, string style, string place)
    {
        string svg = $"<svg id='svg' height='24' viewBox='0 0 48 24' style='vertical-align:top;{style}'></svg>";
        using var laidOut = FieldPage.Of($"<div id='room' style='width:300px'>{page.Replace("SVG", svg)}</div>");

        for (int times = 1; times <= 4; times++)
        {
            Assert.Equal((times, place), (times, Place(laidOut, "svg")));
            laidOut.Container.PerformLayout();
        }
    }

    /// <summary>What comes after it stands beside it, and the drawing fills it.</summary>
    [Fact]
    public void The_Next_Box_Is_Beside_It()
    {
        using var page = Page("", "", "height:2em", "<i id='next' style='display:inline-block;width:10px;height:10px'></i>");

        Assert.Equal("64,22 10x10", Place(page, "next"));

        // FieldPage.InkIn leaves out the last row and column.
        var svg = Rectangle.Round(page.Bounds("svg"));
        var ink = page.InkIn(svg);
        Assert.Equal((svg.Left, svg.Top), (ink.Min(static point => point.X), ink.Min(static point => point.Y)));
        Assert.Equal((svg.Right - 2, svg.Bottom - 2), (ink.Max(static point => point.X), ink.Max(static point => point.Y)));
    }

    /// <summary>
    /// So it is in a flex container and in a grid. It shrinks where a row has no room, and is as wide as a column or a grid that
    /// stretches it, with the drawing in the middle.
    /// </summary>
    /// <remarks>
    /// Not in an <c>inline-grid</c> with a width: with Broiler.Layout 0.1.0-preview.32, nothing in that is laid out. And not with
    /// <c>height: 100%</c> in a grid 60px high, where Chromium makes it 120px wide: the grid finds the width of an item before its
    /// height, and only for an <c>&lt;img&gt;</c> again after that. A <c>&lt;canvas&gt;</c> stays as narrow there.
    /// </remarks>
    [Theory]
    [InlineData("display:flex", "height:2em", "0,0 64x32")]
    [InlineData("display:flex;justify-content:center", "height:2em", "118,0 64x32")]
    [InlineData("display:flex;height:60px", "height:100%", "0,0 120x60")]
    [InlineData("display:flex;width:50px", "height:2em", "0,0 50x32")]
    [InlineData("display:flex;flex-direction:column", "height:2em", "0,0 300x32")]
    [InlineData("display:flex;flex-direction:column;align-items:center", "height:2em", "118,0 64x32")]
    [InlineData("display:flex;flex-direction:column;align-items:flex-start", "height:2em", "0,0 64x32")]
    [InlineData("display:flex;flex-direction:column", "height:2em;margin:0 auto", "118,0 64x32")]
    [InlineData("display:grid", "height:2em", "0,0 64x32")]
    [InlineData("display:grid", "height:2em;justify-self:end", "236,0 64x32")]
    [InlineData("display:grid;justify-items:center", "height:2em", "118,0 64x32")]
    [InlineData("display:grid;justify-items:stretch", "height:2em", "0,0 300x32")]
    [InlineData("display:grid", "height:2em;justify-self:stretch", "0,0 300x32")]
    [InlineData("display:inline-grid;width:auto", "height:2em", "0,0 64x32")]
    public void So_It_Is_As_An_Item(string container, string style, string place)
    {
        using var page = Page(container, "", $"display:block;{style}");
        Assert.Equal(place, Place(page, "svg"));
    }

    /// <summary>Controls, which were right before: a height in pixels, and an <c>&lt;svg&gt;</c> without one or with a width.</summary>
    [Theory]
    [InlineData("height='24'", "", "48x24")]
    [InlineData("", "height:24px", "48x24")]
    [InlineData("height='24'", "height:auto", "48x24")]
    [InlineData("", "", "300x150")]
    [InlineData("", "height:auto", "300x150")]
    [InlineData("width='80'", "height:2em", "80x32")]
    [InlineData("", "width:80px;height:2em", "80x32")]
    [InlineData("", "width:80px", "80x40")]
    public void Control_Others_Are_As_They_Were(string attributes, string style, string size)
    {
        foreach (string place in (string[])["vertical-align:top", "display:block"])
        {
            using var page = Page("", attributes, $"{place};{style}");
            Assert.Equal($"{place} 0,0 {size}", $"{place} {Place(page, "svg")}");
        }
    }

    /// <summary>One without a ratio is 300px wide, whatever its height.</summary>
    [Fact]
    public void Control_Without_A_Ratio_It_Is_300px_Wide()
    {
        using var page = FieldPage.Of("<div id='room' style='width:400px'><svg id='svg' height='24' style='display:block;height:2em'></svg></div>");
        Assert.Equal("0,0 300x32", Place(page, "svg"));
    }

    private static FieldPage Page(string room, string attributes, string style, string after = "") => FieldPage.Of(
        $"<div id='room' style='width:300px;line-height:0;{room}'><svg id='svg' viewBox='0 0 48 24' {attributes} style='{style}'>"
        + $"<rect width='48' height='24' fill='#123'/></svg>{after}</div>");

    /// <summary>Where an element is in the box around it all, and how large.</summary>
    private static string Place(FieldPage page, string id)
    {
        RectangleF room = page.Bounds("room"), box = page.Bounds(id);
        return FormattableString.Invariant($"{Round(box.X - room.X)},{Round(box.Y - room.Y)} {Round(box.Width)}x{Round(box.Height)}");

        static double Round(float length) => Math.Round(length, 1);
    }
}
