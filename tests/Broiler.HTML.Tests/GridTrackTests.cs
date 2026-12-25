using Broiler.Layout.IR;
using static Broiler.HTML.Tests.GridPage;
using static Broiler.HTML.Tests.ShownBoxes;

namespace Broiler.HTML.Tests;

/// <summary>
/// How wide the columns of a grid are and how high its rows, as browsers find that (CSS Grid 2 §7 and §12).
/// </summary>
/// <remarks>
/// Layout gave up on a grid in which a line did not fit into its column: that line went on into the next column, or all items were below each
/// other. An automatic column was as wide as the longest line in it.
/// </remarks>
public sealed class GridTrackTests
{
    /// <summary>Lines break at the width of their column. That goes by the longest one only as long as there is room for it.</summary>
    [Theory]
    [InlineData("grid-template-columns:60px 1fr", "30x10 30x10 30x10 + 50x10 50x10 50x10 50x10", "0 0 60 20 red, 60 0 140 20 lime, 0 20 200 4 black")]
    [InlineData("grid-template-columns:auto 1fr", "30x10 + 50x10 50x10 50x10 50x10", "0 0 30 20 red, 30 0 170 20 lime, 0 20 200 4 black")]
    [InlineData("grid-template-columns:auto auto", "40x10 40x10 40x10 40x10 + 40x10 40x10 40x10 40x10", "0 0 100 20 red, 100 0 100 20 lime, 0 20 200 4 black")]
    [InlineData("grid-template-columns:1fr 3fr", "30x10 30x10 30x10 + 50x10 50x10 50x10 50x10", "0 0 50 30 red, 50 0 150 30 lime, 0 30 200 4 black")]
    [InlineData("grid-template-columns:1fr 1fr", "130x10 + 30x10 30x10 30x10", "0 0 130 20 red, 130 0 70 20 lime, 0 20 200 4 black")]
    [InlineData("grid-template-columns:minmax(0,1fr) minmax(0,1fr)", "130x10 + 30x10 30x10 30x10", "0 0 100 10 red, 100 0 100 10 lime, 0 10 200 4 black")]
    [InlineData("grid-template-columns:minmax(50px,80px) 1fr", "30x10 30x10 30x10 + 50x10 50x10 50x10", "0 0 80 20 red, 80 0 120 20 lime, 0 20 200 4 black")]
    [InlineData("grid-template-columns:fit-content(80px) 1fr", "30x10 30x10 30x10 30x10 30x10 + 50x10 50x10 50x10", "0 0 80 30 red, 80 0 120 30 lime, 0 30 200 4 black")]
    [InlineData("grid-template-columns:min-content 1fr", "30x10 30x10 30x10 + 50x10 50x10 50x10 50x10", "0 0 30 30 red, 30 0 170 30 lime, 0 30 200 4 black")]
    [InlineData("grid-template-columns:max-content 1fr", "30x10 30x10 30x10 + 50x10 50x10 50x10 50x10", "0 0 90 20 red, 90 0 110 20 lime, 0 20 200 4 black")]
    [InlineData("grid-template-columns:25% 75%", "30x10 30x10 30x10 + 50x10 50x10 50x10 50x10", "0 0 50 30 red, 50 0 150 30 lime, 0 30 200 4 black")]
    [InlineData("grid-template-columns:0.25fr 0.25fr", "20x10 20x10 20x10 + 30x10", "0 0 50 20 red, 50 0 50 20 lime, 0 20 200 4 black")]
    [InlineData("grid-template-columns:auto 50px;gap:10px", "40x10 40x10 40x10 40x10 40x10 + 40x10 40x10", "0 0 140 20 red, 150 0 50 20 lime, 0 20 200 4 black")]
    [InlineData("", "50x10 50x10 50x10 50x10 50x10 50x10 + 30x10", "0 0 200 20 red, 0 20 200 10 lime, 0 30 200 4 black")]
    [InlineData("grid-auto-flow:column", "40x10 40x10 40x10 40x10 + 40x10 40x10 40x10 40x10", "0 0 100 20 red, 100 0 100 20 lime, 0 20 200 4 black")]
    [InlineData("grid-auto-flow:column;grid-auto-columns:50px", "20x10 20x10 20x10 + 30x10", "0 0 50 20 red, 50 0 50 20 lime, 0 20 200 4 black")]
    [InlineData("grid-template-columns:40px;grid-auto-columns:60px 30px", "20x10 + 20x10 {grid-column:2} + 20x10 {grid-column:3}", "0 0 40 10 red, 40 0 60 10 lime, 100 0 30 10 blue, 0 10 200 4 black")]
    [InlineData("grid-template-columns:auto auto auto", "40x10 40x10 40x10 40x10 {grid-column:span 2} + 40x10 40x10 40x10 40x10", "0 0 120 20 red, 120 0 80 20 lime, 0 20 200 4 black")]
    [InlineData("grid-template-columns:auto auto", "150x10 {grid-column:span 2} + 30x10 + 50x10", "0 0 200 10 red, 0 10 90 10 lime, 90 10 110 10 blue, 0 20 200 4 black")]
    [InlineData("grid-template-columns:1fr auto", "50x10 50x10 50x10 + 40x10 40x10 40x10 40x10 40x10 {overflow:hidden}", "0 0 50 30 red, 50 0 150 30 lime, 0 30 200 4 black")]
    [InlineData("grid-template-columns:1fr 1fr", "130x10 {min-width:0} + 30x10", "0 0 100 10 red, 100 0 100 10 lime, 0 10 200 4 black")]
    [InlineData("grid-template-columns:calc(50% - 20px) 1fr", "30x10 30x10 30x10 + 30x10", "0 0 80 20 red, 80 0 120 20 lime, 0 20 200 4 black")]
    [InlineData("grid-template-columns:30px 40px;justify-content:center;gap:10px", "20x10 + 20x10", "60 0 30 10 red, 100 0 40 10 lime, 0 10 200 4 black")]
    [InlineData("grid-template-columns:30px 40px 30px;justify-content:space-between", "20x10 + 20x10 + 20x10", "0 0 30 10 red, 80 0 40 10 lime, 170 0 30 10 blue, 0 10 200 4 black")]
    [InlineData("grid-template-columns:auto auto;justify-content:end", "30x10 + 50x10", "120 0 30 10 red, 150 0 50 10 lime, 0 10 200 4 black")]
    [InlineData("grid-template-columns:60px 1fr;direction:rtl", "30x10 30x10 30x10 + 50x10 50x10 50x10 50x10", "140 0 60 20 red, 0 0 140 20 lime, 0 20 200 4 black")]
    [InlineData("grid-template-columns:30px 40px;justify-content:center;direction:rtl", "20x10 + 20x10", "105 0 30 10 red, 65 0 40 10 lime, 0 10 200 4 black")]
    [InlineData("grid-template-columns:auto auto;gap:20px;justify-content:start", "100x10 {grid-column:span 2} + 10x10 + 10x10", "0 0 100 10 red, 0 30 40 10 lime, 60 30 40 10 blue, 0 40 200 4 black")]
    [InlineData("grid-template-columns:1fr 1fr", "250x10 {grid-column:span 2} + 30x10 + 30x10", "0 0 200 10 red, 0 10 100 10 lime, 100 10 100 10 blue, 0 20 200 4 black")]
    [InlineData("grid-template-columns:1fr 1fr", "130x10 {overflow:hidden} + 30x10", "0 0 100 10 red, 100 0 100 10 lime, 0 10 200 4 black")]
    [InlineData("grid-template-columns:min-content 1fr", "30x10 30x10 30x10 {white-space:nowrap} + 10x10", "0 0 90 10 red, 90 0 110 10 lime, 0 10 200 4 black")]
    [InlineData("grid-template-columns:60px 1fr", "{display:table;height:10px} + 10x10", "0 0 60 10 red, 60 0 140 10 lime, 0 10 200 4 black")]
    [InlineData("grid-template-columns:40px;grid-auto-columns:20px 30px;grid-auto-rows:20px", "{grid-column:-4} + {grid-column:-3} + {grid-column:-2} + {grid-column:2} + {grid-column:3}", "0 0 20 20 red, 20 0 30 20 lime, 50 0 40 20 blue, 90 0 20 20 gold, 110 0 30 20 aqua, 0 20 200 4 black")]
    public void Columns_Share_The_Width_Of_The_Grid(string grid, string items, string boxes) => AssertShows(Of(grid, items), boxes);

