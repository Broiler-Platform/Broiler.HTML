using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// The rows, row groups and columns of a table have backgrounds, which show behind their cells. Layout gives them no
/// box, and the painter works out where they lie.
/// </summary>
/// <remarks>Without a box nothing was painted: a table with a colour on every other row had no stripes.</remarks>
public sealed class TableBackgroundTests
{
    private const int Width = 240, Height = 160;

    private const string Gradient = "linear-gradient(120deg,red,yellow,blue)";

    /// <summary>
    /// Tables in many shapes. The part with the class b is to have a background, and the cells with the class c are
    /// those that begin in it.
    /// </summary>
    public static TheoryData<string, string> Shapes => new()
    {
        { "", "<tr class=b><td class=c></td><td class=c></td></tr><tr><td></td><td></td></tr>" },
        { "", "<tr><td></td><td></td></tr><tr class=b><td class=c></td><td class=c></td></tr><tr><td></td><td></td></tr>" },
        { "border-spacing:6px", "<tr><td></td><td></td></tr><tr class=b><td class=c></td><td class=c></td></tr>" },
        { "border-spacing:9px 3px;border:4px solid #999;padding:5px", "<tr class=b><td class=c></td><td class=c></td></tr><tr><td></td><td></td></tr>" },
        { "border-collapse:collapse", "<tr class=b><td class=c></td><td class=c></td></tr><tr><td></td><td></td></tr>" },
        { "", "<tr class=b><td class=c rowspan=2></td><td class=c></td></tr><tr><td></td></tr>" },
        { "border-spacing:5px", "<tr><td></td><td rowspan=3></td><td></td></tr><tr class=b><td class=c></td><td class=c></td></tr><tr><td></td><td></td></tr>" },
        { "", "<tr class=b><td class=c colspan=2></td><td class=c></td></tr><tr><td></td><td></td><td></td></tr>" },
        { "", "<tr class=b><td class=c></td></tr><tr><td></td><td></td><td></td></tr>" },
        { "", "<caption><p style=\"margin:0;height:9px\"></p></caption><tr class=b><td class=c></td><td class=c></td></tr><tr><td></td><td></td></tr>" },
        { "display:block", "<tr class=b><td class=c></td><td class=c></td></tr><tr><td></td><td></td></tr>" },
        { "display:inline-table", "<tr class=b><td class=c></td><td class=c></td></tr><tr><td></td><td></td></tr>" },
        { "border-spacing:4px", "<thead class=b><tr><th class=c></th><th class=c></th></tr></thead><tbody><tr><td></td><td></td></tr></tbody>" },
        { "", "<thead><tr><th></th><th></th></tr></thead><tbody class=b><tr><td class=c></td><td class=c></td></tr><tr><td class=c></td><td class=c></td></tr></tbody>" },
        { "border-spacing:4px", "<tbody><tr><td></td><td></td></tr></tbody><tfoot class=b><tr><td class=c></td><td class=c></td></tr></tfoot>" },
        { "", "<tr class=b><td class=c></td><td style=\"visibility:hidden\"></td><td class=c></td></tr>" },
        { "", "<tr class=b style=\"visibility:hidden\"><td></td><td></td></tr><tr><td></td><td></td></tr>" },
        { "", "<tr class=b style=\"border-radius:9px;overflow:hidden\"><td class=c></td><td class=c></td></tr>" },
        { "", "<tr class=b style=\"position:relative;z-index:1\"><td class=c></td><td class=c></td></tr>" },
        { "border-spacing:3px", "<tr class=b style=\"border:5px solid red\"><td class=c></td><td class=c></td></tr>" },
        { "border-spacing:3px", "<tr><td></td><td><table><tr class=b><td class=c></td><td class=c></td></tr><tr><td></td><td></td></tr></table></td></tr>" },
        { "", "<tr class=b style=\"transform:translate(9px,5px)\"><td class=c></td><td class=c></td></tr>" },
        { "border-spacing:4px", "<col class=b><col><tr><td class=c></td><td></td></tr><tr><td class=c></td><td></td></tr>" },
        { "", "<col><col class=b span=2><col><tr><td></td><td class=c></td><td class=c></td><td></td></tr><tr><td></td><td class=c></td><td class=c></td><td></td></tr>" },
        { "", "<colgroup class=b span=2></colgroup><tr><td class=c></td><td class=c></td><td></td></tr>" },
        { "border-spacing:3px", "<colgroup><col></colgroup><colgroup class=b><col><col></colgroup><tr><td></td><td class=c></td><td class=c></td></tr>" },
        { "", "<col><col class=b><tr><td></td><td class=c rowspan=2></td></tr><tr><td></td></tr><tr><td></td><td class=c></td></tr>" },
        { "", "<col class=b><col><tr><td class=c colspan=2></td></tr><tr><td class=c></td><td></td></tr>" },
        { "", "<col><col class=b><tr><td colspan=2></td></tr><tr><td></td><td class=c></td></tr>" },
        { "", "<col><col><col class=b><tr><td rowspan=2></td><td></td><td class=c></td></tr><tr><td></td><td class=c></td></tr>" },
        { "", "<col><col><col class=b><tr><td colspan=2></td><td class=c></td></tr><tr><td></td><td></td><td class=c></td></tr>" },
        { "", "<col><col class=b><tbody><tr><td rowspan=2></td><td class=c></td></tr></tbody><tbody><tr><td></td><td class=c></td></tr></tbody>" },
        { "", "<tr class=b><td class=c rowspan=2></td><td class=c rowspan=2></td></tr><tr></tr><tr><td></td><td></td></tr>" },
    };

