using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.Layout.IR;
using static Broiler.HTML.Tests.GridPage;
using static Broiler.HTML.Tests.ShownBoxes;

namespace Broiler.HTML.Tests;

/// <summary>What is in the cells of a grid, and what a grid is in: both are as large as in browsers.</summary>
/// <remarks>
/// Layout put all items below each other if one of them was a flex box, a table, a picture, a field or another grid and its row had no height.
/// </remarks>
public sealed class GridContentTests
{
    private const string Two = "grid-template-columns:100px 100px";

    private static readonly Dictionary<string, (string Page, string Boxes)> Cells = new()
    {
        ["a centred box"] = (
            Grid(Two + ";height:60px", Styled("background:red;display:flex;align-items:center;justify-content:center", Box("20x10", "blue")), Styled("background:lime")),
            "0 0 100 60 red, 40 25 20 10 blue, 100 0 100 60 lime, 0 60 200 4 black"),
        ["a card with something at its end"] = (
            Grid(Two, Styled("background:red;position:relative", Box("50x10", "blue"), Box("50x10", "gold", "position:absolute;bottom:0")), Styled("background:lime;height:50px")),
            "0 0 100 50 red, 0 0 50 10 blue, 0 40 50 10 gold, 100 0 100 50 lime, 0 50 200 4 black"),
        ["a row of boxes"] = (
            Grid(Two, Styled("background:red;display:flex;gap:10px", Styled("flex:1;height:10px;background:blue"), Styled("flex:1;height:10px;background:gold")), Styled("background:lime;height:30px")),
            "0 0 100 30 red, 0 0 45 10 blue, 55 0 45 10 gold, 100 0 100 30 lime, 0 30 200 4 black"),
        ["grids"] = (
            Grid(Two + ";height:60px", Grid("grid-template-rows:1fr 1fr", Styled("background:red"), Styled("background:lime")), Grid("justify-items:center;align-items:center;background:blue", Box("20x10", "gold"))),
            "0 0 100 30 red, 0 30 100 30 lime, 100 0 100 60 blue, 140 25 20 10 gold, 0 60 200 4 black"),
        ["a grid that is as wide as its columns"] = (
            Grid("grid-template-columns:auto 1fr", Grid("grid-template-columns:20px 30px;grid-auto-rows:20px", Styled("background:red"), Styled("background:lime")), Styled("background:blue")),
            "0 0 20 20 red, 20 0 30 20 lime, 50 0 150 20 blue, 0 20 200 4 black"),
        ["blocks with margins"] = (
            Grid("grid-template-columns:auto 1fr", Styled("background:red", Box("30x10", "blue", "margin:0 10px"), Styled("min-width:60px;height:10px;background:gold")), Styled("background:lime")),
            "0 0 60 20 red, 10 0 30 10 blue, 0 10 60 10 gold, 60 0 140 20 lime, 0 20 200 4 black"),
        ["a row of boxes that says how wide it is"] = (
            Grid("grid-template-columns:auto 1fr", Styled("background:red;display:flex;flex-wrap:wrap;gap:10px", Box("20x10", "blue"), Box("20x10", "gold")), Styled("background:lime")),
            "0 0 50 10 red, 0 0 20 10 blue, 30 0 20 10 gold, 50 0 150 10 lime, 0 10 200 4 black"),
        ["parts of the height"] = (
            Grid(Two + ";height:50px", Styled("background:red", Styled("height:100%;width:50%;background:blue")), Styled("background:lime", Styled("height:50%;background:gold"))),
            "0 0 100 50 red, 0 0 50 50 blue, 100 0 100 50 lime, 100 0 100 25 gold, 0 50 200 4 black"),
        ["a table"] = (
            Grid("grid-template-columns:80px 1fr", Styled("background:red", "<table style=\"background:blue;border-spacing:0;width:100%\"><tr><td style=\"padding:0;height:20px\"></td></tr></table>"), Styled("background:lime")),
            "0 0 80 20 red, 0 0 80 20 blue, 80 0 120 20 lime, 0 20 200 4 black"),
        ["margins and borders"] = (
            Grid(Two, Styled("background:red", Styled("margin:10px 0;height:10px;background:blue")), Styled("background:lime;padding:5px;border:2px solid lime", Styled("height:10px;background:gold"))),
            "0 0 100 30 red, 0 10 100 10 blue, 100 0 100 30 lime, 107 7 86 10 gold, 0 30 200 4 black"),
        ["something too wide"] = (
            Grid("grid-template-columns:1fr 1fr", Styled("background:red;overflow:hidden", Box("150x20", "blue")), Styled("background:lime;overflow:auto", Box("50x20", "gold"))),
            "0 0 100 20 blue, 100 0 100 20 lime, 100 0 50 20 gold, 0 20 200 4 black"),
        ["something placed"] = (
            Styled("position:relative", Grid(Two, Styled("background:red;height:20px"), Styled("background:lime", Styled("position:absolute;left:5px;top:5px;width:30px;height:10px;background:blue")))),
            "0 0 100 20 red, 100 0 100 20 lime, 5 5 30 10 blue, 0 20 200 4 black"),
        ["a button and a field"] = (
            Grid(Two + ";height:40px", $"<button style=\"background:red;border:0;padding:0\">{Box("20x10", "blue", "margin:auto")}</button><input style=\"background:lime;border:0;padding:0;margin:0\">"),
            "0 0 100 40 red, 40 15 20 10 blue, 100 0 100 40 lime, 0 40 200 4 black"),
        ["loose text with a break"] = (
            Grid(Two, Letter("20x10", "red"), "<br>", Letter("30x10", "lime"), Styled("background:blue")),
            "0 0 20 10 red, 0 10 30 10 lime, 100 10 100 10 blue, 0 20 200 4 black"),
        ["loose letters"] = (
            Grid(Two, Letter("20x10", "red"), "<!-- x -->", Letter("30x10", "lime"), Styled("background:blue")),
            "0 0 20 10 red, 100 0 30 10 lime, 0 10 200 4 black"),
        ["boxes that stand on one line"] = (
            Grid("grid-template-columns:50px 50px 50px;align-items:baseline", Box("20x10", "red"), Box("20x30", "lime"), Box("20x20", "blue")),
            "0 20 20 10 red, 50 0 20 30 lime, 100 10 20 20 blue, 0 30 200 4 black"),
        ["a picture"] = (Grid(Two + ";grid-auto-rows:30px", Picture(), Picture("justify-self:center;align-self:end")), "0 0 20 10 teal, 140 20 20 10 teal, 0 30 200 4 black"),
        ["a picture as wide as its column"] = (Grid(Two, Picture("width:100%"), Styled("background:red")), "0 0 100 50 teal, 100 0 100 50 red, 0 50 200 4 black"),
        ["a picture that is not wider than its column"] = (Grid("grid-template-columns:10px 1fr", Picture("max-width:100%"), Styled("background:red")), "0 0 10 5 teal, 10 0 190 5 red, 0 5 200 4 black"),
        ["a picture as wide as an automatic column"] = (Grid("grid-template-columns:auto 1fr", Picture("width:100%"), Styled("background:red;height:20px")), "0 0 20 10 teal, 20 0 180 20 red, 0 20 200 4 black"),
        ["a picture in a column without a width"] = (Grid("grid-template-columns:0;grid-auto-rows:20px", Picture("width:20px;max-width:100%")), "0 20 200 4 black"),
        ["a picture half as wide as its column"] = (Grid(Two + ";justify-items:center", Picture("width:50%"), Box("30x20", "red")), "25 0 50 25 teal, 135 0 30 20 red, 0 25 200 4 black"),
        ["a picture half as high as its row"] = (
            Grid("grid-template-columns:auto 1fr;height:40px;align-items:center", Picture("height:50%"), Styled("background:red;height:10px")), "0 10 40 20 teal, 40 15 160 10 red, 0 40 200 4 black"),
        ["a picture as high as its row"] = (Grid("grid-template-columns:auto 1fr;height:40px", Picture("height:100%"), Styled("background:red")), "0 0 80 40 teal, 80 0 120 40 red, 0 40 200 4 black"),
        ["pictures as high as their rows"] = (
            Grid("grid-auto-flow:column;grid-template-rows:20px 20px;justify-content:start;gap:10px", Picture("height:100%"), Picture("height:100%"), Picture("height:100%")),
            "0 0 40 20 teal, 0 30 40 20 teal, 50 0 40 20 teal, 0 50 200 4 black"),
        ["a picture half as high as a card"] = (
            Grid("grid-template-columns:auto 1fr;height:40px", Styled("background:blue", Picture("display:block;height:50%")), Styled("background:red")),
            "0 0 40 40 blue, 0 0 40 20 teal, 40 0 160 40 red, 0 40 200 4 black"),
        ["a picture in a card"] = (
            Grid(Two, Styled("background:red", Picture("display:block;width:50%")), Styled("background:lime;height:30px")), "0 0 100 30 red, 0 0 50 25 teal, 100 0 100 30 lime, 0 30 200 4 black"),
        ["a flex box with something empty in it"] = (
            Grid("grid-template-columns:auto 1fr", Styled("background:red;display:flex;gap:10px", Styled("background:gold"), Box("20x10", "blue")), Styled("background:lime")),
            "0 0 30 10 red, 10 0 20 10 blue, 30 0 170 10 lime, 0 10 200 4 black"),
        ["a flex box with a basis"] = (
            Grid("grid-template-columns:auto 1fr", Styled("background:red;display:flex", Styled("flex:0 0 40px;height:10px;background:gold"), Styled("flex:0 0 30px;background:blue", Letter("50x10", "blue"))), Styled("background:lime")),
            "0 0 40 10 gold, 40 0 50 10 blue, 90 0 110 10 lime, 0 10 200 4 black"),
        ["a flex box that shrinks"] = (
            Grid("grid-template-columns:auto 1fr", Styled("background:red;display:flex", Styled("flex:0 1 60px;height:10px;background:gold"), Styled("flex:1 1 90px;background:blue", Letter("50x10", "blue"))), Styled("background:lime")),
            "0 0 50 10 blue, 50 0 150 10 lime, 0 10 200 4 black"),
        ["a flex box that does not grow"] = (
            Grid("grid-template-columns:auto 1fr", Styled("background:red;display:flex", Styled("flex:0 1 40px;background:blue", Letter("30x10", "blue"), " ", Letter("30x10", "blue"))), Styled("background:lime")),
            "0 0 40 20 blue, 40 0 160 20 lime, 0 20 200 4 black"),
        ["a flex box that can be narrower than a word"] = (
            Grid("grid-template-columns:auto 1fr", Styled("background:red;display:flex", Styled("flex:0 1 20px;min-width:0;height:10px;background:blue", Letter("30x4", "gold"))), Styled("background:lime")),
            "0 0 20 10 blue, 0 0 30 4 gold, 20 0 180 10 lime, 0 10 200 4 black"),
        ["a flex box that is no narrower than a word"] = (
            Grid("grid-template-columns:auto 1fr", Styled("background:red;display:flex", Styled("flex:0 1 20px;min-width:auto;height:10px;background:blue", Letter("30x4", "gold"))), Styled("background:lime")),
            "0 0 30 10 blue, 0 0 30 4 gold, 30 0 170 10 lime, 0 10 200 4 black"),
        ["a flex box that clips a word"] = (
            Grid("grid-template-columns:auto 1fr", Styled("background:red;display:flex", Styled("flex:0 1 20px;overflow:hidden;height:10px;background:blue", Letter("30x4", "gold"))), Styled("background:lime")),
            "0 0 20 10 blue, 20 0 180 10 lime, 0 0 20 4 gold, 0 10 200 4 black"),
        ["a flex box that wraps, with a basis"] = (
            Grid("grid-template-columns:min-content 1fr", Styled("background:red;display:flex;flex-wrap:wrap", Styled("flex:0 0 90px;height:10px;background:blue", Letter("40x4", "gold"))), Styled("background:lime")),
            "0 0 90 10 blue, 40 0 160 10 lime, 0 0 40 4 gold, 0 10 200 4 black"),
        ["a flex box with a word beside a line"] = (
            Grid("grid-template-columns:auto 1fr", Styled("display:flex", Styled("flex:0 0 10px;background:gold", Letter("50x10", "gold")), Styled("background:blue", Letter("30x10", "blue"), " ", Letter("30x10", "blue"))), Styled("background:lime")),
            "0 0 50 10 gold, 50 0 60 10 blue, 110 0 90 10 lime, 0 10 200 4 black"),
        ["a flex box with a grid in a line"] = (
            Grid("grid-template-rows:30px", Styled("background:red;display:flex", Styled("background:blue", Grid("display:inline-grid;grid-template-columns:20px 20px;vertical-align:top", Box("10x10", "gold"))))),
            "0 0 200 30 red, 0 0 40 30 blue, 0 0 10 10 gold, 0 30 200 4 black"),
        ["rules"] = (
            Grid("grid-template-columns:40px 1fr", Styled("background:lime"), "<hr style=\"margin:0;border:0;height:2px;background:red\">", "<hr style=\"margin:0;border:3px solid blue;height:0\">"),
            "0 0 40 2 lime, 40 0 160 2 red, 0 2 40 6 blue, 0 8 200 4 black"),
    };