    /// <summary><c>auto-fill</c> leaves room for columns that nothing is in, and <c>auto-fit</c> does not. A list that is not valid is none.</summary>
    [Theory]
    [InlineData("grid-template-columns:repeat(2,1fr) 40px", "30x10 30x10 30x10 + 30x10 + 30x10", "0 0 80 20 red, 80 0 80 20 lime, 160 0 40 20 blue, 0 20 200 4 black")]
    [InlineData("grid-template-columns:repeat(2,20px 30px)", "10x10 + 10x10 + 10x10 + 10x10 + 10x10", "0 0 20 10 red, 20 0 30 10 lime, 50 0 20 10 blue, 70 0 30 10 gold, 0 10 20 10 aqua, 0 20 200 4 black")]
    [InlineData("grid-template-columns:repeat(auto-fill,60px)", "10x10 + 10x10 + 10x10 + 10x10", "0 0 60 10 red, 60 0 60 10 lime, 120 0 60 10 blue, 0 10 60 10 gold, 0 20 200 4 black")]
    [InlineData("grid-template-columns:repeat(auto-fill,minmax(60px,1fr));gap:10px", "30x10 30x10 30x10 30x10 + 10x10", "0 0 60 20 red, 70 0 60 20 lime, 0 20 200 4 black")]
    [InlineData("grid-template-columns:repeat(auto-fit,minmax(60px,1fr));gap:10px", "30x10 30x10 30x10 30x10 + 10x10", "0 0 95 20 red, 105 0 95 20 lime, 0 20 200 4 black")]
    [InlineData("grid-template-columns:repeat(auto-fit,40px);justify-content:center", "10x10 + 10x10", "60 0 40 10 red, 100 0 40 10 lime, 0 10 200 4 black")]
    [InlineData("grid-template-columns:50px repeat(auto-fit,minmax(40px,1fr)) 30px", "10x10 + 10x10 + 10x10 + 10x10 + 10x10", "0 0 50 10 red, 50 0 40 10 lime, 90 0 40 10 blue, 130 0 40 10 gold, 170 0 30 10 aqua, 0 10 200 4 black")]
    [InlineData("grid-template-columns:repeat(auto-fit,minmax(300px,1fr))", "10x10 + 10x10", "0 0 300 10 red, 0 10 300 10 lime, 0 20 200 4 black")]
    [InlineData("grid-template-columns:repeat(auto-fill,60px);display:inline-grid;vertical-align:top;max-width:130px", "10x10 + 10x10 + 10x10", "0 0 60 10 red, 60 0 60 10 lime, 0 10 60 10 blue, 0 20 200 4 black")]
    [InlineData("grid-template-columns:repeat(auto-fill,60px) auto", "10x10 + 10x10", "0 0 200 10 red, 0 10 200 10 lime, 0 20 200 4 black")]
    [InlineData("grid-template-columns:repeat(0,60px)", "10x10 + 10x10", "0 0 200 10 red, 0 10 200 10 lime, 0 20 200 4 black")]
    [InlineData("grid-template-columns:repeat(auto-fill,50px);gap:20px", "10x10 + 10x10 + 10x10 + 10x10", "0 0 50 10 red, 70 0 50 10 lime, 140 0 50 10 blue, 0 30 50 10 gold, 0 40 200 4 black")]
    [InlineData("grid-template-columns:repeat(auto-fill,30px);display:inline-grid;vertical-align:top;box-sizing:border-box;padding:0 10px;max-width:100px;justify-content:end", "10x10 + 10x10 + 10x10", "10 0 30 10 red, 40 0 30 10 lime, 10 10 30 10 blue, 0 20 200 4 black")]
    public void Columns_Are_Repeated_As_Often_As_They_Fit(string grid, string items, string boxes) => AssertShows(Of(grid, items), boxes);