    /// <summary>A colour looks like the same colour on each cell that begins in the row, the group or the column.</summary>
    [Theory]
    [MemberData(nameof(Shapes))]
    public void It_Shows_Behind_The_Cells(string table, string rows)
    {
        using var expected = Paint(Table($"table{{{table}}} .c{{background:#fc0}}", rows));
        using var actual = Paint(Table($"table{{{table}}} .b{{background:#fc0}}", rows));

        AssertSame(expected, actual);
    }

    /// <summary>
    /// An image is laid over all of the row, the group or the column, as over a block of that size, and shows where the
    /// cells are.
    /// </summary>
    [Theory]
    [InlineData("tr.b", 6, 58, 132, 20)]
    [InlineData("tbody.b", 6, 32, 132, 46)]
    [InlineData("col.b", 98, 6, 40, 72)]
    [InlineData("colgroup.b", 52, 6, 86, 72)]
    public void An_Image_Is_Laid_Over_All_Of_It(string part, int x, int y, int width, int height)
    {
        foreach (string background in new[] { Gradient, $"url({TestContent.Picture()})", $"{Gradient} no-repeat right bottom / 50% 60%, url({TestContent.Picture()}) center / cover" })
        {
            string[] of = part.Split('.');
            using var actual = Paint(Table($"table{{border-spacing:6px}} {of[0]}.{of[1]}{{background:{background}}}",
                "<colgroup><col></colgroup><colgroup class=b><col><col class=b></colgroup>" +
                "<thead><tr><td></td><td></td><td></td></tr></thead><tbody class=b><tr><td></td><td></td><td></td></tr><tr class=b><td></td><td></td></tr></tbody>"
                    .Replace(part == "colgroup.b" ? "<col class=b>" : "<colgroup class=b>", part == "colgroup.b" ? "<col>" : "<colgroup>")));
            using var block = Paint($"<div style=\"position:absolute;left:{x}px;top:{y}px;width:{width}px;height:{height}px;background:{background}\"></div>");

            int shown = 0;
            for (int row = 0; row < Height; row++)
            {
                for (int column = 0; column < Width; column++)
                {
                    // Three columns of 40 pixels and rows of 20, with 6 between them. The last row has two cells.
                    bool isCell = column < 138 && row < 78 && column % 46 >= 6 && row % 26 >= 6 && !(column > 92 && row > 52);
                    Assert.Equal(isCell ? block.GetPixel(column, row) : BColor.White, actual.GetPixel(column, row));
                    shown += actual.GetPixel(column, row) != BColor.White ? 1 : 0;
                }
            }

            Assert.True(shown > 1000, "Hardly anything shows.");
        }
    }

    /// <summary>
    /// A row is as tall as the cells that end in it, and a column as wide. Behind a cell that reaches further, their
    /// image repeats.
    /// </summary>
    [Theory]
    [InlineData("<tr class=b><td rowspan=2></td><td></td></tr><tr><td></td></tr>", 80, 20, 40, 40)]
    [InlineData("<col class=b><col><tr><td colspan=2></td></tr><tr><td></td><td></td></tr>", 40, 40, 80, 20)]
    public void An_Image_Repeats_Behind_A_Cell_That_Reaches_Further(string rows, int width, int height, int cellWidth, int cellHeight)
    {
        string image = $"position:absolute;left:0;top:0;background:{Gradient} 0 0 / {width}px {height}px";
        using var expected = Paint($"<div style=\"width:{width}px;height:{height}px;{image}\"></div><div style=\"width:{cellWidth}px;height:{cellHeight}px;{image}\"></div>");
        using var actual = Paint(Table($".b{{background:{Gradient}}}", rows));

        AssertSame(expected, actual);
    }