    private static readonly Dictionary<string, (string Page, string Boxes)> Places = new()
    {
        ["a float"] = (
            Styled("float:left;background:red", Grid("grid-template-columns:auto auto;padding-bottom:5px", Letter("30x10", "blue"), Letter("20x10", "lime"))) + Styled("clear:both"),
            "0 0 50 15 red, 0 0 30 10 blue, 30 0 20 10 lime, 0 15 200 4 black"),
        ["a place of its own"] = (
            Styled("height:50px", Grid("position:absolute;left:10px;top:10px;grid-template-columns:1fr 1fr;background:red;gap:5px", Box("40x20", "blue"), Styled("background:lime"))),
            "10 10 85 20 red, 10 10 40 20 blue, 55 10 40 20 lime, 0 50 200 4 black"),
        ["a flex box as high as the grid gets"] = (
            Styled("display:flex;height:60px", Box("20x60", "gold"), Grid("flex:1;grid-template-rows:auto 1fr", Styled("height:10px;background:red"), Styled("background:lime"))),
            "0 0 20 60 gold, 20 0 180 10 red, 20 10 180 50 lime, 0 60 200 4 black"),
        ["a flex box as high as another box"] = (
            Styled("display:flex", Box("20x50", "gold"), Grid("grid-template-columns:40px 40px;align-content:center", Styled("height:10px;background:red"), Styled("background:lime"))),
            "0 0 20 50 gold, 20 20 40 10 red, 60 20 40 10 lime, 0 50 200 4 black"),
        ["a column of a flex box"] = (
            Styled("display:flex;flex-direction:column;height:80px", Box("200x10", "gold"), Grid("flex:1;grid-template-rows:1fr 1fr", Styled("background:red"), Styled("background:lime"))),
            "0 0 200 10 gold, 0 10 200 35 red, 0 45 200 35 lime, 0 80 200 4 black"),
        ["a column that is wider than the grid at first"] = (
            Styled("display:flex;flex-direction:column", Grid("grid-template-columns:repeat(auto-fit,minmax(40px,1fr))", Box("30x10", "red"), Box("30x10", "lime")), Box("200x10", "teal")),
            "0 0 30 10 red, 100 0 30 10 lime, 0 10 200 10 teal, 0 20 200 4 black"),
        ["a block in such a column"] = (
            Styled("display:flex;flex-direction:column", Styled("", Grid("grid-template-columns:30% 70%", Styled("background:red", Letter("40x10", "blue"), " ", Letter("20x10", "gold")), Styled("background:lime"))), Box("200x10", "teal")),
            "0 0 60 10 red, 0 0 40 10 blue, 40 0 20 10 gold, 60 0 140 10 lime, 0 10 200 10 teal, 0 20 200 4 black"),
        ["a block with a height"] = (
            Styled("height:80px", Grid("height:100%;grid-template-rows:20px 1fr", Styled("background:red"), Styled("background:lime"))), "0 0 200 20 red, 0 20 200 60 lime, 0 80 200 4 black"),
        ["the middle of a box"] = (
            Styled("position:relative;height:80px", Grid("position:absolute;inset:10px;grid-template-rows:20px 1fr", Styled("background:red"), Styled("background:lime"))),
            "10 10 180 20 red, 10 30 180 40 lime, 0 80 200 4 black"),
        ["a line"] = (
            Styled("font-size:0;line-height:0", Letter("20x30", "red"), Grid("display:inline-grid;vertical-align:top;grid-template-columns:20px 30px;grid-auto-rows:10px", Styled("background:lime"), Styled("background:blue"), Styled("background:gold")), Letter("20x30", "aqua")),
            "0 0 20 30 red, 20 0 20 10 lime, 40 0 30 10 blue, 20 10 20 10 gold, 70 0 20 30 aqua, 0 30 200 4 black"),
        ["the end of a box"] = (
            Styled("position:relative;height:60px", Grid("position:absolute;inset:0;align-self:end;grid-template-columns:30px 1fr", Styled("height:10px;background:red"), Styled("background:lime"))),
            "0 50 30 10 red, 30 50 170 10 lime, 0 60 200 4 black"),
        ["a line in a corner that is found late"] = (
            Styled("position:relative;font-size:0;line-height:0", Styled("position:absolute;right:0;bottom:0;background:blue", Grid("display:inline-grid;vertical-align:top;grid-template-columns:20px 20px", Box("10x10", "gold"))), Box("10x50", "red")),
            "0 0 10 50 red, 160 40 40 10 blue, 160 40 10 10 gold, 0 50 200 4 black"),
        ["a corner, as one of a line"] = (
            Styled("position:relative;height:60px", Grid("display:inline-grid;position:absolute;right:0;bottom:0;grid-template-columns:30px 20px", Styled("height:10px;background:red"), Styled("height:24px;background:lime"))),
            "150 36 30 10 red, 180 36 20 24 lime, 0 60 200 4 black"),
        ["a float, as one of a line"] = (
            Styled("height:60px", Grid("display:inline-grid;float:right;grid-template-columns:30px 20px", Styled("height:10px;background:red"), Styled("height:24px;background:lime"))),
            "150 0 30 10 red, 180 0 20 24 lime, 0 60 200 4 black"),
        ["a table"] = (
            Styled("display:table", Styled("display:table-cell", Grid("grid-template-columns:auto auto", Letter("30x10", "red"), Letter("20x10", "lime"))), Styled("display:table-cell;width:20px;background:gold")),
            "0 0 30 10 red, 30 0 20 10 lime, 50 0 20 10 gold, 0 10 200 4 black"),
        ["the middle of the page"] = (
            Grid("grid-template-columns:30px 40px;margin:0 auto;width:max-content", Styled("background:red;height:10px"), Styled("background:lime")), "65 0 30 10 red, 95 0 40 10 lime, 0 10 200 4 black"),
        ["as little room as it needs"] = (
            Grid("width:min-content;grid-template-columns:auto auto", Styled("background:red", Letter("30x10", "blue"), " ", Letter("20x10", "gold")), Styled("background:lime;width:20px")),
            "0 0 30 20 red, 0 0 30 10 blue, 0 10 20 10 gold, 30 0 20 20 lime, 0 20 200 4 black"),
    };