    /// <summary>An item is as high as its row, and that is as high as what is in it, or what the grid says.</summary>
    [Theory]
    [InlineData("grid-template-columns:60px 1fr", "30x10 30x10 30x10 30x10 + 30x10 + 30x10 + 30x15", "0 0 60 20 red, 60 0 140 20 lime, 0 20 60 15 blue, 60 20 140 15 gold, 0 35 200 4 black")]
    [InlineData("grid-auto-rows:30px", "30x10 + 30x40 + 30x10", "0 0 200 30 red, 0 30 200 30 lime, 0 60 200 30 blue, 0 90 200 4 black")]
    [InlineData("grid-template-rows:20px auto 1fr;height:100px", "30x10 + 30x10 + 30x10", "0 0 200 20 red, 0 20 200 10 lime, 0 30 200 70 blue, 0 100 200 4 black")]
    [InlineData("grid-template-rows:1fr 2fr", "30x10 + 30x10", "0 0 200 10 red, 0 10 200 20 lime, 0 30 200 4 black")]
    [InlineData("grid-template-rows:1fr 2fr;min-height:90px", "30x10 + 30x10", "0 0 200 30 red, 0 30 200 60 lime, 0 90 200 4 black")]
    [InlineData("grid-template-rows:25% 75%;height:80px", "30x10 + 30x10", "0 0 200 20 red, 0 20 200 60 lime, 0 80 200 4 black")]
    [InlineData("grid-template-rows:50% auto", "30x20 + 30x40", "0 60 200 4 black, 0 0 200 30 red, 0 30 200 40 lime")]
    [InlineData("height:90px;grid-template-columns:1fr 1fr", "30x10 + 30x20 + 30x30 + 30x10", "0 0 100 40 red, 100 0 100 40 lime, 0 40 100 50 blue, 100 40 100 50 gold, 0 90 200 4 black")]
    [InlineData("height:90px;align-content:end;row-gap:5px", "30x10 + 30x20", "0 55 200 10 red, 0 70 200 20 lime, 0 90 200 4 black")]
    [InlineData("height:90px;align-content:space-between", "30x10 + 30x20", "0 0 200 10 red, 0 70 200 20 lime, 0 90 200 4 black")]
    [InlineData("grid-auto-rows:minmax(20px,auto)", "30x10 + 30x40", "0 0 200 20 red, 0 20 200 40 lime, 0 60 200 4 black")]
    [InlineData("grid-template-rows:minmax(0,1fr) auto;height:50px", "30x40 + 30x30", "0 0 200 20 red, 0 20 200 30 lime, 0 50 200 4 black")]
    [InlineData("grid-template-columns:1fr 1fr", "30x60 {grid-row:span 2} + 30x10 + 30x20", "0 0 100 60 red, 100 0 100 25 lime, 100 25 100 35 blue, 0 60 200 4 black")]
    [InlineData("max-height:40px;grid-auto-rows:30px", "30x10 + 30x10", "0 40 200 4 black, 0 0 200 30 red, 0 30 200 30 lime")]
    [InlineData("grid-template-columns:1fr 1fr;row-gap:10%;height:100px;align-content:start", "30x10 + 30x10 + 30x10", "0 0 100 10 red, 100 0 100 10 lime, 0 20 100 10 blue, 0 100 200 4 black")]
    [InlineData("grid-auto-flow:column;grid-template-rows:repeat(auto-fill,30px);height:70px", "30x10 + 30x10 + 30x10", "0 0 100 30 red, 0 30 100 30 lime, 100 0 100 30 blue, 0 70 200 4 black")]
    [InlineData("grid-auto-flow:column;grid-template-rows:repeat(auto-fill,30px);max-height:70px;justify-content:start", "30x10 + 30x10 + 30x10", "0 0 30 30 red, 0 30 30 30 lime, 30 0 30 30 blue, 0 60 200 4 black")]
    [InlineData("grid-auto-flow:column;grid-template-rows:repeat(auto-fill,30px);min-height:70px;justify-content:start", "30x10 + 30x10 + 30x10 + 30x10", "0 0 30 30 red, 0 30 30 30 lime, 0 60 30 30 blue, 30 0 30 30 gold, 0 90 200 4 black")]
    [InlineData("padding:5px;box-sizing:border-box;height:60px;grid-template-rows:1fr 1fr", "30x10 + 30x10", "5 5 190 25 red, 5 30 190 25 lime, 0 60 200 4 black")]
    [InlineData("min-height:90px", "30x10 + 30x30", "0 0 200 35 red, 0 35 200 55 lime, 0 90 200 4 black")]
    [InlineData("grid-template-rows:minmax(30px,1fr) 2fr", "30x10 + 30x10", "0 0 200 30 red, 0 30 200 60 lime, 0 90 200 4 black")]
    [InlineData("grid-auto-flow:column;grid-template-rows:repeat(auto-fill,20px);row-gap:10%;min-height:50px;justify-content:start", "20x10 + 20x10 + 20x10 + 20x10 + 20x10", "0 60 200 4 black, 0 0 20 20 red, 0 26 20 20 lime, 0 52 20 20 blue, 20 0 20 20 gold, 20 26 20 20 aqua")]
    [InlineData("height:50px", "30x40 {min-height:0} + 30x30", "0 0 200 20 red, 0 20 200 30 lime, 0 50 200 4 black")]
    public void Rows_Share_The_Height_Of_The_Grid(string grid, string items, string boxes) => AssertShows(Of(grid, items), boxes);

