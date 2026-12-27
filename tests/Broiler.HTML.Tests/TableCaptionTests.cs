using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// A <c>&lt;caption&gt;</c> is above or below the border of its table, and so outside of all that the table itself is painted
/// with (CSS 2.1 §17.4).
/// </summary>
/// <remarks>
/// The shadow, background and border went around the captions as well, and one at the top was too low by that border.
/// Chromium paints the two pages of each case alike, too.
/// </remarks>
public sealed class TableCaptionTests
{
    private const int Width = 200;
    private const int Height = 160;

    private const string Frame = "border:4px solid #c60;background:#fec";

    [Theory]
    [InlineData(Frame)]
    [InlineData("border:solid #c60;border-width:15px 0 1px 6px;padding:7px;border-spacing:5px")]
    [InlineData("border:4px solid #c60;border-collapse:collapse;background:#fec")]
    [InlineData("background:linear-gradient(#c60,#fec);padding:6px")]
    [InlineData("background:#fec;border-radius:10px;box-shadow:0 2px 6px #000")]
    [InlineData("border:4px dashed #c60;box-shadow:inset 0 0 0 5px #369,0 0 0 3px #693")]
    [InlineData("position:absolute;top:9px;left:9px;" + Frame)]
    // It is not cut off, either.
    [InlineData("overflow:hidden;" + Frame)]
    [InlineData("overflow:hidden;position:absolute;top:9px;left:9px;" + Frame)]
    public void It_Is_Painted_As_A_Block_Beside_The_Table(string style)
    {
        AssertSame("ABOVE TABLE", "<table style=\"STYLE\"><caption>Above</caption>ROWS</table>", style);
        AssertSame("TABLE BELOW", "<table style=\"STYLE\"><caption style=\"caption-side:bottom\">Below</caption>ROWS</table>", style);

        const string Below = "<caption style=\"caption-side:bottom\">Below</caption>";
        AssertSame("ABOVE ABOVE TABLE BELOW BELOW", $"<table style=\"STYLE\"><caption>Above</caption>{Below}<caption>Above</caption>{Below}ROWS</table>", style);
    }

    [Theory]
    // It has a box of its own.
    [InlineData(
        "<table style=\"border:4px solid #c60\"><caption style=\"margin:5px 10px 8px;padding:3px;border:2px solid #369;background:#cde\">Above</caption>ROWS</table>",
        "<div style=\"margin:5px 10px 8px;padding:3px;border:2px solid #369;background:#cde\">Above</div><table style=\"border:4px solid #c60\">ROWS</table>")]
    // The height of a table is that of its border.
    [InlineData(
        "<table style=\"height:90px;border:4px solid #c60;caption-side:bottom\"><caption>Below</caption>ROWS</table>",
        "<table style=\"height:90px;border:4px solid #c60\">ROWS</table><div>Below</div>")]
    // An outline and a transform are for all of it.
    [InlineData(
        "<table style=\"margin:9px;outline:3px solid #369;border:4px solid #c60\"><caption>Above</caption>ROWS</table>",
        "<div style=\"width:160px;margin:9px;outline:3px solid #369\"><div>Above</div><table style=\"border:4px solid #c60\">ROWS</table></div>")]
    [InlineData(
        "<table style=\"transform:rotate(180deg);border:4px solid #c60;background:#fec\"><caption>Above</caption>ROWS</table>",
        "<div style=\"transform:rotate(180deg)\"><div>Above</div><table style=\"border:4px solid #c60;background:#fec\">ROWS</table></div>")]
    // As old pages have it, and as CSS can have it without a table element.
    [InlineData(
        "<table border=\"5\" bgcolor=\"#ffeecc\"><caption>Above</caption>ROWS</table>",
        "<div>Above</div><table border=\"5\" bgcolor=\"#ffeecc\">ROWS</table>")]
    [InlineData(
        "<div style=\"display:table;width:160px;box-sizing:border-box;border:4px solid #c60\"><div style=\"display:table-caption\">Above</div><div style=\"display:table-cell\">one</div></div>",
        "<div>Above</div><div style=\"display:table;width:160px;box-sizing:border-box;border:4px solid #c60\"><div style=\"display:table-cell\">one</div></div>")]
    // What contains the table clips the caption, too, and nothing else around it does.
    [InlineData(
        "<div style=\"height:5px;overflow:hidden\"><table style=\"position:absolute;top:9px;left:9px;overflow:hidden;border:4px solid #c60\"><caption>Above</caption>ROWS</table></div>",
        "<div style=\"position:absolute;top:9px;left:9px;width:160px\"><div>Above</div><table style=\"border:4px solid #c60\">ROWS</table></div>")]
    [InlineData(
        "<div style=\"height:15px;overflow:hidden\"><table style=\"overflow:hidden;border:4px solid #c60\"><caption>Above</caption>ROWS</table></div>",
        "<div style=\"height:15px;overflow:hidden\"><div>Above</div></div>")]
    // In a line, with nothing else in the table, and with one table in another.
    [InlineData(
        "<table style=\"display:inline-table;vertical-align:top;border:4px solid #c60\"><caption>Above</caption>ROWS</table>",
        "<div style=\"display:inline-block;vertical-align:top;width:160px\"><div>Above</div><table style=\"border:4px solid #c60\">ROWS</table></div>")]
    [InlineData("<table style=\"background:#fec\"><caption>Above</caption></table>", "<div>Above</div>")]
    [InlineData(
        "<table style=\"border:4px solid #c60\"><caption>Above</caption><tr><td><table style=\"width:100px;border:7px solid #369\"><caption>Inside</caption>ROWS</table></td></tr></table>",
        "<div>Above</div><table style=\"border:4px solid #c60\"><tr><td><div style=\"width:100px\">Inside</div><table style=\"width:100px;border:7px solid #369\">ROWS</table></td></tr></table>")]
    public void It_Is_Beside_The_Table_In_Any_Case(string page, string same)
    {
        using var expected = Paint(same);
        using var actual = Paint(page);

        TestContent.AssertSame(expected, actual);
    }

