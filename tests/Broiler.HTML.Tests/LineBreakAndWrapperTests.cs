using System.Drawing;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// The two passes that walk a block's children once: a <c>&lt;br&gt;</c> ends a line or makes an empty one
/// depending on what precedes it, and inline content beside blocks is wrapped run by run.
/// </summary>
public sealed class LineBreakAndWrapperTests
{
    private const int LineHeight = 30;

    /// <summary>
    /// How many lines are above the "b". A <c>&lt;br&gt;</c> after text or an inline block ends that line;
    /// at the start of a block, after a block or after another <c>&lt;br&gt;</c> it makes an empty one; an
    /// absolutely positioned box, a float or a hidden box beside it changes nothing.
    /// </summary>
    [Theory]
    [InlineData("b", 0)]
    [InlineData("a<br>b", 1)]
    [InlineData("a<br><br>b", 2)]
    [InlineData("<br>b", 1)]
    [InlineData("<br><br>b", 2)]
    [InlineData("<div>d</div><br>b", 2)]
    [InlineData("<div>d</div>a<br>b", 2)]
    [InlineData("a<br><div>d</div><br>b", 3)]
    [InlineData("<span style=\"position:absolute\">x</span><br>b", 1)]
    [InlineData("a<span style=\"position:absolute\">x</span><br>b", 1)]
    [InlineData("<div style=\"position:absolute\">x</div>a<br><br>b", 2)]
    [InlineData("<span style=\"display:inline-block;width:9px;height:9px\"></span><br>b", 1)]
    [InlineData("<table style=\"display:inline-table;vertical-align:top\" cellspacing=\"0\" cellpadding=\"0\"><tr><td>a</td></tr></table><br>b", 1)]
    // After an inline box it matters what is at the end of that.
    [InlineData("<i>a</i><br>b", 1)]
    [InlineData("<i>a<br>c</i><br>b", 2)]
    [InlineData("<i><br>a</i><br>b", 2)]
    [InlineData("<i><br>a</i><br><br>b", 3)]
    [InlineData("<i>a<br></i><br>b", 2)]
    [InlineData("<i><br></i><u>a</u><br>b", 2)]
    [InlineData("a<br><i><br></i><i><u><br>c</u></i>b", 3)]
    [InlineData("<i><div>d</div>a</i><br>b", 2)]
    [InlineData("<i>a<div>d</div></i><br>b", 3)]
    // What floats, or is not displayed, is on no line. A cell and a list item begin with an empty one.
    [InlineData("<i style=\"float:right\">x</i><br>b", 1)]
    [InlineData("a<br><i style=\"display:none\">x</i><br>b", 2)]
    [InlineData("a<br style=\"display:none\"> b", 0)]
    [InlineData("<ul style=\"margin:0\"><li>a<li><br>b</ul>", 2)]
    [InlineData("<table style=\"border-spacing:0\"><tr><td style=\"padding:0\">a<td style=\"padding:0\"><br>b</table>", 1)]
    [InlineData("a<i style=\"float:right\">x</i><br>b", 1)]
    [InlineData("a<br><i style=\"float:right\">x</i><br>b", 2)]
    [InlineData("a<br><b><br></b>b", 2)]
    [InlineData("<b>a<br></b><br>b", 2)]
    [InlineData("a <br style=\"display:none\">b", 0)]
    // White space that is kept is on the line, and a line feed that is kept ends it.
    [InlineData("<div style=\"white-space:pre\"><b> </b><br>b</div>", 1)]
    [InlineData("<div style=\"white-space:pre\"> \n<br>b</div>", 2)]
    [InlineData("<div style=\"white-space:pre\">\n<br>b</div>", 2)]
    [InlineData("<div style=\"white-space:pre\"><b> </b>\n<br>b</div>", 2)]
    [InlineData("<div style=\"white-space:pre\"><b> \n<br></b>b</div>", 2)]
    [InlineData("<div style=\"white-space:pre-line\">&nbsp;\n<br>b</div>", 2)]
    public void A_Line_Break_Ends_A_Line_Or_Makes_An_Empty_One(string body, int linesAbove)
    {
        var words = Words(body);

        Assert.Equal(words("b").Top, FirstLine + linesAbove * LineHeight, 1);
    }

    /// <summary>
    /// Text, a block, a run of three inline boxes, a block, text: each run is a line of its own between
    /// the blocks, in the order of the source.
    /// </summary>
    [Fact]
    public void Inline_Runs_Between_Blocks_Keep_Their_Order()
    {
        var words = Words("one<div>two</div>three <i>four</i> <b>five</b><div>six</div>seven");

        float[] tops = [words("one").Top, words("two").Top, words("three").Top, words("six").Top, words("seven").Top];
        Assert.Equal(Enumerable.Range(0, 5).Select(static line => FirstLine + line * LineHeight), tops);
        Assert.Equal(words("three").Top, words("four").Top);
        Assert.Equal(words("three").Top, words("five").Top);
        Assert.True(words("three").Left < words("four").Left && words("four").Left < words("five").Left);
    }

    private static float FirstLine { get; } = Words("b")("b").Top;

    private static Func<string, RectangleF> Words(string body)
    {
        using var container = TestContent.Container();
        container.MaxSize = new SizeF(300, 400);
        container.SetHtmlWithStyleSet(
            $"<!DOCTYPE html><body style=\"margin:0;font:20px/{LineHeight}px sans-serif\">{body}</body>", null, "https://example.test/");
        container.PerformLayout();
        var words = container.CreateDisplayList().Items.OfType<DrawTextItem>().ToList();
        return text => Assert.Single(words, word => word.Text == text).Bounds;
    }
}