    /// <summary>What is as wide as its content is as wide as the grid in it, and not as the columns that stick out of that.</summary>
    [Theory]
    [InlineData("width:20px;grid-template-columns:30px 40px", 20)]
    [InlineData("width:90px;grid-template-columns:30px 40px", 90)]
    [InlineData("max-width:20px;grid-template-columns:30px 40px", 20)]
    [InlineData("max-width:90px;grid-template-columns:30px 40px", 70)]
    [InlineData("min-width:90px;grid-template-columns:30px 40px", 90)]
    [InlineData("width:50px;padding:0 5px;grid-template-columns:30px 40px", 60)]
    [InlineData("max-width:50px;padding:0 5px;grid-template-columns:30px 40px", 60)]
    [InlineData("width:20px;grid-template-columns:auto", 20)]
    [InlineData("grid-template-columns:auto auto", 70)]
    public void A_Box_Is_As_Wide_As_The_Grid_In_It(string grid, int width)
    {
        string inside = GridPage.Grid(grid, "<div style=\"width:30px;height:10px\"></div>", "<div style=\"width:40px;height:10px\"></div>");
        int height = grid.Contains("columns:auto") && !grid.Contains("auto auto") ? 20 : 10;
        foreach (string box in (string[])["<table style=\"border-spacing:0\"><tr><td style=\"padding:0;background:red\">*</table>", "<div style=\"float:left;background:red\">*</div>", "<div style=\"float:left;display:flex;flex-direction:column;background:red\">*</div>", "<div style=\"position:absolute;background:red\">*</div>"])
            AssertShows(box.Replace("*", inside), $"0 0 {width} {height} red");
    }

