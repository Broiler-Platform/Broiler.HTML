using static Broiler.HTML.Tests.GridPage;
using static Broiler.HTML.Tests.ShownBoxes;

namespace Broiler.HTML.Tests;

/// <summary>In which cells of a grid its items are, and where in them, as in browsers (CSS Grid 2 §8 to §11, CSS Box Alignment 3).</summary>
public sealed class GridPlaceTests
{
    private const string Cells = "grid-template-columns:repeat(4,50px);grid-auto-rows:20px", Fields = "grid-template-columns:50px 50px;grid-template-rows:30px 30px";

    /// <summary>An item goes to the lines that it names, or to the next cells that are free.</summary>
    [Theory]
    [InlineData(Cells, "{grid-column:2} + {grid-column:4} + {}", "50 0 50 20 red, 150 0 50 20 lime, 0 20 50 20 blue, 0 40 200 4 black")]
    [InlineData(Cells, "{grid-column:1/3} + {grid-column:span 2} + {grid-column:span 3}", "0 0 100 20 red, 100 0 100 20 lime, 0 20 150 20 blue, 0 40 200 4 black")]
    [InlineData(Cells, "{grid-column:1/-1} + {grid-column:-2} + {grid-row:1}", "0 20 200 20 red, 150 40 50 20 lime, 0 0 50 20 blue, 0 60 200 4 black")]
    [InlineData(Cells, "{grid-row:2;grid-column:2/span 2} + {} + {}", "50 20 100 20 red, 0 0 50 20 lime, 50 0 50 20 blue, 0 40 200 4 black")]
    [InlineData(Cells, "{grid-column:3/2} + {grid-column:2/2} + {grid-column:span 2/4}", "50 0 50 20 red, 50 20 50 20 lime, 50 40 100 20 blue, 0 60 200 4 black")]
    [InlineData(Cells, "{grid-row:span 2} + {grid-column:span 3} + {grid-column:span 2} + {}", "0 0 50 40 red, 50 0 150 20 lime, 50 20 100 20 blue, 150 20 50 20 gold, 0 40 200 4 black")]
    [InlineData(Cells + ";grid-auto-flow:dense", "{grid-column:span 3} + {grid-column:span 2} + {}", "0 0 150 20 red, 0 20 100 20 lime, 150 0 50 20 blue, 0 40 200 4 black")]
    [InlineData(Cells + ";grid-auto-flow:row", "{grid-column:span 3} + {grid-column:span 2} + {}", "0 0 150 20 red, 0 20 100 20 lime, 100 20 50 20 blue, 0 40 200 4 black")]
    [InlineData("grid-template-rows:20px 20px;grid-auto-flow:column;grid-auto-columns:40px", "{} + {} + {grid-row:span 2} + {}", "0 0 40 20 red, 0 20 40 20 lime, 40 0 40 40 blue, 80 0 40 20 gold, 0 40 200 4 black")]
    [InlineData("grid-template-rows:20px 20px 20px;grid-auto-flow:column dense;grid-auto-columns:40px", "{grid-row:span 2} + {grid-row:span 2} + {}", "0 0 40 40 red, 40 0 40 40 lime, 0 40 40 20 blue, 0 60 200 4 black")]
    [InlineData(Cells, "{order:2} + {} + {order:-1}", "100 0 50 20 red, 50 0 50 20 lime, 0 0 50 20 blue, 0 20 200 4 black")]
    [InlineData("grid-template-columns:40px 40px;grid-auto-columns:30px;grid-auto-rows:20px", "{grid-column:-4} + {} + {}", "0 0 30 20 red, 30 0 40 20 lime, 70 0 40 20 blue, 0 20 200 4 black")]
    [InlineData(Cells, "{grid-column:span 6} + {}", "0 0 200 20 red, 0 20 50 20 lime, 0 40 200 4 black")]
    [InlineData("grid-template-columns:[a] 40px [b] 40px [c] 40px [a];grid-auto-rows:20px", "{grid-column:b} + {grid-column:a 2/c} + {grid-column:a/span b}", "40 0 40 20 red, 80 0 40 20 lime, 0 20 40 20 blue, 0 40 200 4 black")]
    [InlineData("grid-template-columns:repeat(3,[x] 30px [y] 20px);grid-auto-rows:20px", "{grid-column:x 2/y 3} + {grid-column:y} + {grid-column:x -1}", "50 0 80 20 red, 30 20 20 20 lime, 100 20 30 20 blue, 0 40 200 4 black")]
    [InlineData(Cells, "{grid-area:2/1/4/3} + {grid-column-start:3} + {grid-row-start:3;grid-column-end:5}", "0 20 100 40 red, 100 0 50 20 lime, 150 40 50 20 blue, 0 60 200 4 black")]
    [InlineData(Cells, "{grid-column:0} + {grid-column:nowhere} + {}", "0 0 50 20 red, 0 20 50 20 blue, 0 40 200 4 black")]
    [InlineData(Cells, "{} + 30x10 {display:none} + {}", "0 0 50 20 red, 50 0 50 20 blue, 0 20 200 4 black")]
    [InlineData(Cells, "{grid-area:2/1} + {grid-row:span 2} + {}", "0 20 50 20 red, 50 0 50 40 lime, 100 0 50 20 blue, 0 40 200 4 black")]
    [InlineData("grid-template-columns:repeat(4,30px);grid-auto-columns:30px;grid-auto-rows:20px", "{grid-area:1/2} + {grid-row:1;grid-column:span 2} + {grid-row:1}", "30 0 30 20 red, 60 0 60 20 lime, 120 0 30 20 blue, 0 20 200 4 black")]
    public void Items_Find_Their_Cells(string grid, string items, string boxes) => AssertShows(Of(grid, items), boxes);