    /// <summary>
    /// Cells that touch are painted as one rectangle. The window smooths the sides of each when a page is scaled or
    /// turned, and they would show as lines.
    /// </summary>
    [Theory]
    [InlineData("tr.b", 20)]
    [InlineData("tbody", 60)]
    [InlineData("col", 60)]
    public void Cells_That_Touch_Are_Painted_As_One(string part, int height)
    {
        using var container = TiledPaint.Lay(Table($"{part}{{background:#fc0}}",
            "<col span=3><tr class=b><td></td><td></td><td></td></tr>" + string.Concat(Enumerable.Repeat("<tr><td></td><td></td><td></td></tr>", 2))), Width, Height);

        var painted = Assert.Single(container.CreateDisplayList().Items.OfType<FillRectItem>());

        Assert.Equal(new RectangleF(0, 0, 120, height), painted.Bounds);
    }

    /// <summary>Where cells and rows meet between two pixels, a see-through colour is not painted twice.</summary>
    [Theory]
    [InlineData("tr{background:rgba(0,0,255,.5)}")]
    [InlineData("tbody{background:rgba(0,0,255,.5)}")]
    [InlineData("col{background:rgba(0,0,255,.5)}")]
    public void See_Through_Colours_Have_No_Seams(string css)
    {
        using var image = Paint(Table($"table{{width:200px;table-layout:fixed}} td{{width:auto;height:15.4px}} td div{{width:auto;height:15.4px}} {css}",
            "<col><col><col>" + string.Concat(Enumerable.Repeat("<tr><td></td><td></td><td></td></tr>", 5))));

        for (int y = 0; y < 76; y++)
        {
            for (int x = 0; x < 199; x++)
                Assert.Equal(new BColor(127, 127, 255), image.GetPixel(x, y));
        }
    }

    /// <summary>The table lies at the bottom, on it column groups, columns, row groups, rows and cells (CSS 2.1 §17.5.1).</summary>
    [Fact]
    public void They_Lie_On_Each_Other_In_Order()
    {
        using var image = Paint("<body style=\"margin:0;background:white\">" + Table(
            "table{background:#fff} colgroup{background:rgba(255,0,0,.5)} col.x{background:rgba(0,255,0,.5)} tbody{background:rgba(0,0,255,.5)}" +
            "tr.x{background:rgba(255,255,0,.5)} td.x{background:rgba(0,0,0,.5)}",
            "<colgroup><col><col class=x></colgroup><tbody><tr><td></td><td></td></tr><tr class=x><td class=x></td><td></td></tr></tbody>"));

        Assert.Equal(Over(255, (255, 0, 0), (0, 0, 255)), image.GetPixel(20, 10));
        Assert.Equal(Over(255, (255, 0, 0), (0, 255, 0), (0, 0, 255)), image.GetPixel(60, 10));
        Assert.Equal(Over(255, (255, 0, 0), (0, 0, 255), (255, 255, 0), (0, 0, 0)), image.GetPixel(20, 30));
        Assert.Equal(Over(255, (255, 0, 0), (0, 255, 0), (0, 0, 255), (255, 255, 0)), image.GetPixel(60, 30));

        // Each colour covers half of what is below it, in whole steps.
        static BColor Over(int page, params (int R, int G, int B)[] colours)
        {
            var below = (R: page, G: page, B: page);
            foreach (var colour in colours)
                below = (Mix(colour.R, below.R), Mix(colour.G, below.G), Mix(colour.B, below.B));
            return new BColor((byte)below.R, (byte)below.G, (byte)below.B);
        }

        static int Mix(int over, int under) => (int)Math.Round((over * (128 / 255.0)) + (under * (127 / 255.0)));
    }

    /// <summary>
    /// A row does not clip what is in it, for CSS applies neither <c>overflow</c> nor <c>border-radius</c> to it. The
    /// whole content was lost, clipped to a box without a size.
    /// </summary>
    [Theory]
    [InlineData("tr{overflow:hidden}")]
    [InlineData("tbody{overflow:auto}")]
    [InlineData("tr{contain:paint}")]
    [InlineData("tr{border-radius:8px}")]
    [InlineData("tr{clip-path:inset(0)}")]
    public void The_Content_Of_A_Row_Is_Not_Lost(string css)
    {
        const string Rows = "<tr><td class=c></td><td></td></tr><tr><td></td><td class=c></td></tr>";
        using var expected = Paint(Table(".c{background:#06c}", Rows));
        using var actual = Paint(Table($".c{{background:#06c}} {css}", Rows));

        AssertSame(expected, actual);
    }