    /// <summary>In a flex box, a grid is as wide as its columns or its style say, with the border around that.</summary>
    [Theory]
    [InlineData("width:90px", 94)]
    [InlineData("width:50px", 54)]
    [InlineData("min-width:90px", 94)]
    [InlineData("width:20px;min-width:90px", 94)]
    [InlineData("flex:0 1 20px", 74)]
    [InlineData("flex:0 1 20px;min-width:50px", 54)]
    public void A_Grid_In_A_Flex_Box_Has_Its_Width(string style, int width)
    {
        string grid = GridPage.Grid($"background:red;border:2px solid red;grid-template-columns:30px 40px;{style}", "<div style=\"height:10px\"></div>");
        AssertShows($"<div style=\"display:flex\">{grid}</div>", $"0 0 {width} 14 red");
        AssertShows($"<div style=\"display:flex;align-items:center;height:34px\">{grid}</div>", $"0 10 {width} 14 red");
        AssertShows($"<div style=\"display:flex;float:left\">{grid}</div>", $"0 0 {width} 14 red");

        // The flex box is as wide as the grid if it is measured itself.
        string clear = grid.Replace("red", "transparent");
        AssertShows($"<div style=\"display:grid;grid-template-columns:min-content\"><div style=\"display:flex;background:red\">{clear}</div></div>", $"0 0 {width} 14 red");
    }