    /// <summary>
    /// A caption that floats or is positioned is none, for example one for screen readers alone. The border is around the
    /// whole table then.
    /// </summary>
    [Theory]
    [InlineData("position:absolute;width:1px;height:1px;margin:-1px;overflow:hidden;clip:rect(0,0,0,0)")]
    [InlineData("position:fixed;top:0")]
    [InlineData("float:left")]
    public void One_Out_Of_The_Flow_Leaves_The_Border_Alone(string style)
    {
        using var container = Lay($"<table style=\"{Frame}\"><caption style=\"{style}\">Caption</caption>ROWS</table>");
        var table = Flatten(container.LatestFragmentTree!).Single(static fragment => fragment.Style.TagName == "table");

        Assert.Equal(table.Bounds, container.CreateDisplayList().Items.OfType<DrawBorderItem>().Single().Bounds);
    }

    /// <summary>A link in it is where it is painted, right up to the edge of the table.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("overflow:hidden")]
    public void A_Link_In_It_Can_Be_Clicked(string style)
    {
        using var container = Lay($"<table style=\"border:20px solid #c60;{style}\"><caption><a href=\"/1\">Caption</a></caption>ROWS</table>");
        var text = container.CreateDisplayList().Items.OfType<DrawTextItem>().Single(static text => text.Text == "Caption").Bounds;

        Assert.Equal(10, text.Y + (text.Height / 2), 1f);
        Assert.Equal("/1", container.GetLinkAt(new PointF(text.X + 2, 3)));
        Assert.Null(container.GetLinkAt(new PointF(text.X + 2, 30)));
    }

    /// <summary>It is moved to its place once, however often the page is looked at, as after each change of the selection.</summary>
    [Fact]
    public void It_Stays_There()
    {
        using var container = Lay("<table style=\"border:9px solid #c60\"><caption>Caption</caption>ROWS</table>");
        var before = Texts();
        container.HandleMouseDown(new PointF(before[1].X + 1, before[1].Y + 5));
        container.HandleMouseMove(new PointF(before[1].Right - 1, before[1].Y + 5), leftButton: true);

        Assert.False(string.IsNullOrEmpty(container.GetSelectedText()));
        Assert.Equal(before, Texts());
        container.PerformLayout();
        Assert.Equal(before, Texts());

        RectangleF[] Texts() => [.. container.CreateDisplayList().Items.OfType<DrawTextItem>().Select(static text => text.Bounds)];
    }

    private static void AssertSame(string expected, string actual, string style)
    {
        // What is beside the table is where that is.
        bool isPlaced = style.Contains("absolute", StringComparison.Ordinal);
        string own = isPlaced ? style.Replace("position:absolute;top:9px;left:9px;", string.Empty, StringComparison.Ordinal) : style;
        string blocks = expected
            .Replace("ABOVE", "<div>Above</div>", StringComparison.Ordinal)
            .Replace("BELOW", "<div>Below</div>", StringComparison.Ordinal)
            .Replace("TABLE", $"<table style=\"{own}\">ROWS</table>", StringComparison.Ordinal);

        using var one = Paint(isPlaced ? $"<div style=\"position:absolute;top:9px;left:9px;width:160px\">{blocks}</div>" : blocks);
        using var other = Paint(actual.Replace("STYLE", style, StringComparison.Ordinal));
        TestContent.AssertSame(one, other);
    }

    private static BBitmap Paint(string body) => TestContent.Paint(Content(body), Width, Height);

    private static HtmlContainer Lay(string body) => TiledPaint.Lay(Content(body), Width, Height);

    private static string Content(string body) =>
        "<style>body{width:160px;font:16px/20px sans-serif;text-align:center} table{width:160px;border-spacing:0} td{padding:0}</style>" +
        body.Replace("ROWS", "<tr><td>one</td><td>two</td></tr>", StringComparison.Ordinal);

    private static IEnumerable<Fragment> Flatten(Fragment fragment) => fragment.Children.SelectMany(Flatten).Prepend(fragment);
}