    public static TheoryData<string> InCells => [.. Cells.Keys];

    public static TheoryData<string> Around => [.. Places.Keys];

    [Theory]
    [MemberData(nameof(InCells))]
    public void A_Cell_Can_Hold(string something) => AssertShows(Cells[something].Page + Below, Cells[something].Boxes);

    [Theory]
    [MemberData(nameof(Around))]
    public void A_Grid_Can_Be_In(string something) => AssertShows(Places[something].Page + Below, Places[something].Boxes);

    /// <summary>In a line, a grid stands on the first item of its first row that asks for it, or on the first one there. The line is 40 pixels down.</summary>
    [Theory]
    [InlineData("", "height:10px", "height:24px", "10 30 30 10 red, 40 30 30 24 lime")]
    [InlineData("grid-template-rows:20px 10px", "grid-area:2/1", "grid-area:1/2;height:12px", "10 48 30 10 red, 40 28 30 12 lime")]
    [InlineData("", "grid-area:1/2;height:10px", "grid-area:1/1;height:24px", "40 16 30 10 red, 10 16 30 24 lime")]
    [InlineData("", "height:10px", "height:24px;align-self:baseline", "10 16 30 10 red, 40 16 30 24 lime")]
    [InlineData("padding:4px", "height:10px", "height:20px", "14 30 30 10 red, 44 30 30 20 lime")]
    [InlineData("height:20px;padding-bottom:5px;margin-bottom:3px;background:blue", "position:absolute", "display:none", "10 12 60 25 blue")]
    public void In_A_Line_It_Stands_On_Its_First_Item(string grid, string first, string second, string boxes) => AssertShows(
        Styled("font-size:0;line-height:0", Letter("10x40", "gold", "vertical-align:baseline"), Grid(
            $"display:inline-grid;vertical-align:baseline;grid-template-columns:30px 30px;{grid}", Styled($"background:red;{first}"), Styled($"background:lime;{second}"))),
        $"0 0 10 40 gold, {boxes}");

