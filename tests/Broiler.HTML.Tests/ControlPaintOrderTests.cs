using static Broiler.HTML.Tests.ShownBoxes;

namespace Broiler.HTML.Tests;

/// <summary>
/// What lies over a <c>progress</c>, a <c>meter</c> and a list box: whatever comes after them on a line, unless the page
/// itself gives the control a <c>position</c> (CSS 2.1 Appendix E).
/// </summary>
/// <remarks>
/// The renderer places the bar and the rows of these controls by <c>position</c>. The controls were painted as if the page
/// had done that, and covered the text after them. What these pages show is what Chromium shows.
/// </remarks>
public sealed class ControlPaintOrderTests
{
    private const string Under = "0 0 100 20 #ddd, 0 0 50 20 #0a84ff, 10 5 30 30 #c33";
    private const string Over = "10 5 30 30 #c33, 0 0 100 20 #ddd, 0 0 50 20 #0a84ff";

    [Theory]
    [InlineData("", Under)]
    [InlineData("display:inline-block;vertical-align:top", Under)]
    // Without a position there is no z-index either.
    [InlineData("z-index:5", Under)]
    [InlineData("position:static", Under)]
    [InlineData("position:relative", Over)]
    [InlineData("position:relative;z-index:5", Over)]
    [InlineData("position:relative;z-index:-1", Under)]
    [InlineData("opacity:.99999", Over)]
    public void A_Bar_Lies_Under_What_Comes_After_It(string style, string boxes)
    {
        string look = $"display:block;width:100px;height:20px;border:0 solid;background:#ddd;{style}";
        string after = "<div style=\"margin-top:-15px\">" + Letter("30x30", "#c33", "margin-left:10px") + "</div>";

        AssertShows($"<div style=\"height:20px\"><progress value=\".5\" style=\"{look}\"></progress></div>{after}", boxes);
        AssertShows($"<div style=\"height:20px\"><meter value=\".5\" style=\"{look}\"></meter></div>{after}", boxes.Replace("#0a84ff", "#4caf50"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("appearance:none")]
    [InlineData("writing-mode:vertical-rl")]
    public void A_List_Box_Lies_Under_What_Comes_After_It(string style) => AssertShows(
        $"<div style=\"height:0\"><select multiple style=\"{style}\"><option>a<option>b</select></div>" + Letter("200x120", "#c33"),
        "0 0 200 120 #c33");
}
