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

    /// <summary>An item can also name an area. The shorthands <c>grid</c> and <c>grid-template</c> can list areas and tracks together.</summary>
    [Theory]
    [InlineData("grid-template-areas:'a a b' 'c c b';grid-template-columns:40px 60px 100px;grid-auto-rows:20px", "{grid-area:b} + {grid-area:c} + {grid-area:a}", "100 0 100 40 red, 0 20 100 20 lime, 0 0 100 20 blue, 0 40 200 4 black")]
    [InlineData("grid-template-areas:'top top' 'side main';grid-template-columns:50px 1fr;grid-template-rows:20px 40px", "{grid-area:main} + {grid-area:side} + {grid-area:top}", "50 20 150 40 red, 0 20 50 40 lime, 0 0 200 20 blue, 0 60 200 4 black")]
    [InlineData("grid-template-areas:'a . b';grid-template-columns:40px 40px 40px;grid-auto-rows:20px", "{} + {grid-area:b} + {grid-column:a-start/b-end}", "0 0 40 20 red, 80 0 40 20 lime, 0 20 120 20 blue, 0 40 200 4 black")]
    [InlineData("grid-template-areas:'a b';grid-auto-rows:20px;width:180px", "{grid-area:b} + {grid-column:b-end}", "60 0 60 20 red, 120 0 60 20 lime, 0 20 200 4 black")]
    [InlineData("grid-template:'a b' 30px 'a c' 20px/60px 1fr", "{grid-area:a} + {grid-area:c} + {grid-area:b}", "0 0 60 50 red, 60 30 140 20 lime, 60 0 140 30 blue, 0 50 200 4 black")]
    [InlineData("grid-template:20px 30px/60px 1fr", "{} + {} + {} + {}", "0 0 60 20 red, 60 0 140 20 lime, 0 20 60 30 blue, 60 20 140 30 gold, 0 50 200 4 black")]
    [InlineData("grid:20px 30px/60px 1fr", "{} + {} + {} + {}", "0 0 60 20 red, 60 0 140 20 lime, 0 20 60 30 blue, 60 20 140 30 gold, 0 50 200 4 black")]
    [InlineData("grid:'a b' 30px 'c c' 20px/60px 1fr", "{grid-area:c} + {grid-area:b} + {grid-area:a}", "0 30 200 20 red, 60 0 140 30 lime, 0 0 60 30 blue, 0 50 200 4 black")]
    [InlineData("grid:auto-flow 25px/60px 1fr", "{} + {} + {}", "0 0 60 25 red, 60 0 140 25 lime, 0 25 60 25 blue, 0 50 200 4 black")]
    [InlineData("grid:20px 20px/auto-flow 60px", "{} + {} + {}", "0 0 60 20 red, 0 20 60 20 lime, 60 0 60 20 blue, 0 40 200 4 black")]
    [InlineData("grid:auto-flow dense 25px/repeat(4,50px)", "{grid-column:span 3} + {grid-column:span 2} + {}", "0 0 150 25 red, 0 25 100 25 lime, 150 0 50 25 blue, 0 50 200 4 black")]
    [InlineData("grid-template-columns:90px;grid:none;grid-auto-rows:20px", "{} + {}", "0 0 200 20 red, 0 20 200 20 lime, 0 40 200 4 black")]
    [InlineData("grid-template-areas:'a a b' 'c c b';grid-template-columns:40px 60px 100px;grid-auto-rows:20px", "{grid-column:a;grid-row:c} + {grid-row:b;grid-column:b}", "0 20 100 20 red, 100 0 100 40 lime, 0 40 200 4 black")]
    [InlineData("grid-template-areas:'a b c';grid-auto-rows:20px;width:180px", "{grid-column:1/-1} + {grid-area:b} + {grid-column:-2}", "0 20 180 20 red, 60 0 60 20 lime, 120 40 60 20 blue, 0 60 200 4 black")]
    [InlineData("grid-auto-flow:column;grid-auto-rows:50px;grid:20px/60px 60px", "10x10 + 10x10 + 10x10", "0 0 60 20 red, 60 0 60 20 lime, 0 20 60 10 blue, 0 30 200 4 black")]
    public void Areas_Have_Names(string grid, string items, string boxes) => AssertShows(Of(grid, items), boxes);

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

    /// <summary>An item with a shape keeps that. What its height gives it for a width counts in its column.</summary>
    [Theory]
    [InlineData("grid-template-columns:1fr 1fr", "{aspect-ratio:2} + 20x10", "0 0 100 50 red, 100 0 100 50 lime, 0 50 200 4 black")]
    [InlineData("grid-template-columns:repeat(4,1fr);gap:4px;width:172px", "{aspect-ratio:1} + {aspect-ratio:1} + {aspect-ratio:1} + {aspect-ratio:1} + {aspect-ratio:1}", "0 0 40 40 red, 44 0 40 40 lime, 88 0 40 40 blue, 132 0 40 40 gold, 0 44 40 40 aqua, 0 84 200 4 black")]
    [InlineData("grid-template-columns:80px 1fr;height:40px", "{aspect-ratio:1} + {aspect-ratio:1;align-self:stretch}", "0 40 200 4 black, 0 0 80 80 red, 80 0 120 120 lime")]
    [InlineData("grid-template-columns:auto 1fr;grid-template-rows:40px", "{aspect-ratio:2;height:40px} + 30x10", "0 0 80 40 red, 80 0 120 40 lime, 0 40 200 4 black")]
    [InlineData("grid-template-columns:1fr 1fr;grid-template-rows:1fr 1fr;aspect-ratio:2", "{} + {} + {} + {}", "0 0 100 50 red, 100 0 100 50 lime, 0 50 100 50 blue, 100 50 100 50 gold, 0 100 200 4 black")]
    [InlineData("grid-template-columns:60px 1fr", "{aspect-ratio:1;width:40px} + 30x50", "0 0 40 40 red, 60 0 140 50 lime, 0 50 200 4 black")]
    [InlineData("grid-template-columns:60px 1fr", "{aspect-ratio:1;width:40px;align-self:stretch} + 30x60", "0 0 40 60 red, 60 0 140 60 lime, 0 60 200 4 black")]
    [InlineData("grid-template-columns:auto 1fr;grid-template-rows:40px", "{aspect-ratio:2;align-self:stretch} + 30x10", "0 0 80 40 red, 80 0 120 40 lime, 0 40 200 4 black")]
    [InlineData("grid-template-columns:auto 1fr;grid-auto-rows:20px", "50x10 {aspect-ratio:1;height:20px} + 10x10 + 50x10 {aspect-ratio:1;height:20px;min-width:0}", "0 0 50 20 red, 50 0 150 20 lime, 0 20 20 20 blue, 0 40 200 4 black")]
    public void Items_Keep_Their_Shape(string grid, string items, string boxes) => AssertShows(Of(grid, items), boxes);

    /// <summary>An item that is not in the flow is where it would be as the only one, or in the area that it names if the grid is positioned.</summary>
    [Theory]
    [InlineData(Fields + ";position:relative", "{position:absolute;top:5px;right:5px;width:20px;height:10px} + {} + {}", "0 0 50 30 lime, 50 0 50 30 blue, 0 60 200 4 black, 175 5 20 10 red")]
    [InlineData(Fields + ";position:relative;width:120px;padding:10px", "{position:absolute;inset:0} + 10x10", "10 10 50 30 lime, 0 80 200 4 black, 0 0 140 80 red")]
    [InlineData(Fields + ";position:relative;width:100px", "{position:absolute;grid-area:2/2;inset:5px} + 10x10 + 10x10", "0 0 50 30 lime, 50 0 50 30 blue, 0 60 200 4 black, 55 35 40 20 red")]
    [InlineData(Fields + ";position:relative;width:120px;padding:10px", "{position:absolute;grid-column:2;top:0;left:0;width:20px;height:50%} + 10x10", "10 10 50 30 lime, 0 80 200 4 black, 60 0 20 40 red")]
    [InlineData(Fields + ";position:relative;place-items:center", "10x10 + {position:absolute;width:20px;height:10px}", "20 10 10 10 red, 0 60 200 4 black, 90 25 20 10 lime")]
    [InlineData(Fields + ";place-items:end", "{position:absolute;width:20px;height:10px} + 10x10", "40 20 10 10 lime, 0 60 200 4 black, 180 50 20 10 red")]
    [InlineData(Fields, "10x10 + {position:absolute;width:20px;height:10px} + 10x10 + 10x10", "0 0 50 30 red, 50 0 50 30 blue, 0 30 50 30 gold, 0 60 200 4 black, 0 0 20 10 lime")]
    [InlineData(Fields + ";position:relative", "10x10 + {position:absolute;width:20px;height:10px;place-self:center}", "0 0 50 30 red, 0 60 200 4 black, 90 25 20 10 lime")]
    [InlineData(Fields + ";position:relative;direction:rtl", "10x10 + {position:absolute;width:20px;height:10px} + {position:absolute;grid-column:1;width:10px;height:10px;top:20px}", "150 0 50 30 red, 0 60 200 4 black, 180 0 20 10 lime, 190 20 10 10 blue")]
    public void Placed_Items_Take_No_Cell(string grid, string items, string boxes) => AssertShows(Of(grid, items), boxes);

    /// <summary>Whatever puts a grid elsewhere takes along what is placed in it.</summary>
    [Theory]
    [InlineData("<div>*</div>", "left:30px;top:20px")]
    [InlineData("<div style=\"position:relative;left:10px;top:20px\">*</div>", "left:20px")]
    [InlineData("<div style=\"display:flex;width:130px;height:80px;align-items:end;justify-content:end\">*</div>", "")]
    [InlineData("<div style=\"display:grid;width:130px;height:80px;place-content:end\">*</div>", "")]
    [InlineData("<table style=\"border-spacing:0;height:80px\"><tr><td style=\"padding:0 0 0 30px;vertical-align:bottom\">*</table>", "")]
    [InlineData("<div style=\"font-size:0;padding-left:30px\">*<i style=\"display:inline-block;vertical-align:top;height:80px\"></i></div>", "display:inline-grid;vertical-align:bottom")]
    public void Placed_Items_Move_With_The_Grid(string around, string style)
    {
        string first = Box("20x10", "red", "position:absolute;right:0;top:0"), last = Box("0x10", "blue", "position:absolute;grid-area:2/2;left:5px;bottom:0;width:20px");

        AssertShows(
            around.Replace("*", Grid($"{Fields};position:relative;width:100px;{style}", first, Box("10x10", "gold"), last)),
            "30 20 10 10 gold, 110 20 20 10 red, 85 70 20 10 blue");
    }
}