    /// <summary>Words wrap in a cell as in a block that is as wide as its column.</summary>
    [Theory]
    [InlineData("grid-template-columns:90px 1fr", 90, 110)]
    [InlineData("grid-template-columns:1fr 3fr", 50, 150)]
    [InlineData("grid-template-columns:repeat(auto-fit,minmax(60px,1fr))", 100, 100)]
    [InlineData("grid-auto-flow:column;grid-auto-columns:1fr", 100, 100)]
    public void Text_Wraps_In_Its_Column(string grid, int first, int second)
    {
        const string One = "Text that is <b>longer</b> than its column", Other = "goes on in <i>the next line</i> of that and not beside it";

        AssertAlike(
            $"<div style=\"position:absolute;width:{first}px\">{One}</div><div style=\"position:absolute;left:{first}px;width:{second}px\">{Other}</div>",
            $"<div style=\"display:grid;{grid}\"><div>{One}</div><div>{Other}</div></div>");
    }

    /// <summary>The text of a row stands on one line, however large the letters are.</summary>
    [Fact]
    public void Text_Stands_On_One_Line() => AssertAlike(
        "<i style=\"display:inline-block;width:60px;font-size:14px\">one</i><i style=\"display:inline-block;width:80px;font-size:28px\">two</i><i style=\"display:inline-block;font-size:20px\">three</i>",
        "<div style=\"display:grid;grid-template-columns:60px 80px 1fr;align-items:baseline\"><i style=\"font-size:14px\">one</i><i style=\"font-size:28px\">two</i><i style=\"font-size:20px\">three</i></div>");