    /// <summary>An item fills its area unless it or the grid says something else.</summary>
    [Theory]
    [InlineData(Fields + ";justify-items:center;align-items:center", "20x10 + 20x10 + 20x10 {justify-self:end;align-self:start} + 20x10 {justify-self:stretch}", "15 10 20 10 red, 65 10 20 10 lime, 30 30 20 10 blue, 50 40 50 10 gold, 0 60 200 4 black")]
    [InlineData(Fields + ";place-items:end", "20x10 + 20x10 {place-self:start center}", "30 20 20 10 red, 65 0 20 10 lime, 0 60 200 4 black")]
    [InlineData(Fields + ";place-items:center stretch", "20x10 + 20x10 {place-self:auto end}", "0 10 50 10 red, 80 10 20 10 lime, 0 60 200 4 black")]
    [InlineData(Fields + ";width:140px;height:100px;place-content:center", "{} + {} + {} + {}", "20 20 50 30 red, 70 20 50 30 lime, 20 50 50 30 blue, 70 50 50 30 gold, 0 100 200 4 black")]
    [InlineData(Fields + ";width:140px;height:80px;place-content:end space-between", "{} + {} + {} + {}", "0 20 50 30 red, 90 20 50 30 lime, 0 50 50 30 blue, 90 50 50 30 gold, 0 80 200 4 black")]
    [InlineData(Fields, "20x10 {margin:auto} + 20x10 {margin-left:auto} + 20x10 {margin-top:auto} + 20x10 {margin:5px}", "15 10 20 10 red, 80 0 20 30 lime, 0 50 50 10 blue, 55 35 40 20 gold, 0 60 200 4 black")]
    [InlineData(Fields, "20x10 {width:20px;height:10px;margin:auto} + {width:50%;height:50%} + {min-height:40px} + {max-width:20px;max-height:10px}", "0 60 200 4 black, 15 10 20 10 red, 50 0 25 15 lime, 0 30 50 40 blue, 50 30 20 10 gold")]
    [InlineData(Fields + ";align-items:end", "20x10 + 20x40", "0 20 50 10 red, 50 -10 50 40 lime, 0 60 200 4 black")]
    [InlineData(Fields + ";justify-items:center", "20x10 + 70x10 {width:max-content} + 70x10 {width:max-content;justify-self:safe center}", "15 0 20 30 red, 40 0 70 30 lime, 0 30 70 30 blue, 0 60 200 4 black")]
    [InlineData(Fields, "20x10 {justify-self:start} + 20x10 20x10 20x10 {justify-self:start} + 20x10 {justify-self:left;align-self:end} + 20x10 {justify-self:right}", "0 0 20 30 red, 50 0 50 30 lime, 0 50 20 10 blue, 80 30 20 30 gold, 0 60 200 4 black")]
    [InlineData(Fields + ";direction:rtl", "20x10 {justify-self:start} + 20x10 {justify-self:end} + 20x10 {justify-self:left} + 20x10 {margin-right:auto}", "180 0 20 30 red, 100 0 20 30 lime, 150 30 20 30 blue, 100 30 20 30 gold, 0 60 200 4 black")]
    [InlineData(Fields, "20x10 {position:relative;left:10px;top:50%} + {}", "50 0 50 30 lime, 0 60 200 4 black, 10 15 50 30 red")]
    [InlineData(Fields, "{align-self:stretch;height:20px} + {justify-self:stretch;width:20px}", "0 0 50 20 red, 50 0 20 30 lime, 0 60 200 4 black")]
    public void Items_Are_Aligned_In_Their_Areas(string grid, string items, string boxes) => AssertShows(Of(grid, items), boxes);
}