    /// <summary>
    /// What else depends on the box of a row, also of one without a background: the middle a transform turns about, a
    /// clip, a shadow and an outline.
    /// </summary>
    [Theory]
    [InlineData("transform:scale(.5)")]
    [InlineData("transform:rotate(90deg)")]
    [InlineData("clip-path:inset(5px 20px)")]
    [InlineData("box-shadow:0 0 0 4px #c00")]
    [InlineData("outline:3px solid #c00")]
    public void A_Row_Has_A_Box(string effect)
    {
        const string Rows = "<tr><td></td><td></td></tr><tr class=b><td></td><td></td></tr><tr><td></td><td></td></tr>";
        using var expected = Paint($"<div style=\"margin-top:20px;width:80px;height:20px;background:#fc0;{effect}\"></div>");
        using var coloured = Paint(Table($".b{{background:#fc0;{effect}}}", Rows));
        using var plain = Paint(Table($".b{{{effect}}} .b td{{background:#fc0}}", Rows));

        AssertSame(expected, coloured);
        AssertSame(expected, plain);
    }

    /// <summary>
    /// Layout may put cells of its own into a row, to keep the place of one from further up or of one that is not
    /// shown. They get no background and count for no column.
    /// </summary>
    [Theory]
    [InlineData("<tr><td rowspan=2></td><td></td></tr><tr class=b><td class=c></td></tr>")]
    [InlineData("<col><col class=b><tr><td rowspan=2></td><td class=c></td></tr><tr><td class=c></td></tr>")]
    [InlineData("<tr class=b><td class=c></td><td style=\"display:none\"></td><td class=c></td></tr><tr><td></td><td></td><td></td></tr>")]
    [InlineData("<col><col class=b><tr><td></td><td style=\"display:none\"></td><td class=c></td></tr>")]
    public void The_Cells_That_Layout_Adds_Do_Not_Count(string rows)
    {
        using var expected = Paint($"<div style=\"float:left\">{Table("table{border-collapse:collapse} .c{background:#fc0}", rows)}</div>");
        using var actual = Paint($"<div style=\"float:left\">{Table("table{border-collapse:collapse} .b{background:#fc0}", rows)}</div>");

        AssertSame(expected, actual);
    }

    /// <summary>Those that it makes for a row without cells do.</summary>
    [Fact]
    public void A_Row_Needs_No_Cell_Elements()
    {
        const string Content = "<p style=\"margin:0;width:40px;height:20px\"></p>";
        using var expected = Paint("<div style=\"width:40px;height:20px;background:#fc0\"></div>");
        using var actual = Paint($"<div style=\"display:table\"><div style=\"display:table-row;background:#fc0\">{Content}</div></div>");

        AssertSame(expected, actual);
    }

    /// <summary>In print, a fixed box appears on every page, and with it the table it holds.</summary>
    [Fact]
    public void They_Show_On_Every_Page()
    {
        using var container = new HtmlContainer { MaxSize = new SizeF(Width, 0), PageSize = new SizeF(Width, 50) };
        container.SetHtmlWithStyleSet("<!DOCTYPE html><body style=\"margin:0\"><p style=\"position:fixed;display:none\"></p><p style=\"position:fixed\"></p>" +
            $"<div style=\"position:fixed;left:0;top:0\">{Table("tr{background:#fc0}", "<tr><td></td></tr>")}</div><p style=\"margin:0;height:150px\"></p>");
        container.PerformLayout();

        var rows = container.CreateDisplayList().Items.OfType<FillRectItem>().Select(item => item.Bounds).OrderBy(row => row.Top);

        Assert.Equal([new RectangleF(0, 0, 40, 20), new RectangleF(0, 50, 40, 20), new RectangleF(0, 100, 40, 20)], rows);
    }

    /// <summary>What a line clamp cuts off has no fragments. The tables after it are not mixed up by that.</summary>
    [Fact]
    public void Boxes_That_Are_Clamped_Away_Are_Passed_Over()
    {
        using var expected = Paint(Clamped(".c{background:#fc0}"));
        using var actual = Paint(Clamped(".b{background:#fc0}"));

        Assert.Equal(new BColor(255, 204, 0), expected.GetPixel(120, 10));
        AssertSame(expected, actual);

        static string Clamped(string css) => "<div style=\"line-clamp:1\"><p>.</p><p>.</p><div style=\"position:absolute;left:100px;top:0\">" +
            Table(css, "<tr class=b><td class=c></td><td class=c></td></tr><tr><td></td><td></td></tr>") + "</div></div>";
    }

    /// <summary>See-through colours of a table are not painted twice, whatever kind of box it stands in.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("position:relative")]
    [InlineData("position:absolute")]
    [InlineData("position:fixed")]
    [InlineData("float:left")]
    [InlineData("display:inline-block")]
    [InlineData("display:flex")]
    [InlineData("isolation:isolate")]
    [InlineData("transform:translate(0)")]
    [InlineData("overflow:hidden")]
    public void They_Are_Painted_Once_In_Any_Box(string css)
    {
        const string Colours = "table{background:#fff} col.b{background:rgba(0,160,0,.4)} tbody{background:rgba(255,0,0,.3)}" +
            "tr.b{background:rgba(0,0,255,.4)} td.b{background:rgba(0,0,0,.2)}";
        const string Rows = "<col><col class=b><tr class=b><td></td><td></td></tr><tr><td class=b></td><td></td></tr>";
        using var expected = Paint(Table(Colours, Rows));
        using var actual = Paint($"<div style=\"{css}\">{Table(Colours, Rows)}</div>");

        Assert.NotEqual(expected.GetPixel(20, 30), expected.GetPixel(60, 30));
        AssertSame(expected, actual);
    }

    /// <summary>Nor are those of a part that is painted by itself, because it is positioned.</summary>
    [Theory]
    [InlineData("col")]
    [InlineData("tbody")]
    [InlineData("tr")]
    [InlineData("td")]
    public void They_Are_Painted_Once_By_Themselves(string part)
    {
        const string Rows = "<col><col><tr><td></td><td></td></tr><tr><td></td><td></td></tr>";
        using var expected = Paint(Table($"{part}{{background:rgba(0,0,255,.4)}}", Rows));
        using var actual = Paint(Table($"{part}{{background:rgba(0,0,255,.4);position:relative}}", Rows));

        Assert.NotEqual(BColor.White, expected.GetPixel(20, 10));
        AssertSame(expected, actual);
    }

    /// <summary>A page with a background of its own paints a column once, and not again with the content.</summary>
    [Fact]
    public void A_Column_Is_Painted_Once()
    {
        using var image = Paint("<body style=\"margin:0;background:#ddd\">" + Table("col{background:rgba(255,0,0,.5)}", "<col><tr><td></td></tr>"));

        Assert.Equal(new BColor(238, 110, 110), image.GetPixel(20, 10));
    }

    /// <summary>The stripes stay when text is selected, for which the fragments are made anew.</summary>
    [Fact]
    public void They_Stay_When_Text_Is_Selected()
    {
        using var container = TiledPaint.Lay(Table("tr{background:#fc0} td{font:16px sans-serif}", "<tr><td>word</td><td></td></tr>"), Width, Height);
        using var before = TiledPaint.Of(container, Width, Height, tiles: 1);

        container.HandleKeyDown(controlKey: true, aKeyCode: true, cKeyCode: false);

        using var after = TiledPaint.Of(container, Width, Height, tiles: 1);
        Assert.Equal(new BColor(255, 204, 0), before.Image.GetPixel(70, 10));
        Assert.Equal(new BColor(255, 204, 0), after.Image.GetPixel(70, 10));
        Assert.NotEqual(before.Image.PixelBytes.ToArray(), after.Image.PixelBytes.ToArray());
    }

    /// <summary>The window shows them as an image does.</summary>
    [Theory]
    [InlineData("tr:nth-child(2n){background:#cde}")]
    [InlineData("table{border-spacing:5px} tr:nth-child(2n){background:rgba(0,0,255,.3)} tbody{background:#fea}")]
    [InlineData("table{border-spacing:5px} tbody{background:linear-gradient(red,blue)}")]
    public void The_Window_Shows_Them(string css) => WindowPaint.AssertLikeAnImage(
        Table(css, string.Concat(Enumerable.Repeat("<tr><td></td><td></td><td></td></tr>", 3))));

    /// <summary>A table at the page's corner. Its cells are 40 by 20 pixels, or as many times that as they have columns and rows.</summary>
    private static string Table(string css, string rows) =>
        "<style>table{border-spacing:0;font:0/0 sans-serif} td,th{padding:0} td div,th div{width:40px;height:20px}</style>" +
        $"<style>{css}</style><table>{rows.Replace("</td>", "<div></div></td>").Replace("</th>", "<div></div></th>")}</table>";

    private static BBitmap Paint(string body) => TestContent.Paint(body, Width, Height);

    private static void AssertSame(BBitmap expected, BBitmap actual) => TestContent.AssertSame(expected, actual);
}