    /// <summary>Loose text in a grid or a flex box is one item, also if there is a line break in it or something that is not seen.</summary>
    [Theory]
    [InlineData("display:grid;grid-template-columns:100px 100px")]
    [InlineData("display:flex;gap:10px")]
    public void Loose_Text_Is_One_Item(string style) => AssertAlike(
        $"<div style=\"{style}\"><div>one<br>two<wbr>three four</div><b>five</b><div>six<br>seven</div></div>",
        $"<div style=\"{style}\">one<br>two<wbr><i hidden>x</i>three<!-- x --> four<b>five</b>six<br>seven</div>");

    /// <summary>What sticks out of a grid makes the page larger, as what sticks out of a block does.</summary>
    [Theory]
    [InlineData("height:20px;width:50px", "<div style=\"height:150px;width:300px\"></div>")]
    [InlineData("height:20px", "<p style=\"margin:0;width:20px;height:20px\"></p><div style=\"position:relative;top:90px;width:20px;height:50px\"></div>")]
    public void The_Page_Is_As_Large_As_What_Is_In_It(string style, string content)
    {
        using var block = TiledPaint.Lay($"<div style=\"{style}\">{content}</div>", Width, Height);
        using var grid = TiledPaint.Lay($"<div style=\"display:grid;{style}\">{content}</div>", Width, Height);

        Assert.True(grid.ActualSize.Height > Height);
        Assert.Equal(block.ActualSize, grid.ActualSize);
    }