    /// <summary>A day has 1440 minutes. A list that is not valid is none, and what never ends does.</summary>
    [Theory]
    [InlineData("grid-template-rows:repeat(1440,0.0625px);grid-template-columns:60px 60px", "{grid-row:1/span 480} + {grid-row:481/span 160;grid-column:2} + {grid-row:961/-1}", "0 0 60 30 red, 60 30 60 10 lime, 0 60 60 30 blue, 0 90 200 4 black")]
    [InlineData("grid-template-columns:50px 50px", "20x10 {grid-row:span 99999999} + 20x10", "0 0 50 10 red, 50 0 50 10 lime, 0 10 200 4 black")]
    [InlineData("grid-template-columns:50px 50px;column-gap:5000px", "20x10 + 20x10", "0 0 50 10 red, 0 10 200 4 black")]
    [InlineData("grid-template-columns:50px 50px;gap:foo;grid-template-areas:'", "20x10 + 20x10", "0 0 50 10 red, 50 0 50 10 lime, 0 10 200 4 black")]
    [InlineData("grid-template-columns:50px 50px", "{height:stretch;grid-row:1} + 20x30 + {width:stretch;height:10px}", "0 0 50 30 red, 50 0 50 30 lime, 0 30 50 10 blue, 0 40 200 4 black")]
    [InlineData("grid-template-columns:50px foo", "20x10 + 20x10", "0 0 200 10 red, 0 10 200 10 lime, 0 20 200 4 black")]
    [InlineData("grid-template-columns:50px -1px", "20x10 + 20x10", "0 0 200 10 red, 0 10 200 10 lime, 0 20 200 4 black")]
    [InlineData("grid-template-columns:minmax(1fr,50px)", "20x10 + 20x10", "0 0 200 10 red, 0 10 200 10 lime, 0 20 200 4 black")]
    public void Odd_Lists_Do_No_Harm(string grid, string items, string boxes) => AssertShows(Of(grid, items), boxes);

    /// <summary>All places are numbers, however long something is, and layout ends.</summary>
    [Theory]
    [InlineData("grid-template-columns:1e40px 1fr;gap:1e40px")]
    [InlineData("grid-template-rows:1e40px 1fr;row-gap:1e9%")]
    [InlineData("grid-template:repeat(9999,repeat(9999,repeat(9999,1px)))/repeat(auto-fill,1e-9px)")]
    [InlineData("grid-auto-columns:1e30fr;grid-auto-rows:0fr;grid-auto-flow:column dense")]
    public void Endless_Grids_End(string grid)
    {
        using var container = TiledPaint.Lay(Of(grid, "20x10 + 20x10 {grid-area:span 9999/span 9999} + {}"), Width, Height);

        Assert.All(In(container.LatestFragmentTree!), static fragment => Assert.True(float.IsFinite(fragment.Bounds.Right) && float.IsFinite(fragment.Bounds.Bottom)));

        static IEnumerable<Fragment> In(Fragment fragment) => fragment.Children.SelectMany(In).Prepend(fragment);
    }
}
