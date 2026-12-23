using System.Drawing;
using Broiler.HTML.Image;
using Broiler.Layout.IR;

namespace Broiler.HTML.Tests;

/// <summary>
/// A no-break space is text, and so are an em space and the like. Only the ASCII white space of HTML collapses (CSS
/// Text 3 §4.1).
/// </summary>
/// <remarks>
/// A text of such spaces alone was dropped unless it was all that is in its element, or had inline elements on both
/// sides. So a blank line made with one was lost as soon as anything else was in the block, and what follows moved up.
/// The numbers are those of Chromium 159 for the same markup.
/// </remarks>
public sealed class NoBreakSpaceTests
{
    private const int LineHeight = 30;
    private const int Width = 300;

    /// <summary>
    /// How many lines are above the "b" with a no-break space in the place of the underscore, and with an ordinary one.
    /// </summary>
    [Theory]
    [InlineData("_<div>b</div>", 1, 0)]
    [InlineData("a<br>_<div>b</div>", 2, 1)]
    [InlineData("<div>a</div>_<div>b</div>", 2, 1)]
    [InlineData("<a name=\"x\"></a>_<div>b</div>", 1, 0)]
    [InlineData("<script>1</script>_<div>b</div>", 1, 0)]
    [InlineData("<i style=\"float:left;width:9px;height:9px\"></i>_<div>b</div>", 1, 0)]
    [InlineData("_<i style=\"float:left;width:9px;height:9px\"></i><div>b</div>", 1, 0)]
    [InlineData("<i style=\"position:absolute\"></i>_<div>b</div>", 1, 0)]
    [InlineData("<p style=\"margin:0\"><b></b>_</p>b", 1, 0)]
    [InlineData("<table cellspacing=\"0\" cellpadding=\"0\"><tr><td><a></a>_</td></tr></table>b", 1, 0)]
    [InlineData("<span>a<div>c</div>_</span><div>b</div>", 3, 2)]
    // A line break ends such a line. It does not make another one.
    [InlineData("a<br>_<br>b", 2, 2)]
    [InlineData("<span>_</span><br>b", 1, 1)]
    [InlineData("<span>_<br></span>b", 1, 1)]
    [InlineData("_<span><br></span>b", 1, 1)]
    [InlineData("<span>a<br>_<br>b</span>", 2, 2)]
    [InlineData("<span>a<br>_</span><br>b", 2, 2)]
    [InlineData("a<script>1</script>_<br>b", 1, 1)]
    // The legend of a fieldset stays the first box in it.
    [InlineData("<fieldset style=\"margin:0;padding:0;border:0\">_<legend style=\"padding:0\">a</legend>b</fieldset>", 1, 1)]
    [InlineData("<fieldset style=\"margin:0;padding:0;border:0\"><legend style=\"padding:0\">a</legend>_<div>b</div></fieldset>", 2, 1)]
    public void It_Is_Text_On_Its_Line(string body, int linesAbove, int withOrdinarySpace)
    {
        Assert.Equal(linesAbove, LinesAbove(body.Replace("_", "&nbsp;")));
        Assert.Equal(withOrdinarySpace, LinesAbove(body.Replace("_", " ")));
    }

    /// <summary>How many lines are above the "b" with these characters on the line before it.</summary>
    [Theory]
    [InlineData("&nbsp;&nbsp;", 2)]
    [InlineData(" &nbsp; ", 2)]
    [InlineData("&emsp;", 2)]
    [InlineData("&thinsp;", 2)]
    [InlineData("&#x202f;", 2)]
    [InlineData("&#x3000;", 2)]
    [InlineData(" ", 1)]
    [InlineData("\n", 1)]
    [InlineData(" \r\n\t ", 1)]
    public void So_Is_Every_Space_That_Does_Not_Collapse(string spaces, int linesAbove) =>
        Assert.Equal(linesAbove, LinesAbove($"a<br>{spaces}<div>b</div>"));

    /// <summary>At the end of a line it takes the room that it has between two words.</summary>
    [Theory]
    [InlineData("&nbsp;")]
    [InlineData("&nbsp;&nbsp;")]
    [InlineData("&emsp;")]
    public void It_Is_As_Wide_At_The_End_Of_A_Line(string spaces)
    {
        float widthWithWord = Words($"<b>a</b>{spaces}<b>b</b>")("b").Left;

        Assert.Equal(Width - widthWithWord, Words($"<div style=\"text-align:right\"><b>a</b>{spaces}</div>")("a").Left, 0.1f);
    }

    /// <summary>An ordinary space takes none there.</summary>
    [Theory]
    [InlineData("<b>a</b> ")]
    [InlineData("<b>a</b> <script>1</script>")]
    [InlineData("<b>a</b> <div>b</div>")]
    public void An_Ordinary_Space_Takes_No_Room_There(string line) =>
        Assert.Equal(Width, Words($"<div style=\"text-align:right\">{line}</div>")("a").Right, 0.1f);

    /// <summary>
    /// A browser moves it out of a table, onto a line of its own above that. The parser leaves it in the table, where it
    /// must not be a cell.
    /// </summary>
    [Theory]
    [InlineData("<tr>&nbsp;<td>a</td>&nbsp;<td>b</td>&nbsp;</tr>")]
    [InlineData("&nbsp;<tbody>&nbsp;<tr><td>a</td><td>b</td></tr>&nbsp;</tbody>&nbsp;")]
    [InlineData("<thead>&nbsp;<tr><td>a</td><td>b</td></tr></thead><tfoot>&nbsp;<tr><td>d</td></tr></tfoot>")]
    public void It_Is_No_Cell_Of_A_Table(string rows)
    {
        var expected = Words($"<table>{rows.Replace("&nbsp;", "")}</table>c");
        var words = Words($"<table>{rows}</table>c");

        Assert.Equal((expected("a"), expected("b"), expected("c")), (words("a"), words("b"), words("c")));
    }

    /// <summary>It is copied as it is, without another space beside it.</summary>
    [Theory]
    [InlineData("<b>a</b>&nbsp;<b>b</b>", "a\u00a0b")]
    [InlineData("<b>a</b>&nbsp; <b>b</b>", "a\u00a0 b")]
    [InlineData("<div>a</div>&nbsp;<div>b</div>", "a\n\u00a0\nb")]
    [InlineData("<b>a</b> <b>b</b>", "a b")]
    [InlineData("<div style=\"white-space:pre\"><b>a</b>  <b>b</b></div>", "a  b")]
    public void It_Is_Copied_As_One_Space(string body, string copied)
    {
        using var container = Lay(body);
        container.HandleKeyDown(controlKey: true, aKeyCode: true, cKeyCode: false);

        Assert.Equal(copied, container.GetSelectedText()?.ReplaceLineEndings("\n"));
    }

    private static int LinesAbove(string body) => (int)Math.Round((Words(body)("b").Top - FirstLine) / LineHeight);

    private static float FirstLine { get; } = Words("b")("b").Top;

    private static Func<string, RectangleF> Words(string body)
    {
        using var container = Lay(body);
        var words = container.CreateDisplayList().Items.OfType<DrawTextItem>().ToList();
        return text => Assert.Single(words, word => word.Text == text).Bounds;
    }

    private static HtmlContainer Lay(string body) =>
        TiledPaint.Lay($"<div style=\"font:20px/{LineHeight}px sans-serif\">{body}</div>", Width, 400);
}