    /// <summary>Whoever reads the finished page sees the grid as the style has it, and a layout with another width starts from there.</summary>
    [Fact]
    public void A_Page_Can_Be_Laid_Out_Again()
    {
        const string Page = "<!DOCTYPE html><body style=\"margin:0\"><div id=\"grid\" style=\"display:grid;grid-template-columns:repeat(auto-fit,minmax(80px,1fr))\">"
            + "<div style=\"height:20px\"></div><div id=\"second\" style=\"height:20px\"></div></div>";
        using var container = TestContent.Container();
        container.SetHtmlWithStyleSet(Page);

        foreach (var (width, left, top) in new[] { (200, 100, 0), (100, 0, 20), (300, 150, 0) })
        {
            container.MaxSize = new SizeF(width, Height);
            container.PerformLayout(new RectangleF(0, 0, width, Height));

            Assert.Equal(new PointF(left, top), container.GetElementRectangle("second")!.Value.Location);
            Assert.Equal("grid", In(container.LatestFragmentTree!).Single(static fragment => fragment.Children.Count == 2 && fragment.Style.TagName == "div").Style.Display);
        }

        static IEnumerable<Fragment> In(Fragment fragment) => fragment.Children.SelectMany(In).Prepend(fragment);
    }

    private static string Styled(string style, params string[] content) => $"<div style=\"{style}\">{string.Concat(content)}</div>";

    private static string Picture(string style = "") => $"<img src=\"{TestContent.Picture(BColor.FromArgb(255, 0, 128, 128))}\" style=\"{style}\">";

    /// <summary>
    /// A grid on a line that says how wide it is has its items in it, whatever it stands on. There was nothing in one that stood on the text of
    /// the line, and it was as tall as its borders.
    /// </summary>
    [Theory]
    [InlineData("width:50px")]
    [InlineData("width:25%")]
    [InlineData("width:50px;vertical-align:top")]
    [InlineData("width:50px;vertical-align:middle")]
    [InlineData("width:50px;height:20px")]
    [InlineData("max-width:50px")]
    public void One_On_A_Line_With_A_Width_Has_Its_Items(string style)
    {
        string letters = string.Join(' ', Letter("20x10", "red"), Letter("20x10", "lime"), Letter("20x10", "blue"));
        foreach (string content in new[] { $"<div>{letters}</div>", $"<span>{letters}</span>" })
        {
            AssertShows(Styled("font-size:0;line-height:0", Grid("display:inline-grid;" + style, content)) + Below,
                "0 0 20 10 red, 20 0 20 10 lime, 0 10 20 10 blue, 0 20 200 4 black");
        }
    }

    [Theory]
    [InlineData("div")]
    [InlineData("button")]
    public void Text_In_One_On_A_Line_Wraps_At_Its_Width(string tag)
    {
        AssertAlike(PageOf("inline-flex"), PageOf("inline-grid"));

        string PageOf(string display) =>
            $"<{tag} style=\"font:16px/20px sans-serif;text-align:left;width:90px;display:{display}\">Two words that wrap here</{tag}>{Below}";
    }
}
